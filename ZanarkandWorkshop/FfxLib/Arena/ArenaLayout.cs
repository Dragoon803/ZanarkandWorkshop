using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using static FFXProjectEditor.FfxLib.Arena.ArenaDocument;

namespace FFXProjectEditor.FfxLib.Arena;

public static class ArenaLayout
{
    public const int Size=312;
    private const string OriginalHash="C5E1F2C203EF583FF9560A3BD20BAAF9F3F0821E912B1311FDD5AD453087067B";
    // Invert only the known, game-tested expansion. Orphaned trial page blocks are discarded.
    private static (byte[] Page,Dictionary<int,int> Map) RestoreBesaid(byte[] page)
    {
        const int originalStart=98472, originalAssignments=814512, assignmentCount=872;
        var elements=Elements(page);
        var rows=elements.Where(e=>e.Page==2).ToArray();
        if(rows.Length!=68)throw new InvalidOperationException("Remove currently supports the added fourth Besaid entry only.");
        int assignments=I32(page,20),table=I32(page,8);
        if(assignments<originalAssignments || page.Length<assignments+assignmentCount*8)
            throw new InvalidDataException("Unsupported expanded Arena layout.");
        var order=Enumerable.Range(0,9).Concat(new[]{-1,-2}).Concat(Enumerable.Range(9,11))
            .Concat(new[]{53,54,55,-3,-4,-5}).Concat(Enumerable.Range(20,33)).Concat(Enumerable.Range(56,7)).ToArray();
        var map=new Dictionary<int,int>();
        var restored=new byte[originalAssignments+assignmentCount*8];
        Array.Copy(page,restored,originalAssignments);
        Array.Copy(page,assignments,restored,originalAssignments,assignmentCount*8);
        for(int i=0;i<order.Length;i++)if(order[i]>=0 && order[i]<53)
        {
            int dest=originalStart+order[i]*Size;map[rows[i].Offset]=dest;
            Array.Copy(page,rows[i].Offset,restored,dest,Size);
        }
        P32(restored,20,originalAssignments);P32(restored,table+16,originalStart);P16(restored,table+20,53);
        foreach(var e in Elements(restored))for(int k=0;k<8;k++)
        {
            int p=e.Offset+0x38+k*12;if(map.TryGetValue(I32(restored,p),out int target))P32(restored,p,(uint)target);
        }
        int Row(int record)=>Elements(restored).Single(e=>e.Page==2 && restored[e.Offset]==0 && U16(restored,e.Offset+22)==record).Offset;
        int first=Row(44),last=Row(66);
        int extra=rows.Single(e=>page[e.Offset]==0 && U16(page,e.Offset+22)==1578).Offset;
        if(I32(restored,first+0x38)!=extra || I32(restored,last+0x44)!=extra)
            throw new InvalidDataException("Unexpected fourth-row navigation.");
        P32(restored,first+0x38,(uint)last);P32(restored,last+0x44,(uint)first);
        if(Convert.ToHexString(SHA256.HashData(restored))!=OriginalHash)
            throw new InvalidDataException("This menu has additional layout changes; removal cannot safely restore it.");
        return(restored,map);
    }
    public static bool CanRemove(byte[]? page,ArenaDocument doc,int record)
    {
        if(page==null || record!=1578 || doc.Records.Count!=1589)return false;
        try{_=RestoreBesaid(page);return true;}
        catch(Exception ex) when(ex is InvalidDataException or InvalidOperationException or ArgumentException){return false;}
    }
    public static byte[] RemoveBesaidExtra(byte[] page,ArenaDocument doc,int record)
    {
        if(record!=1578 || doc.Records.Count!=1589)throw new InvalidOperationException("Remove currently supports the added fourth Besaid entry only.");
        Validate(page,doc);
        var restored=RestoreBesaid(page);
        // These are the final eleven records; no surviving record indexes are shifted.
        doc.Records.RemoveRange(1578,11);
        doc.RelocateFocus(restored.Map);
        Validate(restored.Page,doc);
        return restored.Page;
    }
    public static bool CanExpand(byte[]? page,ArenaDocument doc) => page!=null && doc.Records.Count==1578 && Convert.ToHexString(SHA256.HashData(page))==OriginalHash;
    public static List<(int Page,int Offset)> Elements(byte[] b)
    {
        if(b.Length<36 || U32(b,0)!=1 || I32(b,4)<31)throw new InvalidDataException("Unsupported Arena page header.");
        int table=I32(b,8),assign=I32(b,20),pages=I32(b,4);
        if(table<36 || (long)table+pages*8L>b.Length || assign<36 || assign>b.Length || (b.Length-assign)%8!=0)throw new InvalidDataException("Invalid Arena page tables.");
        var result=new List<(int,int)>();var seen=new HashSet<int>();
        for(int i=0;i<pages;i++)
        {
            int a=I32(b,table+i*8),n=S16(b,table+i*8+4);
            if(a<36 || n<0 || (long)a+n*Size>assign)throw new InvalidDataException("Arena page elements out of bounds.");
            for(int j=0;j<n;j++){if(!seen.Add(a+j*Size))throw new InvalidDataException("Overlapping Arena pages.");result.Add((i,a+j*Size));}
        }
        return result;
    }
    public static void Validate(byte[] page,ArenaDocument doc)
    {
        var elements=Elements(page);var offsets=elements.Select(e=>e.Offset).ToHashSet();int assign=I32(page,20);
        foreach(var e in elements)
        {
            int p=e.Offset,record=S16(page,p+22);
            if(page[p]==0 && (record<0 || record>=doc.Records.Count))throw new InvalidDataException("Invalid Arena text reference.");
            if((long)assign+(U16(page,p+28)+U16(page,p+30))*8>page.Length)throw new InvalidDataException("Invalid Arena variable assignments.");
            for(int k=0;k<8;k++){int target=I32(page,p+0x38+k*12);if(target!=0 && !offsets.Contains(target))throw new InvalidDataException("Broken Arena navigation link.");}
        }
        foreach(var r in doc.Records)foreach(var t in Tokens(r))if(t.Opcode==247 && !offsets.Contains(I32(r,t.Offset+2)))throw new InvalidDataException("Broken Arena text focus link.");
    }
    /// <summary>The exact tested Besaid 3-to-4 transformation, including graphics and native dialog variables.</summary>
    public static byte[] AddBesaid(byte[] page,ArenaDocument doc,ArenaEntry donor)
    {
        if(!CanExpand(page,doc))throw new InvalidOperationException("Add Monster currently supports the original three-entry Besaid layout only.");
        if(donor.Section>=13)throw new InvalidOperationException("Choose an existing ordinary captured monster for this expansion.");
        int table=I32(page,8),assign=I32(page,20),start=I32(page,table+16),count=U16(page,table+20);
        var originals=Enumerable.Range(0,count).Select(i=>page[(start+i*Size)..(start+(i+1)*Size)]).ToList();
        var indices=Enumerable.Range(0,count).Where(i=>originals[i][0]==0 && U16(originals[i],22)>=44 && U16(originals[i],22)<55).ToArray();
        if(count!=53 || indices.Length!=10)throw new InvalidDataException("Unexpected Besaid template.");
        var assignments=page[assign..].ToList();var clones=new List<byte[]>();
        var variables=new Dictionary<int,int>{{2,5},{9,24},{10,25}};
        foreach(int j in indices)
        {
            byte[] e=(byte[])originals[j].Clone();int id=U16(e,22);P16(e,22,1578+id-44);
            if(id is 44 or 45 or 48)P16(e,6,U16(e,6)+114);
            if(variables.TryGetValue(S16(e,38),out int variable))P16(e,38,variable);
            int n=U16(e,28),first=U16(e,30);
            if(n>0)
            {
                P16(e,30,assignments.Count/8);
                for(int k=first;k<first+n;k++)
                {
                    int v=I32(page,assign+k*8);if(!variables.TryGetValue(v,out int newVar))throw new InvalidDataException("Unexpected dialog variable.");
                    assignments.AddRange(BitConverter.GetBytes(newVar));assignments.AddRange(page[(assign+k*8+4)..(assign+k*8+8)]);
                }
            }
            clones.Add(e);
        }
        var graphics=new List<byte[]>();
        foreach(var spec in new[]{(6,114,-1),(4,114,-1),(20,0,5),(38,0,24),(40,0,25)})
        {
            var e=(byte[])originals[spec.Item1].Clone();P16(e,6,U16(e,6)+spec.Item2);if(spec.Item3>=0)P16(e,38,spec.Item3);graphics.Add(e);
        }
        // Negative IDs denote new graphical elements. Keep all list text behind popups.
        var order=Enumerable.Range(0,9).Concat(new[]{-1,-2}).Concat(Enumerable.Range(9,11)).Concat(new[]{53,54,55,-3,-4,-5}).Concat(Enumerable.Range(20,33)).Concat(Enumerable.Range(56,7)).ToArray();
        var all=originals.Concat(clones).ToArray();
        var oldMap=new Dictionary<int,int>();var cloneMap=new Dictionary<int,int>();
        for(int n=0;n<order.Length;n++)
        {
            int i=order[n];if(i>=0 && i<53)oldMap[start+i*Size]=assign+n*Size;
            if(i>=53)cloneMap[start+indices[i-53]*Size]=assign+n*Size;
        }
        void Links(byte[] e,bool clone)
        {
            for(int k=0;k<8;k++){int p=0x38+k*12,t=I32(e,p);if(clone && cloneMap.TryGetValue(t,out int c))P32(e,p,(uint)c);else if(oldMap.TryGetValue(t,out int d))P32(e,p,(uint)d);}
        }
        for(int i=0;i<all.Length;i++)Links(all[i],i>=53);
        var output=page[..assign].ToList();
        foreach(int i in order)output.AddRange(i<0?graphics[-i-1]:all[i]);
        int newAssign=output.Count;output.AddRange(assignments);byte[] result=output.ToArray();
        foreach(var e in Elements(page))for(int k=0;k<8;k++){int p=e.Offset+0x38+k*12;if(oldMap.TryGetValue(I32(page,p),out int d))P32(result,p,(uint)d);}
        P32(result,20,(uint)newAssign);P32(result,table+16,(uint)assign);P16(result,table+20,68);
        int Row(int id)=>oldMap[start+originals.FindIndex(e=>e[0]==0 && U16(e,22)==id)*Size];
        int firstRow=Row(44),lastRow=Row(66),extra=cloneMap[start+indices[0]*Size];
        P32(result,firstRow+0x38,(uint)extra);P32(result,lastRow+0x44,(uint)extra);P32(result,extra+0x38,(uint)lastRow);P32(result,extra+0x44,(uint)firstRow);
        var appended=doc.Records.Skip(44).Take(11).Select(r=>(byte[])r.Clone()).ToArray();
        foreach(var r in appended)foreach(var t in Tokens(r))if(t.Opcode==247)P32(r,t.Offset+2,(uint)cloneMap[I32(r,t.Offset+2)]);
        doc.RelocateFocus(oldMap);doc.Records.AddRange(appended);
        doc.SetReferences(1578,donor.Monster,donor.PriceReference,donor.Capture,donor.Battle);
        Validate(result,doc);return result;
    }
}
