using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace FFXProjectEditor.FfxLib.Character;

/// <summary>Read-only initialization templates. No application settings or game state are accessed.</summary>
public sealed class CharacterStartingData
{
    public const string PlayerRelativePath = "new_uspc/battle/kernel/ply_save.bin";
    public const string EquipmentRelativePath = "jppc/battle/kernel/weapon.bin";
    public const string PartyRelativePath = "jppc/battle/kernel/party.bin";
    private static readonly string[] Names =
        ["Tidus", "Yuna", "Auron", "Kimahri", "Wakka", "Lulu", "Rikku", "Seymour",
         "Valefor", "Ifrit", "Ixion", "Shiva", "Bahamut", "Anima", "Yojimbo", "Cindy", "Sandy", "Mindy"];

    public IReadOnlyList<StartingCharacter> Characters { get; }
    public IReadOnlyList<StartingEquipment> Equipment { get; }
    public string EquipmentStatus { get; }
    public string PartyStatus { get; }

    private CharacterStartingData(IReadOnlyList<StartingCharacter> characters,
        IReadOnlyList<StartingEquipment> equipment, string equipmentStatus, string partyStatus)
    {
        Characters = characters;
        Equipment = equipment;
        EquipmentStatus = equipmentStatus;
        PartyStatus = partyStatus;
    }

    public static CharacterStartingData Load(string masterPath)
    {
        byte[] players = File.ReadAllBytes(Path.Combine(masterPath, PlayerRelativePath));
        var characters = ParseCharacters(players);
        IReadOnlyList<StartingEquipment> equipment = Array.Empty<StartingEquipment>();
        string equipmentStatus;
        try
        {
            equipment = ParseEquipment(File.ReadAllBytes(Path.Combine(masterPath, EquipmentRelativePath)));
            equipmentStatus = "";
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            equipmentStatus = "Equipment preview unavailable: " + ex.Message;
        }

        string partyStatus;
        try
        {
            ValidateTable(File.ReadAllBytes(Path.Combine(masterPath, PartyRelativePath)), 132, 1, "party.bin");
            partyStatus = "Party unlock data is available. Character-specific Overdrive editing is being prepared.";
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            partyStatus = "Party unlock data unavailable: " + ex.Message;
        }
        return new(characters, equipment, equipmentStatus, partyStatus);
    }

    public static IReadOnlyList<StartingCharacter> ParseCharacters(byte[] bytes)
    {
        var (start, _) = ValidateTable(bytes, 148, 18, "ply_save.bin");
        var result = new List<StartingCharacter>();
        for (int id = 0; id < Names.Length; id++)
        {
            var row = bytes.AsSpan(start + id * 148, 148);
            result.Add(new(id, Names[id], Read32(row, 4), Read32(row, 8),
                Array.AsReadOnly(row.Slice(12, 8).ToArray()), row[0x37], row[0x2D], row[0x2E]));
        }
        return result.AsReadOnly();
    }

    public static IReadOnlyList<StartingEquipment> ParseEquipment(byte[] bytes)
    {
        var (start, count) = ValidateTable(bytes, 22, 35, "weapon.bin");
        var result = new List<StartingEquipment>();
        for (int id = 0; id < count; id++)
        {
            var row = bytes.AsSpan(start + id * 22, 22);
            var abilities = new ushort[4];
            for (int a = 0; a < 4; a++) abilities[a] = Read16(row, 14 + a * 2);
            result.Add(new(id, row[4], row[5], row[11], Array.AsReadOnly(abilities)));
        }
        return result.AsReadOnly();
    }

    public IReadOnlyList<StartingEquipment> GetCompatibleEquipment(int characterId, byte type) =>
        Equipment.Where(e => e.Owner == characterId && e.Type == type).ToArray();

    internal static (int Start, int Count) ValidateTable(byte[] bytes, int recordSize, int minimumCount, string file)
    {
        if (bytes.Length < 20) throw new InvalidDataException(file + " has a truncated header.");
        var b = bytes.AsSpan();
        int count = Read16(b, 10) + 1;
        uint start = Read32(b, 16);
        if (Read16(b, 0) != 1 || Read16(b, 8) != 0 || Read16(b, 12) != recordSize ||
            count < minimumCount || Read16(b, 14) != (long)count * recordSize ||
            start < 20 || (long)start + (long)count * recordSize > bytes.Length)
            throw new InvalidDataException(file + " has an unsupported or incomplete record table.");
        return ((int)start, count);
    }

    private static ushort Read16(ReadOnlySpan<byte> b, int offset) => BinaryPrimitives.ReadUInt16LittleEndian(b.Slice(offset, 2));
    private static uint Read32(ReadOnlySpan<byte> b, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(b.Slice(offset, 4));
}

public sealed record StartingCharacter(int Id, string Name, uint BaseHp, uint BaseMp,
    IReadOnlyList<byte> BaseStats, byte PoisonDamage, byte WeaponIndex, byte ArmorIndex)
{
    public string Category => Id < 7 ? "Party member" : Id == 7 ? "Guest character" : "Aeon";
}

public sealed record StartingEquipment(int Id, byte Owner, byte Type, byte Slots, IReadOnlyList<ushort> Abilities)
{
    public string Label => $"Record #{Id}{(Id > 34 ? " (debug)" : "")} · {Slots} ability slot(s)";
}
