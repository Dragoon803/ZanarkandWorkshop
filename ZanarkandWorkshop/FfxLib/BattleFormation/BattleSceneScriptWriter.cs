using System;
using System.Buffers.Binary;
using System.IO;
using FFXProjectEditor.FfxLib.Atel;

namespace FFXProjectEditor.FfxLib.BattleFormation;

public static class BattleSceneScriptWriter
{
    public static byte[] Replace(byte[] original, byte[] script)
    {
        _ = AtelScriptDocument.Read(script);
        if (original.Length < 0x30 || Read(original, 0) != 8 || Read(original, 4) != 0x30)
            throw new InvalidDataException("This battle container layout cannot be relocated safely.");
        int start = Read(original, 4), end = Read(original, 8);
        if (end < start || end > original.Length)
            throw new InvalidDataException("The battle script extent is invalid.");
        int length = script.Length == end - start ? script.Length : checked((script.Length + 15) & ~15);
        int delta = checked(length - (end - start));
        int previous = start;
        for (int field = 8; field <= 0x20; field += 4)
        {
            int offset = Read(original, field);
            if (offset == 0) continue;
            if (offset < previous || offset > original.Length)
                throw new InvalidDataException("Battle chunk offsets are not in the supported order.");
            previous = offset;
        }
        if (delta != 0 && (Read(original, 0x24) != 0 || Read(original, 0x28) != 0 || Read(original, 0x2C) != 0))
            throw new InvalidDataException("Unknown battle header fields prevent safe script resizing.");
        var output = new byte[checked(original.Length + delta)];
        original.AsSpan(0, start).CopyTo(output);
        script.CopyTo(output, start);
        original.AsSpan(end).CopyTo(output.AsSpan(start + length));
        for (int field = 8; field <= 0x20; field += 4)
        {
            int offset = Read(original, field);
            if (offset != 0) BinaryPrimitives.WriteInt32LittleEndian(output.AsSpan(field, 4), checked(offset + delta));
        }
        // Every byte after ATEL, including mapping, text, positions and unknown payload, is copied verbatim.
        if (!original.AsSpan(end).SequenceEqual(output.AsSpan(start + length)))
            throw new InvalidDataException("Script replacement changed an unrelated battle section.");
        _ = BattleSceneScript.Read(output);
        return output;
    }

    private static int Read(byte[] bytes, int offset) => BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset, 4));
}
