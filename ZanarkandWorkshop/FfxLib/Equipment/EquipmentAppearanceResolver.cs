using System;
using System.Buffers.Binary;
using System.IO;
using FFXProjectEditor.Utils.Encoding;

namespace FFXProjectEditor.FfxLib.Equipment;

public sealed record EquipmentAppearanceResult(ushort NameId, ushort ModelId, string Name);

/// <summary>Read-only snapshot of the active project's English equipment name/model table.</summary>
public sealed class EquipmentAppearanceResolver
{
    public const string RelativePath = "new_uspc/battle/kernel/w_name.bin";
    private readonly byte[] bytes;
    private readonly int start, first, count, textStart;
    public EquipmentAppearanceResolver(byte[] data)
    {
        bytes = (byte[])data.Clone();
        if (bytes.Length < 20) throw new InvalidDataException("Truncated w_name.bin header.");
        first = Read16(8);
        count = Read16(10) - first + 1;
        uint offset = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(16, 4));
        if (Read16(0) != 1 || first > 0xFFF || count <= 0 || Read16(10) > 0xFFF || Read16(12) != 72 ||
            Read16(14) != count * 72 || offset < 20 || (long)offset + count * 72 > bytes.Length)
            throw new InvalidDataException("Unsupported or incomplete w_name.bin table.");
        start = (int)offset;
        textStart = start + count * 72;
    }
    private ushort Read16(int offset) => BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset, 2));
    public EquipmentAppearanceResult Resolve(byte owner, byte type, byte slots, byte flags, ReadOnlySpan<ushort> abilities)
    {
        if (owner >= 7) throw new InvalidDataException("Automatic preview is unavailable for this character.");
        ushort nameId = EquipmentNameRules.Select(type, slots, flags, abilities);
        int row = (nameId & 0xFFF) - first;
        if (row < 0 || row >= count) throw new InvalidDataException($"Name entry 0x{nameId:X4} is missing from w_name.bin.");
        int record = start + row * 72;
        int text = textStart + Read16(record + owner * 4);
        if (text >= bytes.Length) throw new InvalidDataException("Equipment name points outside w_name.bin.");
        int end = Array.IndexOf(bytes, (byte)0, text);
        if (end < 0) throw new InvalidDataException("Equipment name is not terminated in w_name.bin.");
        string name;
        try { name = FfxEncoding.DecodeScript(bytes.AsSpan(text, end - text).ToArray()).GetString(FfxEncoding.UsDecoder); }
        catch (Exception ex) when (ex is IndexOutOfRangeException or NullReferenceException or ArgumentException)
        { throw new InvalidDataException("Equipment name text is malformed in w_name.bin.", ex); }
        if (string.IsNullOrWhiteSpace(name)) name = $"Unnamed equipment (0x{nameId:X4})";
        return new(nameId, Read16(record + 0x38 + owner * 2), name);
    }
}
