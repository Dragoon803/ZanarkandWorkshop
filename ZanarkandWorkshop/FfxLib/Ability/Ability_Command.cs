using FFXProjectEditor.FfxLib.Common;
using FFXProjectEditor.FfxLib.Dictionaries;
using FFXProjectEditor.Utils;
using FFXProjectEditor.Utils.Encoding;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xe.BinaryMapper;
using static FFXProjectEditor.FfxLib.Ability.Ability_Structs;

namespace FFXProjectEditor.FfxLib.Ability
{
    /*
     * Fahrenheit layout:
     * - Command: 0x5C bytes
     * - PCommandData: 0x04 bytes
     * - command.bin/item.bin records: 0x60 bytes (Command + PCommandData)
     * - monmagic records: Command only
     *
     * flags_misc is the uint beginning at Command offset 0x1C. The four
     * byte-sized enums below map to its bits 0-7, 8-15, 16-23, and 24-31.
     */
    public class Ability_Command
    {
        [Data] public short Anim1Id { get; set; }
        [Data] public short Anim2Id { get; set; }
        [Data] public byte IconId { get; set; }
        [Data] public byte CasterAnimId { get; set; }
        [Data] public MenuFlags MenuFlgs { get; set; }
        [Data] public byte SubSubMenuCategorization { get; set; }
        [Data] public byte SubMenuCategorization { get; set; }
        [Data] public Character_Enum CharacterUser { get; set; }
        [Data] public TargetFlags TargetFlgs { get; set; }
        [Data] public UsageFlags UsageFlgs { get; set; }
        [Data] public Misc1Flags Misc1Flgs { get; set; }
        [Data] public Misc2Flags Misc2Flgs { get; set; }
        [Data] public Misc3Flags Misc3Flgs { get; set; }
        [Data] public Misc4Flags Misc4Flgs { get; set; }
        [Data] public DamageFlags DamageFlgs { get; set; }
        [Data] public bool StealGil { get; set; }
        [Data] public PreviewFlags PreviewFlgs { get; set; }
        [Data] public DamageTypeFlags DamageTypeFlgs { get; set; }
        [Data] public byte MoveRank { get; set; }
        [Data] public byte CostMp { get; set; }
        [Data] public byte CostOverdrive { get; set; }
        [Data] public byte AttackCritBonus { get; set; }
        [Data] public DamageFormula_Enum DamageFormula { get; set; }
        [Data] public byte AttackAccuracy { get; set; }
        [Data] public byte AttackPower { get; set; }
        [Data] public byte HitCount { get; set; }
        [Data] public byte ShatterChance { get; set; }
        [Data] public ElementFlags ElementFlgs { get; set; }
        [Data] public StatusByteList StatusChance { get; set; }
        [Data] public StatusDurationByteList StatusDuration { get; set; }
        [Data] public StatusFlags StatusFlgs { get; set; }
        [Data] public StatBuffFlags StatBuffFlgs { get; set; }
        [Data] public byte OverdriveCategory { get; set; }
        [Data] public byte StatBuffValue { get; set; }
        [Data] public SpecialBuffFlags SpecialBuffFlgs { get; set; }
        public ExtraCommandInfo ExtraInfo { get; set; }
        public byte[] NameScriptBytes { get; set; }
        public byte[] UnusedText1ScriptBytes { get; set; }
        public byte[] DescriptionScriptBytes { get; set; }
        public byte[] UnusedText2ScriptBytes { get; set; }
        // Text ids kept to keep the original data. Ideally this would be calculated.
        public ushort NameScriptId { get; set; }
        public ushort UnusedText1ScriptId { get; set; }
        public ushort DescriptionScriptId { get; set; }
        public ushort UnusedText2ScriptId { get; set; }


        [Flags]
        public enum MenuFlags : byte
        {
            TopLevelInMenu = 1 << 0,
            CategoryF4     = 1 << 3,
            OpensSubMenu   = 1 << 4,
        }
        public bool FlagMenuMainMenu
        {
            get => BitFlag_Util.IsFlagSet(MenuFlgs, MenuFlags.TopLevelInMenu);
            set => MenuFlgs = BitFlag_Util.SetFlag(MenuFlgs, MenuFlags.TopLevelInMenu, value);
        }
        public bool FlagMenuCategoryF4
        {
            get => BitFlag_Util.IsFlagSet(MenuFlgs, MenuFlags.CategoryF4);
            set => MenuFlgs = BitFlag_Util.SetFlag(MenuFlgs, MenuFlags.CategoryF4, value);
        }
        public bool FlagMenuOpensSubMenu
        {
            get => BitFlag_Util.IsFlagSet(MenuFlgs, MenuFlags.OpensSubMenu);
            set => MenuFlgs = BitFlag_Util.SetFlag(MenuFlgs, MenuFlags.OpensSubMenu, value);
        }

        [Flags]
        public enum TargetFlags : byte
        {
            Enabled     = 1 << 0,
            Enemies     = 1 << 1,
            Multi       = 1 << 2,
            SelfOnly    = 1 << 3,
            UnkF5       = 1 << 4,
            EitherTeam  = 1 << 5,
            Dead        = 1 << 6,
            UnkF8       = 1 << 7,
        }
        public bool FlagTargetEnabled
        {
            get => BitFlag_Util.IsFlagSet(TargetFlgs, TargetFlags.Enabled);
            set => TargetFlgs = BitFlag_Util.SetFlag(TargetFlgs, TargetFlags.Enabled, value);
        }
        public bool FlagTargetEnemies
        {
            get => BitFlag_Util.IsFlagSet(TargetFlgs, TargetFlags.Enemies);
            set => TargetFlgs = BitFlag_Util.SetFlag(TargetFlgs, TargetFlags.Enemies, value);
        }
        public bool FlagTargetMulti
        {
            get => BitFlag_Util.IsFlagSet(TargetFlgs, TargetFlags.Multi);
            set => TargetFlgs = BitFlag_Util.SetFlag(TargetFlgs, TargetFlags.Multi, value);
        }
        public bool FlagTargetSelfOnly
        {
            get => BitFlag_Util.IsFlagSet(TargetFlgs, TargetFlags.SelfOnly);
            set => TargetFlgs = BitFlag_Util.SetFlag(TargetFlgs, TargetFlags.SelfOnly, value);
        }
        public bool FlagTargetUnkF5
        {
            get => BitFlag_Util.IsFlagSet(TargetFlgs, TargetFlags.UnkF5);
            set => TargetFlgs = BitFlag_Util.SetFlag(TargetFlgs, TargetFlags.UnkF5, value);
        }
        public bool FlagTargetEitherTeam
        {
            get => BitFlag_Util.IsFlagSet(TargetFlgs, TargetFlags.EitherTeam);
            set => TargetFlgs = BitFlag_Util.SetFlag(TargetFlgs, TargetFlags.EitherTeam, value);
        }
        public bool FlagTargetDead
        {
            get => BitFlag_Util.IsFlagSet(TargetFlgs, TargetFlags.Dead);
            set => TargetFlgs = BitFlag_Util.SetFlag(TargetFlgs, TargetFlags.Dead, value);
        }
        public bool FlagTargetUnkF8
        {
            get => BitFlag_Util.IsFlagSet(TargetFlgs, TargetFlags.UnkF8);
            set => TargetFlgs = BitFlag_Util.SetFlag(TargetFlgs, TargetFlags.UnkF8, value);
        }

