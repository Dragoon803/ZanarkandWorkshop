using System;
using System.Collections.Generic;
using System.Linq;

namespace FFXProjectEditor.FfxLib.Character;

public static class StartingAbilityCatalog
{
    // PlySave.AbilityMap: command indices 0..95. Bit 33 is unused in Fahrenheit.
    public static IReadOnlyList<int> Commands { get; } = Array.AsReadOnly(Enumerable.Range(0, 96).Where(i => i != 33).ToArray());
    public static string Group(int command) => command switch
    {
        < 6 => "Basic Commands",
        >= 6 and <= 21 or >= 89 and <= 93 => "Skills",
        >= 43 and <= 64 => "White Magic",
        >= 65 and <= 83 => "Black Magic",
        >= 84 and <= 87 => "Aeon Commands",
        _ => "Specials"
    };
    // Party LimitAbilityMap bits correspond to command index minus 96.
    // Individually learned techniques, plus Valefor's alternative Overdrive.
    public static IReadOnlyList<int> Overdrives(int character) => character switch
    {
        0 => Array.AsReadOnly(new[] { 96, 97, 98, 99 }),
        2 => Array.AsReadOnly(new[] { 100, 101, 102, 103 }),
        3 => Array.AsReadOnly(Enumerable.Range(104, 12).ToArray()),
        4 => Array.AsReadOnly(new[] { 116, 117, 118, 119 }),
        8 => Array.AsReadOnly(new[] { 206, 205 }), // Energy Ray, Energy Blast (menu order, not bit order).
        _ => Array.Empty<int>()
    };
}
