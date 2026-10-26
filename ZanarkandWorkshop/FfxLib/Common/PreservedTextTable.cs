using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Buffers.Binary;
using FFXProjectEditor.Utils.Encoding;

namespace FFXProjectEditor.FfxLib.Common;

/// <summary>Preserve raw records and their text pool; append only edited strings.</summary>
internal static class PreservedTextTable
{
    public static byte[] Write(byte[] source, int start, int size, int pointers,
        IReadOnlyList<byte[]> before, IReadOnlyList<byte[]> after)
    {
        if (before.Count != after.Count)
            throw new InvalidDataException("This custom text table cannot be resized safely.");
        int textStart = checked(start + size * before.Count);
        if (start < 0 || textStart > source.Length) throw new InvalidDataException("Text table is outside the file.");
        byte[] records = source[..textStart];
        byte[] originalPool = source[textStart..];
        using var pool = new MemoryStream();
        pool.Write(originalPool);
        for (int row = 0; row < before.Count; row++)
        {
            if (before[row].Length < size || after[row].Length < size)
                throw new InvalidDataException("Incomplete serialized text record.");
            int offset = start + row * size;
            for (int b = 0; b < size; b++)
            {
                if (b < pointers * 4 && b % 4 < 2) continue;
                if (before[row][b] != after[row][b]) records[offset + b] = after[row][b];
            }
            for (int p = 0; p < pointers; p++)
            {
                int field = p * 4;
                byte[] oldScript = FfxEncoding.GetScriptBytesFromTextFile(originalPool,
                    BinaryPrimitives.ReadUInt16LittleEndian(source.AsSpan(offset + field, 2)));
                byte[] newScript = FfxEncoding.GetScriptBytesFromTextFile(after[row][size..],
                    BinaryPrimitives.ReadUInt16LittleEndian(after[row].AsSpan(field, 2)));
                if (oldScript.SequenceEqual(newScript)) continue;
                if (pool.Length + newScript.Length + 1 > 65536)
                    throw new InvalidDataException("Preserving existing text would exceed the 16-bit text limit. No custom data was discarded.");
                BinaryPrimitives.WriteUInt16LittleEndian(records.AsSpan(offset + field, 2), checked((ushort)pool.Length));
                pool.Write(newScript); pool.WriteByte(0);
            }
        }
        return records.Concat(pool.ToArray()).ToArray();
    }
}
