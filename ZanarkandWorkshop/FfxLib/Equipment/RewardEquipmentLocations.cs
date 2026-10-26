using FFXProjectEditor.FfxLib.TreasureMap;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace FFXProjectEditor.FfxLib.Equipment;

public sealed record RewardEquipmentLocations(IReadOnlyDictionary<int, string[]> Maps, int FailedEvents)
{
    // Use the project's treasure table, not vanilla reward assumptions. Include event
    // gifts as well as chests; these are references, not proof of an unconditional grant.
    public static RewardEquipmentLocations Read(string master)
    {
        var catalog = TreasureCatalog.Read(Path.Combine(master, "jppc", "battle", "kernel", "takara.bin"));
        string events = Path.Combine(master, "jppc", "event", "obj");
        if (!Directory.Exists(events)) throw new DirectoryNotFoundException("Field events are unavailable.");
        var candidates = new List<EventTreasureCandidate>();
        int failures = 0;
        foreach (string path in Directory.EnumerateFiles(events, "*.ebp", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
        {
            string name = Path.GetFileNameWithoutExtension(path);
            if (name.StartsWith("cn_", StringComparison.OrdinalIgnoreCase) || name.StartsWith("psv", StringComparison.OrdinalIgnoreCase)) continue;
            try { candidates.AddRange(EventTreasureScanner.Scan(path).Candidates); }
            catch (Exception ex) when (ex is not OutOfMemoryException) { failures++; }
        }
        return FromReferences(catalog.Records, candidates, failures);
    }

    public static RewardEquipmentLocations FromReferences(IEnumerable<TreasureRecord> records,
        IEnumerable<EventTreasureCandidate> candidates, int failedEvents = 0)
    {
        var rewards = records.Where(r => r.Kind == TreasureKind.Equipment).ToDictionary(r => r.Id, r => (int)r.Type);
        var maps = new Dictionary<int, HashSet<string>>();
        foreach (var candidate in candidates)
        foreach (int treasure in candidate.TreasureIds)
        {
            // Test areas are not useful locations in the player-facing reward note.
            if (candidate.FieldId.StartsWith("test", StringComparison.OrdinalIgnoreCase) ||
                !rewards.TryGetValue(treasure, out int reward) || candidate.FieldId.Length != 6) continue;
            if (!maps.TryGetValue(reward, out var fields)) maps[reward] = fields = new(StringComparer.OrdinalIgnoreCase);
            fields.Add(candidate.FieldId);
        }
        return new(maps.ToDictionary(pair => pair.Key, pair => pair.Value.OrderBy(s => s, StringComparer.OrdinalIgnoreCase).ToArray()), failedEvents);
    }
}
