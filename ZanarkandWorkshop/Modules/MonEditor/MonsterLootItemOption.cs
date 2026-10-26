namespace FFXProjectEditor.Modules.MonEditor;

internal sealed record MonsterLootItemOption(ushort ItemId, string DisplayName)
{
    public override string ToString() => FFXProjectEditor.FfxLib.Common.ProjectDropdownNames.Label(DisplayName, ItemId);
}
