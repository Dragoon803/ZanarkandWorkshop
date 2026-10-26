using System;
using System.Collections.Generic;
using System.Linq;

namespace FFXProjectEditor.FfxLib.Atel;

public sealed partial class AtelScriptDocument
{
    // Serialized unresolved destinations remain unresolved after save/reopen and relocation.
    public const int UnresolvedDestination = -1;
    public const ushort UnresolvedJump = ushort.MaxValue;

    private void AcceptRebuilt(byte[] bytes)
    {
        var rebuilt = Read(bytes, BattleWorkerMappingBytes);
        if (rebuilt.WorkerCount != WorkerCount || rebuilt.ScriptCodeOffset != ScriptCodeOffset)
            throw new InvalidOperationException("Rebuilding changed the worker count or code start.");
        Bytes = rebuilt.Bytes;
        ScriptCodeLength = rebuilt.ScriptCodeLength;
        Workers = rebuilt.Workers;
        Instructions = rebuilt.Instructions;
        Statements = AtelDecompiler.Translate(Instructions, CommandNameResolver, ResolveFloatConstant, Workers);
    }

    public void RewriteCode(int start, int end, byte[] replacement, bool preserveFunctionEntryAtInsertion = false)
    {
        bool Boundary(int offset) => offset == ScriptCodeLength || Instructions.Any(i => i.Offset == offset);
        if (start < 0 || end < start || end > ScriptCodeLength || !Boundary(start) || !Boundary(end))
            throw new InvalidOperationException("A code edit must begin and end on complete instruction boundaries.");
        // Decode before mutating, even if the inserted instructions will merge into an existing translated row.
        ParseInstructions(replacement, 0, replacement.Length);
        if (Bytes.AsSpan(ScriptCodeOffset + start, end - start).SequenceEqual(replacement)) return;
        if (replacement.Length == 0)
        {
            // Every function needs an entry instruction, even when it only returns.
            // Check the whole range so selecting several lines cannot bypass this rule.
            int[] functionStarts = Workers.SelectMany(worker => worker.FunctionOffsets)
                .Where(offset => offset >= 0 && offset < ScriptCodeLength).Distinct().OrderBy(offset => offset).ToArray();
            for (int index = 0; index < functionStarts.Length; index++)
            {
                int nextFunction = index + 1 < functionStarts.Length ? functionStarts[index + 1] : ScriptCodeLength;
                if (start <= functionStarts[index] && end >= nextFunction)
                    throw new InvalidOperationException("Keep at least one line in each function, such as Return (3C).");
            }
        }
        int delta = checked(replacement.Length - (end - start));
        int oldEnd = checked(ScriptCodeOffset + ScriptCodeLength);
        int growth = delta > 0 ? checked((delta + 15) & ~15) : 0;
        var edited = new byte[checked(Bytes.Length + growth)];
        Array.Copy(Bytes, edited, ScriptCodeOffset + start);
        Array.Copy(replacement, 0, edited, ScriptCodeOffset + start, replacement.Length);
        Array.Copy(Bytes, ScriptCodeOffset + end, edited, ScriptCodeOffset + start + replacement.Length,
            ScriptCodeLength - end);
        // Preserve ALL trailing bytes, including unknown data and padding.
        Array.Copy(Bytes, oldEnd, edited, oldEnd + growth, Bytes.Length - oldEnd);
        if (growth > 0) RelocateAbsolutePointers(edited, oldEnd, growth);
        if (delta != 0 || ReadInt32(Bytes, 0) != 0)
            WriteInt32(edited, 0, checked(ScriptCodeLength + delta));
        int functionEnd = Workers.SelectMany(worker => worker.FunctionOffsets)
            .Where(offset => offset > start).DefaultIfEmpty(ScriptCodeLength).Min();
        foreach (var worker in Workers)
        {
            Remap(worker.FunctionTableOffset, worker.FunctionOffsets, true);
            Remap(worker.JumpTableOffset, worker.JumpOffsets, false);
        }
        AcceptRebuilt(edited);

        void Remap(int table, IReadOnlyList<int> offsets, bool functionTable)
        {
            table = RelocatedOffset(table, oldEnd, growth);
            for (int index = 0; index < offsets.Count; index++)
            {
                int offset = offsets[index];
                int mapped = offset;
                // Adding before a function's first line must include the new code
                // in that function. Jumps still follow their original instructions.
                if (functionTable && preserveFunctionEntryAtInsertion && start == end && offset == start)
                    mapped = start;
                else if (offset >= 0 && offset >= end) mapped = checked(offset + delta);
                else if (offset >= start && offset < end)
                {
                    mapped = offset == start && replacement.Length > 0 ? start : UnresolvedDestination;
                    // Deleting the opening lines keeps the function at its next surviving
                    // instruction. Never redirect an empty function into the next function,
                    // or silently repair jumps that targeted deleted instructions.
                    if (functionTable && offset == start && replacement.Length == 0 && end < functionEnd)
                        mapped = start;
                }
                WriteInt32(edited, table + index * 4, mapped);
            }
        }
    }

