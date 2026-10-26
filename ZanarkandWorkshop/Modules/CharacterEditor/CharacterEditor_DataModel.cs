using CommunityToolkit.Mvvm.ComponentModel;
using FFXProjectEditor.FfxLib.Character;
using FFXProjectEditor.FfxLib.Dictionaries;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using FFXProjectEditor.Modules.Main;
using FFXProjectEditor.Services;
using FFXProjectEditor.FfxLib.Ability;
using FFXProjectEditor.Utils.Encoding;
using FFXProjectEditor.Converters;
using FFXProjectEditor.FfxLib.Equipment;

namespace FFXProjectEditor.Modules.CharacterEditor;

public sealed class CharacterBaseField : ObservableObject
{
    private decimal? value;
    private readonly Action<decimal?> changed;
    public string Label { get; }
    public string Note { get; init; } = "";
    public decimal Maximum { get; }
    public decimal? Value { get => value; set { if (SetProperty(ref this.value, value)) changed(value); } }
    public CharacterBaseField(string label, uint maximum, uint value, Action<decimal?> changed)
    { Label = label; Maximum = Math.Max(maximum, value); this.value = value; this.changed = changed; }
    public void Refresh(uint next) { value = next; OnPropertyChanged(nameof(Value)); }
}

public sealed class StartingAbilityOption : ObservableObject
{
    private bool learned;
    private readonly Action<bool> changed;
    public int Command { get; }
    public string Name { get; }
    public bool Learned { get => learned; set { if (SetProperty(ref learned, value)) changed(value); } }
    public StartingAbilityOption(int command, string name, bool learned, Action<bool> changed)
    { Command = command; Name = name; this.learned = learned; this.changed = changed; }
    public void Refresh(bool next) { learned = next; OnPropertyChanged(nameof(Learned)); }
}
public sealed record StartingAbilityGroup(string Name, IReadOnlyList<StartingAbilityOption> Options);
public sealed record StartingEquipmentChoice(byte Index, string Label, bool IsSelectable = true);

