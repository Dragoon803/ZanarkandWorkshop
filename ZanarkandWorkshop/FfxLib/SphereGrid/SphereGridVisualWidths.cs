using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace FFXProjectEditor.FfxLib.SphereGrid;

/// <summary>Immutable node-width profile. Asset parsers support offline verification only.</summary>
public sealed class SphereGridVisualWidths
{
    private readonly IReadOnlyDictionary<byte, int> _widths;
    public string ProfileName { get; }
    public string Description { get; }
    public IReadOnlyList<int> HalfWidths { get; }
    // 0xA5B230 fills 0x1860 bytes / 0x30 bytes per entry = 130 types.
    public bool CoversAllNodeTypes => Enumerable.Range(0, 130).All(i => _widths.ContainsKey((byte)i));

    public SphereGridVisualWidths(IReadOnlyDictionary<byte, int> widths,
        string description, string profileName = "Custom profile")
    {
        if (widths.Any(pair => pair.Value <= 0 || pair.Value > short.MaxValue))
            throw new ArgumentOutOfRangeException(nameof(widths));
        _widths = new Dictionary<byte, int>(widths);
        HalfWidths = Array.AsReadOnly(widths.Values.Select(width => width / 2).Distinct().Order().ToArray());
        ProfileName = profileName;
        Description = description;
    }

    public bool TryGetHalfWidth(byte type, out int width)
    {
        if (_widths.TryGetValue(type, out int fullWidth))
        {
            width = fullWidth / 2;
            return true;
        }
        width = 0;
        return false;
    }

    public static int ReadAnimationWidth(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 18) throw new InvalidDataException("Truncated AN2 header.");
        int primitive = BinaryPrimitives.ReadInt16LittleEndian(bytes.Slice(0x10, 2));
        if (primitive < 18 || primitive > bytes.Length - 0x30)
            throw new InvalidDataException("Invalid AN2 primitive offset.");
        int width = (BinaryPrimitives.ReadInt16LittleEndian(bytes.Slice(primitive + 0x2c, 2)) -
                     BinaryPrimitives.ReadInt16LittleEndian(bytes.Slice(primitive + 0x20, 2))) >> 4;
        if (width <= 0 || width > short.MaxValue)
            throw new InvalidDataException("Invalid AN2 node width.");
        return width;
    }

    public static IReadOnlyDictionary<byte, byte> ReadPanelVisuals(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 20) throw new InvalidDataException("Truncated panel.bin header.");
        int sections = BinaryPrimitives.ReadUInt16LittleEndian(bytes);
        if (sections == 0 || sections > (bytes.Length - 8) / 12)
            throw new InvalidDataException("Invalid panel.bin section count.");
        var result = new Dictionary<byte, byte>();
        byte fallbackVisual = 0;
        for (int section = 0; section < sections; section++)
        {
            int h = 8 + section * 12;
            int first = BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(h, 2));
            int last = BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(h + 2, 2));
            int stride = BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(h + 4, 2));
            uint start = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(h + 8, 4));
            if (last < first || stride < 0x17 || start < 8 + sections * 12 ||
                (long)start + (long)(last - first + 1) * stride > bytes.Length)
                throw new InvalidDataException("Invalid panel.bin record bounds.");
            if (section == 0) fallbackVisual = bytes[(int)start + 0x16];
            for (int type = first; type <= Math.Min(last, 129); type++)
                result.TryAdd((byte)type, bytes[(int)start + (type - first) * stride + 0x16]);
        }
        // MsGetExcelData returns the first record when a type is outside all
        // sections. Stock Expert uses types 127 and 129 with a 127-record panel.
        for (int type = 0; type < 130; type++) result.TryAdd((byte)type, fallbackVisual);
        return result;
    }
}