        [Flags]
        public enum UsageFlags : byte
        {
            LongRange  = 1 << 0,
            UnkF2      = 1 << 1,
            UsesCursor = 1 << 2,
        }
        public bool FlagUsageLongRange
        {
            get => BitFlag_Util.IsFlagSet(UsageFlgs, UsageFlags.LongRange);
            set => UsageFlgs = BitFlag_Util.SetFlag(UsageFlgs, UsageFlags.LongRange, value);
        }
        public bool FlagUsageUnkF2
        {
            get => BitFlag_Util.IsFlagSet(UsageFlgs, UsageFlags.UnkF2);
            set => UsageFlgs = BitFlag_Util.SetFlag(UsageFlgs, UsageFlags.UnkF2, value);
        }
        public bool FlagUsageUsesCursor
        {
            get => BitFlag_Util.IsFlagSet(UsageFlgs, UsageFlags.UsesCursor);
            set => UsageFlgs = BitFlag_Util.SetFlag(UsageFlgs, UsageFlags.UsesCursor, value);
        }

        [Flags]
        public enum Misc1Flags : byte
        {
            UseOutsideCombat    = 1 << 0,
            UseInCombat         = 1 << 1,
            DisplayMoveName     = 1 << 2,
            AffectedByDarkness  = 1 << 6,
            AffectedByReflect   = 1 << 7,
        }
        public bool FlagMisc1UseOutsideCombat
        {
            get => BitFlag_Util.IsFlagSet(Misc1Flgs, Misc1Flags.UseOutsideCombat);
            set => Misc1Flgs = BitFlag_Util.SetFlag(Misc1Flgs, Misc1Flags.UseOutsideCombat, value);
        }
        public bool FlagMisc1UseInCombat
        {
            get => BitFlag_Util.IsFlagSet(Misc1Flgs, Misc1Flags.UseInCombat);
            set => Misc1Flgs = BitFlag_Util.SetFlag(Misc1Flgs, Misc1Flags.UseInCombat, value);
        }
        public bool FlagMisc1DisplayMoveName
        {
            get => BitFlag_Util.IsFlagSet(Misc1Flgs, Misc1Flags.DisplayMoveName);
            set => Misc1Flgs = BitFlag_Util.SetFlag(Misc1Flgs, Misc1Flags.DisplayMoveName, value);
        }
        public bool FlagMisc1AffectedByDarkness
        {
            get => BitFlag_Util.IsFlagSet(Misc1Flgs, Misc1Flags.AffectedByDarkness);
            set => Misc1Flgs = BitFlag_Util.SetFlag(Misc1Flgs, Misc1Flags.AffectedByDarkness, value);
        }
        public bool FlagMisc1AffectedByReflect
        {
            get => BitFlag_Util.IsFlagSet(Misc1Flgs, Misc1Flags.AffectedByReflect);
            set => Misc1Flgs = BitFlag_Util.SetFlag(Misc1Flgs, Misc1Flags.AffectedByReflect, value);
        }
        public HitCalcType FlagMisc1HitCalcType
        {
            get => (HitCalcType) (((byte)Misc1Flgs >> 3) & 0b00000111);
            set
            {
                byte valueIn = (byte)((byte)value & 0b00000111);
                byte finalValue = (byte)Misc1Flgs;
                finalValue &= 0b11000111;
                finalValue |= (byte)(valueIn << 3);
                Misc1Flgs = (Misc1Flags)finalValue;
            }
        }
        public enum HitCalcType : byte
        {
            Always           = 0,
            AttackAccuracy   = 1,
            AttackAccuracy_2 = 2,
            Accuracy         = 3,
            Accuracy_2       = 4,
            Accuracy25       = 5,
            Accuracy15       = 6,
            Accuracy05       = 7,
        }

