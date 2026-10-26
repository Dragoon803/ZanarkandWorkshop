using FFXProjectEditor.FfxLib.Dictionaries;
using FFXProjectEditor.Utils;
using System.Collections.Generic;

namespace FFXProjectEditor.Converters
{
    public class DamageFormula_Converter : BaseEnumStringConverter<DamageFormula_Enum>
    {
        public DamageFormula_Converter()
        {
            Options = new Dictionary<DamageFormula_Enum, string>
            {
                {DamageFormula_Enum.NoDamage, "No Damage"},
                {DamageFormula_Enum.StrVsDef, "Str Vs Def"},
                {DamageFormula_Enum.StrIgnoreDef, "Str Ignore Def"},
                {DamageFormula_Enum.MagVsMDef, "Mag Vs MDef"},
                {DamageFormula_Enum.MagIgnoreMDef, "Mag Ignore MDef"},
                {DamageFormula_Enum.TargetCurrentHp, "Target Current Hp / 16"},
                {DamageFormula_Enum.MultiplesOf50, "Multiples Of 50"},
                {DamageFormula_Enum.Healing, "Healing"},
                {DamageFormula_Enum.TargetMaxHp, "Target Max Hp / 16"},
                {DamageFormula_Enum.MultiplesOf50R, "Multiples Of 50 R"},
                {DamageFormula_Enum.TargetMaxMp, "Target Max Mp / 16"},
                {DamageFormula_Enum.TargetTickSpeed, "Target Max CTB / 16"},
                {DamageFormula_Enum.TargetCurrentMp, "Target Current Mp / 16"},
                {DamageFormula_Enum.TargetTickCounter, "Target Current CTB / 16"},
                {DamageFormula_Enum.IgnoreDefenseNR, "Ignore Defense NR"},
                {DamageFormula_Enum.SpecialMagic, "Special Magic"},
                {DamageFormula_Enum.WielderMaxHp, "Wielder Max Hp"},
                {DamageFormula_Enum.WielderHighHp, "Wielder High Hp"},
                {DamageFormula_Enum.WielderHighMp, "Wielder High Mp"},
                {DamageFormula_Enum.WielderLowHp, "Wielder Low Hp"},
                {DamageFormula_Enum.SpecialMagicNR, "Special Magic NR"},
                {DamageFormula_Enum.GilSpent, "Gil Spent"},
                {DamageFormula_Enum.TargetKillCount, "Target Kill Count"},
                {DamageFormula_Enum.MultiplesOf9999, "Multiples Of 9999"},
            };
        }
    }
}
