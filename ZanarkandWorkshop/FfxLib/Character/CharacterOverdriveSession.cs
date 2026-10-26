using System;
using System.Buffers.Binary;

namespace FFXProjectEditor.FfxLib.Character;

public sealed partial class CharacterBaseStatsSession
{
    public static readonly string[] OverdriveModes = ["Warrior", "Comrade", "Stoic", "Healer", "Tactician", "Victim", "Dancer", "Avenger", "Slayer", "Hero", "Rook", "Victor", "Coward", "Ally", "Sufferer", "Daredevil", "Loner", "Unnamed Mode 1", "Unnamed Mode 2", "Aeon"];
    // Fields: selected mode, charge, maximum, Overdrives used, then 17 learning counters.
    private static (int Offset, int Size) OverdriveField(int field) => field switch
    {
        >= 0 and <= 2 => (0x38 + field, 1),
        3 => (0x5C, 4),
        >= 4 and <= 20 => (0x60 + (field - 4) * 2, 2),
        _ => throw new ArgumentOutOfRangeException(nameof(field))
    };
    private static int PlayerOffset(byte[] bytes, int character)
    {
        if (character < 0 || character >= 18) throw new ArgumentOutOfRangeException(nameof(character));
        return checked((int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(16, 4))) + character * 148;
    }
    public uint GetOverdriveField(int character, int field)
    {
        var (offset, size) = OverdriveField(field);
        var span = working.AsSpan(PlayerOffset(working, character) + offset, size);
        return size == 1 ? span[0] : size == 2 ? BinaryPrimitives.ReadUInt16LittleEndian(span) : BinaryPrimitives.ReadUInt32LittleEndian(span);
    }
    public void SetOverdriveField(int character, int field, decimal value)
    {
        var (offset, size) = OverdriveField(field);
        uint maximum = size == 1 ? byte.MaxValue : size == 2 ? ushort.MaxValue : uint.MaxValue;
        if (value < (field == 2 ? 1 : 0) || value > maximum || decimal.Truncate(value) != value)
            throw new ArgumentOutOfRangeException(nameof(value), "Enter a whole number within the field's range. Overdrive Capacity must be at least 1.");
        var next = GetBytes();
        var span = next.AsSpan(PlayerOffset(next, character) + offset, size);
        if (size == 1) span[0] = (byte)value;
        else if (size == 2) BinaryPrimitives.WriteUInt16LittleEndian(span, (ushort)value);
        else BinaryPrimitives.WriteUInt32LittleEndian(span, (uint)value);
        Apply(next);
    }
    public bool GetOverdriveMode(int character, int mode)
    {
        if (mode < 0 || mode >= OverdriveModes.Length) throw new ArgumentOutOfRangeException(nameof(mode));
        return (working[PlayerOffset(working, character) + 0x88 + mode / 8] & (1 << (mode % 8))) != 0;
    }
    public void SetOverdriveMode(int character, int mode, bool enabled)
    {
        _ = GetOverdriveMode(character, mode);
        var next = GetBytes();
        SetBit(next, PlayerOffset(next, character) + 0x88 + mode / 8, mode % 8, enabled);
        Apply(next);
    }
    public void RestoreOverdriveSettings(int character, byte[] original)
    {
        CharacterStartingData.ParseCharacters(original);
        var next = GetBytes();
        int source = PlayerOffset(original, character), target = PlayerOffset(next, character);
        original.AsSpan(source + 0x38, 3).CopyTo(next.AsSpan(target + 0x38, 3));
        original.AsSpan(source + 0x5C, 4).CopyTo(next.AsSpan(target + 0x5C, 4));
        if (character < 8)
        {
            original.AsSpan(source + 0x60, 34).CopyTo(next.AsSpan(target + 0x60, 34));
            for (int mode = 0; mode < OverdriveModes.Length; mode++)
                SetBit(next, target + 0x88 + mode / 8, mode % 8, (original[source + 0x88 + mode / 8] & (1 << (mode % 8))) != 0);
        }
        Apply(next);
    }
}