internal partial class CharacterEditor_DataModel : ObservableObject
{
    private readonly CharacterStartingData data;
    private readonly CharacterBaseStatsSession session;
    private readonly EquipmentAppearanceResolver? appearanceResolver;
    private readonly string appearanceError = "";
    private bool refreshingEquipment;
    private readonly string equipmentPath;
    private readonly byte[]? equipmentSnapshot;
    private readonly Dictionary<ushort, string> gearAbilityNames = new(AutoAbility_Dictionary.Instance);
    public IReadOnlyList<GearValueOption> GearAbilityOptions { get; private set; } = Array.Empty<GearValueOption>();
    public string GearNamesStatus { get; private set; } = "";
    public StartingGearEditorModel? WeaponEditor { get; private set; }
    public StartingGearEditorModel? ArmorEditor { get; private set; }
    public bool HasWeaponEditor => WeaponEditor != null;
    public bool HasArmorEditor => ArmorEditor != null;
    public bool HasGear => session.HasGear;
    public string EquipmentPath => equipmentPath;
    private readonly Dictionary<ushort, string> commandNames = new(CommandCharacter_Dictionary.Instance);
    public string AbilityNamesStatus { get; private set; } = "";
    public bool HasAbilityNamesStatus => !string.IsNullOrEmpty(AbilityNamesStatus);
    public string PlayerPath { get; }
    public string PartyPath { get; }
    [ObservableProperty] private string status = "";
    [ObservableProperty] private string historyStatus = "";
    [ObservableProperty] private string filterText = "";
    [ObservableProperty] private StartingCharacter? selectedCharacter;
    public ObservableCollection<StartingCharacter> DisplayedCharacters { get; } = new();
    public ObservableCollection<CharacterBaseField> BaseFields { get; } = new();
    public IEnumerable<CharacterBaseField> CoreBaseFields => BaseFields.Take(10);
    public IEnumerable<CharacterBaseField> PoisonDamageFields => BaseFields.Skip(10);
    public ObservableCollection<StartingAbilityGroup> AbilityGroups { get; } = new();
    public ObservableCollection<StartingAbilityOption> KnownOverdrives { get; } = new();
    public ObservableCollection<StartingEquipmentChoice> WeaponOptions { get; } = new();
    public ObservableCollection<StartingEquipmentChoice> ArmorOptions { get; } = new();
    public bool CanSelectWeapon => data.Equipment.Count > 0 && WeaponOptions.Any(o => o.IsSelectable);
    public bool CanSelectArmor => data.Equipment.Count > 0 && ArmorOptions.Any(o => o.IsSelectable);
    public StartingEquipmentChoice? SelectedWeapon
    {
        get => SelectedCharacter is { } c ? WeaponOptions.FirstOrDefault(o => o.Index == session.GetEquipment(c.Id, 0)) : null;
        set => SelectEquipment(0, value);
    }
    public StartingEquipmentChoice? SelectedArmor
    {
        get => SelectedCharacter is { } c ? ArmorOptions.FirstOrDefault(o => o.Index == session.GetEquipment(c.Id, 1)) : null;
        set => SelectEquipment(1, value);
    }
    public bool NeedsPartyRecovery => session.HasParty && SelectedCharacter is { } c && StartingAbilityCatalog.Overdrives(c.Id).Count > 0;
    public string KnownOverdrivesNote => SelectedCharacter is not { } c ? "" :
        StartingAbilityCatalog.Overdrives(c.Id).Count > 0
        ? (session.HasParty ? "" : data.PartyStatus)
        : c.Id == 5 ? "Lulu's Fury uses her learned black magic. Separate Fury flags are not edited here."
        : c.Id == 6 ? "Rikku's Mix results are determined by the ingredients used; they are not individual learned techniques."
        : "No independently learned Overdrive toggles are enabled for this character in this version.";
    public bool HasKnownOverdrivesNote => !string.IsNullOrEmpty(KnownOverdrivesNote);
    public bool IsDirty => session.IsDirty;
    public bool CanUndo => session.CanUndo;
    public bool CanRedo => session.CanRedo;
    public bool CanUndoAll => session.IsDirty;
    public bool CanEditBaseStats => SelectedCharacter is { Id: < 8 };
    public string BaseStatsNote => SelectedCharacter is { Id: >= 8 }
        ? "Aeon base stats are calculated from separate growth data. Their zero-filled starting templates do not describe their in-game stats; Aeon growth editing will be added separately."
        : "";
    public string EquipmentStatus => data.EquipmentStatus;
    public string PartyStatus => data.PartyStatus;
    public bool HasSelection => SelectedCharacter is not null;
    public string SelectionTitle => SelectedCharacter is { } c ? $"{c.Name} · {c.Category}" : "Select a character";
    public string WeaponPreview => DescribeEquipment(SelectedCharacter is { } c ? session.GetEquipment(c.Id, 0) : null, 0);
    public string ArmorPreview => DescribeEquipment(SelectedCharacter is { } c ? session.GetEquipment(c.Id, 1) : null, 1);

