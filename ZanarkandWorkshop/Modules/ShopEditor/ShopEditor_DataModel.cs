using CommunityToolkit.Mvvm.ComponentModel;
using FFXProjectEditor.FfxLib.Shop;
using FFXProjectEditor.FfxLib.Equipment;
using FFXProjectEditor.FfxLib.Dictionaries;
using FFXProjectEditor.Modules.CharacterEditor;
using FFXProjectEditor.Modules.EquipmentEditor;
using FFXProjectEditor.Utils.Encoding;
using FFXProjectEditor.Converters;
using FFXProjectEditor.Modules.Main;
using System.Threading.Tasks;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace FFXProjectEditor.Modules.ShopEditor;

public sealed record ShopListItem(ShopKey Key, string Location, string Note, string Merchant = "")
{
    public string Label => string.IsNullOrEmpty(Merchant) ? $"#{Key.Id} · {Location} · {Type}" : $"#{Key.Id} · {Merchant} · {Location} · {Type}";
    public string Type => Key.Kind == ShopKind.Items ? "Items" : "Equipment";
}
public sealed class ShopOfferRow(int slot) : ObservableObject
{
    public int Slot { get; } = slot;
    public string SlotLabel => $"Slot {Slot + 1}";
    private GearChoiceField? choice;
    public GearChoiceField? Choice { get => choice; set => SetProperty(ref choice, value); }
    private string label = "";
    public string Label { get => label; set => SetProperty(ref label, value); }
    private string purchasePrice = "", purchasePriceTip = "";
    public string PurchasePrice { get => purchasePrice; set => SetProperty(ref purchasePrice, value); }
    public string PurchasePriceTip { get => purchasePriceTip; set => SetProperty(ref purchasePriceTip, value); }
}
public sealed class ShopLocation
{
    public string Kind { get; set; } = "";
    public int Id { get; set; }
    public string Location { get; set; } = "";
    public string Note { get; set; } = "";
    public string Merchant { get; set; } = "";
    public int[] PricePercentages { get; set; } = [];
}

