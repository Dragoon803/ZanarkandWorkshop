using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FFXProjectEditor.Utils.Encoding;

namespace FFXProjectEditor.FfxLib.Arena;

public sealed record ArenaEntry(int Record, int Section, ushort Monster, ushort Capture, uint Battle,
    ushort PriceReference, ushort PaymentReference);
public sealed record ArenaSection(int Id, int LabelRecord, string Name);

/// <summary>Lossless localized Arena command container. Unknown commands fail closed.</summary>
public sealed class ArenaDocument
{
    public static readonly int[] Counts = [3,4,8,7,7,8,10,6,9,9,12,9,10,13,14,8];
    public static readonly int[] Labels = [15,16,17,18,19,20,21,22,23,24,25,27,29,31,33,35];
    public byte[] Header { get; }
    public List<byte[]> Records { get; }
    public static ushort U16(byte[] b,int p) => BitConverter.ToUInt16(b,p);
    public static short S16(byte[] b,int p) => BitConverter.ToInt16(b,p);
    public static int I32(byte[] b,int p) => BitConverter.ToInt32(b,p);
    public static uint U32(byte[] b,int p) => BitConverter.ToUInt32(b,p);
    public static void P16(byte[] b,int p,int v) => BitConverter.GetBytes(checked((ushort)v)).CopyTo(b,p);
    public static void P32(byte[] b,int p,uint v) => BitConverter.GetBytes(v).CopyTo(b,p);
    public ArenaDocument(byte[] bytes)
    {
        if(bytes.Length<40 || U32(bytes,0)!=1 || U32(bytes,16)!=36 || U32(bytes,8)!=bytes.Length)
            throw new InvalidDataException("Unsupported Arena text header.");
        int first=I32(bytes,36);
        if(first<6348 || first>bytes.Length || (first-36)%4!=0 || (first-36)/4>32767)
            throw new InvalidDataException("Unsupported Arena record table.");
        Header=bytes[..36]; Records=new();
        int count=(first-36)/4;
        for(int i=0;i<count;i++)
        {
            int a=I32(bytes,36+i*4),z=i+1<count?I32(bytes,40+i*4):bytes.Length;
            if(a<first || z<=a || z>bytes.Length) throw new InvalidDataException("Invalid Arena record offset.");
            var r=bytes[a..z]; _=Tokens(r).ToArray(); Records.Add(r);
        }
    }
    public static IEnumerable<(int Offset,int Opcode,int Size)> Tokens(byte[] r)
    {
        for(int p=0;p<r.Length;)
        {
            int v=r[p],op=-1,n=1;
            if(v==0) { if(p!=r.Length-1)throw new InvalidDataException("Early Arena terminator."); }
            else if(v!=3 && v<48)
            {
                if(p+1>=r.Length)throw new InvalidDataException("Truncated Arena command.");
                n=2;
                if(v==11 && r[p+1]>=240)
                {
                    op=r[p+1]; n=op switch {240=>18,241 or 242 or 243 or 249=>2,244=>10,246 or 248=>14,247 or 251=>6,_=>throw new InvalidDataException("Unknown Arena command.")};
                }
            }
            if(p+n>r.Length)throw new InvalidDataException("Truncated Arena operand.");
            yield return(p,op,n);p+=n;
        }
        if(r.Length==0 || r[^1]!=0)throw new InvalidDataException("Arena record has no terminator.");
    }
    public byte[] Write()
    {
        int length=checked(36+Records.Count*4+Records.Sum(r=>r.Length));
        byte[] b=new byte[length];Header.CopyTo(b,0);P32(b,8,(uint)length);int pos=36+Records.Count*4;
        for(int i=0;i<Records.Count;i++){P32(b,36+i*4,(uint)pos);Records[i].CopyTo(b,pos);pos+=Records[i].Length;}
        return b;
    }
    public static List<(int Start,int Length)> TextSpans(byte[] r)
    {
        var spans=new List<(int,int)>();int start=-1;
        foreach(var t in Tokens(r))
        {
            if(r[t.Offset]>=48){if(start<0)start=t.Offset;}
            else if(start>=0){spans.Add((start,t.Offset-start));start=-1;}
        }
        return spans;
    }
    public static string Decode(byte[] bytes) => new(bytes.Select(b=>FfxEncoding.UsDecoder.TryGetValue(b,out char c)?c:'�').ToArray());
    public string Label(int section)
    {
        var r=Records[Labels[section]];var span=TextSpans(r).Last();return Decode(r[span.Start..(span.Start+span.Length)]);
    }
    public void Rename(int section,string name)
    {
        if(string.IsNullOrWhiteSpace(name) || name.Length>80)throw new ArgumentException("Use a location name of 1–80 characters.");
        var encoded=new List<byte>();
        foreach(char c in name)
        {
            char mapped=c=='\''?'’':c;
            if(!FfxEncoding.UsEncoder.TryGetValue(mapped,out byte v) || v<48)throw new ArgumentException($"Unsupported game-text character: {c}");
            encoded.Add(v);
        }
        int id=Labels[section];var r=Records[id];var s=TextSpans(r).Last();
        Records[id]=r[..s.Start].Concat(encoded).Concat(r[(s.Start+s.Length)..]).ToArray();
    }
    public ArenaEntry Entry(int b,int section)
    {
        if(b<44 || b+10>=Records.Count)throw new InvalidDataException("Incomplete Arena entry.");
        var name=Records[b+8];var price=Records[b+4];var row=Records[b];var yes=Records[b+9];
        var nameTokens=Tokens(name).Where(t=>t.Opcode==244 && U16(name,t.Offset+4)==0x136).ToArray();
        var priceTokens=Tokens(price).Where(t=>t.Opcode==244 && U16(price,t.Offset+4)==0xfb).ToArray();
        if(nameTokens.Length!=1 || priceTokens.Length!=1 || row.Length<18 || row[1]!=240 || U16(row,6)!=12)
            throw new InvalidDataException("Unsupported Arena entry structure.");
        var pay=Tokens(yes).Single(t=>t.Opcode==248 && U16(yes,t.Offset+2)==2);
        var ret=Tokens(yes).Single(t=>t.Opcode==248 && U16(yes,t.Offset+2)==3);
        if(yes[pay.Offset+4]!=0 || U16(yes,pay.Offset+6)!=0xfb || yes[ret.Offset+4]!=3)throw new InvalidDataException("Unsupported Arena payment/selection command.");
        return new(b,section,U16(name,nameTokens[0].Offset+6),U16(row,8),U32(yes,ret.Offset+10),U16(price,priceTokens[0].Offset+6),U16(yes,pay.Offset+8));
    }
    public List<ArenaEntry> Entries(byte[]? page)
    {
        if((Records.Count-1578)%11!=0)throw new InvalidDataException("Incomplete appended Arena block.");
        if(page==null)
        {
            if(Records.Count>1578)throw new InvalidDataException("Expanded Arena text requires its matching GNM page file.");
            return OriginalEntries();
        }
        var owners=ArenaRosterLayout.Owners(page,this);
        var pageOrder=Enumerable.Range(0,16).SelectMany(s=>ArenaRosterLayout.PageOrder(page,this,s,owners).Select((p,i)=>(Page:p,Order:i))).ToDictionary(p=>p.Page,p=>p.Order);
        var rows=ArenaLayout.Elements(page).Where(e=>page[e.Offset]==0 && ArenaRosterLayout.IsRowRecord(U16(page,e.Offset+22),Records.Count))
            .OrderBy(e=>owners[e.Page]).ThenBy(e=>pageOrder[e.Page]).ThenBy(e=>S16(page,e.Offset+6)).ToArray();
        var seen=new HashSet<int>();var result=new List<ArenaEntry>();
        foreach(var row in rows)
        {
            int record=U16(page,row.Offset+22);if(!seen.Add(record))throw new InvalidDataException("An Arena entry appears in multiple menu rows.");
            result.Add(Entry(record,owners[row.Page]));
        }
        return result;
    }
    public List<ArenaEntry> OriginalEntries()
    {
        List<ArenaEntry> result=new();int b=44;
        for(int s=0;s<16;s++)for(int i=0;i<Counts[s];i++,b+=11)result.Add(Entry(b,s));
        return result;
    }
    // Every name/price occurrence is patched by its opcode, not by fixed offsets.
    public void SetReferences(int b,ushort? monster=null,ushort? price=null,ushort? capture=null,uint? battle=null)
    {
        for(int i=b;i<b+11;i++) foreach(var t in Tokens(Records[i]).ToArray())
        {
            var r=Records[i];int p=t.Offset;
            void Set(int source,int getter,int arg)
            {
                if(r[source] is not (0 or 2))return;
                ushort g=U16(r,getter);
                if(g==0x136 && monster.HasValue)P16(r,arg,monster.Value);
                if(g is 0xfb or 0xfc && price.HasValue)P16(r,arg,price.Value);
                if(g==12 && capture.HasValue)P16(r,arg,capture.Value);
            }
            if(t.Opcode==240){Set(p+2,p+6,p+8);Set(p+4,p+10,p+12);}
            if(t.Opcode==244)Set(p+2,p+4,p+6);
            if(t.Opcode==248)
            {
                if(U16(r,p+2)==2)Set(p+4,p+6,p+8);
                if(U16(r,p+2)==3 && battle.HasValue)P32(r,p+10,battle.Value);
            }
        }
    }
    public void RestoreReferences(int record,ArenaEntry original)
    {
        SetReferences(record,original.Monster,original.PriceReference,original.Capture,original.Battle);
        // Payment may intentionally differ from the displayed/check price (Fenrir).
        var yes=Records[record+9];
        var pay=Tokens(yes).Single(t=>t.Opcode==248 && U16(yes,t.Offset+2)==2);
        P16(yes,pay.Offset+8,original.PaymentReference);
    }

    public void RelocateFocus(IReadOnlyDictionary<int,int> map)
    {
        foreach(var r in Records)foreach(var t in Tokens(r))
            if(t.Opcode==247 && map.TryGetValue(I32(r,t.Offset+2),out int dest))P32(r,t.Offset+2,(uint)dest);
    }
}
