using CommunityToolkit.Mvvm.ComponentModel;
using FFXProjectEditor.Converters;
using FFXProjectEditor.FfxLib.Dictionaries;
using FFXProjectEditor.FfxLib.Equipment;
using FFXProjectEditor.Modules.CharacterEditor;
using FFXProjectEditor.Utils.Encoding;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace FFXProjectEditor.Modules.EquipmentEditor;

public sealed class EquipmentCatalogItem : ObservableObject
{
    public EquipmentKey Key { get; }
    private string label = "";
    public string Label { get => label; set => SetProperty(ref label, value); }
    private string name = "", details = "";
    public string Name { get => name; set => SetProperty(ref name, value); }
    public string Details { get => details; set => SetProperty(ref details, value); }
    public string SourceLabel => Key.Source == EquipmentSource.Reward ? "Reward" : Key.Id > 34 ? "Debug" : "Starting";
    public string SourceColor => Key.Source == EquipmentSource.Reward ? "#284737" : Key.Id > 34 ? "#51422B" : "#2D4258";
    public string SourceDescription => Key.Source == EquipmentSource.Reward
        ? "Gear created when a reward is received. This label does not identify where it is obtained."
        : Key.Id > 34 ? "Test equipment that is not loaded when starting a normal new game."
        : "Equipment given when starting a new game.";
    public EquipmentCatalogItem(EquipmentKey key) => Key = key;
}
public sealed class EquipmentNameRow : ObservableObject
{
    public int Id { get; }
    private string label;
    public string Label { get => label; set => SetProperty(ref label, value); }
    public EquipmentNameRow(int id, string label) { Id = id; this.label = label; }
}

