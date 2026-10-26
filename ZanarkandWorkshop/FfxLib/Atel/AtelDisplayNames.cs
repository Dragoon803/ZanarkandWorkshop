using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace FFXProjectEditor.FfxLib.Atel;

// Presentation only: keep parser identifiers, operand roles and serialized values intact.
internal static class AtelDisplayNames
{
    private static readonly HashSet<string> Preserved = new(StringComparer.Ordinal)
    {
        "Actor:None", "Actor:Null", "PC_DUMMY", "PC_DUMMY2",
        "presentWithoutDthPtfSlpSil", "presentWithoutDthPtfSlpSilCnfBsk",
        "presentWithoutDthPtfSlpSilCnfBskYellowHp"
    };
    private static readonly HashSet<string> SpacedInternalNames = new(StringComparer.Ordinal)
    {
        "motion_run_speed_v0", "motion_run_speed", "motion_run_speed_return",
        "motion_attack_offset", "motion_weight", "motion_attack_height", "motion_width",
        "stat_attack_motion_frame", "stat_motion_type", "stat_motion_speed_normal",
        "stat_motion_speed_normal_start"
    };

    internal static string Words(string name)
    {
        var text = name.Replace('_', ' ');
        text = Regex.Replace(text, "([a-z0-9])([A-Z])", "$1 $2");
        text = Regex.Replace(text, "([A-Z])([A-Z][a-z])", "$1 $2");
        text = text.Replace("#", " #");
        return Regex.Replace(text, @"\b[a-z]", m => m.Value.ToUpperInvariant());
    }

    private static readonly IReadOnlyDictionary<string, string> Names = BuildNames();
    private static IReadOnlyDictionary<string, string> BuildNames()
    {
        var names = AtelStatProperties.Names.Values
            .Concat(AtelDecompiler.BattleProperties.Values)
            .Concat(AtelDecompiler.BattleCharacters.Values)
            .Concat(AtelDecompiler.MotionProperties.Values)
            .Concat(AtelDecompiler.CommandProperties.Values)
            .Append("NullReaction").Distinct();
        return names.Where(n => !n.StartsWith('?') && !n.Contains('?') &&
                !Preserved.Contains(n) && (!n.Contains('_') || SpacedInternalNames.Contains(n)))
            .ToDictionary(n => n, n => n == "MP0" ? "MP 0" : Words(n), StringComparer.Ordinal);
    }

    internal static string Identifier(string name) => Names.TryGetValue(name, out var display) ? display : name;

    internal static string Translation(string text) => UserText(Regex.Replace(text,
        @"(?<![\w?])[A-Za-z][A-Za-z0-9_]*(?:#[0-9]+|%)?(?![\w?])", m => Identifier(m.Value)));

    internal static string UserText(string text)
    {
        text = Regex.Replace(text, @"\bvariable\s*\[(?:0x)?([0-9A-Fa-f]+)\]", m => $"Variable [0x{m.Groups[1].Value.ToUpperInvariant().PadLeft(4, '0')}]", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"\[0x([0-9A-Fa-f]+)\]\s+Variable\b", m => $"Variable [0x{m.Groups[1].Value.ToUpperInvariant().PadLeft(4, '0')}]", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"\bp([0-9]+)(?==)", "Unknown P $1");
        text = Regex.Replace(text, @"\bstatement(s)?\b", m => char.IsUpper(m.Value[0]) ? "Line" + m.Groups[1].Value : "line" + m.Groups[1].Value, RegexOptions.IgnoreCase);
        return text.Replace("Battle Logic group", "Battle Logic line").Replace("entire group", "entire line");
    }

    internal static string Routine(string name) => name.Contains('?') || Regex.IsMatch(name, @"^(?:f[0-9A-F]+|t[0-9A-F]+p[0-9A-F]+)$") ? name : Words(name);

    internal static string Parameter(string name) => Regex.IsMatch(name, @"^[pP][0-9]+$")
        ? "Unknown P " + name[1..] : name == "unknown" ? "Unknown Parameter" : name;

    internal static string Field(string role) => role switch
    {
        "Variable assignment" => "Store in Variable",
        "Variable read" => "Read from Variable",
        "Assigned value" => "Value to Store",
        "Selector" => "Selection Method",
        "Random range" => "Max Range Value",
        "Group" => "Search Group",
        _ => role
    };

    internal const string RandomRangeNote = "Random values range from 0 through the Max Range Value.";
}
