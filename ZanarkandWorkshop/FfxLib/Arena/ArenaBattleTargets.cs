using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FFXProjectEditor.FfxLib.Atel;

namespace FFXProjectEditor.FfxLib.Arena;

public sealed record ArenaBattleTarget(uint Selection,uint Encounter,string Folder,string Path,bool Direct);

public static class ArenaBattleTargets
{
    public static bool IsDirect(uint selection)=>selection>=0x02590000 && selection<=0x025cffff;
    public static IReadOnlyList<ArenaBattleTarget> Read(string master)
    {
        string root=System.IO.Path.Combine(master,"jppc/battle/btl");
        if(!Directory.Exists(root))return Array.Empty<ArenaBattleTarget>();
        var result=new List<ArenaBattleTarget>();
        foreach(string folder in Directory.EnumerateDirectories(root,"zzzz*"))
        {
            string name=System.IO.Path.GetFileName(folder);
            var match=Regex.Match(name,@"^zzzz(\d{2})_(\d{2,5})$",RegexOptions.CultureInvariant);
            if(!match.Success || !uint.TryParse(match.Groups[1].Value,out uint zone) || zone>3 || !ushort.TryParse(match.Groups[2].Value,out ushort number))continue;
            string path=System.IO.Path.Combine(folder,name+".bin");if(!File.Exists(path))continue;
            uint encounter=((0x259+zone)<<16)|number;
            int known=Array.IndexOf(ArenaNativeBattles.Encounters,encounter);
            result.Add(new(known>=0?(uint)known:encounter,encounter,name,path,known<0));
        }
        return result.OrderBy(t=>t.Encounter).ToArray();
    }
}

/// <summary>Same-length patch of the Arena caller; normal selections still use the native table.</summary>
public static class ArenaDirectBattlePatch
{
    public const string EventPath="jppc/event/obj/na/nagi0700/nagi0700.ebp";
    private static readonly byte[] Original=Convert.FromHexString(
        "9F2500AE010006D71E00"+
        "9F2700AE000014B52102A028009F2700AE010014B52102A029009F2700AE020014B52102A02A00B01F00"+
        "9F2700AE000014B52102A028009F2700AE010014B52102A029009F2700AE020014B52102A02A00");
    private static byte[] Patched()
    {
        var b=(byte[])Original.Clone();
        // priv17C80 = selection * 3. Packed zzzz encounter IDs exceed this threshold.
        Convert.FromHexString("9F2700AE00100BD71E00").CopyTo(b,0);
        // Direct branch: encounter = menu result, transition = shatter, party override = false.
        // NOP padding preserves all code offsets, jump tables, chunk lengths and other event data.
        Array.Clear(b,52,39);
        Convert.FromHexString("B5FA01A02800AE0000A02900AE0000A02A00").CopyTo(b,52);
        return b;
    }
    private static int Locate(byte[] bytes,byte[] pattern)
    {
        int result=-1;
        for(int i=0;i<=bytes.Length-pattern.Length;i++)if(bytes.AsSpan(i,pattern.Length).SequenceEqual(pattern))
        {if(result>=0)throw new InvalidDataException("Ambiguous Arena battle-dispatch code.");result=i;}
        return result;
    }
    private static void ValidateSite(byte[] bytes,int position)
    {
        int atel=ArenaDocument.I32(bytes,4);
        if(atel<12 || atel>=bytes.Length)throw new InvalidDataException("Invalid Arena event ATEL offset.");
        var script=AtelScriptDocument.Read(bytes[atel..]);int offset=position-atel-script.ScriptCodeOffset;
        int index=script.GetWorkerIndexForCodeOffset(offset);
        if(index<0)throw new InvalidDataException("Arena battle dispatcher is outside its script worker.");
        var worker=script.Workers[index];
        if(worker.JumpOffsets.Count<=0x1f || worker.JumpOffsets[0x1e]!=offset+52 || worker.JumpOffsets[0x1f]!=offset+91)
            throw new InvalidDataException("Arena battle-dispatch jump targets were modified.");
    }
    public static bool IsPatched(byte[] bytes)
    {
        int position=Locate(bytes,Patched());if(position<0)return false;ValidateSite(bytes,position);return true;
    }
    public static byte[] Apply(byte[] bytes)
    {
        if(bytes.Length<12 || !bytes.AsSpan(0,4).SequenceEqual("EV01"u8))throw new InvalidDataException("Invalid Arena event package.");
        if(IsPatched(bytes))return (byte[])bytes.Clone();
        int p=Locate(bytes,Original);
        if(p<0)throw new InvalidDataException("Arena event dispatch was modified or is unsupported; the direct BTL patch cannot be applied.");
        ValidateSite(bytes,p);
        var result=(byte[])bytes.Clone();Patched().CopyTo(result,p);return result;
    }
}
