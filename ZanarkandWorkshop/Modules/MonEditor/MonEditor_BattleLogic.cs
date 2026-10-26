using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using FFXProjectEditor.FfxLib.Atel;
using FFXProjectEditor.Modules.MonEditor;
using FFXProjectEditor.Services;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace FFXProjectEditor;

public partial class MonEditor_Control
{
    private byte[]? _approvedScript;
    private void UpdateBattleActionAvailability()
    {
        bool ready = DataModel.AiDocument != null && !_aiHexIsDirty && !_choosingWorkerJumpDestination;
        bool worker = ready && _selectedWorkerIndex >= 0;
        bool jump = worker && AiWorkerJumpOptions.SelectedItem is WorkerJumpChoice { Index: >= 0 };
        bool line = ready && AiStatementList.SelectedItem is AtelStatement;
        AiRemoveJumpButton.IsEnabled = jump;
        AiChangeWorkerJumpButton.IsEnabled = jump;
        AiWorkerJumpButton.IsEnabled = jump && AiWorkerJumpOptions.SelectedItem is WorkerJumpChoice { ScriptOffset: >= 0 };
        AiAddWorkerJumpButton.IsEnabled = worker;
        AiAddWorkerVariableButton.IsEnabled = worker;
        AiSetFunctionEntryButton.IsEnabled = worker && _selectedFunctionIndex >= 0 && line;
        AiAddLineButton.IsEnabled = line || (ready && DataModel.AiDocument!.Instructions.Count == 0);
        AiReplaceLineButton.IsEnabled = line;
        AiCopyLineButton.IsEnabled = line;
        AiDeleteLineButton.IsEnabled = line;
        bool paste = line && _battleScriptClipboard != null;
        AiPasteLineButton.IsEnabled = paste;
        AiInsertBeforeButton.IsEnabled = paste;
        AiInsertAfterButton.IsEnabled = paste;
    }
    private readonly HashSet<TextBox> _invalidLineInputs = [];
    private sealed record OperationChoice(byte Opcode)
    { public override string ToString() => $"{AtelOpcodeNames.GetName(Opcode)} [0x{Opcode:X2}]"; }
    private sealed record FunctionChoice(ushort Id, string Name)
    { public override string ToString() => $"{Name} [0x{Id:X4}]"; }

    private void AdvancedHexChanged(object? sender, RoutedEventArgs e)
    {
        bool show = (sender as CheckBox)?.IsChecked == true;
        AiAdvancedHexPane.IsVisible = show;
        AiWorkspace.ColumnDefinitions[0].Width = new GridLength(show ? 480 : 0);
        AppSettings_Service.Current.Editors.MonsterAi.HideManualHex = !show;
        SaveLogicVisibilityPreferences();
        if (show) Avalonia.Threading.Dispatcher.UIThread.Post(() => { AiAdvancedHexPane.UpdateLayout(); InitializeJumpDestinationOverlay(); });
    }

    private void ApplyReworkEdit(string description, int offset, Action<AtelScriptDocument> action)
    {
        try
        {
            var before = CaptureAiEditSnapshot();
            DataModel.EditScript(description, action, offset);
            CompleteAiEdit(before);
            var row = DataModel.AiDocument?.Statements.FirstOrDefault(s => s.Offset <= offset && s.Offset + s.ByteLength > offset);
            if (row != null)
            {
                if (!AiStatementList.Items.Cast<AtelStatement>().Contains(row)) AiWorkerList.SelectedIndex = 0;
                AiStatementList.SelectedItem = row; AiStatementList.ScrollIntoView(row); ActivateStatementEditor(row);
            }
            ShowMessageSuccess(description);
        }
        catch (Exception ex) { ShowMessageError(ex.Message); }
    }

    private void RemoveSelectedJump(object? sender, RoutedEventArgs e)
    {
        if (_selectedWorkerIndex < 0 || AiWorkerJumpOptions.SelectedItem is not WorkerJumpChoice jump)
        { ShowMessageError("Select a worker and jump entry first."); return; }
        int worker = _selectedWorkerIndex;
        ApplyReworkEdit("Removed jump entry; references to it are unresolved", 0, d => d.RemoveWorkerJump(worker, jump.Index));
    }

