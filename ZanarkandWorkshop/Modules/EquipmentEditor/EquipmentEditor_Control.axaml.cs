using Avalonia.Controls;
using Avalonia.Interactivity;
using FFXProjectEditor.FfxLib.Equipment;
using FFXProjectEditor.Modules.EquipmentEditor;
using FFXProjectEditor.Modules.CharacterEditor;
using FFXProjectEditor.Modules.Main;
using FFXProjectEditor.Modules.MonEditor;
using FFXProjectEditor.Services;
using System;
using System.IO;
using System.Threading.Tasks;

namespace FFXProjectEditor;

public partial class EquipmentEditor_Control : UserControl, IProjectEditorSave, IProjectEditorHistory
{
    private readonly EquipmentEditor_DataModel model;
    public EquipmentEditor_Control()
    {
        DataContext = model = new(Project_Service.Instance.ProjectPath!);
        InitializeComponent();
        model.PropertyChanged += async (_, e) =>
        {
            if (e.PropertyName == nameof(model.Selected) && model.ShowRewardLocations)
                await model.LoadRewardLocationsAsync();
        };
        model.PropertyChanged += (_, _) => (TopLevel.GetTopLevel(this) as Main_Window)?.RefreshSaveCommandState();
        model.HistoryNavigated += target => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            UpdateLayout();
            if (target.Equipment != null && model.Selected != null) EquipmentList.ScrollIntoView(model.Selected);
            else if (target.NameRow != null && model.NameRow != null) NameList.ScrollIntoView(model.NameRow);

        });
    }
    public bool HasPendingChanges => model.IsDirty;
    public bool CanUndo => model.CanUndo;
    public bool CanRedo => model.CanRedo;
    public bool CanUndoAll => model.IsDirty;
    public bool CanRestore => EditorTabs.SelectedIndex == 0 && model.HasSelection || EditorTabs.SelectedIndex == 1 && model.HasNameSelection;
    public bool IsNamesAppearanceTab => EditorTabs.SelectedIndex == 1;
    public bool CanRestoreAllNames => IsNamesAppearanceTab && model.HasNames;
    public string RecoverySectionName => EditorTabs.SelectedIndex == 1 && model.NameRow is { } row
        ? $"Name & Appearance for {model.NameCharacter.Label} (0x{(0x5000 | row.Id):X4})"
        : model.Selected is { } item ? $"{item.Key.Source} Equipment #{item.Key.Id}" : "Selected Equipment Record";
    public void Undo() => model.HistoryAction(model.Session.Undo);
    public void Redo() => model.HistoryAction(model.Session.Redo);
    public void UndoAll() => model.DiscardAll();
    public void Save() => model.Save();
    public void SaveToMaster(string masterPath, string metadataPath) => model.Save(masterPath, false);
    private async void Transfer_Click(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is Window owner)
            await model.TransferAsync(message => EquipmentTransferCaution_Window.Confirm(owner, message));
    }
    private void Name_LostFocus(object? sender, RoutedEventArgs e) => model.CommitNames();
    private void Choice_Opened(object? sender, EventArgs e) => EquipmentSelectionCommit.Opened(sender);
    private void Choice_Closed(object? sender, EventArgs e) => EquipmentSelectionCommit.Closed(sender, item => CommitChoice(sender, item));
    private void Choice_KeyUp(object? sender, Avalonia.Input.KeyEventArgs e) => EquipmentSelectionCommit.KeyUp(sender, e, item => CommitChoice(sender, item));
    private async void CommitChoice(object? sender, object item)
    {
        if (sender is not ComboBox { DataContext: GearChoiceField choice } box || item is not GearValueOption option) return;
        if (model.Choices.Count > 0 && ReferenceEquals(choice, model.Choices[0]))
        {
            // Restore the stored choice while confirmation is pending, including Cancel.
            box.SelectedItem = choice.Selected;
            if (TopLevel.GetTopLevel(this) is not Window owner) return;
            box.IsEnabled = false;
            try
            {
                await model.ChangeTypeAsync(option.Value, message =>
                    EquipmentTransferCaution_Window.Confirm(owner, message, "Change equipped weapon to armor?"));
            }
            finally { box.IsEnabled = true; choice.Refresh(); }
        }
        else choice.Selected = option;
    }
    private void StoredAppearance_Opened(object? sender, EventArgs e) => EquipmentSelectionCommit.Opened(sender);
    private void StoredAppearance_Closed(object? sender, EventArgs e) => EquipmentSelectionCommit.Closed(sender, item => model.SelectedAppearance = (WeaponAppearance)item);
    private void StoredAppearance_KeyUp(object? sender, Avalonia.Input.KeyEventArgs e) => EquipmentSelectionCommit.KeyUp(sender, e, item => model.SelectedAppearance = (WeaponAppearance)item);
    private void NameAppearance_Opened(object? sender, EventArgs e) => EquipmentSelectionCommit.Opened(sender);
    private void NameAppearance_Closed(object? sender, EventArgs e) => EquipmentSelectionCommit.Closed(sender, item => model.NameAppearance = (WeaponAppearance)item);
    private void NameAppearance_KeyUp(object? sender, Avalonia.Input.KeyEventArgs e) => EquipmentSelectionCommit.KeyUp(sender, e, item => model.NameAppearance = (WeaponAppearance)item);
    private void Undo_Click(object? sender, RoutedEventArgs e) => Undo();
    private void Redo_Click(object? sender, RoutedEventArgs e) => Redo();
    private void UndoAll_Click(object? sender, RoutedEventArgs e) => UndoAll();
    private async void Save_Click(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is Main_Window owner) await owner.SaveActiveEditorAsync();
        else model.Edit(Save);
    }
    public Task RestoreOriginalAsync(Window owner) => RestoreOriginalAsync(owner, false);
    public Task RestoreAllNamesAsync(Window owner) => RestoreOriginalAsync(owner, true);
    private async Task RestoreOriginalAsync(Window owner, bool allNames)
    {
        if (allNames ? !CanRestoreAllNames : !CanRestore) return;
        bool names = IsNamesAppearanceTab;
        int? row = model.NameRow?.Id;
        int character = (int)model.NameCharacter.Value;
        var equipment = model.Selected?.Key;
        string title = names ? allNames ? "Restore All Names & Appearances…" : "Restore Selected Name & Appearance…" : "Restore Original " + RecoverySectionName;
        string scope = names
            ? allNames ? "every weapon and armor name, alternate name, and appearance for all seven characters, including entries hidden by filters"
                : $"the name, alternate name, and appearance for {model.NameCharacter.Label}, entry 0x{(0x5000 | row!.Value):X4} only"
            : "the selected equipment record's supported fields";
        try
        {
            model.CommitNamesOrThrow();
            if (!await RecoverySource_Util.EnsureConfiguredAsync(owner)) return;
            string path = Path.Combine(model.Session.MasterPath, names ? EquipmentEditorSession.NamesPath : EquipmentEditorSession.PathFor(equipment!.Value.Source));
            string original = VanillaReference_Service.ResolveProjectFile(path) ?? throw new IOException("Original Game Files does not contain this equipment file.");
            var verification = VanillaReference_Service.VerifyProjectFile(path);
            if (!await AiRevertConfirmationWindow.Show(owner, title,
                "Restore " + scope + ". " + (names ? "Equipment stats, abilities, and assignments are not restored. " : "Other records and unknown fields are preserved. A restore that would invalidate a starting assignment is blocked; replace that assignment first. ") + "Confirming immediately saves all pending equipment changes." +
                VanillaReference_Service.BuildRestoreTrustNotice([verification]), original,
                verification.RequiresWarning ? "Restore Unverified and Save" : "Restore and Save", "A successful save clears Undo and Redo.")) return;
            byte[] bytes = File.ReadAllBytes(VanillaReference_Service.ResolveAuthorizedProjectFile(path, verification.RequiresWarning));
            if (allNames) model.Session.RestoreAllNames(bytes);
            else if (names) model.Session.RestoreName(row!.Value, character, bytes);
            else model.Session.RestoreRecord(equipment!.Value, bytes);
            model.ReloadNames();
            model.Save();
            model.Status = allNames ? "All names and appearances restored for all seven characters and saved."
                : names ? $"Selected name and appearance restored for {EquipmentEditor_DataModel.CharacterNames[character]}, entry 0x{(0x5000 | row!.Value):X4}, and saved."
                : "Original equipment data restored and saved.";
        }
        catch (Exception ex) { model.Status = "ERROR: " + ex.Message; }
    }
}
