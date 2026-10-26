using FFXProjectEditor.FfxLib.Ability;
using FFXProjectEditor.Utils.Encoding;
using System.Collections.Generic;
using System.IO;

namespace FFXProjectEditor.Services;

// Shared project command names for both ATEL editors. IDs and script bytes stay unchanged.
public static class ScriptCommandNames
{
    public static IReadOnlyDictionary<ushort, string> Load()
    {
        var names = new Dictionary<ushort, string>();
        LoadCommandNames(names, Project_Service.Instance.Path_KernelItemUs, 0x2, true);
        LoadCommandNames(names, Project_Service.Instance.Path_KernelCommandUs, 0x3, true);
        LoadCommandNames(names, Project_Service.Instance.Path_KernelMonMagic1Us, 0x4, false);
        LoadCommandNames(names, Project_Service.Instance.Path_KernelMonMagic2Us, 0x6, false);
        return names;
    }

    private static void LoadCommandNames(Dictionary<ushort, string> names, string path, int category, bool hasExtraInfo)
    {
        if (!File.Exists(path)) return;
        List<Ability_Command> commands = Ability_Command.ReadList(File.ReadAllBytes(path), hasExtraInfo);
        for (int index = 0; index < commands.Count && index <= 0xFFF; index++)
        {
            string name = FfxEncoding.DecodeScript(commands[index].NameScriptBytes).GetString(FfxEncoding.UsDecoder);
            if (string.IsNullOrWhiteSpace(name))
                name = $"Unnamed {(category == 0x2 ? "Item" : "Command")} {index}";
            names[(ushort)((category << 12) | index)] = name;
        }
    }

}