    private void AllocateWorkerTable(AtelWorker worker, int[] entries, int countField, int pointerField)
    {
        if (entries.Length > ushort.MaxValue) throw new InvalidOperationException("Table count exceeds its storage field.");
        // Copy-on-write avoids changing another worker's shared table.
        int table = checked((Bytes.Length + 3) & ~3);
        var edited = new byte[checked(table + entries.Length * 4)];
        Array.Copy(Bytes, edited, Bytes.Length);
        for (int i = 0; i < entries.Length; i++) WriteInt32(edited, table + i * 4, entries[i]);
        WriteUInt16(edited, worker.HeaderOffset + countField, (ushort)entries.Length);
        WriteInt32(edited, worker.HeaderOffset + pointerField, table);
        WriteInt32(edited, 0x10, checked(ReadInt32(Bytes, 0x10) + edited.Length - Bytes.Length));
        AcceptRebuilt(edited);
    }

    public int AddFloatConstant(int workerIndex, float value)
    {
        if (!Workers.Any(w => w.Index == workerIndex)) throw new InvalidOperationException("Select a worker for the float value.");
        int index = Workers.Max(w => w.FloatConstantCount);
        if (index >= ushort.MaxValue) throw new InvalidOperationException("Float count exceeds its storage field.");
        var staged = Read(Bytes, BattleWorkerMappingBytes);
        foreach (var worker in Workers)
        {
            var values = new int[index + 1];
            worker.FloatConstantBits.ToArray().CopyTo(values, 0);
            values[index] = BitConverter.SingleToInt32Bits(value);
            staged.AllocateWorkerTable(staged.Workers[worker.Index], values, 0x06, 0x1C);
        }
        AcceptRebuilt(staged.Bytes);
        return index;
    }

    public int AddIntegerConstant(int workerIndex, int value)
    {
        var worker = Workers.FirstOrDefault(w => w.Index == workerIndex)
            ?? throw new InvalidOperationException("Select a worker for the integer constant.");
        if (worker.IntegerConstantCount >= ushort.MaxValue)
            throw new InvalidOperationException("Integer constant count exceeds its storage field.");
        int index = worker.IntegerConstantCount;
        AllocateWorkerTable(worker, worker.IntegerConstantValues.Append(value).ToArray(), 0x04, 0x18);
        return index;
    }

    public void SetFunctionDestination(int workerIndex, int functionIndex, int destination)
    {
        var worker = Workers.First(w => w.Index == workerIndex);
        if (functionIndex < 0 || functionIndex >= worker.FunctionCount) throw new InvalidOperationException("Select a function.");
        var entries = worker.FunctionOffsets.ToArray();
        entries[functionIndex] = destination;
        AllocateWorkerTable(worker, entries, 0x08, 0x20);
    }

    public void RemoveWorkerJump(int workerIndex, int jumpIndex)
    {
        var worker = Workers.First(w => w.Index == workerIndex);
        if (jumpIndex < 0 || jumpIndex >= worker.JumpCount) throw new InvalidOperationException("Select an existing jump entry.");
        var staged = Read(Bytes, BattleWorkerMappingBytes);
        var edited = (byte[])Bytes.Clone();
        foreach (var instruction in Instructions.Where(i => IsBranch(i.Opcode) && GetWorkerIndexForCodeOffset(i.Offset) == workerIndex))
        {
            ushort value = instruction.Operand;
            if (value == jumpIndex) value = UnresolvedJump;
            else if (value > jumpIndex && value < worker.JumpCount) value--;
            WriteUInt16(edited, ScriptCodeOffset + instruction.Offset + 1, value);
        }
        staged.ReplaceBytes(edited);
        staged.AllocateWorkerTable(staged.Workers[workerIndex], worker.JumpOffsets.Where((_, i) => i != jumpIndex).ToArray(), 0x0A, 0x24);
        AcceptRebuilt(staged.Bytes);
    }

    private static bool IsBranch(byte opcode) => opcode is 0xB0 or 0xB1 or 0xB2 or 0xD5 or 0xD6 or 0xD7;

    public IReadOnlyList<string> GetLogicWarnings(AtelScriptDocument? baseline = null)
    {
        return GetLogicWarningDetails(baseline).Select(warning => warning.TechnicalDetails).ToArray();
    }

