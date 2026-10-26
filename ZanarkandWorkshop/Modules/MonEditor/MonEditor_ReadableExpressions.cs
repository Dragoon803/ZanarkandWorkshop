using FFXProjectEditor.FfxLib.Atel;
using System.Collections.Generic;
using System.Linq;

namespace FFXProjectEditor;

public partial class MonEditor_Control
{
    private sealed record ReadableExpression(AtelInstruction Instruction, ReadableExpression[] Arguments);
    private sealed record ReadableStatement(ReadableExpression Expression, AtelInstruction? Ending);

    private static ReadableExpression? FindReadableParent(ReadableExpression expression, int instructionOffset)
    {
        foreach (var argument in expression.Arguments)
        {
            if (argument.Instruction.Offset == instructionOffset) return expression;
            var parent = FindReadableParent(argument, instructionOffset);
            if (parent != null) return parent;
        }
        return null;
    }

    private static readonly byte[] ReadableUnary = [0x19, 0x1A, 0x1C];
    private static readonly IReadOnlyDictionary<byte, string> ReadableOperators = new Dictionary<byte, string>
    {
        [0x01] = "Either condition (OR)", [0x02] = "Both conditions (AND)",
        [0x03] = "Bitwise OR", [0x04] = "Bitwise XOR", [0x05] = "Bitwise AND",
        [0x06] = "Equal", [0x07] = "Not equal", [0x08] = "Greater Than (Unsigned)",
        [0x09] = "Less Than (Unsigned)", [0x0A] = "Greater Than", [0x0B] = "Less Than",
        [0x0C] = "Greater Than or Equal (Unsigned)", [0x0D] = "Less Than or Equal (Unsigned)",
        [0x0E] = "Greater Than or Equal", [0x0F] = "Less Than or Equal",
        [0x14] = "Add", [0x15] = "Subtract", [0x16] = "Multiply", [0x17] = "Divide",
        [0x18] = "Remainder After Division", [0x19] = "Invert Condition", [0x1A] = "Reverse Sign", [0x1C] = "Bitwise NOT"
    };

    private static bool IsBoundedRandomExpression(ReadableExpression? expression) =>
        expression?.Instruction.Opcode == 0x18 && expression.Arguments.Length == 2 &&
        expression.Arguments[0].Instruction.Opcode == 0xB5 && expression.Arguments[0].Instruction.Operand == 0x00A9 &&
        expression.Arguments[1].Instruction.Opcode == 0xAE && expression.Arguments[1].Instruction.Operand is > 0 and <= 32767;

    // Recognize complete stack expressions only. Unrecognized instructions stay in
    // Byte Edit Mode; never reconstruct a partial expression and lose its operands.
    private static ReadableStatement? ParseReadableStatement(AtelStatement statement)
    {
        var stack = new Stack<ReadableExpression>();
        for (int index = 0; index < statement.Instructions.Count; index++)
        {
            var instruction = statement.Instructions[index];
            byte op = instruction.Opcode;
            bool last = index == statement.Instructions.Count - 1;
            if (op is 0xA0 or 0xA1 or 0xD6 or 0xD7)
                return last && stack.Count == 1 ? new(stack.Pop(), instruction) : null;
            int count;
            if (op is 0xAE or 0xAF or 0x9F) count = 0;
            else if (ReadableOperators.ContainsKey(op)) count = ReadableUnary.Contains(op) ? 1 : 2;
            else if (op is 0xB5 or 0xD8)
            {
                var roles = AtelDecompiler.GetCallParameters(instruction.Operand);
                if (roles == null || op == 0xD8 && !last) return null;
                count = roles.Length;
            }
            else return null;
            if (stack.Count < count) return null;
            var arguments = new ReadableExpression[count];
            for (int i = count - 1; i >= 0; i--) arguments[i] = stack.Pop();
            stack.Push(new(instruction, arguments));
        }
        return stack.Count == 1 ? new(stack.Pop(), null) : null;
    }
}
