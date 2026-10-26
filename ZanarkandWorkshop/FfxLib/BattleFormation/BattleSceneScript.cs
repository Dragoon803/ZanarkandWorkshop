using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FFXProjectEditor.FfxLib.Atel;

namespace FFXProjectEditor.FfxLib.BattleFormation;

public sealed record BattleSceneFunction(int Worker, int Function, int Start, int End, string Label)
{
    public override string ToString() => Label;
}

// A view over the complete ATEL chunk. Scene selection never extracts/rebuilds isolated code.
public sealed class BattleSceneScript
{
    public AtelScriptDocument Document { get; }
    public IReadOnlyList<BattleSceneFunction> Functions { get; }

    private BattleSceneScript(AtelScriptDocument document)
    {
        Document = document;
        var boundaries = document.Instructions.Select(i => i.Offset).ToHashSet();
        int[] entries = document.Workers.SelectMany(w => w.FunctionOffsets)
            .Where(boundaries.Contains).Distinct().OrderBy(o => o).ToArray();
        var functions = new List<BattleSceneFunction>();
        foreach (var worker in document.Workers.Where(w =>
                     w.BattleWorkerType == 4 && w.PurposeSlot is 0x3E or 0x3F))
        {
            for (int f = 0; f < worker.FunctionCount; f++)
            {
                int start = worker.FunctionOffsets[f];
                if (!boundaries.Contains(start)) continue;
                int end = entries.FirstOrDefault(o => o > start, document.ScriptCodeLength);
                string group = f < 2 ? "Initialization" : worker.FunctionBattleSlots.ContainsKey(f)
                    ? worker.PurposeSlot == 0x3F ? "Voice scenes" : "Scenes" : "Supporting functions";
                functions.Add(new(worker.Index, f, start, end,
                    $"{group} · {worker.FunctionName(f)} · w{worker.Index:X2}:f{f:X2} · 0x{start:X4}"));
            }
        }
        Functions = functions.OrderBy(f => document.Workers[f.Worker].FunctionBattleSlots.ContainsKey(f.Function) ? 0 : f.Function < 2 ? 1 : 2)
            .ThenBy(f => document.Workers[f.Worker].PurposeSlot)
            .ThenBy(f => document.Workers[f.Worker].FunctionBattleSlots.GetValueOrDefault(f.Function, f.Function)).ToArray();
    }

    public static BattleSceneScript? Read(BattleFormationFile file) => Read(file.OriginalBytes);

    public static BattleSceneScript? Read(byte[] bytes)
    {
        if (bytes.Length < 0x14) throw new InvalidDataException("The battle file header is truncated.");
        int atel = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(4, 4));
        int mapping = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(8, 4));
        int encounter = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(12, 4));
        if (atel == mapping) return null;
        if (atel < 0x14 || mapping < atel || encounter < mapping || encounter > bytes.Length)
            throw new InvalidDataException("The battle script or worker mapping is outside the file.");
        return new(AtelScriptDocument.Read(
            bytes.AsSpan(atel, mapping - atel).ToArray(),
            bytes.AsSpan(mapping, encounter - mapping).ToArray()));
    }

    public bool CanEditLiteral(BattleSceneFunction function, AtelInstruction instruction) =>
        Functions.Contains(function) && instruction.Opcode == 0xAE && instruction.HasOperand &&
        instruction.Offset >= function.Start && instruction.Offset + 3 <= function.End &&
        Document.Instructions.Any(i => ReferenceEquals(i, instruction)) &&
        // An entry shared by another worker is not exclusively owned by this scene.
        !Document.Workers.Any(w => w.Index != function.Worker && w.FunctionOffsets.Contains(function.Start));

    public byte[] EditLiteral(BattleFormationFile file, BattleSceneFunction function,
        AtelInstruction instruction, ushort value)
    {
        if (!CanEditLiteral(function, instruction))
            throw new InvalidOperationException("Select an inline integer instruction owned by this scene.");
        if (!file.OriginalBytes.AsSpan(file.AtelOffset, file.AtelLength).SequenceEqual(Document.Bytes))
            throw new InvalidOperationException("The script changed. Select the instruction again.");
        var staged = AtelScriptDocument.Read(Document.Bytes);
        staged.ReplaceInstructionOperand(instruction.Offset, value);
        byte[] output = (byte[])file.OriginalBytes.Clone();
        staged.Bytes.CopyTo(output, file.AtelOffset);
        // The initial editor permits exactly a two-byte operand patch, including opaque data.
        int operand = file.AtelOffset + Document.ScriptCodeOffset + instruction.Offset + 1;
        if (output.Length != file.OriginalBytes.Length ||
            !output.AsSpan(0, operand).SequenceEqual(file.OriginalBytes.AsSpan(0, operand)) ||
            !output.AsSpan(operand + 2).SequenceEqual(file.OriginalBytes.AsSpan(operand + 2)))
            throw new InvalidDataException("The scene edit changed data outside its operand.");
        _ = BattleFormationParser.Read(output);
        return output;
    }
}
