using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static FFXProjectEditor.FfxLib.Arena.ArenaDocument;

namespace FFXProjectEditor.FfxLib.Arena;

/// <summary>Experimental roster editing using the game's seven-row pages and existing variable pool.</summary>
public static class ArenaRosterLayout
{
    public static readonly int[][] OriginalPages = [[2],[1],[3,21],[4],[5],[6,22],[7,23],[8],[9,24],[10,25],[11,17],[12,26],[13,27],[14,28],[15,29],[16,30]];
    private const int PrefixSize=814512, TemplateStart=98472, Size=ArenaLayout.Size;
    private static readonly int[] TextTemplate=[12,13,52,-1,16,51,48,50,36,37,39];
    private static readonly int[] Chrome=[0,1,2,9,10,24,33];
    public static bool IsRowRecord(int record,int count)=>record>=44 && record<1551 && (record-44)%11==0 || record>=1578 && record+10<count && (record-1578)%11==0;

    public static Dictionary<int,int> Owners(byte[] page,ArenaDocument doc)
    {
        var elements=ArenaLayout.Elements(page);
        var rows=elements.Where(e=>page[e.Offset]==0 && IsRowRecord(U16(page,e.Offset+22),doc.Records.Count)).ToArray();
        var byOffset=rows.ToDictionary(e=>e.Offset,e=>e.Page);
        var owners=new Dictionary<int,int>();
        for(int s=0;s<16;s++)foreach(int p in OriginalPages[s])owners[p]=s;
        bool changed;
        do
        {
            changed=false;
            foreach(var row in rows)
            {
                if(!owners.TryGetValue(row.Page,out int section))continue;
                for(int k=0;k<4;k++)if(byOffset.TryGetValue(I32(page,row.Offset+0x38+k*12),out int targetPage))
                {
                    if(owners.TryGetValue(targetPage,out int existing))
                    {if(existing!=section)throw new InvalidDataException("Arena list navigation crosses locations.");}
                    else{owners[targetPage]=section;changed=true;}
                }
            }
        }while(changed);
        if(rows.Any(r=>!owners.ContainsKey(r.Page)))throw new InvalidDataException("An Arena page is disconnected from its location.");
        return owners;
    }

    private sealed class Element(byte[] bytes,int oldOffset=-1,int record=-1,int role=-1)
    {
        public byte[] Bytes=bytes;
        public int OldOffset=oldOffset,Record=record,Role=role,Offset;
        public List<(uint Variable,uint Value)> Assignments=new();
    }

    public static List<int> PageOrder(byte[] page,ArenaDocument doc,int section,Dictionary<int,int> owners)
    {
        var rows=ArenaLayout.Elements(page).Where(e=>page[e.Offset]==0 && IsRowRecord(U16(page,e.Offset+22),doc.Records.Count)).ToArray();
        var offsets=rows.ToDictionary(e=>e.Offset,e=>e.Page);var order=new List<int>();int current=OriginalPages[section][0];
        while(!order.Contains(current))
        {
            order.Add(current);var first=rows.Where(e=>e.Page==current).OrderBy(e=>S16(page,e.Offset+6)).FirstOrDefault();
            if(first.Offset==0 || !offsets.TryGetValue(I32(page,first.Offset+0x5c),out int next))break;
            if(owners.GetValueOrDefault(next,-1)!=section)throw new InvalidDataException("Invalid next page.");
            current=next;
        }
        return order.Concat(owners.Where(p=>p.Value==section && !order.Contains(p.Key)).Select(p=>p.Key).Order()).ToList();
    }

