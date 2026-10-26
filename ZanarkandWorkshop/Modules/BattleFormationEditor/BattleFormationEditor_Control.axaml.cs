using Avalonia.Controls;
using FFXProjectEditor.Modules.Main;
using FFXProjectEditor.Modules.MonEditor;
using FFXProjectEditor.Services;
using System;
using System.IO;
using System.Globalization;
using System.Linq;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace FFXProjectEditor.Modules.BattleFormationEditor;

public partial class BattleFormationEditor_Control : UserControl, IProjectEditorSave, IProjectEditorHistory
{
    private bool _restoringFormationSelection;
    private bool _restoringEnemySelection;
    private BattleFormationEditor_DataModel Model => (BattleFormationEditor_DataModel)DataContext!;
    public string? SelectedFolderPath =>
        Model.SelectedFile is null ? null : Path.GetDirectoryName(Model.SelectedFile.FullPath);
    public bool HasPendingChanges => Model.IsDirty;
    public bool CanUndo => Model.CanUndo;
    public bool CanRedo => Model.CanRedo;
    public bool CanUndoAll => Model.CanUndoAll;
    public void Undo() => RunHistoryAction(Model.Undo);
    public void Redo() => RunHistoryAction(Model.Redo);
    public void UndoAll() => RunHistoryAction(Model.UndoAll);
    public void Save() => Model.Save();
    public void SaveToMaster(string masterPath, string metadataPath) => Model.SaveToMaster(masterPath);

    private void RunHistoryAction(Action action)
    {
        try { action(); }
        catch (Exception ex)
        {
            Model.Status = $"The history action could not be completed: {ex.Message}";
        }
    }

    public BattleFormationEditor_Control()
        : this(new BattleFormationEditor_DataModel())
    {
    }

    public BattleFormationEditor_Control(BattleFormationEditor_DataModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        InitializeComponent();
        DataContext = model;
        FormationTabs.SelectionChanged += (_, _) =>
            FormationCanvas.EditCameras = FormationTabs.SelectedIndex == 2;
        FormationCanvas.CameraDragStarted += Model.BeginCameraDrag;
        FormationCanvas.CameraDragPreviewRequested += Model.PreviewCameraDrag;
        FormationCanvas.CameraDragCompleted += Model.CompleteCameraDrag;
        FormationCanvas.CameraDragCanceled += Model.CancelCameraDrag;
        FormationCanvas.PositionDragStarted += Model.BeginPositionDrag;
        FormationCanvas.PositionDragPreviewRequested += Model.PreviewPositionDrag;
        FormationCanvas.PositionDragCompleted += Model.CompletePositionDrag;
        FormationCanvas.PositionDragCanceled += Model.CancelPositionDrag;
    }

