using FFXProjectEditor.FfxLib.Atel;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace FFXProjectEditor.FfxLib.BattleFormation;

public static class BattleFormationExtrasWriter
{
    public static byte[] Apply(byte[] formationBytes, BattleFormationFile source,
        bool voiceLinesEnabled, IReadOnlyList<BattleCameraPreset> cameras)
    {
        byte[] output = (byte[])formationBytes.Clone();
        if (voiceLinesEnabled != source.VoiceLinesEnabled)
            output[source.EncounterOffset] = voiceLinesEnabled ? (byte)1 : (byte)0;
        if (cameras.Count != source.CameraPresets.Count)
            throw new InvalidDataException("The camera preset table no longer matches the loaded battle.");

        // An unrelated formation edit must not reserialize the user's script.
        bool cameraChanged = cameras.Where((camera, i) => camera != source.CameraPresets[i]).Any();
        if (!cameraChanged || source.AtelLength == 0) return output;
        byte[] chunk = output.AsSpan(source.AtelOffset, source.AtelLength).ToArray();
        AtelScriptDocument atel = AtelScriptDocument.Read(chunk);
        for (int i = 0; i < cameras.Count; i++)
        {
            BattleCameraPreset original = source.CameraPresets[i];
            BattleCameraPreset edited = cameras[i];
            Set(atel, original.ReferenceCallOffset - 9, original.ReferenceXIndex, original.ReferenceX, edited.ReferenceX);
            Set(atel, original.ReferenceCallOffset - 6, original.ReferenceYIndex, original.ReferenceY, edited.ReferenceY);
            Set(atel, original.ReferenceCallOffset - 3, original.ReferenceZIndex, original.ReferenceZ, edited.ReferenceZ);
            Set(atel, original.CameraCallOffset - 9, original.CameraXIndex, original.CameraX, edited.CameraX);
            Set(atel, original.CameraCallOffset - 6, original.CameraYIndex, original.CameraY, edited.CameraY);
            Set(atel, original.CameraCallOffset - 3, original.CameraZIndex, original.CameraZ, edited.CameraZ);
            if (original.RollIndex is ushort rollIndex && edited.Roll != original.Roll)
                SetByNearbyCall(atel, original.CameraCallOffset, 0x603A, rollIndex, original.Roll, edited.Roll);
            if (original.ScreenDepthIndex is ushort depthIndex && edited.ScreenDepth != original.ScreenDepth)
                SetByNearbyCall(atel, original.CameraCallOffset, 0x603B, depthIndex, original.ScreenDepth, edited.ScreenDepth);
        }
        atel.Bytes.CopyTo(output, source.AtelOffset);
        return output;
    }

    private static void SetByNearbyCall(AtelScriptDocument atel, int cameraCall, ushort function,
        ushort index, float oldValue, float newValue)
    {
        AtelInstruction call = atel.Instructions.FirstOrDefault(item => item.Offset > cameraCall &&
            item.Offset <= cameraCall + 18 && item.Opcode == 0xD8 && item.Operand == function)
            ?? throw new InvalidDataException($"Camera function 0x{function:X4} could not be relocated.");
        Set(atel, call.Offset - 3, index, oldValue, newValue);
    }

    private static void Set(AtelScriptDocument atel, int instructionOffset, ushort originalIndex,
        float oldValue, float newValue)
    {
        if (newValue == oldValue) return;
        if (!float.IsFinite(newValue)) throw new InvalidDataException("Camera values must be finite numbers.");
        AtelInstruction instruction = atel.Instructions.FirstOrDefault(item => item.Offset == instructionOffset)
            ?? throw new InvalidDataException($"Camera operand at 0x{instructionOffset:X4} was not found.");
        if (instruction.Opcode != 0xAF || instruction.Operand != originalIndex)
            throw new InvalidDataException($"Camera operand at 0x{instructionOffset:X4} changed unexpectedly.");

        ushort destination = originalIndex;
        if (atel.GetFloatReferenceCount(originalIndex) > 1)
        {
            if (!atel.TryFindFloatConstant(newValue, originalIndex, out destination))
            {
                if (!atel.TryFindUnusedFloatConstant(out destination))
                {
                    // With no spare constant, this edit intentionally changes every
                    // instruction using the shared value. The editor warns about it.
                    atel.ReplaceFloatConstant(originalIndex, newValue);
                    return;
                }
                atel.ReplaceFloatConstant(destination, newValue);
            }
            atel.ReplaceInstructionOperand(instructionOffset, destination);
        }
        else atel.ReplaceFloatConstant(originalIndex, newValue);
    }
}
