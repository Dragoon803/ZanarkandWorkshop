using FFXProjectEditor.FfxLib.Atel;
using Avalonia.Controls;
using System.Linq;

namespace FFXProjectEditor;

public partial class MonEditor_Control
{
    private static System.Collections.Generic.IEnumerable<Panel> Panels(Panel root)
    {
        yield return root;
        foreach (var child in root.Children.OfType<Panel>())
            foreach (var panel in Panels(child)) yield return panel;
    }

    private static void RefreshDraftPropertyCaptions(Panel root)
    {
        foreach (var scope in Panels(root))
        {
            var property = scope.Children.OfType<WrapPanel>().FirstOrDefault(p => p.Tag is "Stat property" or "Motion property" or "Command property");
            var value = scope.Children.OfType<WrapPanel>().FirstOrDefault(p => p.Tag is "Value");
            if (property == null || value == null) continue;
            var propertyField = Panels(property).OfType<StackPanel>().FirstOrDefault(p => p.Tag is "Stat property" or "Motion property" or "Command property");
            var choice = propertyField?.Children.OfType<ComboBox>().LastOrDefault(c => c.IsVisible)?.SelectedItem as OperandChoice;
            string? propertyName = choice?.Name;
            var manual = propertyField?.Children.OfType<TextBox>().FirstOrDefault(t => t.IsVisible);
            if (manual != null)
            {
                propertyName = null;
                try
                {
                    ushort id = Modules.MonEditor.MonEditor_DataModel.ParseOperandText(manual.Text ?? "");
                    var names = property.Tag is "Motion property" ? AtelDecompiler.MotionProperties
                        : property.Tag is "Command property" ? AtelDecompiler.CommandProperties : AtelStatProperties.Names;
                    if (names.TryGetValue(id, out var name)) propertyName = name;
                }
                catch (System.InvalidOperationException) { /* Keep an unknown/invalid value neutral. */ }
            }
            string caption = propertyName == null ? "Value" : PropertyValueCaption(propertyName);
            // Only relabel this argument's immediate source/value fields, not a nested call's inputs.
            foreach (var text in value.Children.OfType<StackPanel>().SelectMany(p => p.Children.OfType<TextBlock>()))
                text.Text = caption + ":";
            foreach (var field in value.Children.OfType<WrapPanel>().SelectMany(p => p.Children.OfType<StackPanel>()).Where(p => p.Tag is "Value"))
                field.Children.OfType<TextBlock>().First().Text = caption + ":";
        }
    }

    private static string ArgumentLabel(ushort function, string parameter) => parameter switch
    {
        "property" => function == 0x701A ? "Command property" : function == 0x70B2 ? "Motion property" : "Stat property",
        "btlChr" or "character" when function is 0x70CC or 0x70CD or 0x70CE => "Target Group",
        "btlChr" => "Character",
        "group" when function == 0x701E => "Target Group",
        "value" when function == 0x7009 => "Affected By Gravity",
        "value" when function == 0x7029 => "Floating",
        _ => ReadableName(parameter)
    };

    private string LiveFieldCaption(string role, AtelInstruction instruction)
    {
        var statement = DataModel.AiDocument?.Statements.FirstOrDefault(s => s.Instructions.Any(i => i.Offset == instruction.Offset));
        var expression = statement == null ? null : ParseReadableStatement(statement)?.Expression;
        var parent = expression == null ? null : FindReadableParent(expression, instruction.Offset);
        if (parent?.Instruction.Opcode is 0xB5 or 0xD8)
        {
            ushort function = parent.Instruction.Operand;
            var parameters = AtelDecompiler.GetCallParameters(function);
            int argument = System.Array.FindIndex(parent.Arguments, a => a.Instruction.Offset == instruction.Offset);
            if (parameters != null && argument >= 0 && argument < parameters.Length)
            {
                if (parameters[argument] == "value" && function is 0x7018 or 0x70AB)
                {
                    var property = parent.Arguments[function == 0x7018 ? 1 : 0].Instruction;
                    if (property.Opcode == 0xAE && AtelStatProperties.Names.TryGetValue(property.Operand, out var propertyName))
                        return PropertyValueCaption(propertyName);
                }
                if (role is "Group" or "Character" || role == "Value" && function is 0x7009 or 0x7029)
                    return AtelDisplayNames.Field(ArgumentLabel(function, parameters[argument]));
            }
        }
        var instructions = DataModel.AiDocument?.Instructions.ToArray() ?? [];
        int index = System.Array.FindIndex(instructions, i => i.Offset == instruction.Offset);
        if (index >= 0)
        {
            for (int next = index + 1; next < instructions.Length && next <= index + 12; next++)
            {
                var call = instructions[next];
                if (call.Opcode is not (0xB5 or 0xD8)) continue;
                var parameters = AtelDecompiler.GetCallParameters(call.Operand);
                if (parameters == null) break;
                int start = next - parameters.Length;
                if (start < 0 || index < start || instructions.Skip(start).Take(parameters.Length).Any(i => i.Opcode is not (0xAE or 0xAF or 0x9F))) break;
                string parameter = parameters[index - start];
                if (role is "Group" or "Character" || role == "Value" && call.Operand is 0x7009 or 0x7029)
                    return AtelDisplayNames.Field(ArgumentLabel(call.Operand, parameter));
                if (role == "Value" && call.Operand is 0x7018 or 0x70AB)
                {
                    var property = instructions[start + (call.Operand == 0x7018 ? 1 : 0)];
                    if (property.Opcode == 0xAE && AtelStatProperties.Names.TryGetValue(property.Operand, out var name))
                        return PropertyValueCaption(name);
                }
                break;
            }
        }
        return AtelDisplayNames.Field(role);
    }

    private static string PropertyValueCaption(string name)
    {
        if (name == "PoisonDamage%") return "Percentage";
        var display = AtelDisplayNames.Identifier(name);
        return name.StartsWith('?') || name.Contains('_') && display == name || name.StartsWith("presentWithout")
            ? "Value" : display;
    }
}