        [Flags]
        public enum Misc2Flags : byte
        {
            AbsorbDamage    = 1 << 0,
            StealItem       = 1 << 1,
            MenuUse         = 1 << 2, // Fahrenheit: is_in_use_menu (flags_misc bit 10)
            MenuRight       = 1 << 3, // Fahrenheit: is_in_sub_menu (flags_misc bit 11)
            MenuLeft        = 1 << 4, // Fahrenheit: is_in_trigger_menu (flags_misc bit 12)
            DelayS          = 1 << 5,
            DelayL          = 1 << 6,
            RandomTargets   = 1 << 7,
        }
        public bool FlagMisc2AbsorbDamage
        {
            get => BitFlag_Util.IsFlagSet(Misc2Flgs, Misc2Flags.AbsorbDamage);
            set => Misc2Flgs = BitFlag_Util.SetFlag(Misc2Flgs, Misc2Flags.AbsorbDamage, value);
        }
        public bool FlagMisc2StealItem
        {
            get => BitFlag_Util.IsFlagSet(Misc2Flgs, Misc2Flags.StealItem);
            set => Misc2Flgs = BitFlag_Util.SetFlag(Misc2Flgs, Misc2Flags.StealItem, value);
        }
        public bool FlagMisc2MenuUse
        {
            get => BitFlag_Util.IsFlagSet(Misc2Flgs, Misc2Flags.MenuUse);
            set => Misc2Flgs = BitFlag_Util.SetFlag(Misc2Flgs, Misc2Flags.MenuUse, value);
        }
        public bool FlagMisc2MenuRight
        {
            get => BitFlag_Util.IsFlagSet(Misc2Flgs, Misc2Flags.MenuRight);
            set => Misc2Flgs = BitFlag_Util.SetFlag(Misc2Flgs, Misc2Flags.MenuRight, value);
        }
        public bool FlagMisc2MenuLeft
        {
            get => BitFlag_Util.IsFlagSet(Misc2Flgs, Misc2Flags.MenuLeft);
            set => Misc2Flgs = BitFlag_Util.SetFlag(Misc2Flgs, Misc2Flags.MenuLeft, value);
        }
        public bool FlagMisc2DelayS
        {
            get => BitFlag_Util.IsFlagSet(Misc2Flgs, Misc2Flags.DelayS);
            set => Misc2Flgs = BitFlag_Util.SetFlag(Misc2Flgs, Misc2Flags.DelayS, value);
        }
        public bool FlagMisc2DelayL
        {
            get => BitFlag_Util.IsFlagSet(Misc2Flgs, Misc2Flags.DelayL);
            set => Misc2Flgs = BitFlag_Util.SetFlag(Misc2Flgs, Misc2Flags.DelayL, value);
        }
        public bool FlagMisc2RandomTargets
        {
            get => BitFlag_Util.IsFlagSet(Misc2Flgs, Misc2Flags.RandomTargets);
            set => Misc2Flgs = BitFlag_Util.SetFlag(Misc2Flgs, Misc2Flags.RandomTargets, value);
        }

        [Flags]
        public enum Misc3Flags : byte
        {
            Piercing            = 1 << 0,
            AffectedBySilence   = 1 << 1,
            UseWeaponProps      = 1 << 2,
            TriggerCommand      = 1 << 3,
            CastAnimS           = 1 << 4,
            CastAnimL           = 1 << 5,
            DestroyCaster       = 1 << 6,
            MissToAlive         = 1 << 7,
        }
        public bool FlagMisc3Piercing
        {
            get => BitFlag_Util.IsFlagSet(Misc3Flgs, Misc3Flags.Piercing);
            set => Misc3Flgs = BitFlag_Util.SetFlag(Misc3Flgs, Misc3Flags.Piercing, value);
        }
        public bool FlagMisc3AffectedBySilence
        {
            get => BitFlag_Util.IsFlagSet(Misc3Flgs, Misc3Flags.AffectedBySilence);
            set => Misc3Flgs = BitFlag_Util.SetFlag(Misc3Flgs, Misc3Flags.AffectedBySilence, value);
        }
        public bool FlagMisc3UseWeaponProps
        {
            get => BitFlag_Util.IsFlagSet(Misc3Flgs, Misc3Flags.UseWeaponProps);
            set => Misc3Flgs = BitFlag_Util.SetFlag(Misc3Flgs, Misc3Flags.UseWeaponProps, value);
        }
        public bool FlagMisc3TriggerCommand
        {
            get => BitFlag_Util.IsFlagSet(Misc3Flgs, Misc3Flags.TriggerCommand);
            set => Misc3Flgs = BitFlag_Util.SetFlag(Misc3Flgs, Misc3Flags.TriggerCommand, value);
        }
        public bool FlagMisc3CastAnimS
        {
            get => BitFlag_Util.IsFlagSet(Misc3Flgs, Misc3Flags.CastAnimS);
            set => Misc3Flgs = BitFlag_Util.SetFlag(Misc3Flgs, Misc3Flags.CastAnimS, value);
        }
        public bool FlagMisc3CastAnimL
        {
            get => BitFlag_Util.IsFlagSet(Misc3Flgs, Misc3Flags.CastAnimL);
            set => Misc3Flgs = BitFlag_Util.SetFlag(Misc3Flgs, Misc3Flags.CastAnimL, value);
        }
        public bool FlagMisc3DestroyCaster
        {
            get => BitFlag_Util.IsFlagSet(Misc3Flgs, Misc3Flags.DestroyCaster);
            set => Misc3Flgs = BitFlag_Util.SetFlag(Misc3Flgs, Misc3Flags.DestroyCaster, value);
        }
        public bool FlagMisc3MissToAlive
        {
            get => BitFlag_Util.IsFlagSet(Misc3Flgs, Misc3Flags.MissToAlive);
            set => Misc3Flgs = BitFlag_Util.SetFlag(Misc3Flgs, Misc3Flags.MissToAlive, value);
        }

