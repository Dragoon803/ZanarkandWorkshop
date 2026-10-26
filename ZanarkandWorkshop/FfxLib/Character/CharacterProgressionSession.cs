using System;
using System.Buffers.Binary;

namespace FFXProjectEditor.FfxLib.Character;

public sealed partial class CharacterBaseStatsSession
{
    private static (int Offset, int Size) ProgressionField(int field) => field switch
    {
        0 => (0x14, 4),
        1 => (0x18, 4),
        2 => (0x3B, 1),
        3 => (0x3C, 1),
        4 => (0x3D, 1),
        5 => (0x50, 4),
        6 => (0x54, 4),
        7 => (0x58, 4),
        _ => throw new ArgumentOutOfRangeException(nameof(field))
    };
    public static uint ProgressionMaximum(int field) => ProgressionField(field).Size == 1 ? byte.MaxValue : uint.MaxValue;
    public uint GetProgressionField(int character, int field)
    {
        var (offset, size) = ProgressionField(field);
        var span = working.AsSpan(PlayerOffset(working, character) + offset, size);
        return size == 1 ? span[0] : BinaryPrimitives.ReadUInt32LittleEndian(span);
    }
    public void SetProgressionField(int character, int field, decimal value)
    {
        if (value < 0 || value > ProgressionMaximum(field) || decimal.Truncate(value) != value)
            throw new ArgumentOutOfRangeException(nameof(value), "Enter a whole number within the field's range.");
        var (offset, size) = ProgressionField(field);
        var next = GetBytes();
        var span = next.AsSpan(PlayerOffset(next, character) + offset, size);
        if (size == 1) span[0] = (byte)value;
        else BinaryPrimitives.WriteUInt32LittleEndian(span, (uint)value);
        Apply(next);
    }
    private static int MembershipBit(int flag) => flag switch
    {
        0 => 0,
        1 => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(flag))
    };
    public bool GetMembership(int character, int flag) =>
        (working[PlayerOffset(working, character) + 0x2C] & (1 << MembershipBit(flag))) != 0;
    public void SetMembership(int character, int flag, bool enabled)
    {
        var next = GetBytes();
        SetBit(next, PlayerOffset(next, character) + 0x2C, MembershipBit(flag), enabled);
        Apply(next);
    }
    public void RestoreProgression(int character, byte[] original)
    {
        CharacterStartingData.ParseCharacters(original);
        var next = GetBytes();
        int source = PlayerOffset(original, character), target = PlayerOffset(next, character);
        for (int field = 0; field < 8; field++)
        {
            var (offset, size) = ProgressionField(field);
            original.AsSpan(source + offset, size).CopyTo(next.AsSpan(target + offset, size));
        }
        const byte mask = 0x11;
        next[target + 0x2C] = (byte)((next[target + 0x2C] & ~mask) | (original[source + 0x2C] & mask));
        Apply(next);
    }
}
