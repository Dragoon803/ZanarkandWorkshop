using FFXProjectEditor.FfxLib.Atel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace FFXProjectEditor.Modules.MonEditor;

internal sealed class AiLogicWarningsWindow : Window
{
    internal sealed record WarningGroup(string Heading, string Affected, string Guidance, int Count);

    internal static IReadOnlyList<WarningGroup> GroupWarnings(IReadOnlyList<AtelLogicWarning> warnings)
    {
        var groups = new List<WarningGroup>();
        foreach (var group in warnings.GroupBy(warning => (warning.WorkerIndex, warning.Kind)))
        {
            string worker = group.Key.WorkerIndex < 0 ? "Unassigned Worker" : $"W{group.Key.WorkerIndex:X2}";
            string title;
            string guidance;
            switch (group.Key.Kind)
            {
                case AtelLogicWarningKind.MissingJumpDestination:
                    title = "Missing Jump Destinations";
                    guidance = "These jumps have no valid destination. Select each jump in Worker Setup and use Choose Destination to select a line in the same worker.";
                    if (group.Any(warning => warning.InstructionOffset.HasValue))
                        guidance += " If a jump is not listed, use Add Jump or change the instruction to an existing jump.";
                    break;
                case AtelLogicWarningKind.JumpToAnotherWorker:
                    title = "Jump Destinations in Another Worker";
                    guidance = "These jumps point to a different worker. In Worker Setup, select the worker shown above and use Choose Destination to select a line within that worker for each jump.";
                    break;
                case AtelLogicWarningKind.MissingFunctionStart:
                    title = "Missing Function Starts";
                    guidance = "These functions have no valid starting line. Select the worker and function, select its intended first Battle Logic line, then use Set Function Start in Worker Setup.";
                    break;
                case AtelLogicWarningKind.MissingFunctionEnding:
                    title = "Functions May Continue into Other Code";
                    guidance = "These functions may continue past their last line. Review the final operation and add an appropriate ending, such as Return, or a jump to the intended next line.";
                    break;
                case AtelLogicWarningKind.UnassignedInstruction:
                    title = "Instructions Outside a Function";
                    guidance = "The editor cannot identify a worker or function for these instructions. Review which function should contain them and use Set Function Start to correct its starting line, or undo the edit that left them outside a function.";
                    break;
                case AtelLogicWarningKind.MissingVariable:
                    title = "Variables Not Available in This Worker";
                    guidance = "These instructions use variables that this worker does not have. Choose an existing variable, or use Add Variable in Worker Setup and assign it a value before reading it.";
                    break;
                case AtelLogicWarningKind.MissingNumber:
                    title = "Missing Number Values";
                    guidance = "These instructions refer to number values that do not exist in this worker. Edit each affected line to select or enter a valid number value.";
                    break;
                case AtelLogicWarningKind.InvalidNumber:
                    title = "Invalid Number Values";
                    guidance = "These instructions use a value that is not a finite number. Edit each affected line and replace the value with a regular number, such as 0 or 1.5.";
                    break;
                case AtelLogicWarningKind.UnknownOperation:
                    title = "Operations the Editor Cannot Check";
                    guidance = "The editor does not recognize these operations or calls, so it cannot check their inputs or behavior. Review the affected lines and undo unintended edits, or replace them with supported operations using Change Operation. An unrecognized operation is not necessarily invalid.";
                    break;
                case AtelLogicWarningKind.MissingInputs:
                    title = "Operations with Missing Inputs";
                    guidance = "The editor could not find all the input values needed by these operations. Review each affected Battle Logic line and the values supplied before it; correct the inputs or undo the edit that removed them.";
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(warnings));
            }

            var affected = new List<string>();
            int[] jumps = group.Where(warning => warning.JumpIndex.HasValue)
                .Select(warning => warning.JumpIndex!.Value).Distinct().OrderBy(index => index).ToArray();
            if (jumps.Length > 0)
                affected.Add("Affected jumps: " + string.Join(", ", jumps.Select(index => $"Jump j{index:X2}")));

            var instructions = new List<string>();
            foreach (var warning in group)
            {
                // A cross-worker warning's location describes the destination,
                // not an instruction in the worker that owns the affected jump.
                if (warning.Kind == AtelLogicWarningKind.JumpToAnotherWorker) continue;
                string function = warning.FunctionName == null ? "" : AtelDisplayNames.Routine(warning.FunctionName);
                if (warning.InstructionOffset is int offset)
                {
                    string name = InstructionName(warning.InstructionName);
                    string location = function.Length == 0 ? $"line {offset:X4}" : $"{function}, line {offset:X4}";
                    string jump = warning.JumpIndex.HasValue ? $" → Jump j{warning.JumpIndex.Value:X2}" : "";
                    instructions.Add($"{name}{jump} ({location})");
                }
                else if (function.Length > 0)
                    instructions.Add(function);
            }
            if (instructions.Count > 0)
                affected.Add("Affected " + (group.Key.Kind == AtelLogicWarningKind.MissingFunctionStart ? "functions" : "instructions") +
                    ":\n" + string.Join("\n", instructions.Distinct()));
            if (group.Key.WorkerIndex < 0 && jumps.Length > 0)
                guidance = "The editor cannot identify the worker for these jumps. Correct the function's starting line first, then review each jump's destination in its worker.";

            groups.Add(new WarningGroup($"{worker}: {title} ({group.Count()})", string.Join("\n\n", affected), guidance, group.Count()));
        }
        return groups;
    }

    private static string InstructionName(string? name)
    {
        if (name == null) return "Battle Logic operation";
        if (name.StartsWith("OP_", StringComparison.Ordinal)) return "Unrecognized operation " + name[3..];
        return name switch
        {
            "PUSH_FLOAT_REF" => "Read Number Value",
            "PUSH_INT32_REF" => "Read Integer Value",
            "PUSH_INT16" => "Use Integer Value",
            "GET_VARIABLE" => "Read Variable",
            "SET_VARIABLE" => "Set Variable",
            "GET_ARRAY" => "Read Array Value",
            "SET_ARRAY" => "Set Array Value",
            "CALL_VOID" => "Call",
            "JUMP_TRUE" => "Jump If True",
            "JUMP_FALSE" => "Jump If False",
            "TEST_JUMP" => "Check and Jump",
            "TEST_JUMP_TRUE" => "Check and Jump If True",
            "TEST_JUMP_FALSE" => "Check and Jump If False",
            "NOP" => "No Operation",
            "EQ" => "Equal To",
            "NE" => "Not Equal To",
            "GT" => "Greater Than",
            "LT" => "Less Than",
            "GTE" => "Greater Than or Equal To",
            "LTE" => "Less Than or Equal To",
            "GT_UNSIGNED" => "Greater Than (Unsigned)",
            "LT_UNSIGNED" => "Less Than (Unsigned)",
            "GTE_UNSIGNED" => "Greater Than or Equal To (Unsigned)",
            "LTE_UNSIGNED" => "Less Than or Equal To (Unsigned)",
            "SUB" => "Subtract",
            "MUL" => "Multiply",
            "DIV" => "Divide",
            "MOD" => "Remainder",
            "DUP" => "Duplicate Value",
            _ => AtelDisplayNames.Words(name.ToLowerInvariant())
        };
    }

    public static Task<bool> Show(Window owner, IReadOnlyList<AtelLogicWarning> warnings)
    {
        var window = new AiLogicWarningsWindow { Title = "Battle Script Warnings", Width = 850, Height = 620, MinWidth = 500, MinHeight = 350, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var cancel = new Button { Content = "Cancel" };
        var save = new Button { Content = "Save Anyway" };
        cancel.Click += (_, _) => window.Close(false);
        save.Click += (_, _) => window.Close(true);
        var content = new StackPanel { Spacing = 16 };
        foreach (var group in GroupWarnings(warnings))
        {
            content.Children.Add(new Border
            {
                BorderBrush = Brushes.DimGray, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(12),
                Child = new StackPanel
                {
                    Spacing = 10,
                    Children =
                    {
                        new TextBlock { Text = group.Heading, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap },
                        new SelectableTextBlock { Text = group.Affected, TextWrapping = TextWrapping.Wrap },
                        new TextBlock { Text = group.Guidance, TextWrapping = TextWrapping.Wrap }
                    }
                }
            });
        }
        content.Children.Add(new Expander
        {
            Header = "Technical Details", IsExpanded = false, HorizontalAlignment = HorizontalAlignment.Stretch,
            Content = new TextBox
            {
                Text = string.Join("\n\n", warnings.Select(warning => warning.TechnicalDetails)),
                IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap
            }
        });
        window.Content = new Grid
        {
            Margin = new Thickness(20), RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            Children =
            {
                new TextBlock { Text = $"{warnings.Count} {(warnings.Count == 1 ? "issue" : "issues")} found in the Battle Script. Review the affected lines before saving.\nEach reported issue is counted, including separate instructions that use the same jump.", TextWrapping = TextWrapping.Wrap },
                new ScrollViewer { [Grid.RowProperty] = 1, Content = content, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, Margin = new Thickness(0,12) },
                new StackPanel { [Grid.RowProperty] = 2, Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 12, Children = { cancel, save } }
            }
        };
        return window.ShowDialog<bool>(owner);
    }
}