        [Flags]
        public enum Misc4Flags : byte
        {
            ChargeWarriorHealer = 1 << 0,
            EmptyOverdrive      = 1 << 1,
            ShowSpellcastAura   = 1 << 2,
            RunOffScreen        = 1 << 3,
            CopycatEnabled      = 1 << 4,
            AnimationF6         = 1 << 5,
            AeonOverdrive       = 1 << 6,
            Bribe               = 1 << 7,
        }
        public bool FlagMisc4ChargeWarriorHealer
        {
            get => BitFlag_Util.IsFlagSet(Misc4Flgs, Misc4Flags.ChargeWarriorHealer);
            set => Misc4Flgs = BitFlag_Util.SetFlag(Misc4Flgs, Misc4Flags.ChargeWarriorHealer, value);
        }
        public bool FlagMisc4EmptyOverdrive
        {
            get => BitFlag_Util.IsFlagSet(Misc4Flgs, Misc4Flags.EmptyOverdrive);
            set => Misc4Flgs = BitFlag_Util.SetFlag(Misc4Flgs, Misc4Flags.EmptyOverdrive, value);
        }
        public bool FlagMisc4ShowSpellcastAura
        {
            get => BitFlag_Util.IsFlagSet(Misc4Flgs, Misc4Flags.ShowSpellcastAura);
            set => Misc4Flgs = BitFlag_Util.SetFlag(Misc4Flgs, Misc4Flags.ShowSpellcastAura, value);
        }
        public bool FlagMisc4RunOffScreen
        {
            get => BitFlag_Util.IsFlagSet(Misc4Flgs, Misc4Flags.RunOffScreen);
            set => Misc4Flgs = BitFlag_Util.SetFlag(Misc4Flgs, Misc4Flags.RunOffScreen, value);
        }
        public bool FlagMisc4CopycatEnabled
        {
            get => BitFlag_Util.IsFlagSet(Misc4Flgs, Misc4Flags.CopycatEnabled);
            set => Misc4Flgs = BitFlag_Util.SetFlag(Misc4Flgs, Misc4Flags.CopycatEnabled, value);
        }
        public bool FlagMisc4AnimationF6
        {
            get => BitFlag_Util.IsFlagSet(Misc4Flgs, Misc4Flags.AnimationF6);
            set => Misc4Flgs = BitFlag_Util.SetFlag(Misc4Flgs, Misc4Flags.AnimationF6, value);
        }
        public bool FlagMisc4AeonOverdrive
        {
            get => BitFlag_Util.IsFlagSet(Misc4Flgs, Misc4Flags.AeonOverdrive);
            set => Misc4Flgs = BitFlag_Util.SetFlag(Misc4Flgs, Misc4Flags.AeonOverdrive, value);
        }
        public bool FlagMisc4Bribe
        {
            get => BitFlag_Util.IsFlagSet(Misc4Flgs, Misc4Flags.Bribe);
            set => Misc4Flgs = BitFlag_Util.SetFlag(Misc4Flgs, Misc4Flags.Bribe, value);
        }

        [Flags]
        public enum DamageFlags : byte
        {
            Physical                = 1 << 0,
            Magical                 = 1 << 1,
            CanCrit                 = 1 << 2,
            GearCritBonus           = 1 << 3,
            Heals                   = 1 << 4,
            CleansesStatuses        = 1 << 5,
            SupressBreakDamageLimit = 1 << 6,
            BreaksDamageLimit       = 1 << 7,
        }
        public bool FlagDamagePhysical
        {
            get => BitFlag_Util.IsFlagSet(DamageFlgs, DamageFlags.Physical);
            set => DamageFlgs = BitFlag_Util.SetFlag(DamageFlgs, DamageFlags.Physical, value);
        }
        public bool FlagDamageMagical
        {
            get => BitFlag_Util.IsFlagSet(DamageFlgs, DamageFlags.Magical);
            set => DamageFlgs = BitFlag_Util.SetFlag(DamageFlgs, DamageFlags.Magical, value);
        }
        public bool FlagDamageCanCrit
        {
            get => BitFlag_Util.IsFlagSet(DamageFlgs, DamageFlags.CanCrit);
            set => DamageFlgs = BitFlag_Util.SetFlag(DamageFlgs, DamageFlags.CanCrit, value);
        }
        public bool FlagDamageGearCritBonus
        {
            get => BitFlag_Util.IsFlagSet(DamageFlgs, DamageFlags.GearCritBonus);
            set => DamageFlgs = BitFlag_Util.SetFlag(DamageFlgs, DamageFlags.GearCritBonus, value);
        }
        public bool FlagDamageHeals
        {
            get => BitFlag_Util.IsFlagSet(DamageFlgs, DamageFlags.Heals);
            set => DamageFlgs = BitFlag_Util.SetFlag(DamageFlgs, DamageFlags.Heals, value);
        }
        public bool FlagDamageCleansesStatuses
        {
            get => BitFlag_Util.IsFlagSet(DamageFlgs, DamageFlags.CleansesStatuses);
            set => DamageFlgs = BitFlag_Util.SetFlag(DamageFlgs, DamageFlags.CleansesStatuses, value);
        }
        public bool FlagDamageSupressBreakDamageLimit
        {
            get => BitFlag_Util.IsFlagSet(DamageFlgs, DamageFlags.SupressBreakDamageLimit);
            set => DamageFlgs = BitFlag_Util.SetFlag(DamageFlgs, DamageFlags.SupressBreakDamageLimit, value);
        }
        public bool FlagDamageBreaksDamageLimit
        {
            get => BitFlag_Util.IsFlagSet(DamageFlgs, DamageFlags.BreaksDamageLimit);
            set => DamageFlgs = BitFlag_Util.SetFlag(DamageFlgs, DamageFlags.BreaksDamageLimit, value);
        }

        [Flags]
        public enum PreviewFlags : byte
        {
            Active          = 1 << 0,
            HealMp          = 1 << 1,
            HealStatuses    = 1 << 2,
            IsMap           = 1 << 3,
            IsRenameCard    = 1 << 4,
            IsSphere        = 1 << 5,
            HealHp          = 1 << 6,
            IsRenameCard2   = 1 << 7,
        }
        public bool FlagPreviewActive
        {
            get => BitFlag_Util.IsFlagSet(PreviewFlgs, PreviewFlags.Active);
            set => PreviewFlgs = BitFlag_Util.SetFlag(PreviewFlgs, PreviewFlags.Active, value);
        }
        public bool FlagPreviewHealMp
        {
            get => BitFlag_Util.IsFlagSet(PreviewFlgs, PreviewFlags.HealMp);
            set => PreviewFlgs = BitFlag_Util.SetFlag(PreviewFlgs, PreviewFlags.HealMp, value);
        }
        public bool FlagPreviewHealStatuses
        {
            get => BitFlag_Util.IsFlagSet(PreviewFlgs, PreviewFlags.HealStatuses);
            set => PreviewFlgs = BitFlag_Util.SetFlag(PreviewFlgs, PreviewFlags.HealStatuses, value);
        }
        public bool FlagPreviewIsMap
        {
            get => BitFlag_Util.IsFlagSet(PreviewFlgs, PreviewFlags.IsMap);
            set => PreviewFlgs = BitFlag_Util.SetFlag(PreviewFlgs, PreviewFlags.IsMap, value);
        }
        public bool FlagPreviewIsRenameCard
        {
            get => BitFlag_Util.IsFlagSet(PreviewFlgs, PreviewFlags.IsRenameCard);
            set => PreviewFlgs = BitFlag_Util.SetFlag(PreviewFlgs, PreviewFlags.IsRenameCard, value);
        }
        public bool FlagPreviewIsSphere
        {
            get => BitFlag_Util.IsFlagSet(PreviewFlgs, PreviewFlags.IsSphere);
            set => PreviewFlgs = BitFlag_Util.SetFlag(PreviewFlgs, PreviewFlags.IsSphere, value);
        }
        public bool FlagPreviewHealHp
        {
            get => BitFlag_Util.IsFlagSet(PreviewFlgs, PreviewFlags.HealHp);
            set => PreviewFlgs = BitFlag_Util.SetFlag(PreviewFlgs, PreviewFlags.HealHp, value);
        }
        public bool FlagPreviewIsRenameCard2
        {
            get => BitFlag_Util.IsFlagSet(PreviewFlgs, PreviewFlags.IsRenameCard2);
            set => PreviewFlgs = BitFlag_Util.SetFlag(PreviewFlgs, PreviewFlags.IsRenameCard2, value);
        }

