using System;

namespace FFXProjectEditor.FfxLib.Shop;

// Standard purchase formula; an estimate until validated against the running game.
// Source and limits are documented in docs/SHOP_EDITOR.md.
internal static class ShopPricePreview
{
    internal static ulong? EquipmentBase(int slots, uint[] abilities, Func<int, uint?> price)
    {
        if (slots is < 1 or > 4 || abilities.Length != 4) return null;
        ulong sum = 50;
        int used = 0;
        for (int i = 0; i < abilities.Length; i++)
        {
            uint ability = abilities[i];
            if (ability is 0 or 255) continue;
            if (i >= slots || (ability & 0xF000) != 0x8000) return null;
            uint? value = price((int)(ability & 0xFFF));
            if (!value.HasValue) return null;
            sum += value.Value;
            used++;
        }
        if (used == 0) return slots switch { 1 => 50UL, 2 => 115UL, 3 => 450UL, _ => 100000UL };
        int twiceMultiplier = slots switch { 1 => 2, 2 => 3, 3 => used == 1 ? 9 : 6,
            _ => used == 1 ? 30 : used == 2 ? 15 : 10 };
        return sum * (ulong)twiceMultiplier / 2;
    }
}
