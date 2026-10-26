using Avalonia.Media.Imaging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FFXProjectEditor.Modules.CharacterEditor;

public sealed class WeaponAppearance
{
    [JsonPropertyName("owner")] public int Owner { get; set; }
    [JsonPropertyName("label")] public string Label { get; set; } = "";
    [JsonPropertyName("modelId")] public uint ModelId { get; set; }
    [JsonPropertyName("image")] public string ImagePath { get; set; } = "";
    public string DropdownDisplay => FFXProjectEditor.FfxLib.Common.ProjectDropdownNames.Label(Label, (int)ModelId);
    public string ModelTip => $"Stored Model ID: 0x{ModelId:X4}";
    private Bitmap? bitmap;
    private bool loaded;
    public Bitmap? Thumbnail
    {
        get
        {
            if (!loaded)
            {
                loaded = true;
                if (ImagePath.Length > 0)
                    try { bitmap = new Bitmap(Path.Combine(AppContext.BaseDirectory, "EditorAssets", ImagePath)); }
                    catch (IOException) { }
                    catch (ArgumentException) { }
            }
            return bitmap;
        }
    }
    public static IReadOnlyList<WeaponAppearance> Catalog { get; } = Load("weapon-appearances.json", false);
    public static IReadOnlyList<WeaponAppearance> ArmorCatalog { get; } = Load("armor-appearances.json", true);
    private static IReadOnlyList<WeaponAppearance> Load(string filename, bool armor)
    {
        try
        {
            var entries = JsonSerializer.Deserialize<List<WeaponAppearance>>(File.ReadAllText(
                Path.Combine(AppContext.BaseDirectory, "EditorAssets", filename))) ?? new();
            return entries.Where(e => armor
                    ? (e.Owner is >= 0 and < 7 && e.ModelId is >= 0x4042 and <= 0x4062) || (e.Owner == 7 && e.ModelId == 0x4067)
                    : (e.Owner is >= 0 and < 7 && e.ModelId is >= 0x4001 and <= 0x4041) || (e.Owner == 7 && e.ModelId == 0x4066))
                .OrderBy(e => e.ModelId).ToArray();
        }
        catch (IOException) { return Array.Empty<WeaponAppearance>(); }
        catch (JsonException) { return Array.Empty<WeaponAppearance>(); }
    }
}