    public IReadOnlyList<AtelLogicWarning> GetLogicWarningDetails(AtelScriptDocument? baseline = null)
    {
        var warnings = new List<AtelLogicWarning>();
        static bool Unknown(AtelInstruction instruction) =>
            AtelOpcodeNames.GetName(instruction.Opcode).StartsWith("OP_") ||
            instruction.Opcode is 0xB5 or 0xD8 && AtelDecompiler.GetCallParameters(instruction.Operand) == null;
        static string UnknownKey(AtelScriptDocument document, AtelInstruction instruction)
        {
            int owner = document.GetWorkerIndexForCodeOffset(instruction.Offset);
            var worker = document.Workers.FirstOrDefault(w => w.Index == owner);
            int function = worker == null ? -1 : Enumerable.Range(0, worker.FunctionCount)
                .Where(f => worker.FunctionOffsets[f] >= 0 && worker.FunctionOffsets[f] <= instruction.Offset)
                .OrderByDescending(f => worker.FunctionOffsets[f]).FirstOrDefault(-1);
            var line = document.Statements.FirstOrDefault(s => s.Offset <= instruction.Offset && instruction.Offset < s.Offset + s.ByteLength);
            // Offsets may move after insertion. Match the complete line within its
            // worker/function, counting occurrences so copied unknown code still warns.
            return $"{owner}:{function}:{instruction.Offset - (line?.Offset ?? instruction.Offset)}:{line?.BytesDisplay ?? Convert.ToHexString(instruction.Bytes)}";
        }
        var existingUnknowns = baseline?.Instructions.Where(Unknown)
            .GroupBy(i => UnknownKey(baseline, i)).ToDictionary(g => g.Key, g => g.Count()) ?? new Dictionary<string, int>();
        var boundaries = Instructions.Select(i => i.Offset).ToHashSet();
        void Warn(AtelLogicWarningKind kind, string message, int? offset = null, AtelWorker? worker = null,
            int function = -1, int? jumpIndex = null, int? sourceWorkerIndex = null)
        {
            var lines = new List<string> { message };
            if (worker == null && offset.HasValue)
                worker = Workers.FirstOrDefault(w => w.Index == GetWorkerIndexForCodeOffset(offset.Value));
            if (worker != null)
            {
                lines.Add($"Worker: {worker.Display}");
                if (function < 0 && offset.HasValue)
                    function = Enumerable.Range(0, worker.FunctionCount)
                        .Where(f => worker.FunctionOffsets[f] >= 0 && worker.FunctionOffsets[f] <= offset.Value)
                        .OrderByDescending(f => worker.FunctionOffsets[f]).FirstOrDefault(-1);
                if (function >= 0)
                    lines.Add($"Function: f{function:X2} — {worker.FunctionName(function)}");
            }
            else lines.Add("Worker / function: unassigned");
            if (offset is int position && boundaries.Contains(position))
            {
                lines.Add($"Location: script offset 0x{position:X4}; Battle Script chunk offset 0x{ScriptCodeOffset + position:X6}");
                int workerStart = worker?.FunctionOffsets.Where(o => o >= 0).DefaultIfEmpty(-1).Min() ?? -1;
                if (workerStart >= 0 && position >= workerStart)
                    lines.Add($"Position within worker: +0x{position - workerStart:X4} bytes from its first function entry");
                if (worker != null && function >= 0 && worker.FunctionOffsets[function] >= 0)
                    lines.Add($"Position within function: +0x{position - worker.FunctionOffsets[function]:X4} bytes");
                var instruction = Instructions.First(i => i.Offset == position);
                lines.Add($"Instruction: {instruction.Display}");
                var statement = Statements.FirstOrDefault(s => s.Offset <= position && position < s.Offset + s.ByteLength);
                if (statement != null)
                {
                    lines.Add($"Battle Logic line 0x{statement.Offset:X4}: {statement.BytesDisplay}");
                    lines.Add($"Interpretation: {statement.Translation}");
                }
            }
            else lines.Add("Line / interpretation: unavailable because the destination has no valid instruction.");
            var affectedInstruction = offset.HasValue ? Instructions.FirstOrDefault(i => i.Offset == offset.Value) : null;
            // Cross-worker jump diagnostics describe the destination above, but the
            // warning belongs to the worker whose jump needs correction.
            warnings.Add(new AtelLogicWarning(kind, sourceWorkerIndex ?? worker?.Index ?? -1,
                function >= 0 ? worker?.FunctionName(function) : null,
                offset, affectedInstruction?.OpcodeName, jumpIndex, string.Join(Environment.NewLine, lines)));
        }
        foreach (var worker in Workers)
        {
            for (int f = 0; f < worker.FunctionOffsets.Count; f++)
            {
                int start = worker.FunctionOffsets[f];
                if (!boundaries.Contains(start)) Warn(AtelLogicWarningKind.MissingFunctionStart, $"w{worker.Index:X2}:f{f:X2}: missing function entry ({start}).", worker: worker, function: f);
                else
                {
                    int end = Workers.SelectMany(w => w.FunctionOffsets).Where(o => o > start).DefaultIfEmpty(ScriptCodeLength).Min();
                    var last = Instructions.LastOrDefault(i => i.Offset >= start && i.Offset < end);
                    if (last != null && last.Opcode is not (0x34 or 0x3C or 0x40 or 0x54 or 0xB0))
                        Warn(AtelLogicWarningKind.MissingFunctionEnding, $"w{worker.Index:X2}:f{f:X2}, line 0x{last.Offset:X4}: may fall through the end of the function.", last.Offset, worker, f);
                }
            }
            for (int j = 0; j < worker.JumpOffsets.Count; j++)
            {
                int target = worker.JumpOffsets[j];
                if (!boundaries.Contains(target)) Warn(AtelLogicWarningKind.MissingJumpDestination, $"w{worker.Index:X2}:j{j:X2}: missing/invalid destination ({target}).", worker: worker, jumpIndex: j);
                else if (GetWorkerIndexForCodeOffset(target) != worker.Index)
                    Warn(AtelLogicWarningKind.JumpToAnotherWorker, $"w{worker.Index:X2}:j{j:X2}: destination 0x{target:X4} belongs to another worker. Details below describe the destination.", target, jumpIndex: j, sourceWorkerIndex: worker.Index);
            }
        }
        foreach (var i in Instructions)
        {
            int owner = GetWorkerIndexForCodeOffset(i.Offset);
            var w = Workers.FirstOrDefault(w => w.Index == owner);
            int f = w == null ? -1 : Enumerable.Range(0, w.FunctionCount).Where(n => w.FunctionOffsets[n] >= 0 && w.FunctionOffsets[n] <= i.Offset).OrderByDescending(n => w.FunctionOffsets[n]).FirstOrDefault(-1);
            string location = $"w{owner:X2}:f{f:X2}, line 0x{i.Offset:X4}";
            if (owner < 0)
            {
                location = $"Line 0x{i.Offset:X4} (unassigned worker/function)";
                Warn(AtelLogicWarningKind.UnassignedInstruction, $"{location}: no function entry owns this code; review its entry point.", i.Offset, w, f);
            }
            if (IsBranch(i.Opcode) && (w == null || i.Operand >= w.JumpCount || !boundaries.Contains(w.JumpOffsets[i.Operand])))
                Warn(AtelLogicWarningKind.MissingJumpDestination, $"{location}: jump j{i.Operand:X4} has no valid destination.", i.Offset, w, f, jumpIndex: i.Operand);
            if (i.Opcode is >= 0x9F and <= 0xA4 && (w == null || i.Operand >= w.VariableCount))
                Warn(AtelLogicWarningKind.MissingVariable, $"{location}: variable {i.Operand} is outside the worker's declared variables.", i.Offset, w, f);
            if (i.Opcode == 0xAF && (w == null || i.Operand >= w.FloatConstantCount))
                Warn(AtelLogicWarningKind.MissingNumber, $"{location}: float reference {i.Operand} has no value.", i.Offset, w, f);
            if (i.Opcode == 0xAF && w != null && i.Operand < w.FloatConstantCount &&
                !float.IsFinite(BitConverter.Int32BitsToSingle(w.FloatConstantBits[i.Operand])))
                Warn(AtelLogicWarningKind.InvalidNumber, $"{location}: referenced float is NaN or infinity.", i.Offset, w, f);
            if (Unknown(i))
            {
                string key = UnknownKey(this, i);
                if (existingUnknowns.TryGetValue(key, out int remaining) && remaining > 0)
                    existingUnknowns[key] = remaining - 1;
                else
                    Warn(AtelLogicWarningKind.UnknownOperation, $"{location}: unknown operation; argument and execution behavior cannot be verified.", i.Offset, w, f);
            }
        }
        foreach (var statement in Statements.Where(s => s.Translation.Contains("<?>")))
            Warn(AtelLogicWarningKind.MissingInputs, $"Line 0x{statement.Offset:X4}: translated logic has missing input values; review its arguments and stack usage.", statement.Offset);
        return warnings;
    }
}