        [Flags]
        public enum StatusFlags : ushort
        {
            Scan            = 1 << 0,
            DistillPower    = 1 << 1,
            DistillMana     = 1 << 2,
            DistillSpeed    = 1 << 3,
            DistillMove     = 1 << 4,
            DistillAbility  = 1 << 5,
            Shield          = 1 << 6,
            Boost           = 1 << 7,
            Eject           = 1 << 8,
            AutoLife        = 1 << 9,
            Curse           = 1 << 10,
            Defend          = 1 << 11,
            Guard           = 1 << 12,
            Sentinel        = 1 << 13,
            Doom            = 1 << 14,
        }
        public bool FlagStatusScan
        {
            get => BitFlag_Util.IsFlagSet(StatusFlgs, StatusFlags.Scan);
            set => StatusFlgs = BitFlag_Util.SetFlag(StatusFlgs, StatusFlags.Scan, value);
        }
        public bool FlagStatusDistillPower
        {
            get => BitFlag_Util.IsFlagSet(StatusFlgs, StatusFlags.DistillPower);
            set => StatusFlgs = BitFlag_Util.SetFlag(StatusFlgs, StatusFlags.DistillPower, value);
        }
        public bool FlagStatusDistillMana
        {
            get => BitFlag_Util.IsFlagSet(StatusFlgs, StatusFlags.DistillMana);
            set => StatusFlgs = BitFlag_Util.SetFlag(StatusFlgs, StatusFlags.DistillMana, value);
        }
        public bool FlagStatusDistillSpeed
        {
            get => BitFlag_Util.IsFlagSet(StatusFlgs, StatusFlags.DistillSpeed);
            set => StatusFlgs = BitFlag_Util.SetFlag(StatusFlgs, StatusFlags.DistillSpeed, value);
        }
        public bool FlagStatusDistillMove
        {
            get => BitFlag_Util.IsFlagSet(StatusFlgs, StatusFlags.DistillMove);
            set => StatusFlgs = BitFlag_Util.SetFlag(StatusFlgs, StatusFlags.DistillMove, value);
        }
        public bool FlagStatusDistillAbility
        {
            get => BitFlag_Util.IsFlagSet(StatusFlgs, StatusFlags.DistillAbility);
            set => StatusFlgs = BitFlag_Util.SetFlag(StatusFlgs, StatusFlags.DistillAbility, value);
        }
        public bool FlagStatusShield
        {
            get => BitFlag_Util.IsFlagSet(StatusFlgs, StatusFlags.Shield);
            set => StatusFlgs = BitFlag_Util.SetFlag(StatusFlgs, StatusFlags.Shield, value);
        }
        public bool FlagStatusBoost
        {
            get => BitFlag_Util.IsFlagSet(StatusFlgs, StatusFlags.Boost);
            set => StatusFlgs = BitFlag_Util.SetFlag(StatusFlgs, StatusFlags.Boost, value);
        }
        public bool FlagStatusEject
        {
            get => BitFlag_Util.IsFlagSet(StatusFlgs, StatusFlags.Eject);
            set => StatusFlgs = BitFlag_Util.SetFlag(StatusFlgs, StatusFlags.Eject, value);
        }
        public bool FlagStatusAutoLife
        {
            get => BitFlag_Util.IsFlagSet(StatusFlgs, StatusFlags.AutoLife);
            set => StatusFlgs = BitFlag_Util.SetFlag(StatusFlgs, StatusFlags.AutoLife, value);
        }
        public bool FlagStatusCurse
        {
            get => BitFlag_Util.IsFlagSet(StatusFlgs, StatusFlags.Curse);
            set => StatusFlgs = BitFlag_Util.SetFlag(StatusFlgs, StatusFlags.Curse, value);
        }
        public bool FlagStatusDefend
        {
            get => BitFlag_Util.IsFlagSet(StatusFlgs, StatusFlags.Defend);
            set => StatusFlgs = BitFlag_Util.SetFlag(StatusFlgs, StatusFlags.Defend, value);
        }
        public bool FlagStatusGuard
        {
            get => BitFlag_Util.IsFlagSet(StatusFlgs, StatusFlags.Guard);
            set => StatusFlgs = BitFlag_Util.SetFlag(StatusFlgs, StatusFlags.Guard, value);
        }
        public bool FlagStatusSentinel
        {
            get => BitFlag_Util.IsFlagSet(StatusFlgs, StatusFlags.Sentinel);
            set => StatusFlgs = BitFlag_Util.SetFlag(StatusFlgs, StatusFlags.Sentinel, value);
        }
        public bool FlagStatusDoom
        {
            get => BitFlag_Util.IsFlagSet(StatusFlgs, StatusFlags.Doom);
            set => StatusFlgs = BitFlag_Util.SetFlag(StatusFlgs, StatusFlags.Doom, value);
        }

