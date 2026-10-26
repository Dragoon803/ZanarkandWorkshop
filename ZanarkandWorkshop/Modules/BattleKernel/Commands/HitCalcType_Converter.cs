using FFXProjectEditor.Utils;
using System.Collections.Generic;
using static FFXProjectEditor.FfxLib.Ability.Ability_Command;

namespace FFXProjectEditor.Modules.BattleKernel.Commands
{
    public class HitCalcType_Converter : BaseEnumStringConverter<HitCalcType>
    {
        public HitCalcType_Converter()
        {
            Options = new Dictionary<HitCalcType, string>
            {
                {HitCalcType.Always, "Always - 0"},
                {HitCalcType.AttackAccuracy, "Attack Accuracy - 1"},
                {HitCalcType.AttackAccuracy_2, "Attack Accuracy - 2"},
                {HitCalcType.Accuracy, "Player Accuracy - 3"},
                {HitCalcType.Accuracy_2, "Player Accuracy - 4"},
                {HitCalcType.Accuracy25, "Player Accuracy * 2.5 - 5"},
                {HitCalcType.Accuracy15, "Player Accuracy * 1.5 - 6"},
                {HitCalcType.Accuracy05, "Player Accuracy * 0.5 - 7"},
            };
        }
    }
}