    public static byte[] Rebuild(byte[] source,ArenaDocument doc,int section,IReadOnlyList<int> records)
    {
        if(section<0 || section>=16)throw new ArgumentOutOfRangeException(nameof(section));
        if(source.Length<PrefixSize || source[TemplateStart+12*Size]!=0 || U16(source,TemplateStart+12*Size+22)!=44)
            throw new InvalidDataException("The Arena row template is unavailable in this layout.");
        var oldElements=ArenaLayout.Elements(source);var owners=Owners(source,doc);
        int oldCount=I32(source,4),oldAssignments=I32(source,20);
        var pages=Enumerable.Range(0,oldCount).Select(_=>new List<Element>()).ToList();
        foreach(var old in oldElements)
        {
            var e=new Element(source[old.Offset..(old.Offset+Size)],old.Offset);
            for(int j=U16(e.Bytes,30);j<U16(e.Bytes,30)+U16(e.Bytes,28);j++)
                e.Assignments.Add((U32(source,oldAssignments+j*8),U32(source,oldAssignments+j*8+4)));
            pages[old.Page].Add(e);
        }
        var sectionPages=PageOrder(source,doc,section,owners);
        int needed=Math.Max(1,(records.Count+6)/7);
        while(sectionPages.Count<needed)
        {
            int reusable=Enumerable.Range(31,Math.Max(0,pages.Count-31)).FirstOrDefault(p=>pages[p].Count==0 && !sectionPages.Contains(p),-1);
            if(reusable>=0)sectionPages.Add(reusable);
            else{sectionPages.Add(pages.Count);pages.Add(new());}
        }
        byte[] Template(int index)=>(byte[])source[(TemplateStart+index*Size)..(TemplateStart+(index+1)*Size)].Clone();
        var generated=new Dictionary<(int Record,int Role),Element>();
        var pageRows=new List<List<Element>>();
        foreach(int pg in sectionPages)pages[pg]=new();
        for(int group=0;group<needed;group++)
        {
            var list=pages[sectionPages[group]];var rows=new List<Element>();pageRows.Add(rows);
            // Backgrounds, then row decorations and text, then popup backgrounds and text.
            foreach(int index in Chrome)
            {
                var e=new Element(Template(index));P16(e.Bytes,28,0);P16(e.Bytes,30,0);
                if(index==2)e.Assignments.Add((0,21));
                if(index==9)P16(e.Bytes,22,needed==1?39:group==0?42:group==needed-1?41:40);
                list.Add(e);
            }
            var decorations=new List<Element>();var rowText=new List<Element>();var backdrops=new List<Element>();var popupText=new List<Element>();
            for(int slot=0;slot<7 && group*7+slot<records.Count;slot++)
            {
                int record=records[group*7+slot],confirm=slot+2,poor=slot==0?9:slot+10,uncaptured=slot==0?10:slot+16;
                var vars=new Dictionary<int,int>{{2,confirm},{9,poor},{10,uncaptured}};
                for(int role=0;role<11;role++)if(TextTemplate[role]>=0)
                {
                    var e=new Element(Template(TextTemplate[role]),record:record,role:role);P16(e.Bytes,22,record+role);
                    P16(e.Bytes,28,0);P16(e.Bytes,30,0);
                    for(int k=0;k<8;k++)P32(e.Bytes,0x38+k*12,0);
                    int v=S16(e.Bytes,38);if(vars.TryGetValue(v,out int replacement))P16(e.Bytes,38,replacement);
                    if(role is 0 or 1 or 4)P16(e.Bytes,6,U16(e.Bytes,6)+slot*38);
                    if(role==0){rows.Add(e);e.Assignments.AddRange(new[]{((uint)confirm,0u),((uint)poor,0u),((uint)uncaptured,0u)});}
                    if(role is 6 or 7 or 9)e.Assignments.Add(((uint)(role==6?uncaptured:role==7?poor:confirm),unchecked((uint)-400)));
                    generated[(record,role)]=e;
                    (role is 0 or 1 or 4?rowText:popupText).Add(e);
                }
                foreach(int index in new[]{6,4,20,38,40})
                {
                    var e=new Element(Template(index));P16(e.Bytes,28,0);P16(e.Bytes,30,0);
                    if(index is 6 or 4){P16(e.Bytes,6,U16(e.Bytes,6)+slot*38);decorations.Add(e);}
                    else{P16(e.Bytes,38,vars[S16(e.Bytes,38)]);backdrops.Add(e);}
                }
            }
            list.AddRange(decorations);list.AddRange(rowText);list.AddRange(backdrops);list.AddRange(popupText);
            // The animated selection cursor must be drawn after every dialog backdrop.
            list.Add(new Element(Template(23)));
        }
        // Keep unused original section pages empty. Page numbers belonging to other sections stay stable.
        int table=PrefixSize,position=checked(table+pages.Count*8);
        var relocation=new Dictionary<int,int>();
        foreach(var list in pages)foreach(var e in list){e.Offset=position;position=checked(position+Size);if(e.OldOffset>=0)relocation[e.OldOffset]=e.Offset;}
        var menu=pages[20].Single(e=>e.Bytes[0]==0 && U16(e.Bytes,22)==Labels[section]);
        int first=pageRows[0].FirstOrDefault()?.Offset??menu.Offset;
        foreach(var old in oldElements.Where(e=>owners.GetValueOrDefault(e.Page,-1)==section))
        {
            int record=U16(source,old.Offset+22);
            var target=source[old.Offset]==0?generated.GetValueOrDefault((record,0)):null;
            // Text records inside an entry include its dialog roles.
            if(source[old.Offset]==0)for(int role=0;role<11 && target==null;role++)target=generated.GetValueOrDefault((record-role,role));
            relocation[old.Offset]=target?.Offset??first;
        }
        foreach(var list in pages)foreach(var e in list)if(e.OldOffset>=0)for(int k=0;k<8;k++)
        {
            int p=0x38+k*12;if(relocation.TryGetValue(I32(e.Bytes,p),out int target))P32(e.Bytes,p,(uint)target);
        }
        void Link(Element e,int direction,int target)=>P32(e.Bytes,0x38+direction*12,(uint)target);
        for(int group=0;group<pageRows.Count;group++)
        {
            var rows=pageRows[group];
            for(int i=0;i<rows.Count;i++)
            {
                var row=rows[i];int b=row.Record;
                Link(row,0,rows[(i+rows.Count-1)%rows.Count].Offset);Link(row,1,rows[(i+1)%rows.Count].Offset);
                if(group>0)Link(row,2,pageRows[group-1][0].Offset);
                if(group+1<pageRows.Count)Link(row,3,pageRows[group+1][0].Offset);
                Link(row,7,menu.Offset);
                var yes=generated[(b,9)];var no=generated[(b,10)];
                Link(yes,0,no.Offset);Link(yes,1,no.Offset);Link(yes,7,row.Offset);
                Link(no,0,yes.Offset);Link(no,1,yes.Offset);Link(no,4,row.Offset);Link(no,7,row.Offset);
                foreach(int role in new[]{6,7}){Link(generated[(b,role)],4,row.Offset);Link(generated[(b,role)],7,row.Offset);}
            }
        }
        // Conditional location records keep their unlock checks; only their old destinations move.
        doc.RelocateFocus(relocation);
        foreach(var t in Tokens(doc.Records[Labels[section]]))
            if(t.Opcode==247 && I32(doc.Records[Labels[section]],t.Offset+2)==menu.Offset)P32(doc.Records[Labels[section]],t.Offset+2,(uint)first);
        if(!Tokens(doc.Records[Labels[section]]).Any(t=>t.Opcode==247))Link(menu,4,first);
        // An empty location stays on the location selector. Its records and donor data remain recoverable.
        foreach(int record in records)
        {
            var focus=Tokens(doc.Records[record]).Where(t=>t.Opcode==247).ToArray();
            if(focus.Length!=3)throw new InvalidDataException("Unsupported Arena row focus commands.");
            int[] roles=[6,9,7];for(int i=0;i<3;i++)P32(doc.Records[record],focus[i].Offset+2,(uint)generated[(record,roles[i])].Offset);
        }
        var assignments=new List<byte>();
        foreach(var list in pages)foreach(var e in list)
        {
            if(assignments.Count/8>ushort.MaxValue)throw new InvalidOperationException("The file's assignment index capacity has been reached.");
            P16(e.Bytes,28,e.Assignments.Count);P16(e.Bytes,30,assignments.Count/8);
            foreach(var a in e.Assignments){assignments.AddRange(BitConverter.GetBytes(a.Variable));assignments.AddRange(BitConverter.GetBytes(a.Value));}
        }
        byte[] output=new byte[checked(position+assignments.Count)];Array.Copy(source,output,PrefixSize);
        P32(output,4,(uint)pages.Count);P32(output,8,(uint)table);P32(output,20,(uint)position);
        int cursor=table+pages.Count*8;
        for(int pg=0;pg<pages.Count;pg++)
        {
            P32(output,table+pg*8,(uint)cursor);P16(output,table+pg*8+4,pages[pg].Count);
            foreach(var e in pages[pg]){e.Bytes.CopyTo(output,cursor);cursor+=Size;}
        }
        assignments.CopyTo(output,position);
        ArenaLayout.Validate(output,doc);return output;
    }