    private void Rescan_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) =>
        Model.RefreshFiles();

    public void ReloadAfterFolderRecovery() => Model.ReloadSelected();

    private async void FormationList_SelectionChanged(
        object? sender, SelectionChangedEventArgs e)
    {
        if (_restoringFormationSelection || sender is not ListBox list)
            return;

        BattleFormationFileItem? requested = list.SelectedItem as BattleFormationFileItem;
        BattleFormationFileItem? current = Model.SelectedFile;
        if (ReferenceEquals(requested, current))
            return;

        if (current is not null && Model.IsDirty)
        {
            _restoringFormationSelection = true;
            list.SelectedItem = current;
            _restoringFormationSelection = false;

            if (TopLevel.GetTopLevel(this) is not Main_Window owner)
                return;

            PendingChangesDecision decision = await PendingChanges_Window.Show(owner,
                "Changing battles affects the current formation only.");
            if (decision == PendingChangesDecision.Cancel)
                return;
            if (decision == PendingChangesDecision.Save &&
                !await owner.SaveActiveEditorAsync())
                return;
            if (decision == PendingChangesDecision.Discard)
                Model.ReloadSelected();
        }

        Model.SelectedFile = requested;
    }

    private void EnemySelector_SynchronizeSelection(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_restoringEnemySelection || sender is not ComboBox selector ||
            selector.DataContext is not EnemySlotRow row)
            return;

        // Initial selection can arrive before the options are bound. A rejected
        // removal also restores the model during the binding update.
        // Wait until that update finishes before restoring the visible selection.
        Dispatcher.UIThread.Post(() =>
        {
            if (!ReferenceEquals(selector.DataContext, row) ||
                ReferenceEquals(selector.SelectedItem, row.SelectedEnemy))
                return;

            _restoringEnemySelection = true;
            try { selector.SetCurrentValue(ComboBox.SelectedItemProperty, row.SelectedEnemy); }
            finally { _restoringEnemySelection = false; }
        }, DispatcherPriority.Background);
    }

    private void ZoomOut_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) =>
        FormationCanvas.ZoomOut();

    private void ZoomIn_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) =>
        FormationCanvas.ZoomIn();

    private void ZoomFit_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) =>
        FormationCanvas.Fit();

    private void ResetCamera_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) =>
        RunHistoryAction(Model.ResetSelectedCamera);

    private void CenterCamera_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) =>
        FormationCanvas.CenterSelectedCamera();

    private void CameraCoordinate_ValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        if (sender is not NumericUpDown editor ||
            DataContext is not BattleFormationEditor_DataModel model || model.SelectedCamera is not { } camera)
            return;

        // Avalonia skips the source setter when a corrected value equals the
        // unchanged source. Clear that stale error after the binding has settled.
        Dispatcher.UIThread.Post(() =>
        {
            if (!ReferenceEquals(camera, model.SelectedCamera) || editor.Value is not decimal value)
                return;
            if (!decimal.TryParse(editor.Text, NumberStyles.Float | NumberStyles.AllowThousands,
                CultureInfo.CurrentCulture, out decimal textValue) || textValue != value)
                return;
            float committed = editor.Tag switch
            {
                "CameraX" => camera.CameraX,
                "CameraY" => camera.CameraY,
                "CameraZ" => camera.CameraZ,
                "ReferenceX" => camera.ReferenceX,
                "ReferenceY" => camera.ReferenceY,
                "ReferenceZ" => camera.ReferenceZ,
                "Roll" => camera.Roll,
                "ScreenDepth" => camera.ScreenDepth,
                _ => float.NaN
            };
            if ((float)value != committed)
                return;

            DataValidationErrors.ClearErrors(editor);
            RefreshCameraErrors();
        });
    }

    private void CameraCoordinate_PropertyChanged(object? sender, Avalonia.AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == DataValidationErrors.ErrorsProperty || e.Property == NumericUpDown.TextProperty)
            Dispatcher.UIThread.Post(RefreshCameraErrors);
    }

    private void RefreshCameraErrors()
    {
        if (DataContext is not BattleFormationEditor_DataModel model)
            return;
        model.CameraError = "";
        foreach (NumericUpDown field in this.GetVisualDescendants().OfType<NumericUpDown>())
        {
            if (field.Tag is not string)
                continue;
            if (DataValidationErrors.GetErrors(field) is { } errors)
            {
                foreach (object error in errors)
                {
                    model.CameraError = error is Exception exception
                        ? exception.GetBaseException().Message : error.ToString() ?? "Invalid camera value.";
                    return;
                }
            }
            if (!string.IsNullOrWhiteSpace(field.Text) &&
                (!decimal.TryParse(field.Text, NumberStyles.Float | NumberStyles.AllowThousands,
                    CultureInfo.CurrentCulture, out decimal value) || value < field.Minimum || value > field.Maximum))
            {
                model.CameraError = "Enter a valid number within the camera coordinate's allowed range.";
                return;
            }
        }
    }

    private void ResetPosition_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) =>
        Model.ResetSelectedPosition();
    private void Undo_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Undo();
    private void Redo_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Redo();
    private void UndoAll_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => UndoAll();

    private void PositionSelector_DropDownClosed(object? sender, EventArgs e)
    {
        if (sender is ComboBox { SelectedItem: FormationPositionRow position })
            FormationCanvas.CenterOn(position);
    }

    private async void Save_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is Main_Window owner &&
            !await owner.EnsureActiveProjectRegisteredAsync()) return;
        try
        {
            Model.Save();
        }
        catch (Exception ex)
        {
            await ShowError("Battle formation could not be saved", ex);
        }
    }
    private async void SaveAs_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is Main_Window owner)
            await owner.SaveAsActiveProjectAsync((master, _) =>
            {
                Model.SaveToMaster(master);
                return System.Threading.Tasks.Task.CompletedTask;
            });
    }

    private async System.Threading.Tasks.Task ShowError(string title, Exception ex)
    {
        if (TopLevel.GetTopLevel(this) is Main_Window owner)
            await RecoveryNotice_Window.Show(
                owner, title, ex.Message, Model.SelectedFile?.FullPath ?? "", false);
        else
            Model.Status = $"{title}: {ex.Message}";
    }
}
