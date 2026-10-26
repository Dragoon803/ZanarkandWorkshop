using FFXProjectEditor.FfxLib.Dictionaries;
using FFXProjectEditor.Utils;
using System.Collections.Generic;

namespace FFXProjectEditor.Converters
{
    public class Character_Converter : BaseEnumStringConverter<Character_Enum>
    {
        public Character_Converter()
        {
            Options = new Dictionary<Character_Enum, string>
            {
                {Character_Enum.None, "None - -1"},
                {Character_Enum.Tidus, "Tidus - 0"},
                {Character_Enum.Yuna, "Yuna - 1"},
                {Character_Enum.Auron, "Auron - 2"},
                {Character_Enum.Kimahri, "Kimahri - 3"},
                {Character_Enum.Wakka, "Wakka - 4"},
                {Character_Enum.Lulu, "Lulu - 5"},
                {Character_Enum.Rikku, "Rikku - 6"},
                {Character_Enum.Seymour, "Seymour - 7"},
                {Character_Enum.Valefor, "Valefor - 8"},
                {Character_Enum.Ifrit, "Ifrit - 9"},
                {Character_Enum.Ixion, "Ixion - 10"},
                {Character_Enum.Shiva, "Shiva - 11"},
                {Character_Enum.Bahamut, "Bahamut - 12"},
                {Character_Enum.Anima, "Anima - 13"},
                {Character_Enum.Yojimbo, "Yojimbo - 14"},
                {Character_Enum.Cindy, "Cindy - 15"},
                {Character_Enum.Sandy, "Sandy - 16"},
                {Character_Enum.Mindy, "Mindy - 17"},
            };
        }
    }
}