    /// <summary>Repair the early cursor position in pages generated by previous editor builds.</summary>
    public static byte[] RepairCursorOrder(byte[] source,ArenaDocument doc)
    {
        // Retail and the earlier tested four-row layout use different table locations.
        if(I32(source,8)!=PrefixSize)return source;
        var elements=ArenaLayout.Elements(source);var relocation=new Dictionary<int,int>();
        byte[] result=(byte[])source.Clone();
        foreach(var page in elements.GroupBy(e=>e.Page))
        {
            var list=page.ToArray();
            // Exact signature of the cursor that was mistakenly placed among the page chrome.
            if(list.Length<8)continue;
            if(source[list[0].Offset]!=0 || U16(source,list[0].Offset+22)!=0 ||
               source[list[1].Offset]!=0 || U16(source,list[1].Offset+22)!=3 ||
               source[list[4].Offset]!=0 || U16(source,list[4].Offset+22)!=38)continue;
            int cursor=list[5].Offset;
            if(source[cursor]!=2 || U16(source,cursor+22)!=5 || S16(source,cursor+4)!=-32 || S16(source,cursor+6)!=64)continue;
            var order=list.Where(e=>e.Offset!=cursor).Append(list[5]).ToArray();
            for(int i=0;i<order.Length;i++)
            {
                Array.Copy(source,order[i].Offset,result,list[i].Offset,Size);
                relocation[order[i].Offset]=list[i].Offset;
            }
        }
        if(relocation.Count==0)return source;
        foreach(var e in elements)for(int k=0;k<8;k++)
        {
            int p=e.Offset+0x38+k*12;if(relocation.TryGetValue(I32(result,p),out int target))P32(result,p,(uint)target);
        }
        doc.RelocateFocus(relocation);ArenaLayout.Validate(result,doc);return result;
    }
}
