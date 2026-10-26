using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FFXProjectEditor.FfxLib.Atel;

namespace FFXProjectEditor.FfxLib.BattleFormation;

public static class BattleFormationParser
{
    private const int EnemySlotCount = 8;
    private const int PositionSize = 16;

    public static BattleFormationFile Read(string path, bool includeCameras = true) =>
        Read(File.ReadAllBytes(path), path, includeCameras);

    public static BattleFormationFile Read(byte[] bytes, string sourcePath = "", bool includeCameras = true)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        RequireRange(bytes, 0, 0x14, "battle header");

        int encounterOffset = ReadOffset(bytes, 0x0C, "encounter table");
        int positionHeaderOffset = ReadOffset(bytes, 0x10, "position header");
        if (positionHeaderOffset == 0)
        {
            int start = ReadOffset(bytes, 4, "script"), scriptEnd = ReadOffset(bytes, 8, "worker mapping");
            if (start < 0x14 || scriptEnd <= start || encounterOffset < scriptEnd)
                throw new InvalidDataException("Invalid script-only battle layout.");
            if (includeCameras) _ = BattleSceneScript.Read(bytes);
            return new BattleFormationFile
            {
                OriginalBytes = (byte[])bytes.Clone(), SourcePath = sourcePath,
                EncounterOffset = encounterOffset, PositionHeaderOffset = 0,
                EnemyIds = Enumerable.Repeat(ushort.MaxValue, 8).ToArray(), Positions = [],
                PartyCount = 0, AeonCount = 0, MonsterCount = 0, CanResizeMonsterTables = false,
                VoiceLinesEnabled = false, AtelOffset = start, AtelLength = scriptEnd - start, CameraPresets = []
            };
        }
        if (positionHeaderOffset < 0x14)
            throw new InvalidDataException("The file does not contain an editable battle-formation header.");
        RequireRange(bytes, encounterOffset, 28, "encounter record");
        RequireRange(bytes, positionHeaderOffset, 36, "position header");

        var enemyIds = new ushort[EnemySlotCount];
        for (int i = 0; i < EnemySlotCount; i++)
            enemyIds[i] = BinaryPrimitives.ReadUInt16LittleEndian(
                bytes.AsSpan(encounterOffset + 12 + i * 2, 2));

        byte partyCount = bytes[positionHeaderOffset + 4];
        byte aeonCount = bytes[positionHeaderOffset + 5];
        byte monsterCount = bytes[positionHeaderOffset + 6];

        int? partyStart = TryAddRelativeOffset(bytes, positionHeaderOffset, 16);
        int monsterStart = AddRelativeOffset(bytes, positionHeaderOffset, 32, "monster-position table");
        int monsterRunStart = AddRelativeOffset(bytes, positionHeaderOffset, 36, "monster run-away-position table");
        int? chunkEnd = TryAddRelativeOffset(bytes, positionHeaderOffset, 44);

