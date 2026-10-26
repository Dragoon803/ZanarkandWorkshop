namespace FFXProjectEditor.FfxLib.Atel;

public enum AtelLogicWarningKind
{
    MissingFunctionStart,
    MissingFunctionEnding,
    MissingJumpDestination,
    JumpToAnotherWorker,
    UnassignedInstruction,
    MissingVariable,
    MissingNumber,
    InvalidNumber,
    UnknownOperation,
    MissingInputs
}

// Presentation metadata accompanies each existing validation result.
// TechnicalDetails retains the original diagnostic text for debugging.
public sealed record AtelLogicWarning(AtelLogicWarningKind Kind, int WorkerIndex,
    string? FunctionName, int? InstructionOffset, string? InstructionName,
    int? JumpIndex, string TechnicalDetails);