public sealed class ShopEditor_DataModel : ObservableObject
{
    public ShopEditorSession Session { get; }
    private readonly ShopListItem[] catalog;
    private readonly Dictionary<ShopKey, int[]> scriptPrices = new();
    public string PurchasePrice { get; private set; } = "Est. buy: —";
    public string PurchasePriceTip { get; private set; } = "";
    private readonly Dictionary<ushort, string> itemNames = new(Item_Dictionary.Instance);
    private readonly Dictionary<ushort, string> abilityNames = new(AutoAbility_Dictionary.Instance);
    private readonly EquipmentAppearanceResolver? resolver;
    private int itemCount;
    private string namesStamp = "";
    private string NamesStamp() => string.Join("|", new[] { "item.bin", "a_ability.bin" }.Select(file =>
    {
        var info = new FileInfo(Path.Combine(Session.MasterPath, "new_uspc/battle/kernel", file));
        return info.Exists ? $"{info.Length}:{info.LastWriteTimeUtc.Ticks}" : "missing";
    }));
    public ObservableCollection<ShopListItem> Shops { get; } = new();
    public ObservableCollection<ShopOfferRow> Offers { get; } = new();
    public ObservableCollection<CharacterBaseField> GearProperties { get; } = new();
    public ObservableCollection<GearChoiceField> GearChoices { get; } = new();
    public ObservableCollection<GearChoiceField> Abilities { get; } = new();
    public ObservableCollection<GearFlagToggle> Flags { get; } = new();
    public ObservableCollection<CharacterBaseField> ItemPriceRows { get; } = new();
    public ObservableCollection<CharacterBaseField> AbilityPriceRows { get; } = new();
    private CharacterBaseField[] allItemPrices = [], allAbilityPrices = [];
    private readonly List<(CharacterBaseField Field, Func<uint> Read)> fields = new();
    private ShopListItem? selected;
    public ShopListItem? Selected => selected;
    private ShopOfferRow? selectedOffer;
    public ShopOfferRow? SelectedOffer
    {
        get => selectedOffer;
        set { if (SetProperty(ref selectedOffer, value)) { BuildGear(); OnPropertyChanged(nameof(SelectedSlotLabel)); OnPropertyChanged(nameof(EditingSlotLabel)); } }
    }
    public string SelectedSlotLabel => selectedOffer == null ? "" : $"Selected merchandise: Slot {selectedOffer.Slot + 1}";
    public string EditingSlotLabel => selectedOffer == null ? "Select a slot" : $"Editing Slot {selectedOffer.Slot + 1}";
    public bool CanMoveOfferUp => IsEquipmentShop && selectedOffer?.Slot > 0;
    public bool CanMoveOfferDown => IsEquipmentShop && selectedOffer?.Slot < 15;
    private void RefreshMoveState()
    {
        OnPropertyChanged(nameof(CanMoveOfferUp));
        OnPropertyChanged(nameof(CanMoveOfferDown));
    }
    public void MoveSelectedOffer(int direction)
    {
        if (!IsEquipmentShop || selectedOffer == null || direction is not (-1 or 1)) return;
        int destination = selectedOffer.Slot + direction;
        if (destination is < 0 or >= 16) return;
        Edit(() =>
        {
            Session.MoveOffer(selected!.Key, selectedOffer.Slot, destination);
            SelectedOffer = Offers[destination];
        });
    }
    public bool IsItemShop => selected?.Key.Kind == ShopKind.Items;
    public bool IsEquipmentShop => selected?.Key.Kind == ShopKind.Equipment;
    private string filter = "", status = "";
    public string Filter { get => filter; set { if (SetProperty(ref filter, value)) FilterLists(); } }
    public string Status { get => status; set => SetProperty(ref status, value); }
    private int activeTab;
    public int ActiveTab { get => activeTab; set { if (SetProperty(ref activeTab, value)) { FilterLists(); OnPropertyChanged(nameof(SearchHint)); } } }
    public string SearchHint => ActiveTab == 0 ? "Search shops…" : "Search prices…";
    public string SearchTip => ActiveTab == 0
        ? "Search shop numbers, merchants, locations, stocked items, equipment names, or auto abilities. The current shop stays visible while you edit."
        : "Search item or auto ability prices by name or ID.";
    public bool IsDirty => Session.IsDirty;
    public bool CanUndo => Session.CanUndo;
    public bool CanRedo => Session.CanRedo;
    public bool HasSelection => selected != null;
    public bool HasGear => selected?.Key.Kind == ShopKind.Equipment && selectedOffer != null &&
        Session.Offer(selected.Key, selectedOffer.Slot) is > 0 and var id && id < Session.Count(ShopEditorSession.Equipment);
    public bool CanChangeOffer => selected?.Key.Kind == ShopKind.Items || Session.Has(ShopEditorSession.Equipment);
    public string LoadNotes => string.Join(Environment.NewLine, Session.LoadNotes);
    public bool HasLoadNotes => Session.LoadNotes.Count > 0;
    public bool HasItemPrices => Session.Has(ShopEditorSession.ItemPrices);
    private int UnusedItemPriceCount => Enumerable.Range(0, Session.Count(ShopEditorSession.ItemPrices))
        .Count(id => !itemNames.ContainsKey((ushort)id));
    public bool HasUnusedItemPrices => UnusedItemPriceCount > 0;
    public string UnusedItemPricesNote => $"Showing prices for project items. The file also contains {UnusedItemPriceCount} unused price entries, which are preserved when saving.";
    public bool HasAbilityPrices => Session.Has(ShopEditorSession.AbilityPrices);
    public GearChoiceField? Merchandise { get; private set; }
    public WeaponAppearance? PreviewAppearance { get; private set; }
    public string PreviewText { get; private set; } = "";
    public string SharedNote { get; private set; } = "";
    public event Action<ShopHistoryTarget>? HistoryNavigated;
    public ShopEditor_DataModel(string master)
    {
        Session = new(master);
        itemCount = LoadNames(master, "item.bin", 96, itemNames, 112);
        LoadNames(master, "a_ability.bin", 108, abilityNames, 134);
        namesStamp = NamesStamp();
        try { resolver = new(File.ReadAllBytes(Path.Combine(master, EquipmentAppearanceResolver.RelativePath))); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException)
        { Session.LoadNotes.Add("Equipment previews: " + ex.Message); }
        ShopLocation[] locations = [];
        try
        {
            using var stream = typeof(ShopEditor_DataModel).Assembly.GetManifestResourceStream("FFXProjectEditor.ShopLocations");
            if (stream != null) locations = JsonSerializer.Deserialize<ShopLocation[]>(stream) ?? [];
        }
        catch (JsonException ex) { Session.LoadNotes.Add("Shop locations unavailable: " + ex.Message); }
        catalog = Session.Shops.OrderBy(s => s.Id).ThenBy(s => s.Kind).Select(s =>
        {
            var location = locations.FirstOrDefault(l => l.Kind == s.Kind.ToString() && l.Id == s.Id);
            scriptPrices[s] = location?.PricePercentages ?? [];
            return new ShopListItem(s, location?.Location ?? "Unmapped location",
                location?.Note ?? "No reference to this shop was found in the supplied event output. It may be unused or opened indirectly.", location?.Merchant ?? "");
        }).ToArray();
        allItemPrices = MakePrices(ShopEditorSession.ItemPrices, itemNames, "Item");
        allAbilityPrices = MakePrices(ShopEditorSession.AbilityPrices, abilityNames, "Ability");
        Session.Changed += Refresh;
        Navigate(catalog.FirstOrDefault());
        FilterLists();
    }
    private int LoadNames(string master, string file, int size, Dictionary<ushort, string> names, int fallback)
    {
        try
        {
            byte[] bytes = File.ReadAllBytes(Path.Combine(master, "new_uspc/battle/kernel", file));
            if (bytes.Length < 20) throw new InvalidDataException("Truncated name table.");
            int first = BitConverter.ToUInt16(bytes, 8), last = BitConverter.ToUInt16(bytes, 10);
            int start = BitConverter.ToInt32(bytes, 16), count = last - first + 1;
            if (count <= 0 || last > 0xFFF || BitConverter.ToUInt16(bytes, 12) != size || start < 20 ||
                (long)start + (long)count * size > bytes.Length) throw new InvalidDataException("Invalid name table bounds.");
            byte[] text = bytes.AsSpan(start + count * size).ToArray();
            names.Clear();
            int unreadable = 0;
            for (int id = first; id <= last; id++)
            {
                try
                {
                    int offset = BitConverter.ToUInt16(bytes, start + (id - first) * size);
                    if (offset >= text.Length) throw new InvalidDataException("Name offset is outside the text section.");
                    string name = FfxEncoding.DecodeScript(FfxEncoding.GetScriptBytesFromTextFile(text, offset)).GetString(FfxEncoding.UsDecoder);
                    names[(ushort)id] = string.IsNullOrWhiteSpace(name) ? $"Unnamed #{id}" : name;
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                { names[(ushort)id] = $"Unreadable project name #{id}"; unreadable++; }
            }
            if (unreadable > 0) Session.LoadNotes.Add($"Project names: {file} has {unreadable} unreadable name(s); other project names are still shown.");
            return last + 1;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        { Session.LoadNotes.Add("Using default " + file + " labels: " + ex.Message); return fallback; }
    }
    public void RefreshProjectNames()
    {
        string stamp = NamesStamp();
        if (stamp == namesStamp) return;
        Session.LoadNotes.RemoveAll(note => note.StartsWith("Project names:", StringComparison.Ordinal) || note.StartsWith("Using default ", StringComparison.Ordinal));
        itemNames.Clear(); foreach (var pair in Item_Dictionary.Instance) itemNames[pair.Key] = pair.Value;
        abilityNames.Clear(); foreach (var pair in AutoAbility_Dictionary.Instance) abilityNames[pair.Key] = pair.Value;
        itemCount = LoadNames(Session.MasterPath, "item.bin", 96, itemNames, 112);
        LoadNames(Session.MasterPath, "a_ability.bin", 108, abilityNames, 134);
        namesStamp = stamp;
        allItemPrices = MakePrices(ShopEditorSession.ItemPrices, itemNames, "Item");
        allAbilityPrices = MakePrices(ShopEditorSession.AbilityPrices, abilityNames, "Ability");
        RefreshOffers(); BuildGear(); FilterLists();
        OnPropertyChanged(nameof(LoadNotes)); OnPropertyChanged(nameof(HasLoadNotes));
    }
    private CharacterBaseField[] MakePrices(string path, Dictionary<ushort, string> names, string kind) =>
        Enumerable.Range(0, Session.Count(path)).Select(id => new CharacterBaseField(
            $"{(names.TryGetValue((ushort)id, out var name) ? name : kind + " (unmapped)")}  [#{id}]", uint.MaxValue,
            Session.Price(path, id), value => { if (value.HasValue) Edit(() => Session.SetPrice(path, id, checked((uint)value.Value))); })).ToArray();
    public void Navigate(ShopListItem? item)
    {
        selected = item; OnPropertyChanged(nameof(Selected)); OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(IsItemShop)); OnPropertyChanged(nameof(IsEquipmentShop));
        fields.Clear();
        selectedOffer = null; Offers.Clear();
        if (item != null) for (int slot = 0; slot < 16; slot++) Offers.Add(new(slot));
        RefreshOffers();
        SelectedOffer = Offers.FirstOrDefault();
        if (SelectedOffer == null) BuildGear();
        FilterLists();
    }
    internal async Task<bool> TryNavigateAsync(ShopListItem item, Func<Task<PendingChangesDecision>> decide, Func<Task<bool>>? save = null)
    {
        if (item == selected) return true;
        if (IsDirty)
        {
            var decision = await decide();
            if (decision == PendingChangesDecision.Cancel) return false;
            if (decision == PendingChangesDecision.Save)
            {
                if (save == null) Save();
                else if (!await save()) return false;
            }
            else Discard();
        }
        Navigate(item);
        return true;
    }
    private void FilterLists()
    {
        FilterShops();
        ItemPriceRows.Clear(); AbilityPriceRows.Clear();
        foreach (var row in allItemPrices.Where((p, id) => itemNames.ContainsKey((ushort)id))
            .Where(p => ActiveTab != 1 || p.Label.Contains(filter, StringComparison.OrdinalIgnoreCase))) ItemPriceRows.Add(row);
        foreach (var row in allAbilityPrices.Where(p => ActiveTab != 1 || p.Label.Contains(filter, StringComparison.OrdinalIgnoreCase))) AbilityPriceRows.Add(row);
        OnPropertyChanged(nameof(SearchTip));
        OnPropertyChanged(nameof(HasUnusedItemPrices));
        OnPropertyChanged(nameof(UnusedItemPricesNote));
    }
    private void FilterShops()
    {
        string query = filter.Trim();
        var gearMatches = new Dictionary<int, bool>();
        bool Matches(ShopListItem shop)
        {
            if (ActiveTab != 0 || shop == selected || shop.Label.Contains(query, StringComparison.OrdinalIgnoreCase)) return true;
            if (shop.Merchant.Length > 0 && shop.Merchant.Replace("'", "").Contains(query.Replace("'", "").Replace("’", ""), StringComparison.OrdinalIgnoreCase)) return true;
            for (int slot = 0; slot < 16; slot++)
            {
                int id = Session.Offer(shop.Key, slot);
                if (id == 0) continue;
                if (shop.Key.Kind == ShopKind.Items)
                {
                    if (OfferLabel(shop.Key, (ushort)id).Contains(query, StringComparison.OrdinalIgnoreCase)) return true;
                    continue;
                }
                if (id >= Session.Count(ShopEditorSession.Equipment)) continue;
                if (!gearMatches.TryGetValue(id, out bool matches))
                {
                    matches = GearLabel(id).Contains(query, StringComparison.OrdinalIgnoreCase);
                    for (int abilitySlot = 0; abilitySlot < 4 && !matches; abilitySlot++)
                    {
                        uint ability = Session.Gear(id, 14 + abilitySlot * 2, true);
                        matches = (ability & 0xF000) == 0x8000 &&
                            abilityNames.TryGetValue((ushort)(ability & 0xFFF), out var name) &&
                            name.Contains(query, StringComparison.OrdinalIgnoreCase);
                    }
                    gearMatches[id] = matches;
                }
                if (matches) return true;
            }
            return false;
        }
        var results = catalog.Where(Matches).ToArray();
        // Avoid rebuilding bound lists when edits have not changed the results.
        if (!Shops.SequenceEqual(results))
        {
            Shops.Clear();
            foreach (var shop in results) Shops.Add(shop);
            OnPropertyChanged(nameof(Selected));
        }
    }
    private static string Owner(uint owner) => owner < EquipmentEditor_DataModel.CharacterNames.Length ? EquipmentEditor_DataModel.CharacterNames[owner] : $"Owner {owner}";
    private EquipmentAppearanceResult Preview(int id) => resolver?.Resolve((byte)Session.Gear(id, 4), (byte)Session.Gear(id, 5),
        (byte)Session.Gear(id, 11), (byte)Session.Gear(id, 3), Enumerable.Range(0, 4).Select(i => (ushort)Session.Gear(id, 14 + i * 2, true)).ToArray())
        ?? throw new InvalidDataException("Project equipment names are unavailable.");
    private string GearLabel(int id, bool includeId = true)
    {
        string name;
        try { name = Preview(id).Name; } catch (Exception ex) when (ex is InvalidDataException or ArgumentException) { name = "Equipment"; }
        return $"{name} · {Owner(Session.Gear(id, 4))} · {(Session.Gear(id, 5) == 0 ? "Weapon" : "Armor")}{(includeId ? $" [#{id}]" : "")}";
    }
    private string OfferLabel(ShopKey key, ushort id) => id == 0 ? "Empty" : key.Kind == ShopKind.Items
        ? itemNames.TryGetValue((ushort)(id & 0xFFF), out var name) && (id & 0xF000) == 0x2000 ? name : $"Unknown item 0x{id:X4}"
        : id < Session.Count(ShopEditorSession.Equipment) ? GearLabel(id) : $"Unavailable equipment #{id}";
    private void RefreshOffers()
    {
        if (selected == null) return;
        var key = selected.Key;
        var options = new List<GearValueOption> { new(0, "Empty") };
        if (key.Kind == ShopKind.Items)
            options.AddRange(Enumerable.Range(0, itemCount).Select(id => new GearValueOption((uint)(0x2000 + id),
                itemNames.TryGetValue((ushort)id, out var label) ? label : "Item")));
        else options.AddRange(Enumerable.Range(1, Math.Max(0, Session.Count(ShopEditorSession.Equipment) - 1)).Select(id => new GearValueOption((uint)id, GearLabel(id, false))));
        foreach (var row in Offers)
        {
            row.Label = $"{row.Slot + 1}. {OfferLabel(key, Session.Offer(key, row.Slot))}";
            var estimate = EstimatePurchasePrice(key, row.Slot);
            row.PurchasePrice = Session.Offer(key, row.Slot) == 0 ? "" : estimate.Text;
            row.PurchasePriceTip = estimate.Tip;
            if (row.Choice == null || !row.Choice.Options.SequenceEqual(options))
                row.Choice = new(row.SlotLabel, options, () => Session.Offer(key, row.Slot), value =>
                {
                    // A popup from a previous shop must never edit its old context.
                    if (selected?.Key != key || !Offers.Contains(row)) return;
                    SelectedOffer = row;
                    Edit(() => Session.SetOffer(key, row.Slot, value, itemCount));
                    BuildGear();
                });
            else row.Choice.Refresh();
        }
        Merchandise = selectedOffer?.Choice;
        OnPropertyChanged(nameof(Merchandise));
    }
    private void AddNumber(ObservableCollection<CharacterBaseField> list, string label, uint max, Func<uint> read, Action<uint> write)
    {
        CharacterBaseField? field = null;
        field = new(label, max, read(), value => { if (value.HasValue) Edit(() => write(checked((uint)value.Value))); field!.Refresh(read()); });
        list.Add(field); fields.Add((field, read));
    }
    private void BuildGear()
    {
        fields.Clear();
        GearProperties.Clear(); GearChoices.Clear(); Abilities.Clear(); Flags.Clear(); Merchandise = null;
        if (selected != null && selectedOffer != null)
        {
            var key = selected.Key; int slot = selectedOffer.Slot;
            Merchandise = selectedOffer.Choice;
            if (HasGear)
            {
                int id = Session.Offer(key, slot);
                void Number(string label, int offset, uint max) => AddNumber(GearProperties, label, max, () => Session.Gear(id, offset), v => Session.SetGear(key, slot, offset, v));
                Number("Power", 9, 255); Number("Critical", 10, 255); Number("Ability slots", 11, 4);
                GearChoiceField Choice(string label, int offset, IEnumerable<GearValueOption> values) => new(label, values,
                    () => Session.Gear(id, offset, offset >= 14), v => Edit(() => Session.SetGear(key, slot, offset, v)));
                GearChoices.Add(Choice("Owner", 4, EquipmentEditor_DataModel.CharacterNames.Take(7).Select((name, i) => new GearValueOption((uint)i, name))));
                GearChoices.Add(Choice("Type", 5, [new(0, "Weapon"), new(1, "Armor")]));
                GearChoices.Add(Choice("Damage formula", 8, new DamageFormula_Converter().Options.Select(p => new GearValueOption((uint)p.Key, p.Value))));
                var abilities = new[] { new GearValueOption(255, "Empty"), new GearValueOption(0, "Empty (stored zero)") }
                    .Concat(abilityNames.OrderBy(p => p.Key).Select(p => new GearValueOption((uint)(0x8000 | p.Key), p.Value))).ToArray();
                for (int i = 0; i < 4; i++) Abilities.Add(Choice($"Ability {i + 1}", 14 + i * 2, abilities));
                foreach (var (mask, label) in new (uint, string)[] { (1, "Aeon gear"), (2, "Hidden"), (4, "Celestial"), (8, "Brotherhood") })
                    Flags.Add(new(label, () => (Session.Gear(id, 3) & mask) != 0,
                        value => Edit(() => Session.SetGear(key, slot, 3, value ? Session.Gear(id, 3) | mask : Session.Gear(id, 3) & ~mask))));
            }
        }
        OnPropertyChanged(nameof(Merchandise)); OnPropertyChanged(nameof(HasGear)); OnPropertyChanged(nameof(CanChangeOffer)); RefreshMoveState(); RefreshPreview();
    }
    private void RefreshPreview()
    {
        RefreshPurchasePrice();
        PreviewAppearance = null; PreviewText = ""; SharedNote = "";
        if (HasGear)
        {
            int id = Session.Offer(selected!.Key, selectedOffer!.Slot);
            try
            {
                var result = Preview(id);
                var images = Session.Gear(id, 5) == 0 ? WeaponAppearance.Catalog : WeaponAppearance.ArmorCatalog;
                PreviewAppearance = images.FirstOrDefault(a => a.Owner == Session.Gear(id, 4) && a.ModelId == result.ModelId);
                PreviewText = result.Name + "\n" + Owner(Session.Gear(id, 4)) + (PreviewAppearance == null ? "\nNo image available." : "");
            }
            catch (Exception ex) when (ex is InvalidDataException or ArgumentException) { PreviewText = ex.Message; }
            SharedNote = "Equipment template #" + id + ". Changes affect every shop using this piece: " + string.Join(", ", Session.Uses(id).Select(k => "#" + k.Id)) + ".";
        }
        OnPropertyChanged(nameof(PreviewAppearance)); OnPropertyChanged(nameof(PreviewText)); OnPropertyChanged(nameof(SharedNote));
    }
    private void RefreshPurchasePrice()
    {
        var estimate = selected != null && selectedOffer != null
            ? EstimatePurchasePrice(selected.Key, selectedOffer.Slot)
            : (Text: "Est. buy: —", Tip: "Select merchandise to preview its purchase price.");
        PurchasePrice = estimate.Text;
        PurchasePriceTip = estimate.Tip;
        OnPropertyChanged(nameof(PurchasePrice)); OnPropertyChanged(nameof(PurchasePriceTip));
    }
    private (string Text, string Tip) EstimatePurchasePrice(ShopKey key, int slot)
    {
        string text = "Est. buy: —";
        string tip = "Select merchandise to preview its purchase price.";
        if (slot >= 0)
        {
            int offer = Session.Offer(key, slot);
            ulong? basePrice = null;
            if (offer != 0)
            {
                if (key.Kind == ShopKind.Items)
                {
                    int id = offer & 0xFFF;
                    if ((offer & 0xF000) == 0x2000 && id < Session.Count(ShopEditorSession.ItemPrices))
                        basePrice = Session.Price(ShopEditorSession.ItemPrices, id);
                }
                else if (offer < Session.Count(ShopEditorSession.Equipment))
                    basePrice = ShopPricePreview.EquipmentBase((int)Session.Gear(offer, 11),
                        Enumerable.Range(0, 4).Select(i => Session.Gear(offer, 14 + i * 2, true)).ToArray(),
                        id => id < Session.Count(ShopEditorSession.AbilityPrices) ? Session.Price(ShopEditorSession.AbilityPrices, id) : null);
                tip = "Price unavailable: required price data is missing or this item cannot be priced.";
                if (basePrice.HasValue)
                {
                    var rates = scriptPrices.GetValueOrDefault(key, []).Where(r => r >= 0).ToArray();
                    if (rates.Length == 0)
                    {
                        text = $"Base buy: {basePrice.Value:N0} gil";
                        tip = "Base price only; this shop's price adjustment is unknown.";
                    }
                    else
                    {
                        ulong low = basePrice.Value * (ulong)rates.Min() / 100;
                        ulong high = basePrice.Value * (ulong)rates.Max() / 100;
                        text = low == high ? $"Est. buy: {low:N0} gil" : $"Est. buy: {low:N0}–{high:N0} gil";
                        tip = "Event rates: " + string.Join(", ", rates.Select(r => r + "%")) +
                            ". Ranges depend on story, donations, or dialogue choices.";
                    }
                    tip += " Includes unsaved price edits. Uses supplied scripts; modded games may differ. Excludes the unverified shop-rate field.";
                }
            }
        }
        return (text, tip);
    }
    private void Refresh()
    {
        if (allAbilityPrices.Length != Session.Count(ShopEditorSession.AbilityPrices))
        {
            allAbilityPrices = MakePrices(ShopEditorSession.AbilityPrices, abilityNames, "Ability");
            FilterLists();
        }
        foreach (var field in fields) field.Field.Refresh(field.Read());
        foreach (var choice in GearChoices.Concat(Abilities)) choice.Refresh();
        foreach (var flag in Flags) flag.Refresh();
        Merchandise?.Refresh(); RefreshOffers(); RefreshPreview();
        for (int i = 0; i < allItemPrices.Length; i++) allItemPrices[i].Refresh(Session.Price(ShopEditorSession.ItemPrices, i));
        for (int i = 0; i < allAbilityPrices.Length; i++) allAbilityPrices[i].Refresh(Session.Price(ShopEditorSession.AbilityPrices, i));
        OnPropertyChanged(nameof(IsDirty)); OnPropertyChanged(nameof(CanUndo)); OnPropertyChanged(nameof(CanRedo));
        if (ActiveTab == 0 && !string.IsNullOrWhiteSpace(filter)) FilterShops();
    }
    public void Edit(Action edit)
    {
        try { edit(); Status = ""; }
        catch (Exception ex) when (ex is not OutOfMemoryException) { Status = "ERROR: " + ex.Message; Refresh(); }
    }
    public void UpdatePrices()
    {
        try
        {
            byte[] abilities = File.ReadAllBytes(Path.Combine(Session.MasterPath, "new_uspc/battle/kernel/a_ability.bin"));
            int added = Session.UpdateAbilityPrices(abilities, 100);
            RefreshProjectNames();
            Status = added == 0 ? "Auto ability prices are already up to date." : added > 0
                ? $"Added {added} auto ability price entries. Save to apply."
                : $"Removed {-added} obsolete auto ability price entries. Save to apply.";
        }
        catch (Exception ex) when (ex is not OutOfMemoryException) { Status = "ERROR: " + ex.Message; }
    }
    public void Save(string? destination = null, bool checkpoint = true)
    { Session.Save(destination, checkpoint); Status = checkpoint ? "Shop changes saved." : "Shop changes copied to the new project."; }
    public void Discard() { Session.Discard(); Navigate(selected); Status = "Unsaved shop and price changes discarded."; }
    public void History(bool redo)
    {
        var target = redo ? Session.Redo() : Session.Undo();
        if (target == null) return;
        if (target.Shop is { } key)
        {
            ActiveTab = 0; Navigate(catalog.First(s => s.Key == key));
            if (target.Slot >= 0) SelectedOffer = Offers[target.Slot];
        }
        else { ActiveTab = 1; Filter = ""; }
        Status = (redo ? "Redid " : "Undid ") + (target.Shop is { } s ? $"shop #{s.Id} ({s.Kind}) change." : "price change.");
        HistoryNavigated?.Invoke(target);
    }
}
