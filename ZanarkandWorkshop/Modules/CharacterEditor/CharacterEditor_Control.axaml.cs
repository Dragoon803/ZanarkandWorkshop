using Avalonia.Controls;
using FFXProjectEditor.Modules.CharacterEditor;
using FFXProjectEditor.Services;
using FFXProjectEditor.Modules.Main;
using FFXProjectEditor.Modules.MonEditor;
using System;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using FFXProjectEditor.FfxLib.Character;

namespace FFXProjectEditor;

public partial class CharacterEditor_Control : UserControl, IProjectEditorSave, IProjectEditorHistory
{
    private readonly CharacterEditor_DataModel model;
    public CharacterEditor_Control()
    {
        DataContext = model = new CharacterEditor_DataModel(Project_Service.Instance.ProjectPath!);
        InitializeComponent();
        model.PropertyChanged += (_, _) => (TopLevel.GetTopLevel(this) as Main_Window)?.RefreshSaveCommandState();
    }
    public bool HasPendingChanges => model.IsDirty;
    private bool restoringCharacterSelection;
    private async void Character_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (restoringCharacterSelection || sender is not ListBox list) return;
        var requested = list.SelectedItem as StartingCharacter;
        if (requested == model.SelectedCharacter) return;
        restoringCharacterSelection = true;
        list.SelectedItem = model.SelectedCharacter;
        restoringCharacterSelection = false;
        if (requested is null) return;
        await model.RequestCharacterAsync(requested,
            () => TopLevel.GetTopLevel(this) is Main_Window owner
                ? PendingChanges_Window.Show(owner, "Save or discard changes to " + model.SelectedCharacter?.Name + " before selecting another character.")
                : Task.FromResult(PendingChangesDecision.Cancel),
            () => TopLevel.GetTopLevel(this) is Main_Window owner
                ? owner.SaveActiveEditorAsync() : Task.FromResult(false));
        restoringCharacterSelection = true;
        list.SelectedItem = model.SelectedCharacter;
        restoringCharacterSelection = false;
    }
    private void Equipment_Opened(object? sender, EventArgs e) => EquipmentSelectionCommit.Opened(sender);
    private void Weapon_Closed(object? sender, EventArgs e) => EquipmentSelectionCommit.Closed(sender, item => model.SelectedWeapon = (StartingEquipmentChoice)item);
    private void Armor_Closed(object? sender, EventArgs e) => EquipmentSelectionCommit.Closed(sender, item => model.SelectedArmor = (StartingEquipmentChoice)item);
    private void Weapon_KeyUp(object? sender, Avalonia.Input.KeyEventArgs e) => EquipmentSelectionCommit.KeyUp(sender, e, item => model.SelectedWeapon = (StartingEquipmentChoice)item);
    private void Armor_KeyUp(object? sender, Avalonia.Input.KeyEventArgs e) => EquipmentSelectionCommit.KeyUp(sender, e, item => model.SelectedArmor = (StartingEquipmentChoice)item);
    public bool CanUndo => model.CanUndo;
    public bool CanRedo => model.CanRedo;
    public bool CanUndoAll => model.CanUndoAll;
    public bool CanRestoreBaseStats => model.CanEditBaseStats && EditorTabs.SelectedIndex == 0;
    public bool CanRestoreCurrentTab => CanRestoreBaseStats || (model.HasSelection && EditorTabs.SelectedIndex is 1 or 2 or 3 or 4);
    public string RecoverySectionName => EditorTabs.SelectedIndex switch { 1 => "Starting Abilities", 2 => "Starting Equipment", 3 => "Overdrive", 4 => "Progression", _ => "Base Stats" };
    public void Undo() => model.Undo();
    public void Redo() => model.Redo();
    public void UndoAll() => model.UndoAll();
    public void Save() => model.Save();
    public void SaveToMaster(string masterPath, string metadataPath) => model.SaveToMaster(masterPath);
    private void Undo_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Undo();
    private void Redo_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Redo();
    private void UndoAll_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => UndoAll();
    private async void Save_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is Main_Window owner)
        {
            await owner.SaveActiveEditorAsync();
            return;
        }
        try { Save(); } catch (Exception ex) { model.Status = "ERROR: " + ex.Message; }
    }
    public async Task RestoreOriginalAsync(Window owner)
    {
        if (!CanRestoreCurrentTab) return;
        bool abilities = EditorTabs.SelectedIndex == 1;
        bool equipment = EditorTabs.SelectedIndex == 2;
        bool overdrive = EditorTabs.SelectedIndex == 3;
        bool progression = EditorTabs.SelectedIndex == 4;
        string section = RecoverySectionName;
        try
        {
            if (!await RecoverySource_Util.EnsureConfiguredAsync(owner)) return;
            string? original = VanillaReference_Service.ResolveProjectFile(model.PlayerPath);
            if (original is null) throw new InvalidOperationException("Original Game Files does not contain ply_save.bin.");
            var verifications = new List<RecoveryFileVerification> { VanillaReference_Service.VerifyProjectFile(model.PlayerPath) };
            bool partyNeeded = abilities && model.NeedsPartyRecovery;
            if (partyNeeded)
            {
                if (VanillaReference_Service.ResolveProjectFile(model.PartyPath) is null)
                    throw new InvalidOperationException("Original Game Files does not contain party.bin.");
                verifications.Add(VanillaReference_Service.VerifyProjectFile(model.PartyPath));
            }
            bool warn = verifications.Any(v => v.RequiresWarning);
            bool gearNeeded = equipment && model.HasGear;
            if (gearNeeded)
            {
                if (VanillaReference_Service.ResolveProjectFile(model.EquipmentPath) is null)
                    throw new InvalidOperationException("Original Game Files does not contain weapon.bin.");
                verifications.Add(VanillaReference_Service.VerifyProjectFile(model.EquipmentPath));
                warn = verifications.Any(v => v.RequiresWarning);
            }
            if (!await AiRevertConfirmationWindow.Show(owner, "Restore Original " + section,
                "Restore only " + model.SelectedCharacter!.Name + (equipment
                    ? "'s starting weapon and armor references. " + model.EquipmentRecoveryDescription(original) + " Other tabs and unrelated gear records are preserved. "
                    : abilities
                    ? "'s displayed learned commands and available Overdrive toggles. Other characters' flags and Base Stats are preserved. "
                    : overdrive
                    ? "'s displayed Overdrive settings, unlocked modes, and learning counters. Other edits are preserved. "
                    : progression
                    ? "'s AP, Sphere Levels, battle history, recovery counter, and Join/Joined flags. Other edits are preserved. "
                    : "'s Base Stats, starting current/maximum HP and MP, and Poison Damage. Other edits are preserved. ") +
                "Confirming restores this section and immediately saves all pending character starting data changes to the project." + VanillaReference_Service.BuildRestoreTrustNotice(verifications),
                original, warn ? "Restore Unverified and Save" : "Restore and Save",
                "A successful restore saves a new checkpoint and clears Undo and Redo.")) return;
            original = VanillaReference_Service.ResolveAuthorizedProjectFile(model.PlayerPath, verifications[0].RequiresWarning);
            if (abilities)
                model.RestoreAbilities(original, partyNeeded ? VanillaReference_Service.ResolveAuthorizedProjectFile(model.PartyPath, verifications[1].RequiresWarning) : null);
            else if (equipment) model.RestoreEquipment(original, gearNeeded ? VanillaReference_Service.ResolveAuthorizedProjectFile(model.EquipmentPath, verifications[1].RequiresWarning) : null);
            else if (overdrive) model.RestoreOverdriveSettings(original);
            else if (progression) model.RestoreProgression(original);
            else model.Restore(original);
            model.Save();
            model.Status = "Restored and saved " + model.SelectedCharacter!.Name + "'s " + section + ".";
        }
        catch (Exception ex) { model.Status = "ERROR: " + ex.Message; }
    }
}