        [Flags]
        public enum StatBuffFlags : ushort
        {
            Cheer   = 1 << 0,
            Aim     = 1 << 1,
            Focus   = 1 << 2,
            Reflex  = 1 << 3,
            Luck    = 1 << 4,
            Jinx    = 1 << 5,
        }
        public bool FlagStatBuffCheer
        {
            get => BitFlag_Util.IsFlagSet(StatBuffFlgs, StatBuffFlags.Cheer);
            set => StatBuffFlgs = BitFlag_Util.SetFlag(StatBuffFlgs, StatBuffFlags.Cheer, value);
        }
        public bool FlagStatBuffAim
        {
            get => BitFlag_Util.IsFlagSet(StatBuffFlgs, StatBuffFlags.Aim);
            set => StatBuffFlgs = BitFlag_Util.SetFlag(StatBuffFlgs, StatBuffFlags.Aim, value);
        }
        public bool FlagStatBuffFocus
        {
            get => BitFlag_Util.IsFlagSet(StatBuffFlgs, StatBuffFlags.Focus);
            set => StatBuffFlgs = BitFlag_Util.SetFlag(StatBuffFlgs, StatBuffFlags.Focus, value);
        }
        public bool FlagStatBuffReflex
        {
            get => BitFlag_Util.IsFlagSet(StatBuffFlgs, StatBuffFlags.Reflex);
            set => StatBuffFlgs = BitFlag_Util.SetFlag(StatBuffFlgs, StatBuffFlags.Reflex, value);
        }
        public bool FlagStatBuffLuck
        {
            get => BitFlag_Util.IsFlagSet(StatBuffFlgs, StatBuffFlags.Luck);
            set => StatBuffFlgs = BitFlag_Util.SetFlag(StatBuffFlgs, StatBuffFlags.Luck, value);
        }
        public bool FlagStatBuffJinx
        {
            get => BitFlag_Util.IsFlagSet(StatBuffFlgs, StatBuffFlags.Jinx);
            set => StatBuffFlgs = BitFlag_Util.SetFlag(StatBuffFlgs, StatBuffFlags.Jinx, value);
        }

        [Flags]
        public enum SpecialBuffFlags : ushort
        {
            DoubleHp     = 1 << 0,
            DoubleMp     = 1 << 1,
            Spellspring  = 1 << 2,
            dmg_9999     = 1 << 3,
            AlwaysCrit   = 1 << 4,
            Overdrive150 = 1 << 5,
            Overdrive200 = 1 << 6,
        }
        public bool FlagSpecialBuffDoubleHp
        {
            get => BitFlag_Util.IsFlagSet(SpecialBuffFlgs, SpecialBuffFlags.DoubleHp);
            set => SpecialBuffFlgs = BitFlag_Util.SetFlag(SpecialBuffFlgs, SpecialBuffFlags.DoubleHp, value);
        }
        public bool FlagSpecialBuffDoubleMp
        {
            get => BitFlag_Util.IsFlagSet(SpecialBuffFlgs, SpecialBuffFlags.DoubleMp);
            set => SpecialBuffFlgs = BitFlag_Util.SetFlag(SpecialBuffFlgs, SpecialBuffFlags.DoubleMp, value);
        }
        public bool FlagSpecialBuffSpellspring
        {
            get => BitFlag_Util.IsFlagSet(SpecialBuffFlgs, SpecialBuffFlags.Spellspring);
            set => SpecialBuffFlgs = BitFlag_Util.SetFlag(SpecialBuffFlgs, SpecialBuffFlags.Spellspring, value);
        }
        public bool FlagSpecialBuffDmg9999
        {
            get => BitFlag_Util.IsFlagSet(SpecialBuffFlgs, SpecialBuffFlags.dmg_9999);
            set => SpecialBuffFlgs = BitFlag_Util.SetFlag(SpecialBuffFlgs, SpecialBuffFlags.dmg_9999, value);
        }
        public bool FlagSpecialBuffAlwaysCrit
        {
            get => BitFlag_Util.IsFlagSet(SpecialBuffFlgs, SpecialBuffFlags.AlwaysCrit);
            set => SpecialBuffFlgs = BitFlag_Util.SetFlag(SpecialBuffFlgs, SpecialBuffFlags.AlwaysCrit, value);
        }
        public bool FlagSpecialBuffOverdrive150
        {
            get => BitFlag_Util.IsFlagSet(SpecialBuffFlgs, SpecialBuffFlags.Overdrive150);
            set => SpecialBuffFlgs = BitFlag_Util.SetFlag(SpecialBuffFlgs, SpecialBuffFlags.Overdrive150, value);
        }
        public bool FlagSpecialBuffOverdrive200
        {
            get => BitFlag_Util.IsFlagSet(SpecialBuffFlgs, SpecialBuffFlags.Overdrive200);
            set => SpecialBuffFlgs = BitFlag_Util.SetFlag(SpecialBuffFlgs, SpecialBuffFlags.Overdrive200, value);
        }

        [Flags]
        public enum DamageTypeFlags : byte
        {
            Hp  = 1 << 0,
            Mp  = 1 << 1,
            Ctb = 1 << 2,
        }
        public bool FlagDamageTypeHp
        {
            get => BitFlag_Util.IsFlagSet(DamageTypeFlgs, DamageTypeFlags.Hp);
            set => DamageTypeFlgs = BitFlag_Util.SetFlag(DamageTypeFlgs, DamageTypeFlags.Hp, value);
        }
        public bool FlagDamageTypeMp
        {
            get => BitFlag_Util.IsFlagSet(DamageTypeFlgs, DamageTypeFlags.Mp);
            set => DamageTypeFlgs = BitFlag_Util.SetFlag(DamageTypeFlgs, DamageTypeFlags.Mp, value);
        }
        public bool FlagDamageTypeCtb
        {
            get => BitFlag_Util.IsFlagSet(DamageTypeFlgs, DamageTypeFlags.Ctb);
            set => DamageTypeFlgs = BitFlag_Util.SetFlag(DamageTypeFlgs, DamageTypeFlags.Ctb, value);
        }

