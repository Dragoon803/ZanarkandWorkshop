namespace FFXProjectEditor.FfxLib.Character;

// Offsets within the 22-byte weapon.bin record. Unknown byte +7 and unknown flag bits are preserved.
public enum StartingGearField
{
    NameId = 0, Exists = 2, Owner = 4, Type = 5, EquippedBy = 6,
    DamageFormula = 8, Power = 9, CriticalBonus = 10, Slots = 11, ModelId = 12,
    Ability1 = 14, Ability2 = 16, Ability3 = 18, Ability4 = 20
}
