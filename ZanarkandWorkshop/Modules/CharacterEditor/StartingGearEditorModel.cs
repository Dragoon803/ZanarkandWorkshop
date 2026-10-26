using CommunityToolkit.Mvvm.ComponentModel;
using FFXProjectEditor.FfxLib.Character;
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using FFXProjectEditor.FfxLib.Equipment;

namespace FFXProjectEditor.Modules.CharacterEditor;

public sealed record GearValueOption(uint Value, string Label);
public sealed class GearChoiceField : ObservableObject
{
    private readonly Func<uint> read;
    private readonly Action<uint> write;
    private readonly List<GearValueOption> options;
    public string Label { get; }
    public IReadOnlyList<GearValueOption> Options => options;
    public GearValueOption? Selected
    {
        get => options.FirstOrDefault(o => o.Value == read());
        set { if (value is not null && options.Contains(value) && value.Value != read()) write(value.Value); }
    }
    public GearChoiceField(string label, IEnumerable<GearValueOption> choices, Func<uint> read, Action<uint> write)
    { Label = label; options = (label == "Type" ? choices : choices.Select(o => o with { Label = label.Equals("Damage Formula", StringComparison.OrdinalIgnoreCase) ? o.Label : FFXProjectEditor.FfxLib.Common.ProjectDropdownNames.Label(o.Label, (int)o.Value) })
        .OrderBy(o => FFXProjectEditor.FfxLib.Common.ProjectDropdownNames.SortGroup(o.Label))
        .ThenBy(o => o.Label, StringComparer.CurrentCultureIgnoreCase).ThenBy(o => o.Value)).ToList(); this.read = read; this.write = write; Refresh(); }
    public void Refresh()
    {
        uint current = read();
        if (!options.Any(o => o.Value == current))
        {
            options.Add(new(current, $"Unknown / stored value - 0x{current:X4}"));
            OnPropertyChanged(nameof(Options));
        }
        OnPropertyChanged(nameof(Selected));
    }
}
public sealed class GearFlagToggle : ObservableObject
{
    private readonly Func<bool> read;
    private readonly Action<bool> write;
    public string Label { get; }
    public bool Value { get => read(); set { if (value != read()) write(value); } }
    public GearFlagToggle(string label, Func<bool> read, Action<bool> write) { Label = label; this.read = read; this.write = write; }
    public void Refresh() => OnPropertyChanged(nameof(Value));
}