        [Flags]
        public enum ElementFlags : byte
        {
            Fire        = 1 << 0,
            Blizzard    = 1 << 1,
            Thunder     = 1 << 2,
            Water       = 1 << 3,
            Holy        = 1 << 4,
        }
        public bool FlagElementFire
        {
            get => BitFlag_Util.IsFlagSet(ElementFlgs, ElementFlags.Fire);
            set => ElementFlgs = BitFlag_Util.SetFlag(ElementFlgs, ElementFlags.Fire, value);
        }
        public bool FlagElementBlizzard
        {
            get => BitFlag_Util.IsFlagSet(ElementFlgs, ElementFlags.Blizzard);
            set => ElementFlgs = BitFlag_Util.SetFlag(ElementFlgs, ElementFlags.Blizzard, value);
        }
        public bool FlagElementThunder
        {
            get => BitFlag_Util.IsFlagSet(ElementFlgs, ElementFlags.Thunder);
            set => ElementFlgs = BitFlag_Util.SetFlag(ElementFlgs, ElementFlags.Thunder, value);
        }
        public bool FlagElementWater
        {
            get => BitFlag_Util.IsFlagSet(ElementFlgs, ElementFlags.Water);
            set => ElementFlgs = BitFlag_Util.SetFlag(ElementFlgs, ElementFlags.Water, value);
        }
        public bool FlagElementHoly
        {
            get => BitFlag_Util.IsFlagSet(ElementFlgs, ElementFlags.Holy);
            set => ElementFlgs = BitFlag_Util.SetFlag(ElementFlgs, ElementFlags.Holy, value);
        }

        public Ability_Command()
        {
            StatusChance = new();
            StatusDuration = new();
        }

        public class ExtraCommandInfo
        {
            [Data] public byte OrderingIndexInMenu { get; set; }
            [Data] public sbyte SphereTypeForSphereGrid { get; set; }
            [Data] public byte Reserved1 { get; set; }
            [Data] public byte Reserved2 { get; set; }
        }

        public static Ability_Command ReadSingle(byte[] byteFile, bool hasExtraInfo)
        {
            Ability_Command command;
            using (MemoryStream stream = new MemoryStream(byteFile))
            using (BinaryReader reader = new BinaryReader(stream))
            {
                Ability_CommandStruct commandStruct = BinaryMapping.ReadObject<Ability_CommandStruct>(stream);
                if (hasExtraInfo) {
                    commandStruct.AbilityInfo.ExtraInfo = BinaryMapping.ReadObject<ExtraCommandInfo>(stream);
                }
                byte[] textFile = reader.ReadBytes((int)(byteFile.Length - stream.Position));

                command = commandStruct.AbilityInfo;
                command.NameScriptBytes = FfxEncoding.GetScriptBytesFromTextFile(textFile, commandStruct.NameTSInfo.Offset);
                command.UnusedText1ScriptBytes = FfxEncoding.GetScriptBytesFromTextFile(textFile, commandStruct.UnusedText1TSInfo.Offset);
                command.DescriptionScriptBytes = FfxEncoding.GetScriptBytesFromTextFile(textFile, commandStruct.DescriptionTSInfo.Offset);
                command.UnusedText2ScriptBytes = FfxEncoding.GetScriptBytesFromTextFile(textFile, commandStruct.UnusedText2TSInfo.Offset);
                command.NameScriptId = commandStruct.NameTSInfo.ScriptId;
                command.UnusedText1ScriptId = commandStruct.UnusedText1TSInfo.ScriptId;
                command.DescriptionScriptId = commandStruct.DescriptionTSInfo.ScriptId;
                command.UnusedText2ScriptId = commandStruct.UnusedText2TSInfo.ScriptId;
            }

            return command;
        }

        public static List<Ability_Command> ReadList(byte[] byteFile, bool hasExtraInfo)
        {
            if (byteFile.Length < 20 || BitConverter.ToInt32(byteFile, 16) != 20 ||
                BitConverter.ToUInt16(byteFile, 12) != (hasExtraInfo ? 0x60 : 0x5C))
                throw new InvalidDataException("Unsupported command table layout. The file was not changed.");
            EntryListFile listFile = EntryListFile.Unpack(byteFile);

            List<Ability_Command> commandList = new();
            using (MemoryStream stream = new MemoryStream(listFile.FirstFile))
            using (BinaryReader reader = new BinaryReader(stream))
            {
                for(int i = 0; i < listFile.Header.RealEntryCount; i++)
                {
                    Ability_CommandStruct commandStruct = BinaryMapping.ReadObject<Ability_CommandStruct>(stream);
                    if (hasExtraInfo) {
                        commandStruct.AbilityInfo.ExtraInfo = BinaryMapping.ReadObject<ExtraCommandInfo>(stream);
                    }
                    Ability_Command command = new();

                    command = commandStruct.AbilityInfo;
                    command.NameScriptBytes = FfxEncoding.GetScriptBytesFromTextFile(listFile.SecondFile, commandStruct.NameTSInfo.Offset);
                    command.UnusedText1ScriptBytes = FfxEncoding.GetScriptBytesFromTextFile(listFile.SecondFile, commandStruct.UnusedText1TSInfo.Offset);
                    command.DescriptionScriptBytes = FfxEncoding.GetScriptBytesFromTextFile(listFile.SecondFile, commandStruct.DescriptionTSInfo.Offset);
                    command.UnusedText2ScriptBytes = FfxEncoding.GetScriptBytesFromTextFile(listFile.SecondFile, commandStruct.UnusedText2TSInfo.Offset);
                    command.NameScriptId = commandStruct.NameTSInfo.ScriptId;
                    command.UnusedText1ScriptId = commandStruct.UnusedText1TSInfo.ScriptId;
                    command.DescriptionScriptId = commandStruct.DescriptionTSInfo.ScriptId;
                    command.UnusedText2ScriptId = commandStruct.UnusedText2TSInfo.ScriptId;

                    commandList.Add(command);
                }
            }

            return commandList;
        }


