using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FFXProjectEditor.FfxLib.Character;
using FFXProjectEditor.FfxLib.IO;
using FFXProjectEditor.Utils.Encoding;

namespace FFXProjectEditor.FfxLib.Equipment;

public enum EquipmentSource { Starting, Reward }
public enum EquipmentField { Name, Exists, Flags, Owner, Type, Formula, Power, Critical, Slots, Model, Ability1, Ability2, Ability3, Ability4 }
public readonly record struct EquipmentKey(EquipmentSource Source, int Id);
public sealed record EquipmentHistoryTarget(EquipmentKey? Equipment = null, int? NameRow = null, int? NameOwner = null, int? AssignmentCharacter = null);

/// <summary>Byte-preserving equipment edits with one history and transactional save checkpoint.</summary>
public sealed class EquipmentEditorSession
{
    public const string StartingPath = CharacterStartingData.EquipmentRelativePath;
    public const string RewardPath = "jppc/battle/kernel/buki_get.bin";
    public const string NamesPath = EquipmentAppearanceResolver.RelativePath;
    public const string PlayerPath = CharacterStartingData.PlayerRelativePath;
    private Dictionary<string, byte[]> saved, working;
    private sealed record HistoryEntry(Dictionary<string, byte[]> Bytes, EquipmentHistoryTarget Target);
    private readonly Stack<HistoryEntry> undo = new(), redo = new();
    public EquipmentHistoryTarget? UndoTarget => undo.TryPeek(out var entry) ? entry.Target : null;
    public EquipmentHistoryTarget? RedoTarget => redo.TryPeek(out var entry) ? entry.Target : null;
    private byte[]? previewBytes;
    private EquipmentAppearanceResolver? previewResolver;
    public string MasterPath { get; }
    public List<string> LoadNotes { get; } = new();
    public event Action? Changed;
    public bool IsDirty => !Equal(saved, working);
    public bool CanUndo => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;
    public bool HasNames => working.ContainsKey(NamesPath);
    public bool HasAssignments => working.ContainsKey(PlayerPath) && working.ContainsKey(StartingPath);
    public IReadOnlyList<EquipmentKey> Records => Enum.GetValues<EquipmentSource>().SelectMany(source =>
        working.TryGetValue(PathFor(source), out var bytes)
            ? Enumerable.Range(0, Table(bytes, source == EquipmentSource.Starting ? 22 : 16).Count).Select(id => new EquipmentKey(source, id))
            : Enumerable.Empty<EquipmentKey>()).ToArray();
    public IReadOnlyList<int> NameRows => HasNames ? Enumerable.Range(U16(working[NamesPath], 8), Table(working[NamesPath], 72).Count).ToArray() : [];
    public EquipmentEditorSession(string master)
    {
        MasterPath = Path.GetFullPath(master);
        working = new();
        foreach (var (path, size) in new[] { (StartingPath, 22), (RewardPath, 16), (NamesPath, 72), (PlayerPath, 148) })
        {
            try
            {
                var bytes = File.ReadAllBytes(Path.Combine(master, path));
                var table = Table(bytes, size);
                if (path != NamesPath && U16(bytes, 8) != 0) throw new InvalidDataException("Record range must start at zero.");
                if (path == PlayerPath && table.Count < 18) throw new InvalidDataException("Missing character records.");
                if (path == NamesPath) _ = new EquipmentAppearanceResolver(bytes);
                working.Add(path, bytes);
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException)
            { LoadNotes.Add(Path.GetFileName(path) + ": " + ex.Message); }
        }
        if (!working.ContainsKey(StartingPath) && !working.ContainsKey(RewardPath))
            throw new InvalidDataException("No supported starting or reward equipment table is available. " + string.Join(" ", LoadNotes));
        saved = Clone(working);
    }
    public static string PathFor(EquipmentSource source) => source == EquipmentSource.Starting ? StartingPath : RewardPath;
    private static (int Start, int Count) Table(byte[] b, int size)
    {
        if (b.Length < 20) throw new InvalidDataException("Truncated equipment table header.");
        int first = U16(b, 8), last = U16(b, 10), count = last - first + 1;
        uint start = BitConverter.ToUInt32(b, 16);
        if (U16(b, 0) != 1 || count <= 0 || last > 0xFFF || U16(b, 12) != size || U16(b, 14) != count * size ||
            start < 20 || (long)start + count * size > b.Length)
            throw new InvalidDataException("Unsupported or incomplete equipment table.");
        return ((int)start, count);
    }
    private static int FieldOffset(EquipmentSource source, EquipmentField field)
    {
        int[] offsets = source == EquipmentSource.Starting
            ? [0, 2, 3, 4, 5, 8, 9, 10, 11, 12, 14, 16, 18, 20]
            : [-1, -1, 0, 1, 2, 4, 5, 6, 7, -1, 8, 10, 12, 14];
        int offset = offsets[(int)field];
        return offset >= 0 ? offset : throw new ArgumentException("This field is not stored in reward templates.");
    }
    private static bool Word(EquipmentField field) => field is EquipmentField.Name or EquipmentField.Model or >= EquipmentField.Ability1;
    private static int RecordOffset(Dictionary<string, byte[]> state, EquipmentKey key)
    {
        int size = key.Source == EquipmentSource.Starting ? 22 : 16;
        var (start, count) = Table(state[PathFor(key.Source)], size);
        if (key.Id < 0 || key.Id >= count) throw new ArgumentOutOfRangeException(nameof(key));
        return start + key.Id * size;
    }
    private static ushort Read(Dictionary<string, byte[]> state, EquipmentKey key, EquipmentField field)
    {
        var bytes = state[PathFor(key.Source)];
        int offset = RecordOffset(state, key) + FieldOffset(key.Source, field);
        return Word(field) ? U16(bytes, offset) : bytes[offset];
    }
    public ushort Get(EquipmentKey key, EquipmentField field) => Read(working, key, field);
    private static void Write(Dictionary<string, byte[]> state, EquipmentKey key, EquipmentField field, ushort value)
    {
        var bytes = state[PathFor(key.Source)];
        int offset = RecordOffset(state, key) + FieldOffset(key.Source, field);
        if (Word(field)) Put16(bytes, offset, value); else bytes[offset] = checked((byte)value);
    }
    public void Set(EquipmentKey key, EquipmentField field, uint value, bool allowEquippedWeaponToArmor = false)
    {
        uint maximum = field == EquipmentField.Slots ? 4u : field == EquipmentField.Type ? 1u : Word(field) ? 65535u : 255u;
        if (value > maximum) throw new ArgumentOutOfRangeException(nameof(value));
        if (Get(key, field) == value) return;
        if (field == EquipmentField.Owner) { Transfer(key, checked((byte)value), null); return; }
        if (key.Source == EquipmentSource.Starting && field is EquipmentField.Type or EquipmentField.Exists && !HasAssignments)
            throw new InvalidOperationException("ply_save.bin is required to check starting assignments before changing type or existence.");
        bool confirmedTypeChange = allowEquippedWeaponToArmor && field == EquipmentField.Type && value == 1 && Get(key, field) == 0;
        bool repairsAssignmentType = field == EquipmentField.Type && AssignedCharacters(key).All(c =>
            Assignment(c, (int)value) == key.Id && Assignment(c, 1 - (int)value) != key.Id);
        if (key.Source == EquipmentSource.Starting && field is EquipmentField.Type or EquipmentField.Exists && AssignedCharacters(key).Count > 0 && !confirmedTypeChange && !repairsAssignmentType)
            throw new InvalidOperationException("Choose replacement equipment in the Character Starting Data Editor before changing this item's type or availability.");
        Change(new(Equipment: key), next =>
        {
            Write(next, key, field, (ushort)value);
            if (field >= EquipmentField.Ability1 && value is not 0 and not 255)
            {
                int required = field - EquipmentField.Ability1 + 1;
                if (Read(next, key, EquipmentField.Slots) < required) Write(next, key, EquipmentField.Slots, (ushort)required);
            }
        });
    }
    public void SetFlag(EquipmentKey key, byte mask, bool enabled) => Set(key, EquipmentField.Flags,
        (uint)(enabled ? Get(key, EquipmentField.Flags) | mask : Get(key, EquipmentField.Flags) & ~mask));
    public int Assignment(int character, int type)
    {
        if (character is < 0 or >= 18 || type is < 0 or > 1 || !HasAssignments) throw new ArgumentOutOfRangeException();
        return working[PlayerPath][Table(working[PlayerPath], 148).Start + character * 148 + 0x2D + type];
    }
    public IReadOnlyList<int> AssignedCharacters(EquipmentKey key) => key.Source != EquipmentSource.Starting || key.Id >= 255 || !HasAssignments ? [] :
        Enumerable.Range(0, 18).Where(c => Assignment(c, 0) == key.Id || Assignment(c, 1) == key.Id).ToArray();
    private static void CheckAssignment(Dictionary<string, byte[]> state, int character, int type, int id)
    {
        if (id == 255 && type == 1) return;
        if (id is < 0 or >= 255) throw new InvalidOperationException("A starting weapon must be selected.");
        var key = new EquipmentKey(EquipmentSource.Starting, id);
        if (Read(state, key, EquipmentField.Owner) != character || Read(state, key, EquipmentField.Type) != type || Read(state, key, EquipmentField.Exists) == 0)
            throw new InvalidOperationException("Select existing gear with the matching owner and type.");
    }
    public void Assign(int character, int type, int id)
    {
        _ = Assignment(character, type);
        CheckAssignment(working, character, type, id);
        Change(new(AssignmentCharacter: character), next => next[PlayerPath][Table(next[PlayerPath], 148).Start + character * 148 + 0x2D + type] = (byte)id);
    }
    public void Transfer(EquipmentKey key, byte newOwner, int? replacementWeapon, bool allowUnarmed = false)
    {
        if (Get(key, EquipmentField.Owner) == newOwner) return;
        if (newOwner >= 18) throw new ArgumentOutOfRangeException(nameof(newOwner));
        if (key.Source == EquipmentSource.Starting && !HasAssignments)
            throw new InvalidOperationException("ply_save.bin is required to transfer starting gear safely.");
        Change(new(Equipment: key), next =>
        {
            if (key.Source == EquipmentSource.Starting)
                foreach (int c in AssignedCharacters(key))
                    for (int type = 0; type < 2; type++)
                        if (Assignment(c, type) == key.Id)
                        {
                            int replacement = type == 1 ? 255 : replacementWeapon ?? 255;
                            if (replacement == key.Id) throw new InvalidOperationException("The replacement must be different equipment.");
                            if (type == 0 && replacement == 255)
                            {
                                if (!allowUnarmed) throw new InvalidOperationException("Confirm leaving the previous character unarmed, or select a replacement weapon.");
                            }
                            else CheckAssignment(next, c, type, replacement);
                            next[PlayerPath][Table(next[PlayerPath], 148).Start + c * 148 + 0x2D + type] = (byte)replacement;
                        }
            Write(next, key, EquipmentField.Owner, newOwner);
        });
    }
    public EquipmentAppearanceResult Preview(EquipmentKey key)
    {
        if (!HasNames) throw new InvalidDataException("The project's w_name.bin is unavailable.");
        ushort[] abilities = Enumerable.Range(0, 4).Select(i => Get(key, EquipmentField.Ability1 + i)).ToArray();
        byte slots = (byte)Get(key, EquipmentField.Slots);
        if (key.Source == EquipmentSource.Reward)
        {
            for (int i = 0; i < 4; i++) if (abilities[i] == 0) abilities[i] = 255;
            slots = (byte)Math.Max(slots, abilities.Count(a => a != 255));
        }
        if (!ReferenceEquals(previewBytes, working[NamesPath]))
        {
            previewBytes = working[NamesPath];
            previewResolver = new EquipmentAppearanceResolver(previewBytes);
        }
        return previewResolver!.Resolve((byte)Get(key, EquipmentField.Owner),
            (byte)Get(key, EquipmentField.Type), slots, (byte)Get(key, EquipmentField.Flags), abilities);
    }
    private int NameOffset(int row, int owner)
    {
        if (owner is < 0 or > 6) throw new ArgumentOutOfRangeException(nameof(owner));
        var bytes = working[NamesPath];
        var table = Table(bytes, 72);
        int index = row - U16(bytes, 8);
        if (index < 0 || index >= table.Count) throw new ArgumentOutOfRangeException(nameof(row));
        return table.Start + index * 72;
    }
    public ushort NameModel(int row, int owner) => U16(working[NamesPath], NameOffset(row, owner) + 0x38 + owner * 2);
    public string NameText(int row, int owner, bool alternate)
    {
        byte[] b = working[NamesPath];
        var table = Table(b, 72);
        int offset = table.Start + table.Count * 72 + U16(b, NameOffset(row, owner) + owner * 4 + (alternate ? 28 : 0));
        int end = offset < b.Length ? Array.IndexOf(b, (byte)0, offset) : -1;
        if (end < 0) throw new InvalidDataException("Equipment name is not terminated within the file.");
        return FfxEncoding.DecodeEditableTextScript(b.AsSpan(offset, end - offset).ToArray(), FfxEncoding.UsDecoder);
    }
    public void SetNameModel(int row, int owner, ushort model) => Change(new(NameRow: row, NameOwner: owner), next => Put16(next[NamesPath], NameOffset(row, owner) + 0x38 + owner * 2, model));
    public void SetNames(int row, int owner, string normal, string alternate)
    {
        int record = NameOffset(row, owner);
        var updates = new List<(int Offset, byte[] Bytes)>();
        foreach (bool alt in new[] { false, true })
        {
            string text = alt ? alternate : normal;
            if (text == NameText(row, owner, alt)) continue;
            byte[] encoded;
            try { encoded = FfxEncoding.EncodeTextScript(text, FfxEncoding.UsEncoder); }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            { throw new ArgumentException("This name contains a character unsupported by the English game text encoding.", ex); }
            if (encoded.Contains((byte)0)) throw new ArgumentException("Names cannot contain a null character.");
            updates.Add((record + owner * 4 + (alt ? 28 : 0), encoded));
        }
        Change(new(NameRow: row, NameOwner: owner), next =>
        {
            byte[] b = next[NamesPath];
            var table = Table(b, 72);
            int textStart = table.Start + table.Count * 72;
            foreach (var update in updates)
            {
                int offset = b.Length - textStart;
                if (offset + update.Bytes.Length + 1 > 65536) throw new InvalidDataException("The equipment name text area is full.");
                Put16(b, update.Offset, (ushort)offset);
                b = b.Concat(update.Bytes).Append((byte)0).ToArray();
            }
            next[NamesPath] = b;
        });
    }
    public void RestoreRecord(EquipmentKey key, byte[] original)
    {
        int size = key.Source == EquipmentSource.Starting ? 22 : 16;
        var table = Table(original, size);
        if (U16(original, 8) != 0 || key.Id >= table.Count) throw new InvalidDataException("Original equipment record is unavailable.");
        Change(new(Equipment: key), next =>
        {
            int target = RecordOffset(next, key), source = table.Start + key.Id * size;
            // Restore supported fields only; retain unknown bytes and flag bits.
            foreach (EquipmentField field in Enum.GetValues<EquipmentField>())
            {
                if (key.Source == EquipmentSource.Reward && field is EquipmentField.Name or EquipmentField.Exists or EquipmentField.Model) continue;
                int offset = FieldOffset(key.Source, field);
                ushort value = Word(field) ? U16(original, source + offset) : original[source + offset];
                if (key.Source == EquipmentSource.Starting && !HasAssignments && field is EquipmentField.Owner or EquipmentField.Type or EquipmentField.Exists && Read(next, key, field) != value)
                    throw new InvalidOperationException("ply_save.bin is required to restore ownership, type, or existence safely.");
                if (field == EquipmentField.Flags) value = (ushort)((Read(next, key, field) & 0xF0) | (value & 15));
                Write(next, key, field, value);
            }
            if (HasAssignments && key.Source == EquipmentSource.Starting)
                foreach (int c in AssignedCharacters(key))
                    for (int t = 0; t < 2; t++) if (Assignment(c, t) == key.Id) CheckAssignment(next, c, t, key.Id);
        });
    }
    public void RestoreName(int row, int owner, byte[] original)
    {
        Change(new(NameRow: row, NameOwner: owner), next => RestoreName(next, row, owner, original));
    }
    public void RestoreAllNames(byte[] original)
    {
        // Apply the whole table atomically, preserving unknown fields.
        Change(new(), next =>
        {
            foreach (int row in NameRows)
                for (int owner = 0; owner < 7; owner++) RestoreName(next, row, owner, original);
        });
    }
    private void RestoreName(Dictionary<string, byte[]> next, int row, int owner, byte[] original)
    {
        var table = Table(original, 72);
        int index = row - U16(original, 8);
        if (index < 0 || index >= table.Count) throw new InvalidDataException("Original name row is unavailable.");
        int source = table.Start + index * 72, destination = NameOffset(row, owner);
        byte[] b = next[NamesPath];
        var current = Table(b, 72);
        for (int alt = 0; alt < 2; alt++)
        {
            int text = table.Start + table.Count * 72 + U16(original, source + alt * 28 + owner * 4);
            int end = text < original.Length ? Array.IndexOf(original, (byte)0, text) : -1;
            if (end < 0) throw new InvalidDataException("Original name is malformed.");
            int currentText = current.Start + current.Count * 72 + U16(b, destination + alt * 28 + owner * 4);
            int length = end - text + 1;
            if (currentText <= b.Length - length &&
                b.AsSpan(currentText, length).SequenceEqual(original.AsSpan(text, length))) continue;
            int offset = b.Length - current.Start - current.Count * 72;
            if (offset + end - text + 1 > 65536) throw new InvalidDataException("The equipment name text area is full.");
            Put16(b, destination + alt * 28 + owner * 4, (ushort)offset);
            b = b.Concat(original.AsSpan(text, end - text + 1).ToArray()).ToArray();
        }
        Put16(b, destination + 0x38 + owner * 2, U16(original, source + 0x38 + owner * 2));
        next[NamesPath] = b;
    }
    private void Change(EquipmentHistoryTarget target, Action<Dictionary<string, byte[]>> edit)
    {
        var next = Clone(working);
        edit(next);
        if (Equal(next, working)) return;
        undo.Push(new(working, target)); redo.Clear(); working = next; Changed?.Invoke();
    }
    public void Undo() { if (!CanUndo) return; var entry = undo.Pop(); redo.Push(new(working, entry.Target)); working = entry.Bytes; Changed?.Invoke(); }
    public void Redo() { if (!CanRedo) return; var entry = redo.Pop(); undo.Push(new(working, entry.Target)); working = entry.Bytes; Changed?.Invoke(); }
    public void UndoAll() { working = Clone(saved); undo.Clear(); redo.Clear(); Changed?.Invoke(); }
    public byte[] Bytes(string path) => (byte[])working[path].Clone();
    public void Save(string? destinationMaster = null, bool accept = true)
    {
        string destination = destinationMaster ?? MasterPath;
        // Check every loaded dependency, including assignments and preview tables.
        foreach (var file in saved)
            if (!File.ReadAllBytes(Path.Combine(destination, file.Key)).SequenceEqual(file.Value))
                throw new IOException(Path.GetFileName(file.Key) + " changed outside this editor. Reopen before saving.");
        var writes = working.Where(p => !p.Value.SequenceEqual(saved[p.Key]))
            .Select(p => new FileReplacement(Path.Combine(destination, p.Key), p.Value)).ToArray();
        if (writes.Length > 0) MultiFileSaveTransaction.Save(writes);
        if (accept) { saved = Clone(working); undo.Clear(); redo.Clear(); Changed?.Invoke(); }
    }
    private static ushort U16(byte[] b, int o) => BitConverter.ToUInt16(b, o);
    private static void Put16(byte[] b, int o, ushort v) { b[o] = (byte)v; b[o + 1] = (byte)(v >> 8); }
    private static Dictionary<string, byte[]> Clone(Dictionary<string, byte[]> data) => data.ToDictionary(p => p.Key, p => (byte[])p.Value.Clone());
    private static bool Equal(Dictionary<string, byte[]> a, Dictionary<string, byte[]> b) => a.All(p => p.Value.SequenceEqual(b[p.Key]));
}