public sealed class StartingGearEditorModel : ObservableObject
{
    private readonly EquipmentAppearanceResolver? resolver;
    private readonly string resolverError;
    private EquipmentAppearanceResult? automaticResult;
    private string automaticError = "";
    private readonly CharacterBaseStatsSession session;
    private readonly Action<Action> change;
    private readonly IReadOnlyList<GearValueOption> characters;
    public bool IsDebugEquipment => RecordId > 34;
    public string Owner => characters.FirstOrDefault(c => c.Value == session.GetGear(RecordId, StartingGearField.Owner))?.Label
        ?? $"Unknown ({session.GetGear(RecordId, StartingGearField.Owner)})";
    public string EquippedBy
    {
        get
        {
            var names = characters.Where(c => session.GetEquipment((int)c.Value, 0) == RecordId ||
                session.GetEquipment((int)c.Value, 1) == RecordId).Select(c => c.Label).ToArray();
            return names.Length == 0 ? "None" : string.Join(", ", names);
        }
    }
    public bool IsWeapon => session.GetGear(RecordId, StartingGearField.Type) == 0;
    public uint ModelId => session.GetGear(RecordId, StartingGearField.ModelId);
    public IReadOnlyList<WeaponAppearance> AppearanceOptions { get; private set; } = Array.Empty<WeaponAppearance>();
    public WeaponAppearance? SelectedAppearance
    {
        get => AppearanceOptions.FirstOrDefault(a => a.ModelId == session.GetGear(RecordId, StartingGearField.ModelId));
        set
        {
            if (!refreshingAppearance && value is not null && AppearanceOptions.Contains(value) && value.ModelId != session.GetGear(RecordId, StartingGearField.ModelId))
                change(() => session.SetGear(RecordId, StartingGearField.ModelId, value.ModelId));
        }
    }
    public WeaponAppearance? PreviewAppearance => ModelId == 0
        ? (IsWeapon ? WeaponAppearance.Catalog : WeaponAppearance.ArmorCatalog)
            .FirstOrDefault(a => a.Owner == session.GetGear(RecordId, StartingGearField.Owner) && a.ModelId == automaticResult?.ModelId)
        : SelectedAppearance;
    public string PredictedAppearance => ModelId == 0 && automaticResult is { } result
        ? $"Predicted Model ID: 0x{result.ModelId:X4}" : "";
    public string PredictedName => automaticResult is { } result
        ? $"Expected in-game name: {result.Name}" : "Expected in-game name: unavailable";
    public string PredictedNameNote => automaticResult is null ? automaticError : "Preview only. Stored Name ID is unchanged.";
    public string AppearanceNote => SelectedAppearance?.ModelId == 0
        ? automaticResult is null ? "Preview unavailable: " + automaticError
            : PreviewAppearance is null ? "No image is available for the predicted model."
            : "Automatic updates the preview as abilities, slots, and flags change."
        : PreviewAppearance?.ImagePath.Length > 0 ? "" : "No image is available for this model.";
    private (uint Owner, bool Weapon)? appearanceKey;
    private bool refreshingAppearance;
    private void RefreshAppearance()
    {
        var key = (session.GetGear(RecordId, StartingGearField.Owner), IsWeapon);
        uint modelId = ModelId;
        refreshingAppearance = true;
        try
        {
            automaticResult = null;
            automaticError = resolverError;
            // Name prediction applies even when the user explicitly overrides appearance.
            {
                if (resolver is null && string.IsNullOrEmpty(automaticError)) automaticError = "The project's w_name.bin is unavailable.";
                if (resolver is not null)
                {
                    byte flags = 0;
                    foreach (byte mask in new byte[] { 1, 2, 4, 8 })
                        if (session.GetGearFlag(RecordId, mask)) flags |= mask;
                    try
                    {
                        automaticResult = resolver.Resolve((byte)key.Item1, (byte)session.GetGear(RecordId, StartingGearField.Type),
                            (byte)session.GetGear(RecordId, StartingGearField.Slots), flags,
                            Enumerable.Range(0, 4).Select(i => (ushort)session.GetGear(RecordId, (StartingGearField)(14 + 2 * i))).ToArray());
                    }
                    catch (Exception ex) when (ex is InvalidDataException or ArgumentException) { automaticError = ex.Message; }
                }
            }
            // Keep ItemsSource stable during normal selection changes. Replacing it
            // inside the two-way selection callback can feed an old selection back.
            if (appearanceKey != key || !AppearanceOptions.Any(a => a.ModelId == modelId))
            {
                appearanceKey = key;
                var choices = new List<WeaponAppearance> { new() { Label = "Automatic (game-selected)", ModelId = 0 } };
                var catalog = IsWeapon ? WeaponAppearance.Catalog : WeaponAppearance.ArmorCatalog;
                choices.AddRange(catalog.Where(a => a.Owner == key.Item1));
                if (!choices.Any(a => a.ModelId == modelId))
                    choices.Add(new() { Label = $"Custom Model · 0x{modelId:X4}", ModelId = modelId });
                AppearanceOptions = choices;
                OnPropertyChanged(nameof(AppearanceOptions));
            }
            foreach (string property in new[] { nameof(IsWeapon), nameof(ModelId), nameof(SelectedAppearance), nameof(PreviewAppearance), nameof(AppearanceNote), nameof(PredictedAppearance), nameof(PredictedName), nameof(PredictedNameNote) })
                OnPropertyChanged(property);
        }
        finally { refreshingAppearance = false; }
    }
    private readonly List<(StartingGearField Field, CharacterBaseField Control)> numeric = new();
    private bool typeChangePending;
    public async Task ChangeTypeAsync(uint newType, Func<string, Task<bool>> confirm, Func<bool>? isCurrent = null)
    {
        if (typeChangePending || newType > 1) return;
        uint oldType = session.GetGear(RecordId, StartingGearField.Type);
        if (oldType == newType) return;
        uint[] Wearers() => characters.Where(c => session.GetEquipment((int)c.Value, 0) == RecordId).Select(c => c.Value).ToArray();
        var wearers = Wearers();
        typeChangePending = true;
        try
        {
            if (oldType == 0 && newType == 1 && wearers.Length > 0 && !await confirm(
                $"This weapon is equipped by {string.Join(", ", characters.Where(c => wearers.Contains(c.Value)).Select(c => c.Label))}. " +
                "Changing it to armor while it remains equipped as a weapon will crash the game when it loads this equipment.\n\n" +
                "Continue will change the type and keep the current equipment assignment. You can undo this change before saving. Continue?")) return;
            if (isCurrent?.Invoke() == false || oldType != session.GetGear(RecordId, StartingGearField.Type) || !wearers.SequenceEqual(Wearers())) return;
            change(() => session.SetGear(RecordId, StartingGearField.Type, newType));
        }
        finally { typeChangePending = false; Refresh(); }
    }
    public int RecordId { get; }
    public string Title => $"Edit record #{RecordId}";
    public List<CharacterBaseField> Properties { get; } = new();
    public List<CharacterBaseField> AbilityProperties { get; } = new();
    public List<CharacterBaseField> Identifiers { get; } = new();
    public List<GearChoiceField> Abilities { get; } = new();
    public List<GearChoiceField> Advanced { get; } = new();
    public List<GearFlagToggle> Flags { get; } = new();
    public string SlotNote => Enumerable.Range(0, 4).Any(i => i >= session.GetGear(RecordId, StartingGearField.Slots) &&
        session.GetGear(RecordId, (StartingGearField)(14 + i * 2)) != 255)
        ? "Some stored abilities are beyond the slot count. They are preserved; increase the slot count to make those slots available."
        : "Assigning an ability opens its slot automatically. Lowering the slot count preserves stored abilities.";

