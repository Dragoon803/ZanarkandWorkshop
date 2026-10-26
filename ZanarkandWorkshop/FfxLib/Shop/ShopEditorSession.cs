using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FFXProjectEditor.FfxLib.IO;

namespace FFXProjectEditor.FfxLib.Shop;

public enum ShopKind { Items, Equipment }
public readonly record struct ShopKey(ShopKind Kind, int Id);
public sealed record ShopHistoryTarget(ShopKey? Shop = null, int Slot = -1, string? PriceTable = null, int PriceId = -1);

/// <summary>Kernel tables. All writes preserve unedited records and trailing data.</summary>
public sealed class ShopEditorSession
{
    public const string ItemShops = "jppc/battle/kernel/item_shop.bin";
    public const string EquipmentShops = "jppc/battle/kernel/arms_shop.bin";
    public const string Equipment = "jppc/battle/kernel/shop_arms.bin";
    public const string ItemPrices = "jppc/battle/kernel/item_rate.bin";
    public const string AbilityPrices = "jppc/battle/kernel/arms_rate.bin";
    public static readonly IReadOnlyDictionary<string, int> Sizes = new Dictionary<string, int>
        { [ItemShops] = 34, [EquipmentShops] = 34, [Equipment] = 22, [ItemPrices] = 4, [AbilityPrices] = 4 };
    private Dictionary<string, byte[]> saved, working;
    private sealed record Entry(Dictionary<string, byte[]> Bytes, ShopHistoryTarget Target);
    private readonly Stack<Entry> undo = new(), redo = new();
    public string MasterPath { get; }
    public List<string> LoadNotes { get; } = new();
    public bool IsDirty => !Equal(saved, working);
    public bool CanUndo => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;
    public event Action? Changed;
    public ShopEditorSession(string master)
    {
        MasterPath = Path.GetFullPath(master);
        working = new();
        foreach (var pair in Sizes)
        {
            string path = Path.Combine(MasterPath, pair.Key);
            if (!File.Exists(path)) { LoadNotes.Add(Path.GetFileName(path) + " is missing; its controls are unavailable."); continue; }
            byte[] bytes = File.ReadAllBytes(path);
            Validate(bytes, pair.Value); // Existing malformed files must never silently become editable.
            working.Add(pair.Key, bytes);
        }
        if (!Has(ItemShops) && !Has(EquipmentShops)) throw new InvalidDataException("No supported shop tables were found.");
        saved = Clone(working);
    }
    public bool Has(string path) => working.ContainsKey(path);
    public static string PathFor(ShopKey key) => key.Kind == ShopKind.Items ? ItemShops : EquipmentShops;
    public IReadOnlyList<ShopKey> Shops => Enum.GetValues<ShopKind>().SelectMany(kind =>
        Enumerable.Range(0, Count(PathFor(new(kind, 0)))).Select(id => new ShopKey(kind, id))).ToArray();
    public int Count(string path) => Has(path) ? Validate(working[path], Sizes[path]).Count : 0;
    public static (int Start, int Count) Validate(byte[] bytes, int size)
    {
        if (bytes.Length < 20) throw new InvalidDataException("Truncated shop table header.");
        int count = U16(bytes, 10) + 1;
        uint start = BitConverter.ToUInt32(bytes, 16);
        if (U16(bytes, 0) != 1 || U16(bytes, 8) != 0 || U16(bytes, 12) != size ||
            U16(bytes, 14) != (long)count * size || start < 20 || (long)start + (long)count * size > bytes.Length)
            throw new InvalidDataException("Unsupported or incomplete shop table (record size " + size + ").");
        return ((int)start, count);
    }
    private int Offset(string path, int id)
    {
        if (!Has(path)) throw new InvalidOperationException(Path.GetFileName(path) + " is unavailable.");
        var table = Validate(working[path], Sizes[path]);
        if (id < 0 || id >= table.Count) throw new ArgumentOutOfRangeException(nameof(id));
        return table.Start + id * Sizes[path];
    }
    private static ushort U16(byte[] b, int o) => BitConverter.ToUInt16(b, o);
    private static void Put16(byte[] b, int o, uint v) { b[o] = (byte)v; b[o + 1] = (byte)(v >> 8); }
    public ushort Percentage(ShopKey shop) => U16(working[PathFor(shop)], Offset(PathFor(shop), shop.Id));
    public ushort Offer(ShopKey shop, int slot)
    {
        if (slot is < 0 or >= 16) throw new ArgumentOutOfRangeException(nameof(slot));
        return U16(working[PathFor(shop)], Offset(PathFor(shop), shop.Id) + 2 + slot * 2);
    }
    public void SetPercentage(ShopKey shop, uint value) => SetWord(PathFor(shop), Offset(PathFor(shop), shop.Id), value, new(shop));
    public void SetOffer(ShopKey shop, int slot, uint value, int itemCount)
    {
        _ = Offer(shop, slot);
        if (value != 0 && (shop.Kind == ShopKind.Equipment ? value >= Count(Equipment) : value < 0x2000 || value >= 0x2000 + itemCount))
            throw new ArgumentOutOfRangeException(nameof(value), "Choose an existing merchandise record or Empty.");
        SetWord(PathFor(shop), Offset(PathFor(shop), shop.Id) + 2 + slot * 2, value, new(shop, slot));
    }
    public void MoveOffer(ShopKey shop, int source, int destination)
    {
        ushort offer = Offer(shop, source);
        _ = Offer(shop, destination);
        string path = PathFor(shop);
        int start = Offset(path, shop.Id) + 2;
        Change(new(shop, destination), state =>
        {
            int direction = source < destination ? 1 : -1;
            for (int slot = source; slot != destination; slot += direction)
                Put16(state[path], start + slot * 2, U16(state[path], start + (slot + direction) * 2));
            Put16(state[path], start + destination * 2, offer);
        });
    }
    private void SetWord(string path, int offset, uint value, ShopHistoryTarget target)
    {
        if (value > ushort.MaxValue) throw new ArgumentOutOfRangeException(nameof(value));
        Change(target, state => Put16(state[path], offset, value));
    }
    // shop_arms uses the same 22-byte equipment layout as weapon.bin, without starting assignments.
    public uint Gear(int id, int offset, bool word = false)
    {
        if (offset < 0 || offset + (word ? 2 : 1) > 22) throw new ArgumentOutOfRangeException(nameof(offset));
        int pos = Offset(Equipment, id) + offset;
        return word ? U16(working[Equipment], pos) : working[Equipment][pos];
    }
    public void SetGear(ShopKey shop, int slot, int field, uint value)
    {
        int id = Offer(shop, slot);
        if (shop.Kind != ShopKind.Equipment || id == 0) throw new InvalidOperationException("Select stocked equipment first.");
        bool word = field is 14 or 16 or 18 or 20;
        if (field is not (3 or 4 or 5 or 8 or 9 or 10 or 11 or 14 or 16 or 18 or 20)) throw new ArgumentOutOfRangeException(nameof(field));
        uint max = field == 5 ? 1u : field == 11 ? 4u : word ? 65535u : 255u;
        if (value > max) throw new ArgumentOutOfRangeException(nameof(value));
        int offset = Offset(Equipment, id);
        Change(new(shop, slot), state =>
        {
            if (word) Put16(state[Equipment], offset + field, value);
            else state[Equipment][offset + field] = (byte)value;
            if (word && value is not 0 and not 255)
                state[Equipment][offset + 11] = Math.Max(state[Equipment][offset + 11], (byte)((field - 14) / 2 + 1));
        });
    }
    public uint Price(string path, int id)
    {
        RequirePrices(path);
        return BitConverter.ToUInt32(working[path], Offset(path, id));
    }
    private static void RequirePrices(string path)
    { if (path != ItemPrices && path != AbilityPrices) throw new ArgumentException("Not a price table."); }
    public void SetPrice(string path, int id, uint value)
    {
        RequirePrices(path);
        int offset = Offset(path, id);
        Change(new(PriceTable: path, PriceId: id), state => BitConverter.GetBytes(value).CopyTo(state[path], offset));
    }
    public int UpdateAbilityPrices(byte[] abilities, uint defaultValue)
    {
        if (abilities.Length < 20) throw new InvalidDataException("Truncated auto ability table header.");
        int first = U16(abilities, 8), last = U16(abilities, 10);
        int count = last - first + 1;
        uint start = BitConverter.ToUInt32(abilities, 16);
        if (U16(abilities, 0) != 1 || count <= 0 || last > 0xFFF || U16(abilities, 12) != 108 ||
            U16(abilities, 14) != (long)count * 108 || start < 20 || (long)start + (long)count * 108 > abilities.Length)
            throw new InvalidDataException("Unsupported or incomplete auto ability table.");
        if (!Has(AbilityPrices)) throw new InvalidOperationException("arms_rate.bin is unavailable.");
        var table = Validate(working[AbilityPrices], 4);
        int required = last + 1;
        if (required == table.Count) return 0;
        int added = required - table.Count;
        Change(new(PriceTable: AbilityPrices, PriceId: added > 0 ? table.Count : required - 1), state =>
        {
            byte[] original = state[AbilityPrices];
            int end = table.Start + table.Count * 4;
            byte[] expanded = new byte[checked(original.Length + added * 4)];
            Array.Copy(original, 0, expanded, 0, table.Start + Math.Min(table.Count, required) * 4);
            Array.Copy(original, end, expanded, table.Start + required * 4, original.Length - end);
            for (int id = table.Count; id < required; id++)
                BitConverter.GetBytes(defaultValue).CopyTo(expanded, table.Start + id * 4);
            Put16(expanded, 10, (uint)last);
            Put16(expanded, 14, (uint)(required * 4));
            state[AbilityPrices] = expanded;
        });
        return added;
    }
    public IReadOnlyList<ShopKey> Uses(int gear) => Shops.Where(s => s.Kind == ShopKind.Equipment && Enumerable.Range(0, 16).Any(i => Offer(s, i) == gear)).ToArray();
    private void Change(ShopHistoryTarget target, Action<Dictionary<string, byte[]>> edit)
    {
        var next = Clone(working); edit(next);
        if (Equal(working, next)) return;
        undo.Push(new(Clone(working), target)); redo.Clear(); working = next; Changed?.Invoke();
    }
    public ShopHistoryTarget? Undo()
    {
        if (!undo.TryPop(out var entry)) return null;
        redo.Push(new(Clone(working), entry.Target)); working = entry.Bytes; Changed?.Invoke(); return entry.Target;
    }
    public ShopHistoryTarget? Redo()
    {
        if (!redo.TryPop(out var entry)) return null;
        undo.Push(new(Clone(working), entry.Target)); working = entry.Bytes; Changed?.Invoke(); return entry.Target;
    }
    public void Discard() { working = Clone(saved); undo.Clear(); redo.Clear(); Changed?.Invoke(); }
    public void Save(string? destination = null, bool checkpoint = true)
    {
        string root = Path.GetFullPath(destination ?? MasterPath);
        if (checkpoint && !string.Equals(root, MasterPath, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Save As cannot advance the source checkpoint.");
        foreach (var pair in saved)
            if (!File.ReadAllBytes(Path.Combine(MasterPath, pair.Key)).SequenceEqual(pair.Value))
                throw new IOException(Path.GetFileName(pair.Key) + " changed outside this editor. Reopen the editor before saving.");
        var replacements = working.Where(p => !p.Value.SequenceEqual(saved[p.Key]))
            .Select(p => new FileReplacement(Path.Combine(root, p.Key), p.Value)).ToArray();
        foreach (var pair in working) Validate(pair.Value, Sizes[pair.Key]);
        if (replacements.Length > 0) MultiFileSaveTransaction.Save(replacements);
        if (checkpoint) { saved = Clone(working); undo.Clear(); redo.Clear(); Changed?.Invoke(); }
    }
    public void RestoreShop(ShopKey shop, byte[] original, byte[]? originalEquipment = null)
    {
        string path = PathFor(shop);
        var table = Validate(original, 34);
        if (shop.Id >= table.Count) throw new InvalidDataException("Original shop is missing.");
        int offset = Offset(path, shop.Id);
        int source = table.Start + shop.Id * 34;
        var equipmentRecords = new List<(int Source, int Destination)>();
        if (originalEquipment != null)
        {
            if (shop.Kind != ShopKind.Equipment) throw new ArgumentException("Equipment recovery requires an equipment shop.");
            var gearTable = Validate(originalEquipment, 22);
            for (int slot = 0; slot < 16; slot++)
            {
                int id = U16(original, source + 2 + slot * 2);
                if (id == 0) continue;
                if (id >= gearTable.Count) throw new InvalidDataException("Original stocked equipment is unavailable.");
                equipmentRecords.Add((gearTable.Start + id * 22, Offset(Equipment, id)));
            }
        }
        Change(new(shop), state =>
        {
            Array.Copy(original, source, state[path], offset, 34);
            foreach (var record in equipmentRecords)
                RestoreGearRecord(state[Equipment], record.Destination, originalEquipment!, record.Source);
        });
    }
    public void RestorePrices(string path, byte[] original)
        => RestorePriceTables(new Dictionary<string, byte[]> { [path] = original });
    public void RestorePriceTables(IReadOnlyDictionary<string, byte[]> originals)
    {
        var records = originals.Select(pair =>
        {
            RequirePrices(pair.Key);
            var table = Validate(pair.Value, 4);
            if (table.Count > Count(pair.Key) || (pair.Key == ItemPrices && table.Count != Count(pair.Key)))
                throw new InvalidDataException("Price table record counts differ.");
            return (Path: pair.Key, Bytes: pair.Value, table.Start, table.Count, Destination: Offset(pair.Key, 0));
        }).ToArray();
        if (records.Length == 0) return;
        Change(new(PriceTable: records[0].Path), state =>
        {
            foreach (var record in records)
                Array.Copy(record.Bytes, record.Start, state[record.Path], record.Destination, record.Count * 4);
        });
    }
    public void RestoreGear(ShopKey shop, int slot, byte[] original)
    {
        int id = Offer(shop, slot);
        var table = Validate(original, 22);
        if (shop.Kind != ShopKind.Equipment || id == 0 || id >= table.Count) throw new InvalidDataException("Original stocked equipment is unavailable.");
        int source = table.Start + id * 22, destination = Offset(Equipment, id);
        Change(new(shop, slot), state =>
        {
            RestoreGearRecord(state[Equipment], destination, original, source);
        });
    }
    private static void RestoreGearRecord(byte[] bytes, int destination, byte[] original, int source)
    {
        bytes[destination + 3] = (byte)((bytes[destination + 3] & 0xF0) | (original[source + 3] & 0x0F));
        foreach (int field in new[] { 4, 5, 8, 9, 10, 11, 14, 15, 16, 17, 18, 19, 20, 21 }) bytes[destination + field] = original[source + field];
    }
    private static Dictionary<string, byte[]> Clone(Dictionary<string, byte[]> state) => state.ToDictionary(p => p.Key, p => (byte[])p.Value.Clone());
    private static bool Equal(Dictionary<string, byte[]> a, Dictionary<string, byte[]> b) => a.Count == b.Count && a.All(p => b.TryGetValue(p.Key, out var value) && p.Value.SequenceEqual(value));
}
