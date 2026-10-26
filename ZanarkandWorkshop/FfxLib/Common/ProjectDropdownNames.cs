using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FFXProjectEditor.FfxLib.Ability;
using FFXProjectEditor.FfxLib.Dictionaries;
using FFXProjectEditor.Utils.Encoding;

namespace FFXProjectEditor.FfxLib.Common;

/// <summary>Read fresh project names for selectors; never modify the shared vanilla dictionaries.</summary>
public static class ProjectDropdownNames
{
    public static string Label(string name, int id) => $"{name} - 0x{id:X4}";
    public static string MonsterLabel(string name, int monsterId) => $"{name} - m{monsterId:D3}";
    public static int SortGroup(string name) => name.StartsWith("None", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Empty", StringComparison.OrdinalIgnoreCase) ? 0 :
        name.StartsWith("Unknown", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Unnamed", StringComparison.OrdinalIgnoreCase) ? 2 : 1;
    public static Dictionary<ushort, string> Items(string? master) => Commands(master, "item.bin", true, Item_Dictionary.Instance);
    public static Dictionary<ushort, string> Commands(string? master, string file, bool extra,
        IEnumerable<KeyValuePair<ushort, string>>? fallback = null)
    {
        var names = fallback?.ToDictionary(p => p.Key, p => p.Value) ?? new();
        if (string.IsNullOrEmpty(master)) return names;
        string path = Path.Combine(master, "new_uspc", "battle", "kernel", file);
        if (!File.Exists(path)) return names;
        var records = Ability_Command.ReadList(File.ReadAllBytes(path), extra);
        names.Clear();
        for (int i = 0; i < records.Count && i <= 0xFFF; i++)
        {
            string name = FfxEncoding.DecodeEditableTextScript(records[i].NameScriptBytes, FfxEncoding.UsDecoder);
            names[(ushort)i] = string.IsNullOrWhiteSpace(name) ? $"Unnamed entry {i}" : name;
        }
        return names;
    }
    public static Dictionary<ushort, string> AutoAbilities(string? master) => TextTable(master, "a_ability.bin", AutoAbility_Dictionary.Instance);
    public static Dictionary<ushort, string> Monsters(string? master)
    {
        var names = Monster_Dictionary.Instance.ToDictionary(p => (ushort)p.Key, p => p.Value);
        for (int i = 1; i <= 3; i++)
            foreach (var pair in TextTable(master, $"monster{i}.bin")) names[pair.Key] = pair.Value;
        return names;
    }
    private static Dictionary<ushort, string> TextTable(string? master, string file,
        IEnumerable<KeyValuePair<ushort, string>>? fallback = null)
    {
        var names = fallback?.ToDictionary(p => p.Key, p => p.Value) ?? new();
        if (string.IsNullOrEmpty(master)) return names;
        string path = Path.Combine(master, "new_uspc", "battle", "kernel", file);
        if (!File.Exists(path)) return names;
        byte[] bytes = File.ReadAllBytes(path);
        if (bytes.Length < 20) throw new InvalidDataException($"Truncated {file} name table.");
        int first = BitConverter.ToUInt16(bytes, 8), last = BitConverter.ToUInt16(bytes, 10);
        int size = BitConverter.ToUInt16(bytes, 12), start = BitConverter.ToInt32(bytes, 16);
        long end = (long)start + (last - first + 1) * size;
        if (last < first || size < 2 || start < 20 || end > bytes.Length)
            throw new InvalidDataException($"Invalid {file} name table.");
        names.Clear();
        for (int id = first; id <= last; id++)
        {
            int text = checked((int)end + BitConverter.ToUInt16(bytes, start + (id - first) * size));
            if (text >= bytes.Length) throw new InvalidDataException($"Invalid name offset in {file}.");
            int zero = Array.IndexOf(bytes, (byte)0, text);
            if (zero < 0) throw new InvalidDataException($"Unterminated name in {file}.");
            string name = FfxEncoding.DecodeEditableTextScript(bytes[text..zero], FfxEncoding.UsDecoder);
            names[(ushort)id] = string.IsNullOrWhiteSpace(name) ? $"Unnamed entry {id}" : name;
        }
        return names;
    }
}