public sealed class EquipmentEditor_DataModel : ObservableObject
{
    public EquipmentEditorSession Session { get; }
    public static readonly string[] CharacterNames = ["Tidus", "Yuna", "Auron", "Kimahri", "Wakka", "Lulu", "Rikku", "Seymour", "Valefor", "Ifrit", "Ixion", "Shiva", "Bahamut", "Anima", "Yojimbo", "Cindy", "Sandy", "Mindy"];
    public IReadOnlyList<GearValueOption> Characters { get; } = CharacterNames.Select((n, i) => new GearValueOption((uint)i, $"{n}")).OrderBy(o => o.Label, StringComparer.CurrentCultureIgnoreCase).ThenBy(o => o.Value).ToArray();
    public IReadOnlyList<GearValueOption> CharacterFilters { get; } = new[] { new GearValueOption(255, "All characters") }.Concat(CharacterNames.Select((n, i) => new GearValueOption((uint)i, $"{n} - {i}")).OrderBy(o => o.Label, StringComparer.CurrentCultureIgnoreCase).ThenBy(o => o.Value)).ToArray();
    public IReadOnlyList<GearValueOption> Types { get; } = [new(255, "Weapons & Armor"), new(0, "Weapons"), new(1, "Armor")];
    public IReadOnlyList<GearValueOption> Sources { get; } = [new(255, "All sources"), new(0, "Starting equipment"), new(1, "Reward Equipment")];
    public IReadOnlyList<GearValueOption> NameCharacters => Characters.Where(o => o.Value < 7).ToArray();
    public IReadOnlyList<GearValueOption> AbilityOptions { get; private set; } = [];
    private readonly EquipmentCatalogItem[] catalog;
    private string filter = "", status = "", nameFilter = "";
    private string historyStatus = "";
    private int activeTab;
    public int ActiveTab
    {
        get => activeTab;
        set
        {
            if (!SetProperty(ref activeTab, value)) return;
            OnPropertyChanged(nameof(ShowEquipmentSearch));
            OnPropertyChanged(nameof(ShowNameSearch));
        }
    }
    public bool ShowEquipmentSearch => ActiveTab == 0;
    public bool ShowNameSearch => ActiveTab == 1;
    public event Action<EquipmentHistoryTarget>? HistoryNavigated;
    private GearValueOption characterFilter, typeFilter, sourceFilter, nameTypeFilter;
    private EquipmentCatalogItem? selected;
    public ObservableCollection<EquipmentCatalogItem> Items { get; } = new();
    public string Filter { get => filter; set { if (SetProperty(ref filter, value)) FilterItems(); } }
    public GearValueOption CharacterFilter { get => characterFilter; set { if (value != null && SetProperty(ref characterFilter, value)) FilterItems(); } }
    public GearValueOption TypeFilter { get => typeFilter; set { if (value != null && SetProperty(ref typeFilter, value)) FilterItems(); } }
    public GearValueOption SourceFilter { get => sourceFilter; set { if (value != null && SetProperty(ref sourceFilter, value)) FilterItems(); } }
    public string Status { get => status; set { if (SetProperty(ref status, value)) OnPropertyChanged(nameof(History)); } }
    public string LoadNotes => string.Join(Environment.NewLine, Session.LoadNotes);
    public bool HasLoadNotes => Session.LoadNotes.Count > 0;
    public string History => Status.Length > 0 ? Status : historyStatus;
    public bool CanUndo => Session.CanUndo || HasNameDraft;
    public bool CanRedo => Session.CanRedo && !HasNameDraft;
    public bool IsDirty => Session.IsDirty || HasNameDraft;
    private bool HasNameDraft
    {
        get
        {
            if (NameRow == null) return false;
            try { return NormalName != Session.NameText(NameRow.Id, (int)NameCharacter.Value, false) || AlternateName != Session.NameText(NameRow.Id, (int)NameCharacter.Value, true); }
            catch (Exception ex) when (ex is not OutOfMemoryException) { return false; }
        }
    }
    public bool HasNames => Session.HasNames;
    public bool HasAssignments => Session.HasAssignments;
    public EquipmentCatalogItem? Selected
    {
        get => selected;
        set { if (SetProperty(ref selected, value)) { BuildRecord(); OnPropertyChanged(nameof(HasSelection)); } }
    }
    public bool HasSelection => Selected != null;
    private readonly string masterPath;
    private Task? locationLoad;
    private RewardEquipmentLocations? rewardLocations;
    private string locationError = "";
    public bool ShowRewardLocations => Selected?.Key.Source == EquipmentSource.Reward;
    public string RewardLocationText
    {
        get
        {
            if (!ShowRewardLocations) return "";
            // FFX Archipelago Planner.xlsx, Treasures: A81/A88/A119 are "Trashed";
            // A5/A12/A21/A56 are "Potentially Trashed". These are buki_get IDs,
            // not treasure IDs. Describe the original game, never the mod's usage.
            string usage = Selected!.Key.Id switch
            {
                23 or 25 or 38 => "Documented as unused in the original game. ",
                2 or 4 or 7 or 17 => "Possibly unused in the original game. ",
                _ => ""
            };
            if (locationError.Length > 0) return usage + "Map locations unavailable: " + locationError;
            if (rewardLocations == null) return usage + "Loading map locations…";
            string text = rewardLocations.Maps.TryGetValue(Selected!.Key.Id, out var maps)
                ? "Maps in this project: " + string.Join("; ", maps.Select(id => $"{Modules.TreasureMapEditor.TreasureFieldNameLookup.GetDisplayName(id + "00", id[..4])} ({id})"))
                : "Location unknown. No map found in this project.";
            return usage + text + (rewardLocations.FailedEvents > 0 ? " Some locations could not be checked." : "");
        }
    }
    public Task LoadRewardLocationsAsync() => locationLoad ??= LoadRewardLocationsCoreAsync();
    private async Task LoadRewardLocationsCoreAsync()
    {
        try { rewardLocations = await Task.Run(() => RewardEquipmentLocations.Read(masterPath)); }
        catch (Exception ex) when (ex is not OutOfMemoryException) { locationError = ex is FileNotFoundException or DirectoryNotFoundException ? "The project's treasure table or field events are missing." : "The project's location data could not be read."; }
        OnPropertyChanged(nameof(RewardLocationText));
    }
    public List<CharacterBaseField> Properties { get; private set; } = new();
    public IEnumerable<CharacterBaseField> CoreProperties => Properties.Take(2);
    public IEnumerable<CharacterBaseField> AbilityProperties => Properties.Skip(2).Take(1);
    public IEnumerable<CharacterBaseField> Identifiers => Properties.Skip(3);
    public List<GearChoiceField> Choices { get; private set; } = new();
    public List<GearChoiceField> Abilities { get; private set; } = new();
    public List<GearFlagToggle> Flags { get; private set; } = new();
    public IReadOnlyList<WeaponAppearance> AppearanceOptions { get; private set; } = [];
    public WeaponAppearance? SelectedAppearance
    {
        get => Selected is { Key.Source: EquipmentSource.Starting } item ? AppearanceOptions.FirstOrDefault(a => a.ModelId == Session.Get(item.Key, EquipmentField.Model)) : null;
        set { if (!refreshing && value != null && AppearanceOptions.Contains(value) && Selected is { } item) Edit(() => Session.Set(item.Key, EquipmentField.Model, value.ModelId)); }
    }
    public bool IsStarting => Selected?.Key.Source == EquipmentSource.Starting;
    public string AppearanceNote => IsStarting ? "The game may recalculate the stored appearance." : "Individual reward appearances require runtime support.";
    public string AppearanceDetails => IsStarting
        ? "The preview shows your stored appearance choice, or the generated model when Automatic is selected. The game can recalculate this appearance; preserving an override requires runtime support."
        : "Reward equipment has no stored Model ID. Individual appearance overrides require runtime support. Shared name/model mappings are not changed here.";
    public bool HasRecordNote => Selected == null || Selected.Key is { Source: EquipmentSource.Starting, Id: > 34 };
    public string RecordNote => Selected == null ? "Select equipment to begin." : HasRecordNote
        ? "Debug weapons do not appear in game and cause battles to softlock. In-game hooks may be required." : "";
    public string RecordDetails => Selected == null ? "Select equipment to begin." : HasRecordNote
        ? "Debug weapons do not appear in game and cause battles to softlock. In-game hooks may be required." : "";
    public string Owner => Selected is { } item ? OwnerName(Session.Get(item.Key, EquipmentField.Owner)) : "";
    public string EquippedBy => Selected is { } item ? string.Join(", ", Session.AssignedCharacters(item.Key).Select(c => CharacterNames[c])) is { Length: > 0 } names ? names : "None" : "";
    public string Prediction { get; private set; } = "";
    public WeaponAppearance? PreviewAppearance { get; private set; }
    public bool HasPreviewImage => PreviewAppearance?.Thumbnail != null;
    public string SlotNote => "Reducing slots keeps stored abilities, which can still affect naming.";
    public string SlotDetails => "Adding an ability opens its slot. Reducing slots keeps hidden abilities, which can still affect the name.";
    private GearValueOption? transferOwner, replacement;
    public GearValueOption? TransferOwner { get => transferOwner; set { if (SetProperty(ref transferOwner, value)) OnPropertyChanged(nameof(CanTransfer)); } }
    public GearValueOption? Replacement { get => replacement; set { if (SetProperty(ref replacement, value)) OnPropertyChanged(nameof(CanTransfer)); } }
    private bool transferPending;
    public bool CanTransfer => !transferPending && Selected is { } item && TransferOwner is { } owner && owner.Value != Session.Get(item.Key, EquipmentField.Owner) &&
        (!IsStarting || HasAssignments);
    public string TransferNote => IsStarting ? "A replacement weapon is optional. You'll be warned if a character is left unarmed." : "Changes the reward recipient.";
    public string TransferDetails => IsStarting
        ? "Without a replacement, transferring a weapon leaves its previous owner unarmed after confirmation. Armor is unequipped without a warning. Equip the new owner in Character Starting Data Editor."
        : "Change who receives this reward. Starting equipment is unchanged.";
    public IReadOnlyList<GearValueOption> ReplacementOptions { get; private set; } = [];
    public ObservableCollection<EquipmentNameRow> NameRows { get; } = new();
    private EquipmentNameRow? nameRow;
    private GearValueOption nameCharacter;
    private string normalName = "", alternateName = "";
    private decimal? nameModel;
    private bool refreshing;
    private bool nameReadable;
    public string NameFilter { get => nameFilter; set { if (TryCommitNames() && SetProperty(ref nameFilter, value)) { FilterNames(); LoadName(); } } }
    public GearValueOption NameTypeFilter
    {
        get => nameTypeFilter;
        set
        {
            if (value == null || value == nameTypeFilter) return;
            if (!TryCommitNames()) { OnPropertyChanged(nameof(NameTypeFilter)); return; }
            if (SetProperty(ref nameTypeFilter, value)) { FilterNames(); LoadName(); }
        }
    }
    public EquipmentNameRow? NameRow { get => nameRow; set { if (value != null && value != nameRow) { if (!TryCommitNames()) { OnPropertyChanged(nameof(NameRow)); return; } if (SetProperty(ref nameRow, value)) LoadName(); } } }
    public GearValueOption NameCharacter { get => nameCharacter; set { if (value != null && value != nameCharacter) { if (!TryCommitNames()) { OnPropertyChanged(nameof(NameCharacter)); return; } if (SetProperty(ref nameCharacter, value)) { FilterNames(); LoadName(); } } } }
    // Text drafts commit on focus loss before navigation, Save, or history commands.
    public string NormalName { get => normalName; set { if (SetProperty(ref normalName, value)) { if (!refreshing) historyStatus = ""; DraftChanged(); } } }
    public string AlternateName { get => alternateName; set { if (SetProperty(ref alternateName, value)) { if (!refreshing) historyStatus = ""; DraftChanged(); } } }
    private void DraftChanged() { OnPropertyChanged(nameof(IsDirty)); OnPropertyChanged(nameof(History)); OnPropertyChanged(nameof(CanUndo)); OnPropertyChanged(nameof(CanRedo)); }
    public decimal? NameModel
    {
        get => nameModel;
        set
        {
            if (!SetProperty(ref nameModel, value)) return;
            OnPropertyChanged(nameof(NameModelLabel));
            if (refreshing || NameRow is not { } row) return;
            Edit(() => Session.SetNameModel(row.Id, (int)NameCharacter.Value, Whole(value, 65535)));
            nameModel = Session.NameModel(row.Id, (int)NameCharacter.Value);
            OnPropertyChanged(nameof(NameModel)); OnPropertyChanged(nameof(NameModelLabel)); OnPropertyChanged(nameof(NameAppearance));
        }
    }
    public string NameModelLabel => NameModel is { } model ? $"Model Used: 0x{(ushort)model:X4}" : "Model Used: —";
    public bool HasNameSelection => NameRow != null && nameReadable;
    public string NamingRequirements => NameRow is { } row
        ? EquipmentNamingRequirements.Describe(row.Id, id => AbilityOptions.FirstOrDefault(a => a.Value == id)?.Label ?? $"Ability 0x{id:X4}")
        : "Select a name entry to view its requirements.";
    public string NamingPriorityNote => EquipmentNamingRequirements.PriorityNote;
    public IReadOnlyList<WeaponAppearance> NameAppearanceOptions { get; private set; } = [];
    public WeaponAppearance? NameAppearance
    {
        get => NameAppearanceOptions.FirstOrDefault(a => a.ModelId == NameModel);
        set { if (!refreshing && value != null && NameAppearanceOptions.Contains(value)) NameModel = value.ModelId; }
    }
    public EquipmentEditor_DataModel(string master)
    {
        masterPath = Path.GetFullPath(master);
        Session = new(master);
        characterFilter = CharacterFilters[0]; typeFilter = Types[0]; sourceFilter = Sources[0]; nameCharacter = Characters.Single(o => o.Value == 0); nameTypeFilter = Types[0];
        catalog = Session.Records.Select(k => new EquipmentCatalogItem(k)).ToArray();
        LoadAbilities(master);
        Session.Changed += Refresh;
        Refresh(); FilterItems(); FilterNames();
    }
    private void LoadAbilities(string master)
    {
        var names = new Dictionary<ushort, string>(AutoAbility_Dictionary.Instance);
        try
        {
            byte[] b = File.ReadAllBytes(Path.Combine(master, "new_uspc/battle/kernel/a_ability.bin"));
            if (b.Length < 20) throw new InvalidDataException("Truncated auto-ability file.");
            int first = BitConverter.ToUInt16(b, 8), last = BitConverter.ToUInt16(b, 10), start = BitConverter.ToInt32(b, 16);
            if (last < first || last > 0xFFF || start < 20 || BitConverter.ToUInt16(b, 12) != 108 || (long)start + (last - first + 1) * 108 > b.Length) throw new InvalidDataException("Unsupported auto-ability table.");
            var text = b.AsSpan(start + (last - first + 1) * 108).ToArray();
            var loaded = new Dictionary<ushort, string>();
            for (int id = first; id <= last; id++)
                loaded[(ushort)id] = FfxEncoding.DecodeScript(FfxEncoding.GetScriptBytesFromTextFile(text, BitConverter.ToUInt16(b, start + (id - first) * 108))).GetString(FfxEncoding.UsDecoder);
            foreach (var pair in loaded) names[pair.Key] = pair.Value;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException) { Session.LoadNotes.Add("Using default auto-ability names: " + ex.Message); }
        AbilityOptions = new[] { new GearValueOption(255, "Empty"), new GearValueOption(0, "Zero (stored empty value)") }.Concat(names.Where(p => p.Key <= 0xFFF && p.Key != 255).OrderBy(p => p.Key).Select(p => new GearValueOption((uint)(0x8000 | p.Key), p.Value))).ToArray();
    }
    private static string OwnerName(int owner) => owner < CharacterNames.Length ? CharacterNames[owner] : $"Unknown owner {owner}";
    private string Label(EquipmentCatalogItem item)
    {
        var key = item.Key;
        string name;
        try { name = Session.Preview(key).Name; } catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException) { name = "Name unavailable"; }
        string type = Session.Get(key, EquipmentField.Type) switch { 0 => "Weapon", 1 => "Armor", var other => $"Type {other}" };
        item.Name = name;
        item.Details = $"{OwnerName(Session.Get(key, EquipmentField.Owner))} · {type} · #{key.Id}";
        return $"#{key.Id}{(key.Source == EquipmentSource.Starting && key.Id > 34 ? " (debug)" : "")} · {name} · {OwnerName(Session.Get(key, EquipmentField.Owner))} · {type} · {(key.Source == EquipmentSource.Starting ? "Starting" : "Reward")}";
    }
    private void FilterItems()
    {
        var keep = Selected;
        Items.Clear();
        foreach (var item in catalog.Where(i => (SourceFilter.Value == 255 || (uint)i.Key.Source == SourceFilter.Value) &&
            (TypeFilter.Value == 255 || Session.Get(i.Key, EquipmentField.Type) == TypeFilter.Value) &&
            (CharacterFilter.Value == 255 || Session.Get(i.Key, EquipmentField.Owner) == CharacterFilter.Value) &&
            i.Label.Contains(Filter, StringComparison.OrdinalIgnoreCase))) Items.Add(item);
        if (keep != null && Items.Contains(keep)) Selected = keep;
        else Selected = null;
    }
    private void BuildRecord()
    {
        Properties = new(); Choices = new(); Abilities = new(); Flags = new();
        if (Selected is { } item)
        {
            var key = item.Key;
            void Number(EquipmentField field, string label, uint max) => Properties.Add(new(label, max, Session.Get(key, field), v => Edit(() => Session.Set(key, field, Whole(v, max))))
                { Note = field == EquipmentField.Power ? "Base 16:\nPower 16 = 100%." : "" });
            GearChoiceField Choice(EquipmentField field, string label, IEnumerable<GearValueOption> options) => new(label, options, () => Session.Get(key, field), v => Edit(() => Session.Set(key, field, v)));
            Number(EquipmentField.Power, "Power", 255); Number(EquipmentField.Critical, "Critical Bonus", 255); Number(EquipmentField.Slots, "Ability Slots", 4);
            Choices.Add(Choice(EquipmentField.Type, "Type", [new(0, "Weapon"), new(1, "Armor")]));
            Choices.Add(Choice(EquipmentField.Formula, "Damage Formula", new DamageFormula_Converter().Options.Select(p => new GearValueOption((uint)p.Key, p.Value))));
            for (int i = 0; i < 4; i++) Abilities.Add(Choice(EquipmentField.Ability1 + i, $"Slot {i + 1}", AbilityOptions));
            foreach (var (mask, label) in new (byte, string)[] { (1, "Aeon gear"), (2, "Hidden"), (4, "Celestial"), (8, "Brotherhood") })
                Flags.Add(new(label, () => (Session.Get(key, EquipmentField.Flags) & mask) != 0, value => Edit(() => Session.SetFlag(key, mask, value))));
            if (IsStarting)
            {
                Number(EquipmentField.Name, "Name ID (stored)", 65535); Number(EquipmentField.Model, "Model ID (stored)", 65535);
                Flags.Add(new("Exists", () => Session.Get(key, EquipmentField.Exists) != 0, value => Edit(() => Session.Set(key, EquipmentField.Exists, value ? 1u : 0u))));
            }
            TransferOwner = Characters.FirstOrDefault(c => c.Value == Session.Get(key, EquipmentField.Owner));
            Replacement = null;
        }
        foreach (string p in new[] { nameof(Properties), nameof(CoreProperties), nameof(AbilityProperties), nameof(Identifiers), nameof(Choices), nameof(Abilities), nameof(Flags) }) OnPropertyChanged(p);
        RefreshRecord();
        if (Selected != null) Replacement = ReplacementOptions.FirstOrDefault(o => o.Value == 255);
    }
    private void RefreshRecord()
    {
        OnPropertyChanged(nameof(ShowRewardLocations));
        OnPropertyChanged(nameof(RewardLocationText));
        bool wasRefreshing = refreshing;
        refreshing = true;
        try
        {
            if (Selected is { } item)
            {
                var key = item.Key;
                foreach (var c in Choices.Concat(Abilities)) c.Refresh();
                foreach (var f in Flags) f.Refresh();
                EquipmentField[] fields = IsStarting ? [EquipmentField.Power, EquipmentField.Critical, EquipmentField.Slots, EquipmentField.Name, EquipmentField.Model] : [EquipmentField.Power, EquipmentField.Critical, EquipmentField.Slots];
                for (int i = 0; i < Properties.Count; i++) Properties[i].Refresh(Session.Get(key, fields[i]));
                var owner = Session.Get(key, EquipmentField.Owner);
                var type = Session.Get(key, EquipmentField.Type);
                var images = type == 0 ? WeaponAppearance.Catalog : WeaponAppearance.ArmorCatalog;
                uint stored = IsStarting ? Session.Get(key, EquipmentField.Model) : 0u;
                var options = images.Where(a => a.Owner == owner).ToList();
                options.Insert(0, new() { Label = "Automatic (stored 0)", ModelId = 0 });
                if (!options.Any(a => a.ModelId == stored)) options.Add(new() { Label = $"Custom model 0x{stored:X4}", ModelId = stored });
                AppearanceOptions = options.OrderBy(o => o.ModelId != 0).ThenBy(o => o.Label, StringComparer.CurrentCultureIgnoreCase).ThenBy(o => o.ModelId).ToArray();
                if (owner >= 7)
                {
                    string modelLabel = type == 0 ? "Weapon" : "Armor";
                    Prediction = IsStarting
                        ? $"Name ID: 0x{Session.Get(key, EquipmentField.Name):X4} · No Name\n{modelLabel} model ID: 0x{stored:X4} (stored)"
                        : $"No Name\nName ID: Not stored\n{modelLabel} model ID: Not stored";
                    PreviewAppearance = null;
                }
                else try
                {
                    var prediction = Session.Preview(key);
                    string modelLabel = Session.Get(key, EquipmentField.Type) == 0 ? "Weapon" : "Armor";
                    Prediction = $"Name ID: 0x{prediction.NameId:X4} {prediction.Name}\n{modelLabel} model ID: 0x{prediction.ModelId:X4}";
                    uint previewModel = prediction.ModelId;
                    PreviewAppearance = images.FirstOrDefault(a => a.Owner == owner && a.ModelId == previewModel);
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException)
                {
                    Prediction = "Generated preview unavailable: " + ex.Message;
                    PreviewAppearance = IsStarting ? images.FirstOrDefault(a => a.Owner == owner && a.ModelId == stored) : null;
                }
                ReplacementOptions = new[] { new GearValueOption(255, "None — leave unarmed") }
                    .Concat(Compatible((int)owner, 0).Where(o => o.Value != key.Id)).ToArray();
            }
            else { Prediction = ""; PreviewAppearance = null; }
            foreach (string p in new[] { nameof(Owner), nameof(EquippedBy), nameof(IsStarting), nameof(AppearanceNote), nameof(AppearanceDetails), nameof(RecordNote), nameof(RecordDetails), nameof(HasRecordNote), nameof(Prediction), nameof(PreviewAppearance), nameof(HasPreviewImage), nameof(AppearanceOptions), nameof(SelectedAppearance), nameof(ReplacementOptions), nameof(CanTransfer), nameof(TransferNote), nameof(TransferDetails) }) OnPropertyChanged(p);
        }
        finally { refreshing = wasRefreshing; }
    }
    private IReadOnlyList<GearValueOption> Compatible(int character, int type) => catalog.Where(i => i.Key.Source == EquipmentSource.Starting && i.Key.Id < 255 &&
        Session.Get(i.Key, EquipmentField.Owner) == character && Session.Get(i.Key, EquipmentField.Type) == type && Session.Get(i.Key, EquipmentField.Exists) != 0)
        .OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(i => i.Key.Id)
        .Select(i => new GearValueOption((uint)i.Key.Id, FFXProjectEditor.FfxLib.Common.ProjectDropdownNames.Label(i.Name, i.Key.Id))).ToArray();
    private bool typeChangePending;
    public async Task ChangeTypeAsync(uint newType, Func<string, Task<bool>> confirm)
    {
        if (typeChangePending || Selected is not { } item) return;
        ushort oldType = Session.Get(item.Key, EquipmentField.Type);
        if (newType == oldType) return;
        int[] EquippedWeaponCharacters() => Session.AssignedCharacters(item.Key)
            .Where(c => Session.Assignment(c, 0) == item.Key.Id).ToArray();
        int[] wearers = EquippedWeaponCharacters();
        bool needsWarning = oldType == 0 && newType == 1 && wearers.Length > 0;
        typeChangePending = true;
        try
        {
            if (needsWarning && !await confirm(
                $"This weapon is equipped by {string.Join(", ", wearers.Select(c => CharacterNames[c]))}. " +
                "Changing it to armor while it remains equipped as a weapon will crash the game when it loads this equipment.\n\n" +
                "Continue will change the type and keep the current equipment assignment. You can undo this change before saving. Continue?")) return;
            if (Selected?.Key != item.Key || Session.Get(item.Key, EquipmentField.Type) != oldType ||
                !wearers.SequenceEqual(EquippedWeaponCharacters())) return;
            Edit(() => Session.Set(item.Key, EquipmentField.Type, newType, allowEquippedWeaponToArmor: needsWarning));
        }
        finally { typeChangePending = false; RefreshRecord(); }
    }

    public async Task TransferAsync(Func<string, Task<bool>> confirm)
    {
        if (!CanTransfer || Selected is not { } item || TransferOwner is not { } owner) return;
        int replacementId = (int)(Replacement?.Value ?? 255);
        ushort previousOwner = Session.Get(item.Key, EquipmentField.Owner);
        var affected = Session.AssignedCharacters(item.Key)
            .Where(c => replacementId == 255 && Session.Assignment(c, 0) == item.Key.Id)
            .Select(c => $"{CharacterNames[c]} will be left unarmed.")
            .ToArray();
        transferPending = true;
        OnPropertyChanged(nameof(CanTransfer));
        try
        {
            if (affected.Length > 0 && !await confirm(string.Join("\n", affected) +
                "\n\nThis may cause unexpected behavior in battle. You can undo this transfer before saving. Continue?")) return;
            // A delayed confirmation must never transfer a newly selected item.
            if (Selected?.Key != item.Key || TransferOwner?.Value != owner.Value ||
                (Replacement?.Value ?? 255) != replacementId || Session.Get(item.Key, EquipmentField.Owner) != previousOwner) return;
            Edit(() => Session.Transfer(item.Key, (byte)owner.Value, replacementId, allowUnarmed: true));
        }
        finally { transferPending = false; OnPropertyChanged(nameof(CanTransfer)); }
    }

    private void SortNameRows()
    {
        var sortedRows = NameRows
        .OrderBy(row => row.Label, StringComparer.CurrentCultureIgnoreCase)
        .ThenBy(row => row.Id)
        .ToList();

        for (int i = 0; i < sortedRows.Count; i++)
        {
            int currentIndex = NameRows.IndexOf(sortedRows[i]);

            if (currentIndex != i)
            {
                NameRows.Move(currentIndex, i);
            }
        }
    }

    private void FilterNames()
    {
        var old = NameRow;
        NameRows.Clear();
        foreach (int row in Session.NameRows)
        {
            // w_name rows 0x00–0x49 are weapons; armor starts at 0x4A,
            // including the unused/default entries at the end of each group.
            // Classify by entry ID so renames and model swaps cannot change category.
            uint type = row < 0x4A ? 0u : 1u;
            if (NameTypeFilter.Value != 255 && NameTypeFilter.Value != type) continue;
            string text;
            try { text = Session.NameText(row, (int)NameCharacter.Value, false); } catch (Exception ex) when (ex is not OutOfMemoryException) { text = "Unreadable name"; }
            string label = text;
            string nameId = $"0x{(0x5000 | row):X4}";
            if (label.Contains(NameFilter, StringComparison.OrdinalIgnoreCase) ||
                nameId.Contains(NameFilter, StringComparison.OrdinalIgnoreCase))
                NameRows.Add(new(row, label));
        }
        SortNameRows();
        if (old != null) { nameRow = NameRows.FirstOrDefault(r => r.Id == old.Id); OnPropertyChanged(nameof(NameRow)); OnPropertyChanged(nameof(HasNameSelection)); }
    }
    private void LoadName()
    {
        bool wasRefreshing = refreshing;
        refreshing = true;
        nameReadable = false;
        try
        {
            if (NameRow is { } row)
            {
                NormalName = Session.NameText(row.Id, (int)NameCharacter.Value, false);
                AlternateName = Session.NameText(row.Id, (int)NameCharacter.Value, true);
                NameModel = Session.NameModel(row.Id, (int)NameCharacter.Value);
                var options = WeaponAppearance.Catalog.Concat(WeaponAppearance.ArmorCatalog).Where(a => a.Owner == NameCharacter.Value).ToList();
                uint currentModel = Session.NameModel(row.Id, (int)NameCharacter.Value);
                if (!options.Any(a => a.ModelId == currentModel)) options.Add(new() { Label = $"Custom model 0x{currentModel:X4}", ModelId = currentModel });
                NameAppearanceOptions = options.OrderBy(o => o.ModelId != 0).ThenBy(o => o.Label, StringComparer.CurrentCultureIgnoreCase).ThenBy(o => o.ModelId).ToArray();
                nameReadable = true;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException) { Status = "ERROR: " + ex.Message; }
        finally
        {
            try { foreach (string p in new[] { nameof(HasNameSelection), nameof(NameAppearanceOptions), nameof(NameAppearance), nameof(NamingRequirements) }) OnPropertyChanged(p); }
            finally { refreshing = wasRefreshing; }
        }
    }
    public void CommitNames()
    {
        TryCommitNames();
    }
    private void CommitNamesCore()
    {
        if (!refreshing && NameRow != null && HasNameDraft)
            Session.SetNames(NameRow.Id, (int)NameCharacter.Value, NormalName, AlternateName);
    }
    public void CommitNamesOrThrow() => CommitNamesCore();
    public void ReloadNames() { FilterNames(); LoadName(); DraftChanged(); }
    private bool TryCommitNames()
    {
        try { CommitNamesCore(); return true; }
        catch (Exception ex) when (ex is not OutOfMemoryException) { Status = "ERROR: " + ex.Message; return false; }
    }
    public void Edit(Action action)
    {
        try { historyStatus = ""; action(); Status = ""; OnPropertyChanged(nameof(History)); }
        catch (Exception ex) when (ex is not OutOfMemoryException) { Status = "ERROR: " + ex.Message; RefreshRecord(); }
    }
    private void Refresh()
    {
        foreach (var item in catalog) item.Label = Label(item);
        foreach (var row in NameRows)
        {
            try { row.Label = Session.NameText(row.Id, (int)NameCharacter.Value, false); }
            catch (Exception ex) when (ex is not OutOfMemoryException) { row.Label = "Unreadable name"; }
        }
        SortNameRows();
        RefreshRecord();
        foreach (string p in new[] { nameof(History), nameof(CanUndo), nameof(CanRedo), nameof(IsDirty) }) OnPropertyChanged(p);
    }
    public void HistoryAction(Action action)
    {
        bool undoing = action == (Action)Session.Undo;
        if (!TryCommitNames())
        {
            if (undoing)
            {
                LoadName();
                historyStatus = "Undid invalid name draft.";
                Status = "";
                DraftChanged();
            }
            return;
        }
        var target = undoing ? Session.UndoTarget : action == (Action)Session.Redo ? Session.RedoTarget : null;
        bool wasRefreshing = refreshing;
        refreshing = true;
        try
        {
            action();
            if (target?.NameRow is int row && target.NameOwner is int owner)
            {
                nameCharacter = Characters.Single(o => o.Value == owner); OnPropertyChanged(nameof(NameCharacter));
                nameRow = null;
                FilterNames();
                var entry = NameRows.FirstOrDefault(r => r.Id == row);
                if (entry == null) { entry = new(row, Session.NameText(row, owner, false)); NameRows.Add(entry); }
                SortNameRows();
                nameRow = entry; OnPropertyChanged(nameof(NameRow)); LoadName(); ActiveTab = 1;
            }
            else
            {
                FilterNames(); LoadName();
                if (target?.Equipment is { } key)
                {
                    var entry = catalog.Single(c => c.Key == key);
                    // Keep the search text, but reveal the history target even when it is filtered out.
                    if (!Items.Contains(entry)) Items.Add(entry);
                    Selected = entry; ActiveTab = 0;
                }
                else if (target?.AssignmentCharacter != null) ActiveTab = 0;
            }
        }
        finally { refreshing = wasRefreshing; }
        if (target != null)
        {
            string description = target.Equipment is { } key ? $"{key.Source} equipment #{key.Id}"
                : target.NameRow is int row ? $"{CharacterNames[target.NameOwner!.Value]} name/model 0x{(0x5000 | row):X4}"
                : $"{CharacterNames[target.AssignmentCharacter!.Value]} starting assignments";
            historyStatus = $"{(undoing ? "Undid" : "Redid")}: {description}.";
            HistoryNavigated?.Invoke(target);
        }
        Status = ""; DraftChanged();
    }
    public void DiscardAll()
    {
        bool changed = IsDirty;
        bool wasRefreshing = refreshing; refreshing = true;
        try { Session.UndoAll(); FilterNames(); LoadName(); }
        finally { refreshing = wasRefreshing; }
        historyStatus = changed ? "Undid all equipment changes since the last save." : "";
        DraftChanged(); Status = "";
    }
    public void Save(string? master = null, bool accept = true)
    {
        CommitNamesCore(); Session.Save(master, accept); historyStatus = "";
        Status = "Equipment changes saved."; FilterNames(); OnPropertyChanged(nameof(History));
    }
    private static ushort Whole(decimal? value, uint max) => value is { } v && v == decimal.Truncate(v) && v >= 0 && v <= max
        ? (ushort)v : throw new ArgumentException($"Enter a whole number from 0 to {max}.");
}
