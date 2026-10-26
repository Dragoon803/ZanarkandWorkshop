using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FFXProjectEditor.FfxLib.IO;

namespace FFXProjectEditor.FfxLib.Character;

/// <summary>Byte-preserving character template and shared starting ability editing.</summary>
public sealed partial class CharacterBaseStatsSession
{
    private byte[] saved;
    private byte[] working;
    private byte[]? savedParty;
    private byte[]? workingParty;
    private byte[]? savedGear;
    private byte[]? workingGear;
    private readonly IReadOnlyList<StartingEquipment> equipment;
    private sealed record Snapshot(byte[] Players, byte[]? Party, byte[]? Gear);
    private readonly Stack<Snapshot> undo = new();
    private readonly Stack<Snapshot> redo = new();
    public CharacterBaseStatsSession(byte[] bytes, byte[]? party = null, IReadOnlyList<StartingEquipment>? equipment = null, byte[]? gear = null)
    {
        CharacterStartingData.ParseCharacters(bytes);
        saved = (byte[])bytes.Clone();
        working = (byte[])bytes.Clone();
        this.equipment = equipment?.ToArray() ?? Array.Empty<StartingEquipment>();
        if (gear is not null)
        {
            CharacterStartingData.ParseEquipment(gear);
            savedGear = (byte[])gear.Clone();
            workingGear = (byte[])gear.Clone();
        }
        if (party is not null)
        {
            CharacterStartingData.ValidateTable(party, 132, 1, "party.bin");
            savedParty = (byte[])party.Clone();
            workingParty = (byte[])party.Clone();
        }
    }
    public bool HasParty => workingParty is not null;
    public bool PartyIsDirty => workingParty is not null && !workingParty.SequenceEqual(savedParty!);
    public bool HasGear => workingGear is not null;
    public bool GearIsDirty => workingGear is not null && !workingGear.SequenceEqual(savedGear!);
    public IReadOnlyList<StartingEquipment> CurrentEquipment => workingGear is null ? equipment : CharacterStartingData.ParseEquipment(workingGear);
    public bool IsDirty => !working.SequenceEqual(saved) || PartyIsDirty || GearIsDirty;
    public bool EquipmentIsDirty => Enumerable.Range(0, 18).Any(c =>
        working[EquipmentOffset(working, c, 0)] != saved[EquipmentOffset(saved, c, 0)] ||
        working[EquipmentOffset(working, c, 1)] != saved[EquipmentOffset(saved, c, 1)]);
    public bool CanUndo => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;
    public void DiscardChanges()
    {
        working = (byte[])saved.Clone();
        workingParty = savedParty is null ? null : (byte[])savedParty.Clone();
        workingGear = savedGear is null ? null : (byte[])savedGear.Clone();
        undo.Clear();
        redo.Clear();
    }
    public byte[] GetBytes() => (byte[])working.Clone();
    public byte[]? GetPartyBytes() => workingParty is null ? null : (byte[])workingParty.Clone();
    public byte[]? GetGearBytes() => workingGear is null ? null : (byte[])workingGear.Clone();
    public static uint Maximum(int field) => field switch
    {
        0 or 1 => uint.MaxValue,
        >= 2 and <= 9 => 255,
        10 => 100,
        _ => throw new ArgumentOutOfRangeException(nameof(field))
    };
    private static int Offset(byte[] bytes, int character, int field)
    {
        if (character < 0 || character > 7) throw new ArgumentOutOfRangeException(nameof(character));
        _ = Maximum(field);
        return checked((int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(16, 4))) + character * 148 +
            (field < 2 ? 4 + field * 4 : field == 10 ? 0x37 : 10 + field);
    }
    public uint Get(int character, int field)
    {
        int offset = Offset(working, character, field);
        return field < 2 ? BinaryPrimitives.ReadUInt32LittleEndian(working.AsSpan(offset, 4)) : working[offset];
    }
    public void Set(int character, int field, decimal value)
    {
        if (value < 0 || value > Maximum(field) || decimal.Truncate(value) != value)
            throw new ArgumentOutOfRangeException(nameof(value), "Enter a whole number within the field's range.");
        int offset = Offset(working, character, field);
        var next = GetBytes();
        if (field < 2)
        {
            // PlySave: base HP/MP +0x04/+0x08, current +0x1C/+0x20, max +0x24/+0x28.
            // Keep the new-game template fully healed as one history operation.
            foreach (int delta in new[] { 0, 0x18, 0x20 })
                BinaryPrimitives.WriteUInt32LittleEndian(next.AsSpan(offset + delta, 4), (uint)value);
        }
        else next[offset] = (byte)value;
        Apply(next);
    }
    private void Apply(byte[] next, byte[]? party = null, byte[]? gear = null)
    {
        party ??= workingParty;
        gear ??= workingGear;
        if (next.SequenceEqual(working) && (party is null || party.SequenceEqual(workingParty!)) &&
            (gear is null || gear.SequenceEqual(workingGear!))) return;
        undo.Push(new(working, workingParty, workingGear));
        working = next;
        workingParty = party;
        workingGear = gear;
        redo.Clear();
    }
    public void Undo() { if (CanUndo) { redo.Push(new(working, workingParty, workingGear)); var s = undo.Pop(); working = s.Players; workingParty = s.Party; workingGear = s.Gear; } }
    public void Redo() { if (CanRedo) { undo.Push(new(working, workingParty, workingGear)); var s = redo.Pop(); working = s.Players; workingParty = s.Party; workingGear = s.Gear; } }
    public void UndoAll() { if (IsDirty) Apply((byte[])saved.Clone(), savedParty is null ? null : (byte[])savedParty.Clone(), savedGear is null ? null : (byte[])savedGear.Clone()); }

