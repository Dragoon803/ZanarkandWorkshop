using Avalonia.Controls;
using System;
using FFXProjectEditor.Modules.CharacterEditor;
using FFXProjectEditor.Modules.EquipmentEditor;

namespace FFXProjectEditor;

public partial class StartingGearGeneral_Control : UserControl
{
    public StartingGearGeneral_Control() => InitializeComponent();
    private void Choice_Opened(object? sender, EventArgs e) => EquipmentSelectionCommit.Opened(sender);
    private void Choice_Closed(object? sender, EventArgs e) => EquipmentSelectionCommit.Closed(sender, item => CommitChoice(sender, item));
    private void Choice_KeyUp(object? sender, Avalonia.Input.KeyEventArgs e) => EquipmentSelectionCommit.KeyUp(sender, e, item => CommitChoice(sender, item));
    private async void CommitChoice(object? sender, object item)
    {
        if (sender is not ComboBox { DataContext: GearChoiceField choice } box || item is not GearValueOption option ||
            DataContext is not StartingGearEditorModel model) return;
        if (choice.Label != "Type") { choice.Selected = option; return; }
        box.SelectedItem = choice.Selected;
        if (TopLevel.GetTopLevel(this) is not Window owner) return;
        box.IsEnabled = false;
        try
        {
            await model.ChangeTypeAsync(option.Value,
                message => EquipmentTransferCaution_Window.Confirm(owner, message, "Change equipped weapon to armor?"),
                () => ReferenceEquals(DataContext, model));
        }
        finally { box.IsEnabled = true; choice.Refresh(); }
    }
}