        int atelOffset = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(0x04, 4)));
        int atelEnd = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(0x08, 4)));
        IReadOnlyList<BattleCameraPreset> cameras = [];
        if (includeCameras && atelOffset >= 0x14 && atelEnd > atelOffset && atelEnd <= bytes.Length)
        {
            byte[] atelBytes = bytes.AsSpan(atelOffset, atelEnd - atelOffset).ToArray();
            byte[]? workerMapping = encounterOffset > atelEnd
                ? bytes.AsSpan(atelEnd, encounterOffset - atelEnd).ToArray()
                : null;
            cameras = ReadCameraPresets(AtelScriptDocument.Read(atelBytes, workerMapping));
        }
        else
        {
            atelOffset = 0;
            atelEnd = 0;
        }

        var positions = new List<FormationPosition>(
            partyCount * 2 + aeonCount + monsterCount * 2);
        if (partyStart is int readablePartyStart)
        {
            int partyCursor = readablePartyStart;
            ReadPositions(bytes, positions, FormationPositionKind.Party, partyCount, ref partyCursor);
            ReadPositions(bytes, positions, FormationPositionKind.PartySecondary, partyCount, ref partyCursor);
            ReadPositions(bytes, positions, FormationPositionKind.Aeon, aeonCount, ref partyCursor);
        }

        int monsterCursor = monsterStart;
        ReadPositions(bytes, positions, FormationPositionKind.Monster, monsterCount, ref monsterCursor);
        int monsterRunCursor = monsterRunStart;
        ReadPositions(bytes, positions, FormationPositionKind.MonsterSecondary, monsterCount, ref monsterRunCursor);

        return new BattleFormationFile
        {
            OriginalBytes = (byte[])bytes.Clone(),
            SourcePath = sourcePath,
            EncounterOffset = encounterOffset,
            PositionHeaderOffset = positionHeaderOffset,
            EnemyIds = enemyIds,
            Positions = positions,
            PartyCount = partyCount,
            AeonCount = aeonCount,
            MonsterCount = monsterCount,
            CanResizeMonsterTables = monsterRunStart == monsterStart + monsterCount * PositionSize &&
                chunkEnd is int end && end >= monsterRunStart + monsterCount * PositionSize,
            VoiceLinesEnabled = bytes[encounterOffset] != 0,
            AtelOffset = atelOffset,
            AtelLength = atelEnd - atelOffset,
            CameraPresets = cameras
        };
    }

    private static IReadOnlyList<BattleCameraPreset> ReadCameraPresets(AtelScriptDocument atel)
    {
        var result = new List<BattleCameraPreset>();
        AtelInstruction[] code = atel.Instructions.ToArray();
        (AtelInstruction Call, AtelInstruction X, AtelInstruction Y, AtelInstruction Z)? reference = null;
        for (int i = 3; i < code.Length; i++)
        {
            AtelInstruction call = code[i];
            if (call.Opcode != 0xD8) continue;
            if (call.Operand == 0x6020 && TryLiteralArguments(code, i, 3, out AtelInstruction[] refArgs))
            {
                reference = (call, refArgs[0], refArgs[1], refArgs[2]);
                continue;
            }
            bool isPolar = call.Operand == 0x6004;
            if (call.Operand is not (0x6002 or 0x6004) || reference is null ||
                !TryLiteralArguments(code, i, 3, out AtelInstruction[] camArgs)) continue;

            var r = reference.Value;
            if (!TryFloat(atel, r.X, out float rx) || !TryFloat(atel, r.Y, out float ry) ||
                !TryFloat(atel, r.Z, out float rz) || !TryFloat(atel, camArgs[0], out float cx) ||
                !TryFloat(atel, camArgs[1], out float cy) || !TryFloat(atel, camArgs[2], out float cz)) continue;

            ushort? rollIndex = null, depthIndex = null;
            float roll = 0, depth = 0;
            for (int j = i + 1; j < Math.Min(code.Length, i + 7); j++)
            {
                if (code[j].Opcode != 0xD8) continue;
                if (code[j].Operand == 0x603A && TryLiteralArguments(code, j, 1, out AtelInstruction[] rollArgs) &&
                    TryFloat(atel, rollArgs[0], out roll)) rollIndex = rollArgs[0].Operand;
                if (code[j].Operand == 0x603B && TryLiteralArguments(code, j, 1, out AtelInstruction[] depthArgs) &&
                    TryFloat(atel, depthArgs[0], out depth)) depthIndex = depthArgs[0].Operand;
            }
            result.Add(new BattleCameraPreset(result.Count, r.Call.Offset, call.Offset,
                r.X.Operand, r.Y.Operand, r.Z.Operand,
                camArgs[0].Operand, camArgs[1].Operand, camArgs[2].Operand,
                rollIndex, depthIndex, rx, ry, rz, cx, cy, cz, roll, depth));
            result[^1] = result[^1] with { IsPolar = isPolar };
            reference = null;
        }
        return AddCameraContexts(atel, result);
    }

    private static IReadOnlyList<BattleCameraPreset> AddCameraContexts(
        AtelScriptDocument atel, IReadOnlyList<BattleCameraPreset> cameras)
    {
        var functions = atel.Workers
            .SelectMany(worker => worker.FunctionOffsets.Select((offset, index) =>
                (Worker: worker, Index: index, Offset: offset)))
            .OrderBy(item => item.Offset)
            .ToArray();
        var contexts = new List<(BattleCameraPreset Camera, string BaseContext)>();
        foreach (BattleCameraPreset camera in cameras)
        {
            var function = functions.LastOrDefault(item => item.Offset <= camera.CameraCallOffset);
            string functionName = function.Worker is null ? "" : function.Worker.FunctionName(function.Index);
            string context = FriendlyCameraContext(functionName);
            if (function.Worker is not null)
            {
                string[] subjects = FindCameraSubjects(atel, function.Worker, function.Offset,
                    functions.FirstOrDefault(item => item.Offset > function.Offset).Offset,
                    camera.CameraCallOffset);
                if (subjects.Length > 0)
                    context += $" — {string.Join('/', subjects)}";
                else if (functionName is "CamNormal" or "CamSelect")
                    context += " — Party/Default";
            }
            contexts.Add((camera, context));
        }

        var totals = contexts.GroupBy(item => item.BaseContext)
            .ToDictionary(group => group.Key, group => group.Count());
        var seen = new Dictionary<string, int>();
        return contexts.Select(item =>
        {
            seen.TryGetValue(item.BaseContext, out int ordinal);
            seen[item.BaseContext] = ++ordinal;
            string label = totals[item.BaseContext] > 1
                ? $"{item.BaseContext} — Shot {ordinal}"
                : item.BaseContext;
            return item.Camera with { Context = label };
        }).ToArray();
    }

    private static string FriendlyCameraContext(string name)
    {
        if (name.StartsWith("btlScene", StringComparison.OrdinalIgnoreCase))
            return $"Script Scene {name[8..]}";
        return name switch
        {
            "CamEnter" => "Battle Entry",
            "CamSelect" => "Command Selection",
            "CamNormal" => "Normal Battle",
            "CamPlayerVictory" => "Player Victory",
            "CamPlayerDefeat" => "Player Defeat",
            "CamSwap" => "Party Swap",
            "CamSummon" => "Summon",
            "CamMagicStart" => "Magic Start",
            "CamMagicLaunch" => "Magic Launch",
            "init" => "Camera Initialization",
            "main" => "Camera Main",
            "" => "Unknown Context",
            _ when name.StartsWith("f", StringComparison.OrdinalIgnoreCase) => $"Script Function {name[1..]}",
            _ => name.Replace("Cam", "Camera ", StringComparison.Ordinal)
        };
    }

    private static string[] FindCameraSubjects(AtelScriptDocument atel, AtelWorker worker,
        int functionStart, int nextFunctionStart, int cameraOffset)
    {
        int functionEnd = nextFunctionStart > functionStart ? nextFunctionStart : atel.ScriptCodeLength;
        int blockStart = worker.JumpOffsets.Where(offset => offset >= functionStart && offset <= cameraOffset)
            .DefaultIfEmpty(-1).Max();
        if (blockStart < 0) return [];
        AtelInstruction[] code = atel.Instructions
            .Where(item => item.Offset >= functionStart && item.Offset < functionEnd).ToArray();
        var ids = new List<int>();
        for (int i = 0; i + 3 < code.Length; i++)
        {
            if (code[i].Opcode != 0xAE || code[i + 1].Opcode != 0x29 ||
                code[i + 2].Opcode != 0x06 || code[i + 3].Opcode != 0xD6) continue;
            int jumpIndex = code[i + 3].Operand;
            if (jumpIndex < worker.JumpOffsets.Count && worker.JumpOffsets[jumpIndex] == blockStart)
                ids.Add(code[i].Operand);
        }
        return ids.Distinct().Select(AeonName).Where(name => name is not null).Cast<string>().ToArray();
    }

    private static string? AeonName(int actorId) => actorId switch
    {
        0x08 => "Valefor", 0x09 => "Ifrit", 0x0A => "Ixion", 0x0B => "Shiva",
        0x0C => "Bahamut", 0x0D => "Anima", 0x0E => "Yojimbo", 0x0F => "Cindy",
        0x10 => "Sandy", 0x11 => "Mindy", _ => null
    };

    private static bool TryLiteralArguments(AtelInstruction[] code, int callIndex, int count,
        out AtelInstruction[] arguments)
    {
        arguments = code.Skip(callIndex - count).Take(count).ToArray();
        return arguments.Length == count && arguments.All(item => item.Opcode == 0xAF);
    }

    private static bool TryFloat(AtelScriptDocument atel, AtelInstruction instruction, out float value) =>
        atel.TryGetFloatConstant(instruction.Operand, out value);

    private static void ReadPositions(
        byte[] bytes,
        List<FormationPosition> destination,
        FormationPositionKind kind,
        int count,
        ref int cursor)
    {
        int byteCount = checked(count * PositionSize);
        RequireRange(bytes, cursor, byteCount, $"{kind} position table");
        for (int i = 0; i < count; i++)
        {
            int offset = cursor + i * PositionSize;
            destination.Add(new FormationPosition(
                kind,
                i,
                offset,
                ReadSingle(bytes, offset),
                ReadSingle(bytes, offset + 4),
                ReadSingle(bytes, offset + 8),
                ReadSingle(bytes, offset + 12)));
        }
        cursor += byteCount;
    }

    private static float ReadSingle(byte[] bytes, int offset) =>
        BitConverter.Int32BitsToSingle(
            BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset, 4)));

    private static int ReadOffset(byte[] bytes, int at, string label)
    {
        uint value = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at, 4));
        if (value > int.MaxValue)
            throw new InvalidDataException($"{label} offset 0x{value:X8} is unsupported.");
        int offset = (int)value;
        if (offset < 0 || offset >= bytes.Length)
            throw new InvalidDataException(
                $"{label} offset 0x{offset:X} is outside the {bytes.Length}-byte file.");
        return offset;
    }

    private static int AddRelativeOffset(
        byte[] bytes, int baseOffset, int fieldOffset, string label)
    {
        RequireRange(bytes, baseOffset + fieldOffset, 4, $"{label} pointer");
        uint relative = BinaryPrimitives.ReadUInt32LittleEndian(
            bytes.AsSpan(baseOffset + fieldOffset, 4));
        long absolute = (long)baseOffset + relative;
        if (absolute < 0 || absolute > int.MaxValue || absolute >= bytes.Length)
            throw new InvalidDataException(
                $"{label} relative offset 0x{relative:X} resolves outside the file.");
        return (int)absolute;
    }

    private static int? TryAddRelativeOffset(byte[] bytes, int baseOffset, int fieldOffset)
    {
        if (baseOffset + fieldOffset < 0 || baseOffset + fieldOffset > bytes.Length - 4) return null;
        uint relative = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(baseOffset + fieldOffset, 4));
        long absolute = (long)baseOffset + relative;
        return absolute >= 0 && absolute < bytes.Length ? (int)absolute : null;
    }

    private static void RequireRange(byte[] bytes, int offset, int length, string label)
    {
        if (offset < 0 || length < 0 || offset > bytes.Length - length)
            throw new InvalidDataException(
                $"{label} requires 0x{length:X} bytes at 0x{offset:X}, outside the 0x{bytes.Length:X}-byte file.");
    }
}