    private static int AbilityOffset(byte[] bytes, int character, int command)
    {
        if (character < 0 || character >= 18 || !StartingAbilityCatalog.Commands.Contains(command))
            throw new ArgumentOutOfRangeException(nameof(command));
        return checked((int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(16, 4))) + character * 148 + 0x3E + command / 8;
    }
    private static int OverdriveOffset(byte[] party, int character, int command)
    {
        if (!StartingAbilityCatalog.Overdrives(character).Contains(command)) throw new ArgumentOutOfRangeException(nameof(command));
        return CharacterStartingData.ValidateTable(party, 132, 1, "party.bin").Start + 0x24 + (command - 96) / 8;
    }
    private static void SetBit(byte[] bytes, int offset, int bit, bool enabled)
    { bytes[offset] = (byte)(enabled ? bytes[offset] | (1 << bit) : bytes[offset] & ~(1 << bit)); }
    public bool GetAbility(int character, int command) => (working[AbilityOffset(working, character, command)] & (1 << (command % 8))) != 0;
    public void SetAbility(int character, int command, bool enabled)
    {
        var next = GetBytes();
        SetBit(next, AbilityOffset(next, character, command), command % 8, enabled);
        Apply(next);
    }
    public bool GetOverdrive(int character, int command)
    {
        var party = workingParty ?? throw new InvalidOperationException("Party unlock data is unavailable.");
        return (party[OverdriveOffset(party, character, command)] & (1 << ((command - 96) % 8))) != 0;
    }
    public void SetOverdrive(int character, int command, bool enabled)
    {
        var party = GetPartyBytes() ?? throw new InvalidOperationException("Party unlock data is unavailable.");
        SetBit(party, OverdriveOffset(party, character, command), (command - 96) % 8, enabled);
        Apply(GetBytes(), party);
    }
    public void RestoreAbilities(int character, byte[] original, byte[]? originalParty)
    {
        CharacterStartingData.ParseCharacters(original);
        var next = GetBytes();
        var party = GetPartyBytes();
        foreach (int command in StartingAbilityCatalog.Commands)
            SetBit(next, AbilityOffset(next, character, command), command % 8,
                (original[AbilityOffset(original, character, command)] & (1 << (command % 8))) != 0);
        if (party is not null && StartingAbilityCatalog.Overdrives(character).Count > 0)
        {
            if (originalParty is null) throw new InvalidDataException("Original party.bin is required to restore this character's Overdrives.");
            foreach (int command in StartingAbilityCatalog.Overdrives(character))
                SetBit(party, OverdriveOffset(party, character, command), (command - 96) % 8,
                    (originalParty[OverdriveOffset(originalParty, character, command)] & (1 << ((command - 96) % 8))) != 0);
        }
        Apply(next, party);
    }
    private static int EquipmentOffset(byte[] bytes, int character, byte type)
    {
        if (character < 0 || character >= 18) throw new ArgumentOutOfRangeException(nameof(character));
        if (type > 1) throw new ArgumentOutOfRangeException(nameof(type));
        return checked((int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(16, 4))) + character * 148 + 0x2D + type;
    }
    public byte GetEquipment(int character, byte type) => working[EquipmentOffset(working, character, type)];
    public void SetEquipment(int character, byte type, byte index)
    {
        int offset = EquipmentOffset(working, character, type);
        var catalog = CurrentEquipment;
        if (catalog.Count == 0) throw new InvalidOperationException("Equipment data is unavailable. Reopen after restoring weapon.bin.");
        if (index == 255 && type == 1) { } // The existing no-armor sentinel.
        else if (index == 255 || !catalog.Any(e => e.Id == index && e.Owner == character && e.Type == type))
            throw new ArgumentException("Choose an available equipment record matching the character and equipment type.");
        var next = GetBytes();
        next[offset] = index;
        Apply(next);
    }
    public IReadOnlyList<int> EquipmentRecoveryIds(int character, byte[] original)
    {
        CharacterStartingData.ParseCharacters(original);
        return new[] { (int)GetEquipment(character, 0), GetEquipment(character, 1),
            original[EquipmentOffset(original, character, 0)], original[EquipmentOffset(original, character, 1)] }
            .Where(id => id != 255 && CurrentEquipment.Any(e => e.Id == id)).Distinct().OrderBy(id => id).ToArray();
    }
    public void RestoreEquipment(int character, byte[] original, byte[]? originalGear = null)
    {
        CharacterStartingData.ParseCharacters(original);
        var next = GetBytes();
        var gear = GetGearBytes();
        if (gear is not null)
        {
            if (originalGear is null) throw new InvalidDataException("Original weapon.bin is required to restore starting gear.");
            CharacterStartingData.ParseEquipment(originalGear);
            foreach (int id in EquipmentRecoveryIds(character, original))
                originalGear.AsSpan(GearOffset(originalGear, id), 22).CopyTo(gear.AsSpan(GearOffset(gear, id), 22));
        }
        for (byte type = 0; type < 2; type++)
            next[EquipmentOffset(next, character, type)] = original[EquipmentOffset(original, character, type)];
        Apply(next, gear: gear);
    }
    private static int GearOffset(byte[] bytes, int id)
    {
        var table = CharacterStartingData.ValidateTable(bytes, 22, 35, "weapon.bin");
        if (id < 0 || id >= table.Count) throw new ArgumentOutOfRangeException(nameof(id), "Equipment record is not present in weapon.bin.");
        return table.Start + id * 22;
    }
    private static int GearFieldWidth(StartingGearField field) => field switch
    {
        StartingGearField.NameId or StartingGearField.ModelId or StartingGearField.Ability1 or StartingGearField.Ability2 or StartingGearField.Ability3 or StartingGearField.Ability4 => 2,
        StartingGearField.Exists or StartingGearField.Owner or StartingGearField.Type or StartingGearField.EquippedBy or StartingGearField.DamageFormula or StartingGearField.Power or StartingGearField.CriticalBonus or StartingGearField.Slots => 1,
        _ => throw new ArgumentOutOfRangeException(nameof(field))
    };
    public uint GetGear(int id, StartingGearField field)
    {
        var bytes = workingGear ?? throw new InvalidOperationException("weapon.bin is unavailable.");
        int width = GearFieldWidth(field), offset = GearOffset(bytes, id) + (int)field;
        return width == 2 ? BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset, 2)) : bytes[offset];
    }
    public void SetGear(int id, StartingGearField field, decimal value)
    {
        int width = GearFieldWidth(field);
        uint max = field switch { StartingGearField.Exists or StartingGearField.Type => 1, StartingGearField.Owner => 17,
            StartingGearField.DamageFormula => 23, StartingGearField.Slots => 4, _ => width == 2 ? 65535u : 255u };
        if (value < 0 || value > max || value != decimal.Truncate(value) ||
            (field == StartingGearField.EquippedBy && value > 17 && value != 255) ||
            ((int)field >= 14 && value != 255 && (value < 0x8000 || value > 0x8FFF)))
            throw new ArgumentOutOfRangeException(nameof(value), "Enter a supported whole-number value.");
        var next = GetGearBytes() ?? throw new InvalidOperationException("weapon.bin is unavailable.");
        int start = GearOffset(next, id), offset = start + (int)field;
        if (width == 2) BinaryPrimitives.WriteUInt16LittleEndian(next.AsSpan(offset, 2), (ushort)value);
        else next[offset] = (byte)value;
        // Assigning a non-empty ability opens its slot, without deleting any other ability.
        if ((int)field >= 14 && value != 255)
            next[start + 11] = Math.Max(next[start + 11], (byte)(((int)field - 14) / 2 + 1));
        Apply(GetBytes(), gear: next);
    }
    public bool GetGearFlag(int id, byte mask)
    {
        if (mask is not (1 or 2 or 4 or 8)) throw new ArgumentOutOfRangeException(nameof(mask));
        var bytes = workingGear ?? throw new InvalidOperationException("weapon.bin is unavailable.");
        return (bytes[GearOffset(bytes, id) + 3] & mask) != 0;
    }
    public void SetGearFlag(int id, byte mask, bool enabled)
    {
        _ = GetGearFlag(id, mask);
        var bytes = GetGearBytes()!;
        int offset = GearOffset(bytes, id) + 3;
        bytes[offset] = (byte)(enabled ? bytes[offset] | mask : bytes[offset] & ~mask);
        Apply(GetBytes(), gear: bytes);
    }
    public void Restore(int character, byte[] original)
    {
        CharacterStartingData.ParseCharacters(original);
        var next = GetBytes();
        for (int field = 0; field <= 10; field++)
        {
            original.AsSpan(Offset(original, character, field), field < 2 ? 4 : 1)
                .CopyTo(next.AsSpan(Offset(next, character, field)));
            if (field < 2)
                foreach (int delta in new[] { 0x18, 0x20 })
                    original.AsSpan(Offset(original, character, field) + delta, 4)
                        .CopyTo(next.AsSpan(Offset(next, character, field) + delta));
        }
        Apply(next);
    }
    public void Save(string path, bool acceptChanges = true) => Save(path, null, acceptChanges);
    public void Save(string path, string? partyPath, bool acceptChanges = true) => Save(path, partyPath, null, acceptChanges);
    public void Save(string path, string? partyPath, string? gearPath, bool acceptChanges = true)
    {
        var replacements = new List<FileReplacement>();
        if (!working.SequenceEqual(saved))
        {
            if (!File.ReadAllBytes(path).SequenceEqual(saved))
                throw new IOException("ply_save.bin changed outside this editor. Reopen the editor before saving.");
            replacements.Add(new(path, working));
        }
        if (PartyIsDirty)
        {
            if (partyPath is null) throw new IOException("A party.bin destination is required.");
            if (!File.ReadAllBytes(partyPath).SequenceEqual(savedParty!))
                throw new IOException("party.bin changed outside this editor. Reopen the editor before saving.");
            replacements.Add(new(partyPath, workingParty!));
        }
        if (GearIsDirty || (EquipmentIsDirty && HasGear))
        {
            if (gearPath is null) throw new IOException("A weapon.bin destination is required.");
            if (!File.ReadAllBytes(gearPath).SequenceEqual(savedGear!))
                throw new IOException("weapon.bin changed outside this editor. Reopen the editor before saving.");
            if (GearIsDirty) replacements.Add(new(gearPath, workingGear!));
        }
        if (replacements.Count > 0) MultiFileSaveTransaction.Save(replacements);
        if (acceptChanges)
        {
            saved = GetBytes();
            savedParty = GetPartyBytes();
            savedGear = GetGearBytes();
            undo.Clear();
            redo.Clear();
        }
    }
}
