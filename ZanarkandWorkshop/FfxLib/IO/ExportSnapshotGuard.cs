using System;
using System.IO;

namespace FFXProjectEditor.FfxLib.IO;

/// <summary>Exports must use the same snapshot as the open editor, including a copied destination.</summary>
public static class ExportSnapshotGuard
{
    public static void Verify(string source, string destination, byte[] expected)
    {
        VerifyFile(source, expected);
        // Direct exports may create new files. Existing copies must still match
        // the loaded snapshot so a change during project copying is not lost.
        if (File.Exists(destination)) VerifyFile(destination, expected);
    }

    private static void VerifyFile(string path, byte[] expected)
    {
        if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(expected))
            throw new IOException($"'{Path.GetFileName(path)}' changed outside the editor. Reopen it before saving or using Save As; no external edits were overwritten.");
    }
}
