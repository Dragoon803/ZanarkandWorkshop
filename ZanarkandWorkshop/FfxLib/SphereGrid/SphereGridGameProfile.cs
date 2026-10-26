using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;

namespace FFXProjectEditor.FfxLib.SphereGrid;

/// <summary>Self-contained standard PC profile. Provenance: qa/ghidra/sphere-grid-profile.json.</summary>
public static class SphereGridGameProfile
{
    public const string Id = "standard-pc-v1";
    public const string Name = "Standard game profile";
    public const string SineTableSha256 = "f731a73365757355e67360578fe1e9ce49bdaf39a1b51809e6fe3bd972068346";
    public const int SineTableLength = 4096;
    private static readonly float[] SineTable = ReadSineTable();

    // Exact mapping from the reference panel/AN2 assets, including native
    // first-record fallback for types 127-129. Types outside this table remain unknown.
    public static SphereGridVisualWidths VisualWidths { get; } = new(
        Enumerable.Range(0, 130).ToDictionary(type => (byte)type,
            type => type == 1 ? 22 : type is >= 2 and <= 38 ? 30 : 38),
        "Built-in standard PC node widths and game sine table. No panel or visual files are required. " +
        "Counts are predicted for the standard game; custom node visuals may differ.", Name);

    /// <summary>Native 16-bit angle addressing: discard four low bits, then index the table.</summary>
    public static float Sin16(int phase) => SineTable[(phase & 0xffff) >> 4];

    private static float[] ReadSineTable()
    {
        using Stream stream = typeof(SphereGridGameProfile).Assembly.GetManifestResourceStream(
            "FFXProjectEditor.SphereGrid.StandardPcSine") ??
            throw new InvalidDataException("The built-in Sphere Grid sine table is missing.");
        byte[] bytes = new byte[SineTableLength * 4];
        stream.ReadExactly(bytes);
        if (stream.ReadByte() != -1)
            throw new InvalidDataException("Invalid built-in Sphere Grid sine table length.");
        if (!Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))
            .Equals(SineTableSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The built-in Sphere Grid sine table failed its integrity check.");
        var result = new float[SineTableLength];
        for (int i = 0; i < result.Length; i++)
            result[i] = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(i * 4, 4)));
        return result;
    }
}