    public CharacterEditor_DataModel(string masterPath)
    {
        data = CharacterStartingData.Load(masterPath);
        PlayerPath = Path.Combine(masterPath, CharacterStartingData.PlayerRelativePath);
        PartyPath = Path.Combine(masterPath, CharacterStartingData.PartyRelativePath);
        byte[]? party = null;
        try
        {
            var bytes = File.ReadAllBytes(PartyPath);
            CharacterStartingData.ValidateTable(bytes, 132, 1, "party.bin");
            party = bytes;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException) { }
        equipmentPath = Path.Combine(masterPath, CharacterStartingData.EquipmentRelativePath);
        if (data.Equipment.Count > 0) equipmentSnapshot = File.ReadAllBytes(equipmentPath);
        session = new(File.ReadAllBytes(PlayerPath), party, data.Equipment, equipmentSnapshot);
        try { appearanceResolver = new(File.ReadAllBytes(Path.Combine(masterPath, EquipmentAppearanceResolver.RelativePath))); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        { appearanceError = "Could not read the project's w_name.bin: " + ex.Message; }
        LoadCommandNames(masterPath);
        LoadGearAbilityNames(masterPath);
        ApplyFilter();
    }

    private void LoadGearAbilityNames(string masterPath)
    {
        try
        {
            byte[] bytes = File.ReadAllBytes(Path.Combine(masterPath, "new_uspc/battle/kernel/a_ability.bin"));
            if (bytes.Length < 20) throw new InvalidDataException("Truncated auto-ability header.");
            int min = BitConverter.ToUInt16(bytes, 8), max = BitConverter.ToUInt16(bytes, 10);
            int start = BitConverter.ToInt32(bytes, 16), count = max - min + 1;
            if (BitConverter.ToUInt16(bytes, 12) != 0x6C || min > max || max > 0xFFF || start < 20 || (long)start + count * 0x6C > bytes.Length)
                throw new InvalidDataException("Unsupported auto-ability table.");
            byte[] text = bytes.AsSpan(start + count * 0x6C).ToArray();
            var names = new Dictionary<ushort, string>();
            for (int i = 0; i < count; i++)
            {
                ushort offset = BitConverter.ToUInt16(bytes, start + i * 0x6C);
                string name = FfxEncoding.DecodeScript(FfxEncoding.GetScriptBytesFromTextFile(text, offset)).GetString(FfxEncoding.UsDecoder);
                names[(ushort)(min + i)] = string.IsNullOrWhiteSpace(name) ? $"Unnamed Auto Ability {min + i}" : name;
            }
            foreach (var pair in names) gearAbilityNames[pair.Key] = pair.Value;
            GearNamesStatus = "";
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        { GearNamesStatus = "Using default auto-ability names: " + ex.Message; }
        GearAbilityOptions = new[] { new GearValueOption(255, "Empty") }.Concat(gearAbilityNames
            .Where(p => p.Key <= 0xFFF && p.Key != 255).OrderBy(p => p.Key)
            .Select(p => new GearValueOption((uint)(0x8000 | p.Key), p.Value))).ToArray();
    }

    private void LoadCommandNames(string masterPath)
    {
        try
        {
            var commands = Ability_Command.ReadList(File.ReadAllBytes(Path.Combine(masterPath, "new_uspc/battle/kernel/command.bin")), true);
            // Decode into a temporary map so an unreadable name cannot leave partially loaded labels.
            var names = new Dictionary<ushort, string>();
            for (int i = 0; i < commands.Count && i <= ushort.MaxValue; i++)
            {
                string name = FfxEncoding.DecodeScript(commands[i].NameScriptBytes).GetString(FfxEncoding.UsDecoder);
                names[(ushort)i] = string.IsNullOrWhiteSpace(name) ? $"Unnamed Command {i}" : name;
            }
            foreach (var entry in names) commandNames[entry.Key] = entry.Value;
            AbilityNamesStatus = "";
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            AbilityNamesStatus = "Using default ability names: the project's command.bin could not be read. " + ex.Message;
        }
    }

    partial void OnFilterTextChanged(string value) => ApplyFilter();
    public bool IsCharacterTransitionPending { get; private set; }
    public async Task RequestCharacterAsync(StartingCharacter requested,
        Func<Task<PendingChangesDecision>> decide, Func<Task<bool>> save)
    {
        if (IsCharacterTransitionPending || requested == SelectedCharacter || !DisplayedCharacters.Contains(requested)) return;
        IsCharacterTransitionPending = true;
        OnPropertyChanged(nameof(IsCharacterTransitionPending));
        try
        {
            if (IsDirty)
            {
                var decision = await decide();
                if (decision == PendingChangesDecision.Cancel) return;
                if (decision == PendingChangesDecision.Save && (!await save() || IsDirty)) return;
            }
            // A resolved context must not carry Undo or Redo into another character.
            session.DiscardChanges();
            HistoryStatus = "";
            SelectedCharacter = requested;
            ApplyFilter();
            RefreshState();
        }
        catch (Exception ex) { Status = "ERROR: " + ex.Message; }
        finally
        {
            IsCharacterTransitionPending = false;
            OnPropertyChanged(nameof(IsCharacterTransitionPending));
            OnPropertyChanged(nameof(SelectedCharacter));
        }
    }
    private void ApplyFilter()
    {
        var selected = SelectedCharacter;
        var filtered = data.Characters.Where(c => c.Name.Contains(FilterText.Trim(), StringComparison.OrdinalIgnoreCase) ||
            (c == selected && (IsDirty || CanUndo || CanRedo || IsCharacterTransitionPending))).ToArray();
        foreach (var c in DisplayedCharacters.Except(filtered).ToArray()) DisplayedCharacters.Remove(c);
        for (int i = 0; i < filtered.Length; i++)
            if (!DisplayedCharacters.Contains(filtered[i])) DisplayedCharacters.Insert(i, filtered[i]);
        SelectedCharacter = selected is not null && filtered.Contains(selected) ? selected : null;
    }

    partial void OnSelectedCharacterChanged(StartingCharacter? value)
    {
        BuildOverdriveFields();
        BuildProgressionFields();
        BaseFields.Clear();
        if (value is { Id: < 8 })
        {
            string[] labels = ["Base HP", "Base MP", "Strength", "Defense", "Magic", "Magic Defense", "Agility", "Luck", "Evasion", "Accuracy", "Poison Damage (%)"];
            for (int i = 0; i < labels.Length; i++)
            {
                int field = i;
                BaseFields.Add(new(labels[i], CharacterBaseStatsSession.Maximum(i), session.Get(value.Id, i), next =>
                {
                    try
                    {
                        if (next is null) throw new ArgumentException("Enter a whole number.");
                        session.Set(value.Id, field, next.Value);
                        RefreshState();
                    }
                    catch (ArgumentException ex)
                    {
                        BaseFields[field].Refresh(session.Get(value.Id, field));
                        Status = ex.Message;
                    }
                }));
            }
        }
        AbilityGroups.Clear();
        KnownOverdrives.Clear();
        if (value is not null)
        {
            foreach (var group in StartingAbilityCatalog.Commands.GroupBy(StartingAbilityCatalog.Group))
                AbilityGroups.Add(new(group.Key, group.Select(command => new StartingAbilityOption(command, commandNames[(ushort)command],
                    session.GetAbility(value.Id, command), enabled => { session.SetAbility(value.Id, command, enabled); RefreshState(); })).ToArray()));
            if (session.HasParty)
                foreach (int command in StartingAbilityCatalog.Overdrives(value.Id))
                    KnownOverdrives.Add(new(command, commandNames[(ushort)command], session.GetOverdrive(value.Id, command), enabled =>
                    { session.SetOverdrive(value.Id, command, enabled); RefreshState(); }));
        }
        RefreshEquipmentOptions();
        foreach (string property in new[] { nameof(HasSelection), nameof(SelectionTitle), nameof(KnownOverdrivesNote), nameof(HasKnownOverdrivesNote),
            nameof(CanEditBaseStats), nameof(BaseStatsNote), nameof(CoreBaseFields), nameof(PoisonDamageFields) }) OnPropertyChanged(property);
    }

    private void RefreshState()
    {
        foreach (string name in new[] { nameof(IsDirty), nameof(CanUndo), nameof(CanRedo), nameof(CanUndoAll) }) OnPropertyChanged(name);
    }
    private void RefreshFields()
    {
        RefreshOverdriveFields();
        RefreshProgressionFields();
        if (SelectedCharacter is { Id: < 8 } c)
            for (int i = 0; i < BaseFields.Count; i++) BaseFields[i].Refresh(session.Get(c.Id, i));
        if (SelectedCharacter is { } selected)
        {
            foreach (var option in AbilityGroups.SelectMany(g => g.Options)) option.Refresh(session.GetAbility(selected.Id, option.Command));
            foreach (var option in KnownOverdrives) option.Refresh(session.GetOverdrive(selected.Id, option.Command));
        }
        RefreshEquipmentOptions();
        RefreshState();
    }
    public void Undo()
    {
        if (!CanUndo) return;
        session.Undo(); RefreshFields();
        HistoryStatus = $"Undid: {SelectedCharacter?.Name} starting data change.";
    }
    public void Redo()
    {
        if (!CanRedo) return;
        session.Redo(); RefreshFields();
        HistoryStatus = $"Redid: {SelectedCharacter?.Name} starting data change.";
    }
    public void UndoAll()
    {
        if (!CanUndoAll) return;
        session.UndoAll(); RefreshFields();
        HistoryStatus = $"Undid all: {SelectedCharacter?.Name} starting data changes since the last save.";
    }
    public void Restore(string originalPath)
    {
        if (!CanEditBaseStats) return;
        session.Restore(SelectedCharacter!.Id, File.ReadAllBytes(originalPath));
        RefreshFields();
        Status = "Original Base Stats staged for " + SelectedCharacter.Name + ". Save to apply.";
    }
    public void Save()
    {
        SaveFile(PlayerPath, PartyPath, equipmentPath, true);
        HistoryStatus = "";
        RefreshState();
        Status = EditorSaveStatus.Success("Character starting data");
    }
    public void RestoreAbilities(string originalPath, string? originalParty)
    {
        if (SelectedCharacter is null) return;
        session.RestoreAbilities(SelectedCharacter.Id, File.ReadAllBytes(originalPath), originalParty is null ? null : File.ReadAllBytes(originalParty));
        RefreshFields();
        Status = "Original Starting Abilities staged for " + SelectedCharacter.Name + ". Save to apply.";
    }
    public string EquipmentRecoveryDescription(string originalPath) => !session.HasGear || SelectedCharacter is null ? "" :
        "Restore all properties of gear records " + string.Join(", ", session.EquipmentRecoveryIds(SelectedCharacter.Id, File.ReadAllBytes(originalPath)).Select(i => "#" + i)) + ". These records are shared wherever referenced. ";
    public void RestoreEquipment(string originalPath, string? originalGear = null)
    {
        if (SelectedCharacter is null) return;
        session.RestoreEquipment(SelectedCharacter.Id, File.ReadAllBytes(originalPath), originalGear is null ? null : File.ReadAllBytes(originalGear));
        RefreshFields();
        Status = "Original Starting Equipment staged for " + SelectedCharacter.Name + ". Save to apply.";
    }
    public void SaveToMaster(string masterPath) => SaveFile(Path.Combine(masterPath, CharacterStartingData.PlayerRelativePath),
        Path.Combine(masterPath, CharacterStartingData.PartyRelativePath), Path.Combine(masterPath, CharacterStartingData.EquipmentRelativePath), false);
    private void SaveFile(string path, string partyPath, string gearPath, bool acceptChanges)
    {
        if (VanillaReference_Service.IsProtectedVanillaPath(path) || (session.PartyIsDirty && VanillaReference_Service.IsProtectedVanillaPath(partyPath)) ||
            (session.GearIsDirty && VanillaReference_Service.IsProtectedVanillaPath(gearPath)))
            throw new IOException("Cannot write to the Original Game Files folder.");
        session.Save(path, partyPath, gearPath, acceptChanges);
    }

    private void SelectEquipment(byte type, StartingEquipmentChoice? choice)
    {
        if (refreshingEquipment || choice is null || SelectedCharacter is not { } c) return;
        var options = type == 0 ? WeaponOptions : ArmorOptions;
        if (!choice.IsSelectable || !options.Contains(choice)) return;
        try { session.SetEquipment(c.Id, type, choice.Index); RefreshState(); }
        catch (ArgumentException ex) { Status = ex.Message; }
        catch (InvalidOperationException ex) { Status = ex.Message; }
        RefreshEquipmentOptions();
    }
    private void RefreshEquipmentOptions()
    {
        refreshingEquipment = true;
        try
        {
            if (SelectedCharacter is null) { WeaponOptions.Clear(); ArmorOptions.Clear(); }
            if (SelectedCharacter is { } c)
                for (byte type = 0; type < 2; type++)
                {
                    var options = new List<StartingEquipmentChoice>();
                    foreach (var entry in session.CurrentEquipment.Where(e => e.Id < 255 && e.Owner == c.Id && e.Type == type))
                        {
                            string name = entry.Label;
                            if (appearanceResolver != null)
                            {
                                try { name = appearanceResolver.Resolve((byte)entry.Owner, (byte)entry.Type, (byte)session.GetGear(entry.Id, StartingGearField.Slots), (byte)Enumerable.Range(0, 4).Where(bit => session.GetGearFlag(entry.Id, (byte)(1 << bit))).Sum(bit => 1 << bit), Enumerable.Range(0, 4).Select(i => (ushort)session.GetGear(entry.Id, (StartingGearField)(14 + i * 2))).ToArray()).Name; }
                                catch (InvalidDataException) { }
                            }
                            if (entry.Id > 34 && name != entry.Label) name += " (debug)";
                            options.Add(new((byte)entry.Id, FFXProjectEditor.FfxLib.Common.ProjectDropdownNames.Label(name, entry.Id)));
                        }
                    if (type == 1 && data.Equipment.Count > 0) options.Add(new(255, "None - 0x00FF"));
                    byte index = session.GetEquipment(c.Id, type);
                    if (!options.Any(o => o.Index == index))
                        options.Insert(0, new(index, index == 255 ? "None (preserved) - 0x00FF" : $"Record #{index} · unavailable/incompatible · preserved", false));
                    options = options.OrderBy(o => o.Index != 255).ThenBy(o => !o.IsSelectable).ThenBy(o => o.Label, StringComparer.CurrentCultureIgnoreCase).ThenBy(o => o.Index).ToList();
                    var current = type == 0 ? WeaponOptions : ArmorOptions;
                    if (!current.SequenceEqual(options))
                    {
                        current.Clear();
                        foreach (var option in options) current.Add(option);
                    }
                }
            RefreshGearEditors();
            NotifyEquipment();
        }
        finally { refreshingEquipment = false; }
    }
    private void NotifyEquipment()
    {
        foreach (string property in new[] { nameof(SelectedWeapon), nameof(SelectedArmor), nameof(WeaponPreview), nameof(ArmorPreview),
            nameof(CanSelectWeapon), nameof(CanSelectArmor) }) OnPropertyChanged(property);
    }

    private void EditGear(Action edit)
    {
        try { edit(); RefreshState(); }
        catch (ArgumentException ex) { Status = ex.Message; }
        catch (InvalidOperationException ex) { Status = ex.Message; }
        RefreshEquipmentOptions();
    }
    private void RefreshGearEditors()
    {
        var weapon = Refresh(WeaponEditor, 0);
        var armor = Refresh(ArmorEditor, 1);
        if (!ReferenceEquals(WeaponEditor, weapon)) { WeaponEditor = weapon; OnPropertyChanged(nameof(WeaponEditor)); OnPropertyChanged(nameof(HasWeaponEditor)); }
        if (!ReferenceEquals(ArmorEditor, armor)) { ArmorEditor = armor; OnPropertyChanged(nameof(ArmorEditor)); OnPropertyChanged(nameof(HasArmorEditor)); }
        StartingGearEditorModel? Refresh(StartingGearEditorModel? current, byte type)
        {
            if (SelectedCharacter is not { } c || !session.HasGear) return null;
            byte id = session.GetEquipment(c.Id, type);
            if (id == 255 || !session.CurrentEquipment.Any(e => e.Id == id)) return null;
            if (current?.RecordId == id) { current.Refresh(); return current; }
            return new(id, session, EditGear, GearAbilityOptions,
                data.Characters.Select(ch => new GearValueOption((uint)ch.Id, ch.Name)).ToArray(),
                new DamageFormula_Converter().Options.Select(p => new GearValueOption((uint)p.Key, p.Value)).ToArray(), appearanceResolver, appearanceError);
        }
    }

    private string DescribeEquipment(byte? index, byte type)
    {
        if (index is null) return "";
        if (index == 255) return "None (#255)";
        var entry = session.CurrentEquipment.FirstOrDefault(e => e.Id == index);
        if (entry is null) return $"Record #{index}: preview unavailable.";
        string warning = entry.Owner != SelectedCharacter!.Id || entry.Type != type
            ? "\nThis record does not match the selected character and equipment type." : "";
        string owner = data.Characters.FirstOrDefault(c => c.Id == entry.Owner)?.Name ?? $"Owner #{entry.Owner}";
        return $"Record #{entry.Id}{(entry.Id > 34 ? " (debug)" : "")} · {owner}{warning}";
    }
}
