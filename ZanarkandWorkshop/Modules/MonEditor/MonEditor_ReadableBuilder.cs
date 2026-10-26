using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using FFXProjectEditor.FfxLib.Atel;
using FFXProjectEditor.Modules.MonEditor;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace FFXProjectEditor;

public partial class MonEditor_Control
{
    private sealed record ReadableOperation(string Name, ushort? Function = null, byte Opcode = 0)
    { public override string ToString() => Name; }
    private sealed record ReadableValue(string Name, ushort Value, byte Opcode = 0xAE, string? DisplayOverride = null)
    { public override string ToString() => Name; }

    private static string ReadableName(string name) => name.Contains('?') ? name : AtelDisplayNames.Words(name);

    private static string FriendlyReadablePreview(string text)
    {
        foreach (var call in AtelDecompiler.KnownCalls.OrderByDescending(c => c.Value.Length))
            text = text.Replace(call.Value, ReadableName(call.Value.Split('.').Last()));
        text = System.Text.RegularExpressions.Regex.Replace(text, @"\s+\[0x[0-9A-Fa-f]+\]|\s+\(0x[0-9A-Fa-f]+\)", "");
        text = System.Text.RegularExpressions.Regex.Replace(text, @",\s*unused=0(?=,|\))", "");
        text = AtelDisplayNames.Translation(text);
        text = System.Text.RegularExpressions.Regex.Replace(text,
            @"\(Get Random Value\(\) % (?<divisor>[0-9]+)\)", m =>
                int.TryParse(m.Groups["divisor"].Value, out int divisor) && divisor is > 0 and <= 32767
                    ? $"Random Value (0 to {divisor - 1})" : m.Value);
        return text;
    }

