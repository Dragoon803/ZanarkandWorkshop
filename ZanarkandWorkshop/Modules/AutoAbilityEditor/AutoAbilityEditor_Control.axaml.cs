using Avalonia.Controls;
using Avalonia.Platform.Storage;
using FFXProjectEditor.Modules.AutoAbilityEditor;
using FFXProjectEditor.Modules.Main;
using FFXProjectEditor.Modules.MonEditor;
using FFXProjectEditor.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Input;
using Avalonia.Threading;

namespace FFXProjectEditor;

public partial class AutoAbilityEditor_Control : UserControl, IProjectEditorSave, IProjectEditorHistory
{
    private readonly AutoAbilityEditor_DataModel DataModel;
    private AutoAbilityEntry? _lastAbilitySelection;
    private bool _selectionTransitionInProgress;
    public AutoAbilityEditor_Control()
    {
        DataModel = new AutoAbilityEditor_DataModel();
        DataContext = DataModel;
        InitializeComponent();
        AddHandler(InputElement.PointerReleasedEvent, (_, _) => QueueDirtyRefresh(),
            Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(InputElement.KeyUpEvent, (_, _) => QueueDirtyRefresh(),
            Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
    }
    private void AbilityStructureChange(Action change)
    {
        _selectionTransitionInProgress = true;
        try
        {
            change();
            _lastAbilitySelection = DataModel.SelectedAbility;
            if (DataModel.SelectedAbility != null) AbilityList.ScrollIntoView(DataModel.SelectedAbility);
        }
        catch (Exception ex) { DataModel.Status = "ERROR: " + ex.Message; }
        finally { _selectionTransitionInProgress = false; }
    }
    private void Button_AddAbility(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => AbilityStructureChange(DataModel.AddAbility);
    private void Button_CopyAbility(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => AbilityStructureChange(DataModel.CopyAbility);
    private async void Button_RemoveAbility(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (!DataModel.CanRemoveAbility || DataModel.SelectedAbility is not { } selected ||
            TopLevel.GetTopLevel(this) is not Window owner) return;
        bool confirmed = await AiRevertConfirmationWindow.ShowWithoutSource(owner, $"Remove {selected.Name}?",
            $"This removes {selected.DisplayId} and all its customization recipes. Other ability IDs stay unchanged. " +
            "Equipment, scripts, and existing game saves may still reference this ID; those references are not changed.",
            "Remove Ability", "You can undo this change. Nothing is written until Save.");
        if (confirmed) AbilityStructureChange(DataModel.RemoveAbility);
    }
    private async void Button_ChangeMenuOrder(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is not Window owner) return;
        try
        {
            if (owner is Main_Window main && !await main.EnsureActiveProjectRegisteredAsync()) return;
            DataModel.RefreshDirtyState();
            await new RecipeMenuOrder_Window(DataModel).ShowDialog<bool>(owner);
        }
        catch (Exception ex) { DataModel.Status = "ERROR: " + ex.Message; }
    }
    private void Button_AddRecipe(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        try { DataModel.AddRecipe(); }
        catch (Exception ex) { DataModel.Status = "ERROR: " + ex.Message; }
    }
    private void Button_RemoveRecipe(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        try { if (sender is Button { DataContext: RecipeRecord recipe }) DataModel.RemoveRecipe(recipe); }
        catch (Exception ex) { DataModel.Status = "ERROR: " + ex.Message; }
    }
    private void QueueDirtyRefresh() =>
        Dispatcher.UIThread.Post(DataModel.RefreshDirtyState, DispatcherPriority.Background);
    private void Filter_Changed(object? sender, TextChangedEventArgs e) => DataModel.ApplyFilter();

    private async void AbilityList_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_selectionTransitionInProgress || AbilityList.SelectedItem is not AutoAbilityEntry selected)
            return;
        if (_lastAbilitySelection is null)
        {
            _lastAbilitySelection = selected;
            return;
        }
        if (selected.Id == _lastAbilitySelection.Id)
        {
            _lastAbilitySelection = selected;
            return;
        }

        DataModel.RefreshDirtyState();
        if (!DataModel.IsDirty)
        {
            _lastAbilitySelection = selected;
            return;
        }

        ushort requestedId = selected.Id;
        AutoAbilityEntry previous = _lastAbilitySelection;
        _selectionTransitionInProgress = true;
        try
        {
            AbilityList.SelectedItem = previous;
            if (TopLevel.GetTopLevel(this) is not Main_Window owner) return;
            PendingChangesDecision decision = await PendingChanges_Window.Show(owner,
                "Selecting another Auto Ability will replace the current editing context.");
            if (decision == PendingChangesDecision.Cancel) return;
            if (decision == PendingChangesDecision.Save && !await owner.SaveActiveEditorAsync()) return;
            if (decision == PendingChangesDecision.Discard) DataModel.Load();

            AutoAbilityEntry? requested = DataModel.AllAbilities.FirstOrDefault(ability => ability.Id == requestedId);
            if (requested is null) return;
            DataModel.SelectedAbility = requested;
            AbilityList.SelectedItem = requested;
            AbilityList.ScrollIntoView(requested);
            _lastAbilitySelection = requested;
        }
        finally { _selectionTransitionInProgress = false; }
    }
    public bool HasPendingChanges
    {
        get
        {
            // Pointer/key refreshes are queued so bound controls can commit first.
            // A navigation click can otherwise reach the shell before that queued
            // refresh and incorrectly report this editor as clean.
            DataModel.RefreshDirtyState();
            return DataModel.IsDirty;
        }
    }
    public void Save() => DataModel.Save();
    public bool CanUndo => DataModel.CanUndo;
    public bool CanRedo => DataModel.CanRedo;
    public bool CanUndoAll => DataModel.CanUndoAll;
    public void Undo() => AbilityStructureChange(DataModel.Undo);
    public void Redo() => AbilityStructureChange(DataModel.Redo);
    public void UndoAll() => AbilityStructureChange(DataModel.UndoAll);
    private void Button_Undo(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Undo();
    private void Button_Redo(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Redo();
    private void Button_UndoAll(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => UndoAll();
    public void SaveToMaster(string masterPath, string metadataPath) => DataModel.SaveToMaster(masterPath);
    private async void Button_Save(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is Main_Window owner &&
            !await owner.EnsureActiveProjectRegisteredAsync()) return;
        try { DataModel.Save(); }
        catch (Exception ex) { DataModel.Status = "ERROR: " + ex.Message; }
    }
    private async void Button_SaveAs(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is Main_Window owner)
            await owner.SaveAsActiveProjectAsync((master, _) =>
            {
                DataModel.SaveToMaster(master);
                return System.Threading.Tasks.Task.CompletedTask;
            });
    }

    private async void Button_RestoreOriginalAbility(
        object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (DataModel.SelectedAbility is not AutoAbilityEntry selected ||
            TopLevel.GetTopLevel(this) is not Window owner)
            return;

        try
        {
            if (!await RecoverySource_Util.EnsureConfiguredAsync(owner))
            { DataModel.Status = "Restore Original Ability was cancelled."; return; }

            string? originalAbilityPath = VanillaReference_Service.ResolveProjectFile(
                Project_Service.Instance.Path_KernelAutoAbilityUs);
            if (originalAbilityPath == null)
                throw new FileNotFoundException(
                    "The configured Original Game Files folder does not contain a_ability.bin.");
            string? originalRecipePath = VanillaReference_Service.ResolveProjectFile(
                Project_Service.Instance.Path_KernelCustomization);

            var restoreFiles = new List<RecoveryFileVerification>
            {
                VanillaReference_Service.VerifyProjectFile(Project_Service.Instance.Path_KernelAutoAbilityUs)
            };
            if (originalRecipePath is not null)
                restoreFiles.Add(VanillaReference_Service.VerifyProjectFile(
                    Project_Service.Instance.Path_KernelCustomization));
            bool confirmed = await AiRevertConfirmationWindow.Show(
                owner,
                $"Restore Original {selected.Name}?",
                "This restores only the selected Auto Ability's properties and all associated text. " +
                "If matching project and original recipes exist, that recipe is restored too. " +
                "Every other Auto Ability and recipe remains unchanged." +
                VanillaReference_Service.BuildRestoreTrustNotice(restoreFiles),
                originalAbilityPath,
                restoreFiles.Any(file => file.RequiresWarning) ? "Restore Unverified and Save" : "Restore and Save",
                "Confirming immediately validates and saves the restored ability data to the active project.");
            if (!confirmed)
            {
                DataModel.Status = "Restore Original Ability was cancelled.";
                return;
            }

            var approvedUnverifiedPaths = restoreFiles
                .Where(file => file.RequiresWarning)
                .Select(file => file.RelativePath)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            RecoveryFileVerification currentAbility = VanillaReference_Service.VerifyProjectFile(
                Project_Service.Instance.Path_KernelAutoAbilityUs);
            originalAbilityPath = VanillaReference_Service.ResolveAuthorizedProjectFile(
                Project_Service.Instance.Path_KernelAutoAbilityUs,
                approvedUnverifiedPaths.Contains(currentAbility.RelativePath));
            if (originalRecipePath is not null)
            {
                RecoveryFileVerification currentRecipe = VanillaReference_Service.VerifyProjectFile(
                    Project_Service.Instance.Path_KernelCustomization);
                originalRecipePath = VanillaReference_Service.ResolveAuthorizedProjectFile(
                    Project_Service.Instance.Path_KernelCustomization,
                    approvedUnverifiedPaths.Contains(currentRecipe.RelativePath));
            }
            DataModel.RestoreSelectedOriginalAbilityAndSave(originalAbilityPath, originalRecipePath);
            DataContext = null;
            DataContext = DataModel;
            EditorTabs.SelectedIndex = 0;
        }
        catch (Exception ex)
        {
            DataModel.Status = "ERROR: " + ex.Message;
        }
    }

    public async Task RestoreOriginalAsync(Window owner)
    {
        try
        {
            if (!await RecoverySource_Util.EnsureConfiguredAsync(owner))
            { DataModel.Status = "Restore Original was cancelled."; return; }
        }
        catch (Exception ex) { DataModel.Status = "ERROR: " + ex.Message; return; }

        int selectedTab = EditorTabs.SelectedIndex;
        string abilityPath = Project_Service.Instance.Path_KernelAutoAbilityUs;
        string recipePath = Project_Service.Instance.Path_KernelCustomization;
        string? originalAbilityPath = VanillaReference_Service.ResolveProjectFile(abilityPath);
        string? originalRecipePath = VanillaReference_Service.ResolveProjectFile(recipePath);
        if (originalAbilityPath == null || originalRecipePath == null)
        {
            DataModel.Status =
                "ERROR: Recovery requires both original a_ability.bin and kaizou.bin files. No files were restored.";
            return;
        }

        string explanation =
            "This will restore all Auto Abilities and customization recipes from the original game files " +
            "(a_ability.bin and kaizou.bin), including recipe menu order.\n\n" +
            "All saved and unsaved changes in both Auto Ability Editor tabs will be discarded.";
        RecoveryFileVerification abilityVerification = VanillaReference_Service.VerifyProjectFile(abilityPath);
        RecoveryFileVerification recipeVerification = VanillaReference_Service.VerifyProjectFile(recipePath);
        explanation += VanillaReference_Service.BuildRestoreTrustNotice([abilityVerification, recipeVerification]);
        bool confirmed = await AiRevertConfirmationWindow.Show(owner, "Restore Original Auto Ability Editor",
            explanation, originalAbilityPath,
            abilityVerification.RequiresWarning || recipeVerification.RequiresWarning ? "Restore Unverified Files" : "Restore and Reload",
            "Confirming will immediately validate and write both original files into the active project.");
        if (!confirmed)
        {
            DataModel.Status = "Restore Original was cancelled.";
            return;
        }

        try
        {
            originalAbilityPath = VanillaReference_Service.ResolveAuthorizedProjectFile(
                abilityPath, abilityVerification.RequiresWarning);
            originalRecipePath = VanillaReference_Service.ResolveAuthorizedProjectFile(
                recipePath, recipeVerification.RequiresWarning);
            DataModel.RestoreOriginalAndSave(originalAbilityPath, originalRecipePath);
            DataContext = null;
            DataContext = DataModel;
            EditorTabs.SelectedIndex = selectedTab;
        }
        catch (Exception ex)
        {
            DataModel.Status = "ERROR: " + ex.Message;
        }
    }
}
