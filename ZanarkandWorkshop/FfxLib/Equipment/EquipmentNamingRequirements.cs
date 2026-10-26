using System;
using System.Linq;

namespace FFXProjectEditor.FfxLib.Equipment;

/// <summary>Core conditions for each row selected by EquipmentNameRules, before priority exclusions.</summary>
public static class EquipmentNamingRequirements
{
    public const string PriorityNote = "These are core requirements. Higher-priority abilities, combinations, or special flags can select another name entry. Renaming an entry or changing its model does not change these rules.";

    public static string Describe(int row, Func<ushort, string> abilityName)
    {
        string Name(int id) => abilityName((ushort)(0x8000 | id));
        string All(params int[] ids) => "Requires all of:\n" + string.Join("\n", ids.Select(id => "• " + Name(id)));
        string Any(params int[] ids) => "Requires one of:\n" + string.Join("\n", ids.Select(id => "• " + Name(id)));
        string Count(int count, params int[] ids) => $"Requires at least {count} of these abilities:\n" + string.Join("\n", ids.Select(id => "• " + Name(id)));
        string Both(int[] first, int[] second) => "Requires at least one from each group:\n" +
            string.Join("\n", new[] { first, second }.Select((ids, i) => $"Group {i + 1}: " + string.Join(" OR ", ids.Select(Name))));
        string Elements(int[] ids) => "Requires protection for at least two different elements:\n" +
            string.Join("\n", ids.Select(id => "• " + Name(id) + " OR " + Name(id - 1)));
        int[] strikes = [46, 54, 58, 62, 66, 70, 74];
        int[] proofs = [48, 52, 56, 60, 64, 68, 72, 76, 78, 80, 82];
        int[] elements = [30, 34, 38, 42];
        int[] strength = [98, 99, 100, 101], magic = [102, 103, 104, 105];
        int[] defense = [106, 107, 108, 109], magicDefense = [110, 111, 112, 113];
        int[] hp = [114, 115, 116, 117], mp = [118, 119, 120, 121];
        int[] sos = [89, 90, 91, 92, 93, 94, 95, 96, 97];
        return row switch
        {
            0x00 => "Requires the Celestial weapon flag. No auto ability is required.",
            0x01 => "Requires the Brotherhood weapon flag, with the Celestial flag off. No auto ability is required.",
            0x02 => All(122),
            0x03 => All(elements),
            0x04 => All(25),
            0x05 => All(15, 19, 17),
            0x06 => All(15, 17),
            0x07 => All(14, 18),
            0x08 => All(15), 0x09 => All(14), 0x0a => All(19), 0x0b => All(18),
            0x0c => All(17), 0x0d => All(16), 0x0f => All(13),
            0x10 => Count(4, strikes),
            0x13 => All(strength), 0x14 => All(magic),
            0x15 => All(6) + "\n\n" + Count(3, magic),
            0x16 => All(12), 0x17 => All(26),
            0x18 => Count(3, elements),
            0x19 => Count(3, strikes) + "\n\nA fourth ability from this group selects another entry. Zombiestrike does not count toward this group.",
            0x1a => All(5) + "\n\n" + Any(3, 4),
            0x1b => Any(3, 4) + "\n\nMagic Counter selects the combined counter entry instead.",
            0x1c => All(124), 0x1d => All(125), 0x1e => All(126), 0x1f => All(127),
            0x20 => All(5), 0x21 => All(6), 0x22 => All(7), 0x23 => All(1), 0x24 => All(2),
            0x25 => All(46), 0x26 => All(74), 0x27 => All(54), 0x28 => All(58),
            0x29 => All(62), 0x2a => All(66), 0x2b => All(70),
            0x2c => Count(3, strength), 0x2d => Count(3, magic), 0x2e => Count(2, elements),
            // Strike variants are already intercepted by earlier single-strike rules.
            0x2f => Count(2, 47, 55, 59, 63, 67, 71, 75),
            0x30 => All(47), 0x31 => All(75), 0x32 => All(55), 0x33 => All(59),
            0x34 => All(63), 0x35 => All(67), 0x36 => All(71), 0x37 => All(0),
            0x38 => All(30), 0x39 => All(34), 0x3a => All(38), 0x3b => All(42),
            0x3c => "Requires four ability slots. No specific auto ability is required.",
            0x3d => Both(strength, magic) + "\n\nRequires fewer than four ability slots.",
            0x3e => "Requires two or three ability slots. No specific auto ability is required.",
            0x3f => Any(104, 105) + "\n\nRequires zero or one ability slot.",
            0x40 => Any(100, 101) + "\n\nRequires zero or one ability slot.",
            0x41 => All(103) + "\n\nRequires zero or one ability slot.",
            0x42 => All(102) + "\n\nRequires zero or one ability slot.",
            0x43 => All(99) + "\n\nRequires zero or one ability slot.",
            0x44 => All(98) + "\n\nRequires zero or one ability slot.",
            0x45 => All(11) + "\n\nRequires zero or one ability slot.",
            0x46 => "Fallback for weapons with zero or one ability slot when no earlier naming rule matches. No specific auto ability is required.",
            0x4a => All(23, 24), 0x4b => All(23), 0x4c => All(24),
            0x4d => All(33, 37, 41, 45), 0x4e => All(32, 36, 40, 44),
            0x4f => All(84, 85, 87, 88), 0x50 => All(8, 9, 10), 0x51 => All(8, 9),
            0x52 => Count(4, proofs),
            0x53 => All(defense), 0x54 => All(magicDefense), 0x55 => All(hp), 0x56 => All(mp),
            0x57 => All(22), 0x58 => All(21), 0x59 => All(27, 28),
            0x5a => Count(3, 84, 85, 86, 87, 88),
            0x5b => Count(3, 33, 37, 41, 45),
            0x5c => All(27), 0x5d => All(28), 0x5e => All(10), 0x5f => All(9),
            0x60 => All(94, 95, 96, 97), 0x61 => Count(4, sos),
            0x62 => Count(3, proofs), 0x63 => All(29), 0x64 => All(8),
            0x65 => Count(3, 32, 36, 40, 44), 0x66 => Count(3, sos),
            0x67 => Count(2, 84, 85, 86, 87, 88), 0x68 => Count(2, sos),
            0x69 => Any(87, 92), 0x6a => Any(86, 91), 0x6b => Any(88, 93),
            0x6c => Any(84, 89), 0x6d => Any(85, 90), 0x6e => All(7),
            0x6f => Count(3, defense), 0x70 => Count(3, magicDefense),
            0x71 => Count(3, hp), 0x72 => Count(3, mp),
            0x73 => Elements([33, 37, 41, 45]),
            0x74 => Count(2, proofs),
            0x75 => All(33), 0x76 => All(37), 0x77 => All(41), 0x78 => All(45),
            0x79 => Any(82, 83), 0x7a => Any(78, 79), 0x7b => Any(80, 81),
            0x7c => Any(76, 77), 0x7d => Any(48, 49), 0x7e => Any(52, 53),
            0x7f => Any(56, 57), 0x80 => Any(60, 61), 0x81 => Any(64, 65),
            0x82 => Any(68, 69), 0x83 => Any(72, 73),
            0x84 => Any(32, 31), 0x85 => Any(36, 35), 0x86 => Any(40, 39), 0x87 => Any(44, 43),
            0x88 => All(94), 0x89 => All(97), 0x8a => All(96), 0x8b => All(95),
            0x8c => Count(4, hp.Concat(mp).ToArray()),
            0x8d => "Requires four ability slots. No specific auto ability is required.",
            0x8e => Both(defense, magicDefense) + "\n\nRequires fewer than four ability slots.",
            0x8f => Count(2, defense) + "\n\nRequires fewer than four ability slots.",
            0x90 => Count(2, magicDefense) + "\n\nRequires fewer than four ability slots.",
            0x91 => Count(2, hp) + "\n\nRequires fewer than four ability slots.",
            0x92 => Count(2, mp) + "\n\nRequires fewer than four ability slots.",
            0x93 => Any(108, 109) + "\n\nRequires fewer than four ability slots.",
            0x94 => Any(112, 113) + "\n\nRequires fewer than four ability slots.",
            0x95 => Any(120, 121) + "\n\nRequires fewer than four ability slots.",
            0x96 => Any(116, 117) + "\n\nRequires fewer than four ability slots.",
            0x97 => "Requires three ability slots. No specific auto ability is required.",
            0x98 => Any(106, 107) + "\n\nRequires fewer than three ability slots.",
            0x99 => Any(110, 111) + "\n\nRequires fewer than three ability slots.",
            0x9a => Any(118, 119) + "\n\nRequires fewer than three ability slots.",
            0x9b => Any(114, 115) + "\n\nRequires fewer than three ability slots.",
            0x9c => "Fallback for armor with two ability slots when no earlier naming rule matches. No specific auto ability is required.",
            0x9d => "Fallback for armor with zero or one ability slot when no earlier naming rule matches. No specific auto ability is required.",
            0x9e => All(128),
            _ => "No automatic selection rule was found for this name entry. It may be referenced directly by stored equipment or game scripts."
        };
    }
}