    private void SetFunctionEntryToLine(object? sender, RoutedEventArgs e)
    {
        if (_selectedWorkerIndex < 0 || _selectedFunctionIndex < 0 || AiStatementList.SelectedItem is not AtelStatement line)
        { ShowMessageError("Select a worker, a specific function, and the line that should become its entry."); return; }
        int worker = _selectedWorkerIndex, function = _selectedFunctionIndex;
        ApplyReworkEdit("Changed function entry", line.Offset, d => d.SetFunctionDestination(worker, function, line.Offset));
    }

    private void RefreshLiveLine(int offset)
    {
        // Keep the actual input controls alive so typing, focus and selection are not interrupted.
        _synchronizingStatementSelection = true;
        _synchronizingInstructionSelection = true;
        try
        {
            var doc = DataModel.AiDocument!;
            var range = GetActiveScriptRange();
            AiStatementList.ItemsSource = _selectedWorkerIndex < 0 ? doc.Statements : doc.Statements.Where(s => s.Offset >= range.Start && s.Offset < range.End).ToArray();
            AiInstructionList.ItemsSource = doc.Instructions;
            AiStatementList.SelectedItem = doc.Statements.FirstOrDefault(s => s.Offset <= offset && s.Offset + s.ByteLength > offset);
            AiHexText.Text = DataModel.AiHex;
            _aiHexIsDirty = false;
            AiApplyHexButton.IsEnabled = false;
            SetDirty(true);
            FooterStateChanged?.Invoke(this, EventArgs.Empty);
        }
        finally { _synchronizingStatementSelection = false; _synchronizingInstructionSelection = false; }
    }

