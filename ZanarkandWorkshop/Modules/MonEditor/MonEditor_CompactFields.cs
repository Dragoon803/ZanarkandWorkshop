using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using FFXProjectEditor.FfxLib.Atel;
using System;
using System.Linq;

namespace FFXProjectEditor;

public partial class MonEditor_Control
{
    private sealed record CompactOperandField(StackPanel Panel, ComboBox? Options, TextBox? Input, ComboBox? Category);

    // Shared by live line editing and the staged Add/Change operation forms.
    private CompactOperandField CreateCompactOperandField(string role, OperandChoice[] choices,
        AtelInstruction instruction, Action changed, Action? modeChanged = null, string? caption = null, bool preserveUnlistedValue = true)
    {
			var field = new StackPanel
			{
				Orientation = Avalonia.Layout.Orientation.Vertical,
				Width = 190,
				HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
				Margin = new Avalonia.Thickness(4, 0)
			};
			var label = new TextBlock
			{
                Text = (caption ?? AtelDisplayNames.Field(role)) + ":",
				VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
				HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
				Margin = new Avalonia.Thickness(0, 0, 0, 3)
			};
            ComboBox? options = null;
            ComboBox? referenceKind = null;
            TextBox? valueText = null;
            if (IsActorReferenceRole(role))
            {
                referenceKind = new ComboBox
                {
                    ItemsSource = ActorReferenceKinds,
                    Width = 190,
                    HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
                    Margin = new Avalonia.Thickness(0, 0, 0, 4)
                };
                options = new ComboBox
                {
                    Width = 190,
                    HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch
                };
                ActorReferenceKindChoice detected = DetectActorReferenceKind(instruction);
                referenceKind.SelectedItem = detected;
                PopulateActorReferenceOptions(options, detected, instruction);
                referenceKind.SelectionChanged += (_, _) =>
                {
                    if (referenceKind.SelectedItem is ActorReferenceKindChoice kind)
                        PopulateActorReferenceOptions(options, kind, instruction, selectFirst: true);
                    changed();
                };
            }
            else if (IsCommandRole(role))
            {
                referenceKind = new ComboBox
                {
                    ItemsSource = CommandEditorKinds,
                    Width = 190,
                    HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
                    Margin = new Avalonia.Thickness(0, 0, 0, 4)
                };
                options = new ComboBox
                {
                    Width = 190,
                    HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch
                };
                CommandEditorKindChoice detected = DetectCommandEditorKind(instruction);
                referenceKind.SelectedItem = detected;
                PopulateCommandOptions(options, detected, instruction);
                referenceKind.SelectionChanged += (_, _) =>
                {
                    if (referenceKind.SelectedItem is CommandEditorKindChoice kind)
                        PopulateCommandOptions(options, kind, instruction, selectFirst: true);
                    changed();
                };
            }
            else if (IsStatPropertyRole(role))
            {
                referenceKind = new ComboBox
                {
                    ItemsSource = StatPropertyGroups,
                    Width = 190,
                    HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
                    Margin = new Avalonia.Thickness(0, 0, 0, 4)
                };
                options = new ComboBox
                {
                    Width = 190,
                    HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch
                };
                StatPropertyGroupChoice detected = DetectStatPropertyGroup(instruction);
                referenceKind.SelectedItem = detected;
                PopulateStatPropertyOptions(options, detected, instruction);
                referenceKind.SelectionChanged += (_, _) =>
                {
                    if (referenceKind.SelectedItem is StatPropertyGroupChoice group)
                        PopulateStatPropertyOptions(options, group, instruction, selectFirst: true);
                    changed();
                };
            }
            else if (choices.Length > 0)
            {
				options = new ComboBox
				{
					ItemsSource = choices,
					Width = 190,
					HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch
				};
                options.SelectedItem = role == "Comparison"
                    ? choices.FirstOrDefault(choice => choice.Opcode == instruction.Opcode)
                    : choices.FirstOrDefault(choice => choice.Value == instruction.Operand && choice.Opcode == instruction.Opcode);
            }
            else
            {
				valueText = new TextBox
				{
					Text = $"0x{instruction.Operand:X4}", Width = 190,
					HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
					FontFamily = new FontFamily("Consolas")
				};
			}
            if (options != null)
            {
                if (options.SelectedItem == null && preserveUnlistedValue)
                {
                    var current = new OperandChoice("Unlisted Value", instruction.Operand, instruction.Opcode);
                    options.ItemsSource = options.Items.Cast<OperandChoice>().Append(current).ToArray();
                    options.SelectedItem = current;
                }
                valueText = new TextBox { Text = $"0x{instruction.Operand:X4}", Width = 190, IsVisible = false, FontFamily = new FontFamily("Consolas") };
            }
            if (role == "Random range" && valueText != null)
            {
                valueText.Name = "RandomMaximum";
                valueText.Text = (instruction.Operand - 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                valueText.Watermark = "Max Range Value";
                ToolTip.SetTip(valueText, AtelDisplayNames.RandomRangeNote);
            }
			field.Children.Add(label);
			if (referenceKind != null) field.Children.Add(referenceKind);
			if (options != null) field.Children.Add(options);
			if (valueText != null) { field.Children.Add(valueText); }
			if (options != null)
				options.SelectionChanged += (_, _) => changed();

        if (options != null && valueText != null)
        {
            var numeric = valueText;
            var picker = options;
            var manual = new Button { Content = "Manual value", HorizontalAlignment = HorizontalAlignment.Left, Padding = new Avalonia.Thickness(5, 2), Margin = new Avalonia.Thickness(0, 3, 0, 0) };
            manual.Click += (_, _) =>
            {
                bool useNumber = !numeric.IsVisible;
                label.Text = (useNumber && role == "Command" ? "Command ID" : caption ?? AtelDisplayNames.Field(role)) + ":";
                if (useNumber && picker.SelectedItem is OperandChoice selected) numeric.Text = role == "Random range" ? (selected.Value - 1).ToString(System.Globalization.CultureInfo.InvariantCulture) : $"0x{selected.Value:X4}";
                numeric.IsVisible = useNumber; picker.IsVisible = !useNumber;
                if (referenceKind != null) referenceKind.IsVisible = !useNumber;
                manual.Content = useNumber ? "Use list" : "Manual value";
                if (useNumber) numeric.Focus();
                if (useNumber) modeChanged?.Invoke(); else changed();
            };
            field.Children.Add(manual);
        }
        if (role == "Random range")
        {
            var note = new TextBlock { Text = AtelDisplayNames.RandomRangeNote, TextWrapping = TextWrapping.Wrap };
            note.Classes.Add("infoNote"); field.Children.Add(note);
        }
        return new(field, options, valueText, referenceKind);
    }
}