        public byte[] WriteSingle(bool hasExtraInfo)
        {
            Ability_CommandStruct commandStruct = new();
            commandStruct.AbilityInfo = this;

            // Text File
            byte[] textFile = new byte[0];

            commandStruct.NameTSInfo.Offset = (ushort)textFile.Length;
            commandStruct.NameTSInfo.ScriptId = NameScriptId;
            textFile = FfxEncoding.WriteBytesIntoTextFile(textFile, NameScriptBytes);

            commandStruct.UnusedText1TSInfo.Offset = (ushort)textFile.Length;
            commandStruct.UnusedText1TSInfo.ScriptId = UnusedText1ScriptId;
            textFile = FfxEncoding.WriteBytesIntoTextFile(textFile, UnusedText1ScriptBytes);

            commandStruct.DescriptionTSInfo.Offset = (ushort)textFile.Length;
            commandStruct.DescriptionTSInfo.ScriptId = DescriptionScriptId;
            textFile = FfxEncoding.WriteBytesIntoTextFile(textFile, DescriptionScriptBytes);

            commandStruct.UnusedText2TSInfo.Offset = (ushort)textFile.Length;
            commandStruct.UnusedText2TSInfo.ScriptId = UnusedText2ScriptId;
            textFile = FfxEncoding.WriteBytesIntoTextFile(textFile, UnusedText2ScriptBytes);

            using (MemoryStream stream = new MemoryStream())
            {
                // Stat sheet
                BinaryMapping.WriteObject(stream, commandStruct);
                if (hasExtraInfo) {
                    BinaryMapping.WriteObject(stream, commandStruct.AbilityInfo.ExtraInfo);
                }

                return stream.ToArray().Concat(textFile).ToArray();
            }
        }

        public static byte[] WriteList(List<Ability_Command> commandList, bool hasExtraInfo, byte[]? source = null)
        {
            if (source is not null) return WritePreserving(commandList, hasExtraInfo, source);
            List<Ability_CommandStruct> commandStructList = new();

            // Text File
            byte[] textFile = new byte[0];
            foreach (Ability_Command command in commandList)
            {
                Ability_CommandStruct commandStruct = new();

                commandStruct.AbilityInfo = command;

                commandStruct.NameTSInfo.Offset = (ushort)textFile.Length;
                commandStruct.NameTSInfo.ScriptId = command.NameScriptId;
                textFile = FfxEncoding.WriteBytesIntoTextFile(textFile, command.NameScriptBytes);

                commandStruct.UnusedText1TSInfo.Offset = (ushort)textFile.Length;
                commandStruct.UnusedText1TSInfo.ScriptId = command.UnusedText1ScriptId;
                textFile = FfxEncoding.WriteBytesIntoTextFile(textFile, command.UnusedText1ScriptBytes);

                commandStruct.DescriptionTSInfo.Offset = (ushort)textFile.Length;
                commandStruct.DescriptionTSInfo.ScriptId = command.DescriptionScriptId;
                textFile = FfxEncoding.WriteBytesIntoTextFile(textFile, command.DescriptionScriptBytes);

                commandStruct.UnusedText2TSInfo.Offset = (ushort)textFile.Length;
                commandStruct.UnusedText2TSInfo.ScriptId = command.UnusedText2ScriptId;
                textFile = FfxEncoding.WriteBytesIntoTextFile(textFile, command.UnusedText2ScriptBytes);

                commandStructList.Add(commandStruct);
            }

            byte[] listFile;
            using (MemoryStream stream = new MemoryStream())
            {
                foreach (Ability_CommandStruct commandStruct in commandStructList)
                {
                    // Stat sheet
                    BinaryMapping.WriteObject(stream, commandStruct);
                    if (hasExtraInfo) {
                        BinaryMapping.WriteObject(stream, commandStruct.AbilityInfo.ExtraInfo);
                    }
                }

                listFile = stream.ToArray();
            }

            short entrySize = (short) (hasExtraInfo ? 0x60 : 0x5C);

            return EntryListFile.Pack(entrySize, (short)commandList.Count, listFile, textFile);
        }

        private static byte[] WritePreserving(List<Ability_Command> commands, bool extra, byte[] source)
        {
            var old = ReadList(source, extra);
            int size = extra ? 0x60 : 0x5C;
            if (commands.Count == 0 || commands.Count > 0x1000 || BitConverter.ToUInt16(source, 8) != 0)
                throw new InvalidDataException("Unsupported command table range; no data was rewritten.");
            int oldText = checked(20 + old.Count * size);
            if (oldText > source.Length) throw new InvalidDataException("Command records exceed the file.");
            using var pool = new MemoryStream();
            pool.Write(source.AsSpan(oldText));
            var records = new byte[checked(commands.Count * size)];
            static byte[][] Scripts(Ability_Command c) => [c.NameScriptBytes, c.UnusedText1ScriptBytes, c.DescriptionScriptBytes, c.UnusedText2ScriptBytes];
            for (int i = 0; i < commands.Count; i++)
            {
                byte[] current = commands[i].WriteSingle(extra);
                byte[]? previous = i < old.Count ? old[i].WriteSingle(extra) : null;
                if (previous is not null) Array.Copy(source, 20 + i * size, records, i * size, size);
                for (int b = 0; b < size; b++)
                {
                    // Text offsets refer to the preserved pool, not WriteSingle's temporary pool.
                    if (b < 16 && b % 4 < 2) continue;
                    if (previous is null || current[b] != previous[b]) records[i * size + b] = current[b];
                }
                var scripts = Scripts(commands[i]);
                var previousScripts = i < old.Count ? Scripts(old[i]) : null;
                for (int p = 0; p < 4; p++)
                {
                    if (previousScripts is not null && scripts[p].SequenceEqual(previousScripts[p])) continue;
                    if (pool.Length + scripts[p].Length + 1 > 65536)
                        throw new InvalidDataException("Preserving existing command text would exceed the 16-bit text limit. No data was discarded.");
                    ushort offset = checked((ushort)pool.Length);
                    records[i * size + p * 4] = (byte)offset;
                    records[i * size + p * 4 + 1] = (byte)(offset >> 8);
                    pool.Write(scripts[p]); pool.WriteByte(0);
                }
            }
            byte[] header = source[..20];
            if (commands.Count != old.Count)
            {
                System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(10, 2), checked((ushort)(commands.Count - 1)));
                System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(14, 2), unchecked((ushort)records.Length));
            }
            return header.Concat(records).Concat(pool.ToArray()).ToArray();
        }
    }
}