    private void AttachSimpleLiveInput(TextBox input, int offset, int statementOffset, ushort? floatIndex = null,
        bool isolateSharedFloat = false)
    {
        bool sessionChanged = false;
        input.LostFocus += (_, _) => sessionChanged = false;
        input.TextChanged += (_, _) =>
        {
            if (_buildingGroupEditors || !input.IsVisible) return;
            try
            {
                var doc = DataModel.AiDocument!;
                Action<AtelScriptDocument> change;
                bool unchanged;
                if (floatIndex is ushort index)
                {
                    if (isolateSharedFloat) index = doc.Instructions.First(instruction => instruction.Offset == offset).Operand;
                    if (!float.TryParse(input.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
                        throw new FormatException("Enter a valid floating-point value.");
                    if (!float.IsFinite(value))
                        throw new FormatException("Enter a finite number; NaN and infinity are not allowed.");
                    unchanged = doc.TryGetFloatConstant(index, out float current) &&
                        BitConverter.SingleToInt32Bits(current) == BitConverter.SingleToInt32Bits(value);
                    change = d =>
                    {
                        if (isolateSharedFloat && d.GetFloatReferenceCount(index) > 1)
                        {
                            // Give this instruction its own value instead of changing
                            // unrelated operations that share the original constant.
                            int worker = d.GetWorkerIndexForCodeOffset(offset);
                            if (worker < 0) throw new InvalidOperationException("Select an instruction within a worker before editing its decimal value.");
                            int independent = d.AddFloatConstant(worker, value);
                            d.ReplaceInstructionOperand(offset, checked((ushort)independent));
                        }
                        else d.ReplaceFloatConstant(index, value);
                    };
                }
                else
                {
                    ushort value = GetSemanticChoices(doc.Instructions.First(i => i.Offset == offset)).Role == "Random range"
                        ? ParseRandomMaximum(input.Text) : MonEditor_DataModel.ParseOperandText(input.Text ?? "");
                    unchanged = doc.Instructions.First(i => i.Offset == offset).Operand == value;
                    change = d => d.ReplaceInstructionOperand(offset, value);
                }
                if (!unchanged)
                {
                    DataModel.EditScript("Edited Battle Logic value", change, statementOffset, !sessionChanged);
                    sessionChanged = true;
                    RefreshLiveLine(statementOffset);
                }
                _invalidLineInputs.Remove(input);
                ResolveNumericMessage(!unchanged);
                input.BorderBrush = Brushes.Gray;
                ToolTip.SetTip(input, null);
            }
            catch (Exception ex)
            {
                _invalidLineInputs.Add(input);
                input.BorderBrush = Brushes.OrangeRed;
                ToolTip.SetTip(input, ex.Message);
            }
        };
    }

    private void BuildCompleteLineEditor(AtelStatement statement)
    {
        _invalidLineInputs.Clear();
        _groupOperandEditors.Clear();
        AiGroupEditorPanel.Children.Clear();
        AiGroupEditorPanel.IsVisible = true;
        AiGroupEditorPanel.Children.Add(new TextBlock { Text = "Edit line — changes update the working copy immediately", FontWeight = FontWeight.Bold });
        foreach (var original in statement.Instructions)
        {
            int offset = original.Offset;
            var row = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3) };
            row.Children.Add(new TextBlock { Text = $"0x{offset:X4}", Width = 70, VerticalAlignment = VerticalAlignment.Center });
            var op = new ComboBox { Width = 205, ItemsSource = Enumerable.Range(0, 256).Select(n => new OperationChoice((byte)n)).ToArray() };
            op.SelectedIndex = original.Opcode;
            op.SelectionChanged += (_, _) =>
            {
                if (op.SelectedItem is not OperationChoice choice || choice.Opcode == DataModel.AiDocument!.Instructions.First(i => i.Offset == offset).Opcode) return;
                var current = DataModel.AiDocument.Instructions.First(i => i.Offset == offset);
                byte[] bytes = choice.Opcode < 0x80 ? [choice.Opcode] : [choice.Opcode, (byte)current.Operand, (byte)(current.Operand >> 8)];
                ApplyReworkEdit("Changed operation", statement.Offset, d => d.RewriteCode(offset, offset + current.Bytes.Length, bytes));
            };
            row.Children.Add(op);
            if (_choosingWorkerJumpDestination)
            {
                var destination = new Button { Content = "Target this instruction" };
                destination.Click += (_, _) => PreviewWorkerJumpDestination(offset, original.OpcodeName);
                row.Children.Add(destination);
            }
            if (IsJumpInstruction(original))
            {
                var go = new Button { Content = "Go to Destination", Margin = new Thickness(5, 0) };
                go.Click += (_, _) => { _activeJumpInstruction = DataModel.AiDocument!.Instructions.First(i => i.Offset == offset); Button_JumpToDestination(go, new RoutedEventArgs()); };
                row.Children.Add(go);
            }
            var semantic = GetSemanticChoices(original);
            if (original.HasOperand)
            {
                string role = semantic.Role ?? (original.Opcode is 0xB5 or 0xD8 ? "Function ID" : "Operand");
                row.Children.Add(new TextBlock { Text = role + ":", Margin = new Thickness(8, 0), VerticalAlignment = VerticalAlignment.Center });
                var value = new TextBox { Width = 125, Text = original.Operand.ToString(CultureInfo.InvariantCulture) };
                var format = new ComboBox { Width = 110, ItemsSource = new[] { "Decimal", "Hex", "Signed" }, SelectedIndex = original.Opcode == 0xAE ? 2 : semantic.Role == null ? 1 : 0 };
                bool formatting = false, sessionChanged = false;
                string Display(ushort bits) => format.SelectedIndex switch { 1 => $"0x{bits:X4}", 2 => unchecked((short)bits).ToString(CultureInfo.InvariantCulture), _ => bits.ToString(CultureInfo.InvariantCulture) };
                value.Text = Display(original.Operand);
                format.SelectionChanged += (_, _) => { if (formatting) return; formatting = true; value.Text = Display(DataModel.AiDocument!.Instructions.First(i => i.Offset == offset).Operand); formatting = false; };
                value.LostFocus += (_, _) => sessionChanged = false;
                value.TextChanged += (_, _) =>
                {
                    if (formatting) return;
                    try
                    {
                        ushort number = MonEditor_DataModel.ParseOperandText(value.Text ?? "");
                        if (format.SelectedIndex == 1 && !(value.Text ?? "").Trim().StartsWith("0x", StringComparison.OrdinalIgnoreCase) && !(value.Text ?? "").Trim().EndsWith("h", StringComparison.OrdinalIgnoreCase))
                        { formatting = true; format.SelectedIndex = 0; formatting = false; }
                        var current = DataModel.AiDocument!.Instructions.First(i => i.Offset == offset);
                        _invalidLineInputs.Remove(value); value.BorderBrush = Brushes.Gray;
                        if (current.Operand == number) return;
                        DataModel.EditScript("Edited " + role, d => d.ReplaceInstructionOperand(offset, number), statement.Offset, !sessionChanged);
                        sessionChanged = true; RefreshLiveLine(statement.Offset);
                    }
                    catch (Exception ex) { _invalidLineInputs.Add(value); value.BorderBrush = Brushes.OrangeRed; ToolTip.SetTip(value, ex.Message); }
                };
                row.Children.Add(value); row.Children.Add(format);
                if (semantic.Choices.Length > 0)
                {
                    var named = new ComboBox { Width = 270, Margin = new Thickness(5, 0), ItemsSource = semantic.Choices };
                    named.SelectedItem = semantic.Choices.FirstOrDefault(c => c.Value == original.Operand && c.Opcode == original.Opcode);
                    named.SelectionChanged += (_, _) =>
                    {
                        if (named.SelectedItem is OperandChoice c)
                            ApplyReworkEdit("Changed " + role, statement.Offset, d => d.ReplaceInstruction(offset, c.Opcode, c.Value));
                    };
                    row.Children.Add(named);
                }
                if (original.Opcode == 0xAF && DataModel.AiDocument!.TryGetFloatConstant(original.Operand, out float number))
                {
                    var floatBox = new TextBox { Width = 130, Text = number.ToString("R", CultureInfo.InvariantCulture) };
                    int references = DataModel.AiDocument.GetFloatReferenceCount(original.Operand);
                    row.Children.Add(new TextBlock { Text = $" Shared value ({references} references):", VerticalAlignment = VerticalAlignment.Center });
                    row.Children.Add(floatBox);
                    bool floatSession = false;
                    floatBox.LostFocus += (_, _) => floatSession = false;
                    floatBox.TextChanged += (_, _) =>
                    {
                        if (!float.TryParse(floatBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
                        { _invalidLineInputs.Add(floatBox); floatBox.BorderBrush = Brushes.OrangeRed; return; }
                        _invalidLineInputs.Remove(floatBox); floatBox.BorderBrush = Brushes.Gray;
                        try
                        {
                            var current = DataModel.AiDocument!.Instructions.First(i => i.Offset == offset);
                            if (DataModel.AiDocument.TryGetFloatConstant(current.Operand, out float old) && BitConverter.SingleToInt32Bits(old) == BitConverter.SingleToInt32Bits(v)) return;
                            DataModel.EditScript("Edited shared float", d => d.ReplaceFloatConstant(current.Operand, v), statement.Offset, !floatSession);
                            floatSession = true; RefreshLiveLine(statement.Offset);
                        }
                        catch (Exception ex) { ShowMessageError(ex.Message); }
                    };
                    var independent = new Button { Content = "Make independent", Margin = new Thickness(5, 0) };
                    independent.Click += (_, _) => ApplyReworkEdit("Created independent float value", statement.Offset, d =>
                    {
                        int worker = d.GetWorkerIndexForCodeOffset(offset);
                        if (worker < 0) worker = 0;
                        var current = d.Instructions.First(i => i.Offset == offset);
                        d.TryGetFloatConstant(current.Operand, out float existing);
                        int index = d.AddFloatConstant(worker, existing);
                        d.ReplaceInstructionOperand(offset, checked((ushort)index));
                    });
                    row.Children.Add(independent);
                }
            }
            AiGroupEditorPanel.Children.Add(row);
        }
    }

    public async Task<bool> PrepareBattleScriptSaveAsync()
    {
        // Approval belongs to this save attempt only; canceling cannot retain
        // permission from an earlier attempt.
        _approvedScript = null;
        if (_invalidLineInputs.Count > 0) { ShowMessageError("Complete or correct the highlighted numeric fields before saving."); return false; }
        if (_aiHexIsDirty)
        {
            Button_ValidateAi(null, new RoutedEventArgs());
            if (_aiHexIsDirty || _lastAiActionException != null) return false;
        }
        var doc = DataModel.AiDocument;
        if (doc == null) return true;
        var warnings = DataModel.GetAiSaveWarnings();
        if (warnings.Count > 0 && TopLevel.GetTopLevel(this) is Window owner)
        {
            bool accepted = await AiLogicWarningsWindow.Show(owner, warnings);
            if (!accepted) return false;
        }
        else if (warnings.Count > 0) return false;
        _approvedScript = (byte[])doc.Bytes.Clone();
        return true;
    }

    private bool HasSaveApproval()
    {
        // Consume the approval even if validation or writing subsequently fails.
        // The next save must review unresolved warnings again.
        var approvedScript = _approvedScript;
        _approvedScript = null;
        if (_aiHexIsDirty) { ShowMessageError("Apply and review pending hex edits before saving."); return false; }
        if (_invalidLineInputs.Count > 0) { ShowMessageError("Correct incomplete numeric input before saving."); return false; }
        var doc = DataModel.AiDocument;
        if (doc == null || DataModel.GetAiSaveWarnings().Count == 0 || approvedScript?.SequenceEqual(doc.Bytes) == true) return true;
        ShowMessageError("Review the Battle Script warnings using Save before writing this script.");
        return false;
    }

    private void BeginAddLine(object? sender, RoutedEventArgs e) => BuildOperationEditor(true);
    private void BeginReplaceLine(object? sender, RoutedEventArgs e) => BuildOperationEditor(false);

    private void BuildOperationEditor(bool insert)
    {
        BuildReadableOperationEditor(insert);
    }

    private void BuildManualOperationEditor(bool insert)
    {
        var selected = AiStatementList.SelectedItem as AtelStatement;
        if (selected == null && insert && DataModel.AiDocument?.Instructions.Count == 0)
            selected = new AtelStatement(new[] { new AtelInstruction(0, 0, new byte[] { 0 }) }, "Empty script");
        if (selected == null)
        { ShowMessageError("Select an existing Battle Logic line as the insertion or replacement point."); return; }
        AiGroupEditorPanel.Children.Clear(); AiGroupEditorPanel.IsVisible = true;
        var panel = AiGroupEditorPanel;
        panel.Children.Add(new TextBlock { Text = insert ? "Add New Line" : "Change Operation", FontWeight = FontWeight.Bold });
        var readable = new Button { Content = "Back to readable operations" };
        readable.Click += (_, _) => BuildReadableOperationEditor(insert);
        panel.Children.Add(readable);
        var placement = new ComboBox { ItemsSource = new[] { "Before selected line", "After selected line" }, SelectedIndex = 0, IsVisible = insert, Width = 240 };
        panel.Children.Add(placement);
        var functions = new ComboBox { Width = 440, PlaceholderText = "Choose a known function (or edit instructions below)", ItemsSource = AtelDecompiler.KnownCalls.Select(c => new FunctionChoice(c.Key, c.Value)).ToArray() };
        panel.Children.Add(functions);
        var fields = new StackPanel { Spacing = 4 };
        panel.Children.Add(fields);
        var rows = new List<(ComboBox Op, TextBox Value, TextBlock Label)>();
        var preview = new TextBlock { TextWrapping = TextWrapping.Wrap, MaxWidth = 1100 };
        byte[]? built = null;
        var commit = new Button { Content = insert ? "Insert Line" : "Replace Line" };
        void UpdatePreview()
        {
            try
            {
                var bytes = new List<byte>();
                foreach (var row in rows)
                {
                    byte opcode = ((OperationChoice)row.Op.SelectedItem!).Opcode;
                    bytes.Add(opcode); row.Value.IsVisible = opcode >= 0x80;
                    if (opcode >= 0x80) { ushort operand = MonEditor_DataModel.ParseOperandText(row.Value.Text ?? ""); bytes.Add((byte)operand); bytes.Add((byte)(operand >> 8)); }
                }
                built = bytes.ToArray();
                var instructions = new List<AtelInstruction>();
                for (int i = 0; i < built.Length;) { int length = built[i] >= 0x80 ? 3 : 1; instructions.Add(new AtelInstruction(i, built[i], built.AsSpan(i, length).ToArray())); i += length; }
                preview.Text = string.Join(Environment.NewLine, AtelDecompiler.Translate(instructions).Select(s => s.Translation));
                commit.IsEnabled = built.Length > 0;
            }
            catch (Exception ex) { built = null; commit.IsEnabled = false; preview.Text = "Complete the arguments: " + ex.Message; }
        }
        void AddInstruction(byte opcode, string value, string label)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            var name = new TextBlock { Text = label, Width = 180, VerticalAlignment = VerticalAlignment.Center };
            var operation = new ComboBox { Width = 240, ItemsSource = Enumerable.Range(0, 256).Select(n => new OperationChoice((byte)n)).ToArray(), SelectedIndex = opcode };
            var input = new TextBox { Width = 160, Text = value, Watermark = "Decimal or 0xHEX" };
            var remove = new Button { Content = "Remove" };
            var entry = (operation, input, name);
            rows.Add(entry); row.Children.Add(name); row.Children.Add(operation); row.Children.Add(input); row.Children.Add(remove); fields.Children.Add(row);
            operation.SelectionChanged += (_, _) => UpdatePreview(); input.TextChanged += (_, _) => UpdatePreview();
            remove.Click += (_, _) => { rows.Remove(entry); fields.Children.Remove(row); UpdatePreview(); };
        }
        functions.SelectionChanged += (_, _) =>
        {
            if (functions.SelectedItem is not FunctionChoice call) return;
            var previousCall = selected.Instructions.LastOrDefault(i => i.Opcode is 0xB5 or 0xD8);
            var oldRoles = previousCall == null ? null : AtelDecompiler.GetCallParameters(previousCall.Operand);
            var oldArgs = previousCall == null ? [] : selected.Instructions.TakeWhile(i => i.Offset != previousCall.Offset).ToArray();
            fields.Children.Clear(); rows.Clear();
            foreach (string role in AtelDecompiler.GetCallParameters(call.Id) ?? [])
            {
                int oldIndex = oldRoles == null ? -1 : Array.IndexOf(oldRoles, role);
                var argument = !insert && oldRoles != null && oldArgs.Length == oldRoles.Length && oldIndex >= 0 ? oldArgs[oldIndex] : null;
                AddInstruction(argument?.Opcode ?? 0xAE, argument?.Operand.ToString(CultureInfo.InvariantCulture) ?? "", AtelDisplayNames.Parameter(role) + (argument == null ? " (required)" : ""));
            }
            AddInstruction(insert ? (byte)0xD8 : previousCall?.Opcode ?? 0xD8, call.Id.ToString(CultureInfo.InvariantCulture), "Function");
            UpdatePreview();
        };
        if (!insert) foreach (var i in selected.Instructions) AddInstruction(i.Opcode, i.Operand.ToString(CultureInfo.InvariantCulture), "Instruction");
        var add = new Button { Content = "Add Instruction / Unknown Operation" };
        add.Click += (_, _) => { AddInstruction(0xAE, "", "Operand"); UpdatePreview(); };
        panel.Children.Add(add); panel.Children.Add(new TextBlock { Text = "Preview", FontWeight = FontWeight.Bold }); panel.Children.Add(preview);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var cancel = new Button { Content = "Cancel" }; cancel.Click += (_, _) => ActivateStatementEditor(selected);
        actions.Children.Add(commit); actions.Children.Add(cancel); panel.Children.Add(actions);
        commit.Click += (_, _) =>
        {
            if (built == null) return;
            int start = DataModel.AiDocument!.Instructions.Count == 0 ? 0 : insert && placement.SelectedIndex == 1 ? selected.Offset + selected.ByteLength : selected.Offset;
            int end = insert ? start : selected.Offset + selected.ByteLength;
            ApplyReworkEdit(insert ? "Inserted Battle Logic" : "Replaced Battle Logic", start,
                d => d.RewriteCode(start, end, built, preserveFunctionEntryAtInsertion: insert && placement.SelectedIndex == 0));
        };
        UpdatePreview(); FocusSelectionEditor();
    }
}