    public StartingGearEditorModel(int id, CharacterBaseStatsSession session, Action<Action> change,
        IReadOnlyList<GearValueOption> autoAbilities, IReadOnlyList<GearValueOption> characters, IReadOnlyList<GearValueOption> formulas,
        EquipmentAppearanceResolver? resolver = null, string resolverError = "")
    {
        RecordId = id; this.session = session; this.change = change;
        this.characters = characters;
        this.resolver = resolver; this.resolverError = resolverError;
        AddNumber(AbilityProperties, StartingGearField.Slots, "Ability Slots", 4);
        AddNumber(Properties, StartingGearField.Power, "Power", 255);
        AddNumber(Properties, StartingGearField.CriticalBonus, "Critical Bonus", 255);
        AddNumber(Identifiers, StartingGearField.NameId, "Name ID (stored)", 65535);
        for (int i = 0; i < 4; i++) Abilities.Add(Choice($"Slot {i + 1}", (StartingGearField)(14 + 2 * i), autoAbilities));
        Advanced.Add(Choice("Damage Formula", StartingGearField.DamageFormula, formulas));
        Advanced.Add(Choice("Type", StartingGearField.Type, new[] { new GearValueOption(0, "Weapon"), new GearValueOption(1, "Armor") }));
        // All clean starting records store zero here, including other owners' gear.
        // Do not present this template byte as an actual runtime equipment assignment.
        // Starting assignments are edited through ply_save's weapon/armor references.
        Flags.Add(new("Exists", () => session.GetGear(id, StartingGearField.Exists) != 0, value => change(() => session.SetGear(id, StartingGearField.Exists, value ? 1 : 0))));
        foreach (var (mask, label) in new (byte, string)[] { (1, "Aeon gear"), (2, "Hidden"), (4, "Celestial"), (8, "Brotherhood") })
            Flags.Add(new(label, () => session.GetGearFlag(id, mask), value => change(() => session.SetGearFlag(id, mask, value))));
        RefreshAppearance();

        void AddNumber(List<CharacterBaseField> destination, StartingGearField field, string label, uint maximum)
        {
            var control = new CharacterBaseField(label, maximum, session.GetGear(id, field), value => change(() =>
            {
                if (value is null) throw new ArgumentException("Enter a whole number.");
                session.SetGear(id, field, value.Value);
            })) { Note = field == StartingGearField.Power ? "Base 16: Power 16 = 100%." : "" };
            numeric.Add((field, control)); destination.Add(control);
        }
        GearChoiceField Choice(string label, StartingGearField field, IEnumerable<GearValueOption> choices) =>
            new(label, choices, () => session.GetGear(id, field), value => change(() => session.SetGear(id, field, value)));
    }
    public void Refresh()
    {
        OnPropertyChanged(nameof(Owner));
        OnPropertyChanged(nameof(EquippedBy));
        RefreshAppearance();
        foreach (var (field, control) in numeric) control.Refresh(session.GetGear(RecordId, field));
        foreach (var field in Abilities.Concat(Advanced)) field.Refresh();
        foreach (var flag in Flags) flag.Refresh();
        OnPropertyChanged(nameof(SlotNote));
    }
}