    private static ushort ParseRandomMaximum(string? text)
    {
        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int max) || max < 0 || max > 32766)
            throw new InvalidOperationException("Enter a maximum from 0 to 32766.");
        return (ushort)(max + 1);
    }

    private void BuildReadableOperationEditor(bool insert)
    {
        var doc = DataModel.AiDocument;
        var selected = AiStatementList.SelectedItem as AtelStatement;
        if (doc == null) return;
        if (selected == null && insert && doc.Instructions.Count == 0)
            selected = new AtelStatement([new AtelInstruction(0, 0x3C, [0x3C])], "Empty script");
        if (selected == null) { ShowMessageError("Select a Battle Logic line first."); return; }
        var source = selected;
        var panel = AiGroupEditorPanel;
        panel.Children.Clear(); panel.IsVisible = true;
        _invalidLineInputs.Clear();
        panel.Children.Add(new TextBlock { Text = insert ? "Add New Line" : "Change Operation", FontWeight = FontWeight.Bold });
        var placement = new ComboBox { Width = 260, ItemsSource = new[] { "Before selected line", "After selected line" }, SelectedIndex = 0, IsVisible = insert };

        bool HasResult(ushort function) => function is 0x00A9 or 0x700F or 0x7010 or 0x7019 or 0x701A or 0x701E or 0x7021 or 0x70B0 or 0x70E0
            || doc.Instructions.Any(i => i.Opcode == 0xB5 && i.Operand == function);
        var operations = AtelDecompiler.KnownCalls
            .Where(c => AtelDecompiler.GetCallParameters(c.Key) is { } roles && !roles.Any(r =>
                r.Contains("unknown", StringComparison.OrdinalIgnoreCase) || r.Contains('?') ||
                r.Length > 1 && r[0] == 'p' && r[1..].All(char.IsDigit)))
            .Select(c => new ReadableOperation(c.Key switch {
                0x70AB => "Set Self Stat", 0x70B2 => "Set Motion Property", 0x7018 => "Set Character Stat",
                0x700B => "Perform Command", 0x705A => "Force Perform Command",
                0x7010 => "Find Matching Character", 0x701E => "Count Character Overlap", _ => ReadableName(c.Value.Split('.').Last()) }, c.Key))
            .OrderBy(c => c.Name).ToList();
        operations.Insert(0, new("Return from this function", Opcode: 0x3C));
        operations.Insert(1, new("Jump To", Opcode: 0xB0));
        operations.Insert(2, new("Set Variable", Opcode: 0xA0));
        operations.Insert(3, new("If Condition, Jump", Opcode: 0xD7));
        const double fieldWidth = 260;
        var operation = new ComboBox { Width = fieldWidth, ItemsSource = operations, PlaceholderText = "Choose an operation" };
        var header = new WrapPanel { Orientation = Orientation.Horizontal };
        StackPanel HeaderField(string label, Control control)
        {
            var column = new StackPanel { Width = fieldWidth, Spacing = 3, Margin = new Avalonia.Thickness(4, 0, 12, 6), HorizontalAlignment = HorizontalAlignment.Left };
            column.Children.Add(new TextBlock { Text = AtelDisplayNames.Field(label) + ":", HorizontalAlignment = HorizontalAlignment.Left });
            column.Children.Add(control); return column;
        }
        header.Children.Add(HeaderField("Operation", operation));
        var placementColumn = HeaderField("Placement", placement); placementColumn.IsVisible = insert;
        header.Children.Add(placementColumn); panel.Children.Add(header);
        var statementPrefix = new WrapPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(statementPrefix);
        var explanation = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.LightSkyBlue };
        panel.Children.Add(explanation);
        Panel fields = new StackPanel { Spacing = 6 }; panel.Children.Add(fields);
        var preview = new TextBlock {
            Name = "AiReadablePreviewText", TextWrapping = TextWrapping.Wrap,
            HorizontalAlignment = HorizontalAlignment.Stretch, TextAlignment = TextAlignment.Left,
            FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White
        };
        var footer = AiReadableFooter; footer.IsVisible = true;
        var previewRow = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        previewRow.Children.Add(new TextBlock {
            Name = "AiReadablePreviewLabel", Text = "Preview", FontWeight = FontWeight.Bold,
            FontSize = 14, Foreground = Brushes.LightSkyBlue,
            VerticalAlignment = VerticalAlignment.Top, Margin = new Avalonia.Thickness(0, 0, 14, 0)
        });
        var previewScroll = new ScrollViewer {
            Content = preview, MaxHeight = 90,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto
        };
        Grid.SetColumn(previewScroll, 1); previewRow.Children.Add(previewScroll);
        footer.Children.Add(new Border {
            Name = "AiReadablePreviewCard", Background = Brush.Parse("#172B38"),
            BorderBrush = Brushes.LightSkyBlue, BorderThickness = new Avalonia.Thickness(3, 0, 0, 0),
            Padding = new Avalonia.Thickness(12, 10), Child = previewRow
        });
        var commit = new Button { Content = insert ? "Insert Line" : "Replace Line", IsEnabled = false };
        var cancel = new Button { Content = "Cancel" };
        cancel.Click += (_, _) => ActivateStatementEditor(source);
        var manual = new Button { Content = "Edit instructions in Byte Edit Mode" };
        manual.Click += (_, _) => { AiManualMode.IsChecked = true; BuildManualOperationEditor(insert); };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        actions.Children.Add(commit); actions.Children.Add(cancel); actions.Children.Add(manual); footer.Children.Add(actions);
        var builders = new List<Func<AtelScriptDocument, byte[]>>();
        var refreshValueFields = new List<Action>();
        bool building = false;
        byte callOpcode = 0xD8;
        ComboBox? outcome = null;
        Func<AtelScriptDocument, byte[]>? destination = null;
        Func<AtelScriptDocument, byte[]>? resultVariable = null;
        Func<byte[]>? randomRange = null;
        byte[] Encode(byte opcode, ushort value = 0) => opcode < 0x80 ? [opcode] : [opcode, (byte)value, (byte)(value >> 8)];
        byte[] Build(AtelScriptDocument target)
        {
            if (operation.SelectedItem is not ReadableOperation choice) throw new InvalidOperationException("Choose an operation.");
            var bytes = builders.SelectMany(b => b(target)).ToList();
            if (choice.Function is ushort function)
            {
                int action = outcome?.SelectedIndex ?? 0;
                var rangeBytes = randomRange?.Invoke() ?? [];
                if (rangeBytes.Length > 0 && action == 0 && callOpcode == 0xD8)
                    throw new InvalidOperationException("Store the random result in a variable or use it as a condition.");
                bytes.AddRange(Encode(action != 0 || rangeBytes.Length > 0 ? (byte)0xB5 : callOpcode, function));
                bytes.AddRange(rangeBytes);
                if (action is 1 or 2)
                {
                    var jump = destination!(target); jump[0] = action == 1 ? (byte)0xD7 : (byte)0xD6; bytes.AddRange(jump);
                }
                if (action == 3) bytes.AddRange(resultVariable!(target));
            }
            else if (choice.Opcode == 0x3C) bytes.Add(0x3C);
            return bytes.ToArray();
        }
        void Update()
        {
            if (building) return;
            building = true;
            try
            {
                foreach (var refresh in refreshValueFields.ToArray()) refresh();
            }
            finally { building = false; }
            RefreshDraftPropertyCaptions(panel);
            try
            {
                var draft = AtelScriptDocument.Read(doc.Bytes.ToArray());
                var bytes = Build(draft);
                int start = doc.Instructions.Count == 0 ? 0 : insert && placement.SelectedIndex == 1 ? source.Offset + source.ByteLength : source.Offset;
                draft.RewriteCode(start, insert ? start : source.Offset + source.ByteLength, bytes,
                    preserveFunctionEntryAtInsertion: insert && placement.SelectedIndex == 0);
                string rawPreview = string.Join(Environment.NewLine, draft.Statements.Where(s => s.Offset >= start && s.Offset < start + bytes.Length).Select(s => s.Translation));
                ToolTip.SetTip(preview, AtelDisplayNames.UserText(rawPreview));
                preview.Text = FriendlyReadablePreview(rawPreview);
                commit.IsEnabled = bytes.Length > 0;
            }
            catch (Exception ex) { preview.Text = ex.Message; commit.IsEnabled = false; }
        }
        Func<AtelScriptDocument, byte[]> Field(string label, AtelInstruction? existing, IEnumerable<ReadableValue>? choices = null, bool floating = false, byte defaultOpcode = 0xAE)
        {
            string role = label switch { "Set variable" => "Variable assignment", "Destination" => "Jump", _ => label };
            if (defaultOpcode == 0x9F && !IsActorReferenceRole(role)) role = "Variable read";
            bool isFloat = existing == null ? floating : existing.Opcode == 0xAF;
            var seed = existing ?? new AtelInstruction(source.Offset, defaultOpcode, Encode(defaultOpcode, role == "Command" ? (ushort)0x4000 : (ushort)0));
            var values = choices?.Select(v => new OperandChoice(v.Name, v.Value, v.Opcode, v.DisplayOverride)).ToArray() ?? [];
            var compact = CreateCompactOperandField(isFloat ? "Value" : role, isFloat ? [] : values, seed, Update, Update,
                caption: isFloat ? AtelDisplayNames.Field(role) : null, preserveUnlistedValue: existing != null);
            var row = compact.Panel;
            row.Tag = role;
            row.Width = fieldWidth; row.Margin = new Avalonia.Thickness(4, 0, 12, 6);
            foreach (var control in row.Children)
            {
                control.HorizontalAlignment = HorizontalAlignment.Left;
                if (control is ComboBox or TextBox) control.Width = fieldWidth;
            }
            fields.Children.Add(row);
            var dropdown = compact.Options;
            var input = compact.Input!;
            if (dropdown != null)
            {
                dropdown.PlaceholderText = label == "Set variable" ? "Choose a Variable" : "Choose " + AtelDisplayNames.Field(label).ToLowerInvariant();
                if (existing == null) dropdown.SelectedItem = null;
            }
            if (existing == null) input.Text = "";
            else if (isFloat && doc.TryGetFloatConstant(existing.Operand, out float currentFloat)) input.Text = currentFloat.ToString("R", CultureInfo.InvariantCulture);
            if (label == "Random range")
            {
                input.Text = existing == null ? "" : (existing.Operand - 1).ToString(CultureInfo.InvariantCulture);
            }
            input.Watermark = label == "Random range" ? "Max Range Value" : isFloat ? "Number (for example 3.5)" : "Decimal or 0xHEX";
            input.TextChanged += (_, _) => Update();
            return target =>
            {
                if (dropdown is { IsVisible: true })
                {
                    if (dropdown.SelectedItem is not OperandChoice value) throw new InvalidOperationException(label == "Set variable" ? "Choose a Variable." : "Choose " + AtelDisplayNames.Field(label).ToLowerInvariant() + ".");
                    return Encode(value.Opcode, value.Value);
                }
                if (isFloat)
                {
                    if (!float.TryParse(input.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) || !float.IsFinite(f)) throw new InvalidOperationException("Enter a number for " + label.ToLowerInvariant() + ".");
                    if (existing?.Opcode == 0xAF && target.TryGetFloatConstant(existing.Operand, out float old) && BitConverter.SingleToInt32Bits(old) == BitConverter.SingleToInt32Bits(f)) return Encode(0xAF, existing.Operand);
                    int worker = target.GetWorkerIndexForCodeOffset(source.Offset);
                    if (worker < 0) worker = _selectedWorkerIndex;
                    if (worker < 0) throw new InvalidOperationException("Select a worker for the floating-point value.");
                    return Encode(0xAF, checked((ushort)target.AddFloatConstant(worker, f)));
                }
                if (label == "Random range") return Encode(0xAE, ParseRandomMaximum(input.Text));
                return Encode(dropdown?.SelectedItem is OperandChoice selectedValue ? selectedValue.Opcode : existing?.Opcode ?? defaultOpcode, MonEditor_DataModel.ParseOperandText(input.Text ?? ""));
            };
        }
        IEnumerable<ReadableValue> Jumps(byte opcode)
        {
            int worker = _selectedWorkerIndex >= 0 ? _selectedWorkerIndex : doc.GetWorkerIndexForCodeOffset(source.Offset);
            return GetJumpChoices(worker, opcode).Select(v => new ReadableValue(v.Name, v.Value, v.Opcode, v.DisplayOverride));
        }
        var parsed = ParseReadableStatement(source);
        var randomExpression = parsed?.Expression;
        bool boundedRandom = IsBoundedRandomExpression(randomExpression);
        var oldCall = boundedRandom ? randomExpression!.Arguments[0].Instruction : parsed?.Expression?.Instruction;
        bool supported = oldCall?.Opcode is 0xB5 or 0xD8;
        var oldArgs = boundedRandom ? [] : supported ? parsed!.Expression!.Arguments : [];
        var tail = parsed?.Ending;
        IEnumerable<ReadableValue> Variables(byte opcode) => GetVariableChoices(source.Instructions[0], opcode)
            .Select(v => new ReadableValue("Variable", v.Value, opcode));
        IEnumerable<ReadableValue>? Choices(ushort function, string role)
        {
            if (role is "target" or "character" or "group" or "btlChr") return CharacterTargets.Concat(SelectorTargets).Concat(MonsterTypeTargets)
                .Select(v => new ReadableValue(v.DisplayOverride ?? AtelDisplayNames.Identifier(v.Name), v.Value, v.Opcode));
            if (role == "command") return DataModel.AiCommandNames.Select(v => new ReadableValue(v.Value, v.Key));
            if (role == "property") return (function == 0x70B2 ? AtelDecompiler.MotionProperties : function == 0x701A ? AtelDecompiler.CommandProperties : AtelStatProperties.Names)
                .Select(v => new ReadableValue(AtelDisplayNames.Identifier(v.Value), v.Key));
            if (role == "selector") return [new("Any/All", 0), new("Highest", 1), new("Lowest", 2), new("Not", 0x80)];
            if (role is "disabled" or "visible") return GetToggleChoices(role == "disabled" ? "Disabled" : "Visible")
                .Select(v => new ReadableValue(v.Name, v.Value, v.Opcode));
            if (function is 0x7009 or 0x7029 && role == "value") return [new("False", 0), new("True", 1)];
            if (function == 0x7026 && role == "state") return AtelStatProperties.EnumValues[0x0008].Select(v => new ReadableValue(AtelDisplayNames.Identifier(v.Value), v.Key));
            if (function == 0x7034 && role == "result") return [new("Defeat", 1), new("Victory", 2), new("Player Escaped", 3), new("Monster Escaped", 4)];
            return null;
        }
        Func<byte[]> RandomRange(bool limited, int? maximumValue)
        {
            var limit = new CheckBox { Content = "Limit random range", IsChecked = limited, Margin = new Avalonia.Thickness(0, 3, 0, 0) };
            AtelInstruction? original = maximumValue.HasValue ? new AtelInstruction(source.Offset, 0xAE, Encode(0xAE, (ushort)(maximumValue.Value + 1))) : null;
            var range = Field("Random range", original, Enumerable.Range(1, 256).Select(n => new ReadableValue($"0 to {n - 1}", (ushort)n)));
            var rangeField = (StackPanel)fields.Children.Last();
            // CheckBox derives from Button; keep the toggle outside the controls it enables.
            var rangeInputs = rangeField.Children.Where(c => c is ComboBox or TextBox or Button).ToArray();
            void EnableRange() { foreach (var control in rangeInputs) control.IsEnabled = limit.IsChecked == true; }
            rangeField.Children.Add(limit); EnableRange();
            limit.IsCheckedChanged += (_, _) => { EnableRange(); Update(); };
            return () => limit.IsChecked == true ? range(doc).Append((byte)0x18).ToArray() : [];
        }
        byte[] ExpressionBytes(ReadableExpression node) => node.Arguments.SelectMany(ExpressionBytes).Concat(node.Instruction.Bytes).ToArray();
        ReadableExpression? DraftExpression(Func<AtelScriptDocument, byte[]>? expression)
        {
            if (expression == null) return null;
            try
            {
                // Build on a copy: a decimal input may allocate a constant.
                var bytes = expression(AtelScriptDocument.Read(doc.Bytes.ToArray()));
                var instructions = new List<AtelInstruction>();
                for (int offset = 0; offset < bytes.Length;)
                {
                    int size = bytes[offset] >= 0x80 ? 3 : 1;
                    instructions.Add(new AtelInstruction(offset, bytes[offset], bytes.Skip(offset).Take(size).ToArray()));
                    offset += size;
                }
                return ParseReadableStatement(new AtelStatement(instructions, ""))?.Expression;
            }
            catch (InvalidOperationException) { return null; } // An incomplete draft has no known property yet.
        }
        (string Role, ReadableValue[] Choices) StatChoices(ReadableExpression? property)
        {
            if (property?.Instruction.Opcode != 0xAE) return ("Value", []);
            var result = GetStatValueChoices(property.Instruction.Operand, new AtelInstruction(source.Offset, 0xAE, Encode(0xAE)));
            return (result.Role ?? "Value", result.Choices.Select(v => new ReadableValue(v.Name, v.Value, v.Opcode)).ToArray());
        }
        (string Role, ReadableValue[] Choices) ComparisonChoices(Func<AtelScriptDocument, byte[]>? expression, string label)
        {
            var value = DraftExpression(expression);
            if (value?.Instruction.Opcode == 0xB5 && value.Arguments.Length == 2)
            {
                if (value.Instruction.Operand == 0x700F) return StatChoices(value.Arguments[1]);
                if (value.Instruction.Operand == 0x701A && value.Arguments[1].Instruction.Opcode == 0xAE && value.Arguments[1].Instruction.Operand == 1)
                    return ("Damage Type", AtelDecompiler.DamageTypes.Select(v => new ReadableValue(v.Value, v.Key)).ToArray());
            }
            return (label, []);
        }
        Func<AtelScriptDocument, byte[]> Expression(string label, ReadableExpression? existing, IEnumerable<ReadableValue>? choices = null, bool floating = false, int depth = 0, Func<(string Role, ReadableValue[] Choices)>? valueContext = null)
        {
            if (choices == null && valueContext == null && label is not ("Left value" or "Right value") && existing?.Instruction.Opcode == 0xAE)
            {
                var semantic = GetSemanticChoices(existing.Instruction);
                if (semantic.Choices.Length > 0 && semantic.Role != "Damage Type") choices = semantic.Choices.Select(v => new ReadableValue(AtelDisplayNames.Identifier(v.Name), v.Value, v.Opcode));
            }
            var parent = fields;
            var group = new WrapPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Tag = label };
            parent.Children.Add(group);
            var modes = new List<ReadableOperation> { new("Whole Number", Opcode: 0xAE), new("Stored Variable", Opcode: 0x9F), new("Decimal Value", Opcode: 0xAF) };
            modes.AddRange(ReadableOperators.Select(p => new ReadableOperation(p.Value, Opcode: p.Key)));
            modes.AddRange(operations.Where(o => o.Function is ushort fn && HasResult(fn)).Select(o => o with { Name = "Result of: " + o.Name }));
            var mode = new ComboBox { Width = fieldWidth, ItemsSource = modes, PlaceholderText = "Value source" };
            var sourceRow = new StackPanel { Orientation = Orientation.Vertical, Spacing = 3, Width = fieldWidth, Margin = new Avalonia.Thickness(4, 0, 12, 6), HorizontalAlignment = HorizontalAlignment.Left };
            sourceRow.Children.Add(new TextBlock { Text = AtelDisplayNames.Field(label) + ":", HorizontalAlignment = HorizontalAlignment.Left });
            sourceRow.Children.Add(mode); group.Children.Add(sourceRow);
            var content = new WrapPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left }; group.Children.Add(content);
            Func<AtelScriptDocument, byte[]>? build = null;
            string? contextKey = null;
            void SelectSource()
            {
                if (mode.SelectedItem is not ReadableOperation value) return;
                bool wasBuilding = building; building = true;
                var previous = fields; fields = content; content.Children.Clear();
                contextKey = null;
                var node = existing != null && (value.Function != null ? (existing.Instruction.Opcode == 0xB5 && existing.Instruction.Operand == value.Function || value.Function == 0x00A9 && IsBoundedRandomExpression(existing)) : existing.Instruction.Opcode == value.Opcode) ? existing : null;
                if (value.Function is ushort fn)
                {
                    var roles = AtelDecompiler.GetCallParameters(fn)!;
                    var args = new Func<AtelScriptDocument, byte[]>[roles.Length];
                    for (int i = 0; i < roles.Length; i++)
                    {
                        int argumentIndex = i;
                        string role = roles[i];
                        args[i] = role == "unused"
                            ? _ => node == null ? Encode(0xAE, 0) : ExpressionBytes(node.Arguments[argumentIndex])
                            : Expression(ArgumentLabel(fn, role), node?.Arguments[i], Choices(fn, role), fn == 0x7028 || fn == 0x70B2 && role == "value", depth + 1,
                                valueContext: role == "value" && fn is 0x7018 or 0x70AB ? () => StatChoices(DraftExpression(args[fn == 0x7018 ? 1 : 0])) : null);
                    }
                    var range = fn == 0x00A9 ? RandomRange(node == null || IsBoundedRandomExpression(node), IsBoundedRandomExpression(node) ? node!.Arguments[1].Instruction.Operand - 1 : null) : null;
                    build = target => args.SelectMany(a => a(target)).Concat(Encode(0xB5, fn)).Concat(range?.Invoke() ?? []).ToArray();
                }
                else if (ReadableOperators.ContainsKey(value.Opcode))
                {
                    Func<AtelScriptDocument, byte[]>? left = null;
                    Func<AtelScriptDocument, byte[]>? right = null;
                    bool comparison = value.Opcode is >= 0x06 and <= 0x0F;
                    left = Expression("Left value", node?.Arguments[0], depth: depth + 1,
                        valueContext: comparison ? () => ComparisonChoices(right, "Left value") : null);
                    right = ReadableUnary.Contains(value.Opcode) ? null : Expression("Right value", node?.Arguments[1], depth: depth + 1,
                        valueContext: comparison ? () => ComparisonChoices(left, "Right value") : null);
                    build = target => left(target).Concat(right?.Invoke(target) ?? []).Append(value.Opcode).ToArray();
                }
                else build = Field(label, node?.Instruction, value.Opcode == 0x9F ? Variables(0x9F) : value.Opcode == 0xAE ? choices : null, value.Opcode == 0xAF, value.Opcode);
                bool complex = value.Function != null || ReadableOperators.ContainsKey(value.Opcode);
                sourceRow.IsVisible = true;
                if (!complex && content.Children.LastOrDefault() is StackPanel valueRow)
                {
                    // Actor categories keep their Target/Character caption even for a stored reference.
                    valueRow.Children.OfType<TextBlock>().First().Text = value.Opcode == 0x9F && !IsActorReferenceRole(label)
                        ? "Variable:" : label == "Assigned value" ? value.Name + ":" : AtelDisplayNames.Field(label) + ":";
                }
                fields = previous; building = wasBuilding; Update();
            }
            mode.SelectionChanged += (_, _) => SelectSource();
            mode.SelectedItem = existing == null ? modes.First(m => m.Opcode == (floating ? 0xAF : 0xAE) && m.Function == null)
                : IsBoundedRandomExpression(existing) ? modes.First(m => m.Function == 0x00A9)
                : modes.FirstOrDefault(m => existing.Instruction.Opcode == 0xB5 ? m.Function == existing.Instruction.Operand : m.Function == null && m.Opcode == existing.Instruction.Opcode);
            if (valueContext != null)
            {
                refreshValueFields.Add(() =>
                {
                    if (!Panels(panel).Contains(content) || mode.SelectedItem is not ReadableOperation { Function: null, Opcode: 0xAE }) return;
                    var context = valueContext();
                    string key = context.Role + string.Join("|", context.Choices.Select(v => $"{v.Name}:{v.Opcode}:{v.Value}"));
                    if (key == contextKey) return;
                    AtelInstruction? current = null;
                    try
                    {
                        var bytes = build!(AtelScriptDocument.Read(doc.Bytes.ToArray()));
                        current = new AtelInstruction(source.Offset, 0xAE, bytes);
                    }
                    catch (InvalidOperationException) { /* Leave an unfinished value blank. */ }
                    var previous = fields; fields = content; content.Children.Clear();
                    build = Field(context.Role, current, context.Choices);
                    fields = previous;
                    contextKey = key;
                });
            }
            return target => build?.Invoke(target) ?? throw new InvalidOperationException("Choose a value source.");
        }
        operation.SelectionChanged += (_, _) =>
        {
            if (operation.SelectedItem is not ReadableOperation choice) return;
            building = true; fields.Children.Clear(); statementPrefix.Children.Clear(); builders.Clear(); refreshValueFields.Clear(); outcome = null; destination = null; resultVariable = null; randomRange = null;
            bool retain = !insert && supported && choice.Function == oldCall?.Operand;
            callOpcode = retain ? oldCall!.Opcode : (byte)0xD8;
            explanation.Text = choice.Function switch
            {
                0x00A9 => "",
                0x7010 => "Finds a character using the chosen group and property.",
                0x700B or 0x705A => "Uses the chosen attack or ability on the target.",
                0x701E => "Counts characters that belong to both selections.",
                _ => ""
            };
            explanation.IsVisible = !string.IsNullOrEmpty(explanation.Text);
            if (choice.Function is ushort function)
            {
                var roles = AtelDecompiler.GetCallParameters(function)!;
                var outerFields = fields;
                var arguments = new WrapPanel { Orientation = Orientation.Horizontal };
                fields.Children.Add(arguments); fields = arguments;
                for (int i = 0; i < roles.Length; i++)
                {
                    string role = roles[i];
                    var argumentPanel = fields;
                    if (role == "unused")
                    {
                        var preserved = retain ? ExpressionBytes(oldArgs[i]) : Encode(0xAE, 0);
                        builders.Add(_ => preserved.ToArray());
                        continue;
                    }
                    var argument = retain ? oldArgs[i] : null;
                    if (role == "unused" && argument == null) argument = new ReadableExpression(new AtelInstruction(0, 0xAE, [0xAE, 0, 0]), []);
                    builders.Add(Expression(ArgumentLabel(function, role), argument, Choices(function, role), function == 0x70B2 && role == "value" || function == 0x7028,
                        valueContext: role == "value" && function is 0x7018 or 0x70AB ? () => StatChoices(DraftExpression(builders[function == 0x7018 ? 1 : 0])) : null));
                    fields = argumentPanel;
                }
                fields = outerFields;
                if (function == 0x00A9)
                {
                    randomRange = RandomRange(!retain || boundedRandom, retain && boundedRandom ? randomExpression!.Arguments[1].Instruction.Operand - 1 : null);
                }
                int action = retain ? tail?.Opcode switch { 0xD7 => 1, 0xD6 => 2, 0xA0 or 0xA1 => 3, _ => 0 } : function == 0x00A9 ? 3 : 0;
                outcome = new ComboBox { Width = fieldWidth, ItemsSource = new[] { "Run Without Using Result", "Check — if false, jump", "Check — if true, jump", "Set variable to the result" }, SelectedIndex = action };
                outcome.IsVisible = HasResult(function);
                var argumentPanelForOutcome = fields; fields = statementPrefix;
                var useRow = new StackPanel { Orientation = Orientation.Vertical, Width = fieldWidth, Margin = new Avalonia.Thickness(4, 0, 12, 6), Spacing = 3, IsVisible = outcome.IsVisible };
                useRow.Children.Add(new TextBlock { Text = "Use the Result:", HorizontalAlignment = HorizontalAlignment.Left });
                useRow.Children.Add(outcome); fields.Children.Add(useRow);
                destination = Field("Destination", retain && tail?.Opcode is 0xD6 or 0xD7 ? tail : null, Jumps(0xD7), defaultOpcode: 0xD7);
                var destinationRow = fields.Children.Last(); destinationRow.IsVisible = action is 1 or 2;
                resultVariable = Field("Set variable", retain && tail?.Opcode is 0xA0 or 0xA1 ? tail : null, Variables(retain && tail?.Opcode == 0xA1 ? (byte)0xA1 : (byte)0xA0), defaultOpcode: 0xA0);
                var variableRow = fields.Children.Last(); variableRow.IsVisible = action == 3;
                outcome.SelectionChanged += (_, _) => { destinationRow.IsVisible = outcome.SelectedIndex is 1 or 2; variableRow.IsVisible = outcome.SelectedIndex == 3; Update(); };
                fields = argumentPanelForOutcome;
            }
            else if (choice.Opcode == 0xB0) builders.Add(Field("Destination", !insert && source.Instructions.Count == 1 && source.Instructions[0].Opcode == 0xB0 ? source.Instructions[0] : null, Jumps(0xB0), defaultOpcode: 0xB0));
            else if (choice.Opcode is 0xA0 or 0xD7)
            {
                bool same = !insert && parsed != null && (choice.Opcode == 0xA0 ? tail?.Opcode is 0xA0 or 0xA1 : tail?.Opcode is 0xD6 or 0xD7);
                if (choice.Opcode == 0xA0)
                {
                    var argumentPanel = fields; fields = statementPrefix;
                    var store = Field("Set variable", same ? tail : null, Variables(same && tail?.Opcode == 0xA1 ? (byte)0xA1 : (byte)0xA0), defaultOpcode: 0xA0);
                    builders.Add(Expression("Assigned value", same ? parsed!.Expression : null));
                    builders.Add(store);
                    fields = argumentPanel;
                }
                else
                {
                    var argumentPanel = fields; fields = statementPrefix;
                    builders.Add(Expression("Condition", same ? parsed!.Expression : null));
                    var when = new ComboBox { Width = fieldWidth, ItemsSource = new[] { "If false", "If true" }, SelectedIndex = same && tail?.Opcode == 0xD6 ? 1 : 0 };
                    fields.Children.Add(HeaderField("Check", when)); when.SelectionChanged += (_, _) => Update();
                    var jump = Field("Destination", same ? tail : null, Jumps(0xD7), defaultOpcode: 0xD7);
                    builders.Add(target => { var bytes = jump(target); bytes[0] = when.SelectedIndex == 0 ? (byte)0xD7 : (byte)0xD6; return bytes; });
                    fields = argumentPanel;
                }
            }
            building = false; Update();
        };
        if (!insert)
        {
            operation.SelectedItem = supported ? operations.FirstOrDefault(c => c.Function == oldCall!.Operand) : parsed?.Ending?.Opcode is 0xA0 or 0xA1 ? operations.First(c => c.Opcode == 0xA0) : parsed?.Ending?.Opcode is 0xD6 or 0xD7 ? operations.First(c => c.Opcode == 0xD7) : source.Instructions.Count == 1 ? operations.FirstOrDefault(c => c.Function == null && c.Opcode == source.Instructions[0].Opcode) : null;
            if (operation.SelectedItem == null) preview.Text = "This line has no complete readable form yet. Choose a new operation to replace it, or use Byte Edit Mode to preserve and edit its instructions.";
        }
        commit.Click += (_, _) =>
        {
            int start = doc.Instructions.Count == 0 ? 0 : insert && placement.SelectedIndex == 1 ? source.Offset + source.ByteLength : source.Offset;
            ApplyReworkEdit(insert ? "Inserted Battle Logic" : "Replaced Battle Logic", start, target =>
            {
                var bytes = Build(target);
                target.RewriteCode(start, insert ? start : source.Offset + source.ByteLength, bytes,
                    preserveFunctionEntryAtInsertion: insert && placement.SelectedIndex == 0);
            });
        };
        placement.SelectionChanged += (_, _) => Update();
        FocusSelectionEditor();
    }
}
