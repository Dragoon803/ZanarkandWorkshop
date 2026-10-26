using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FFXProjectEditor.FfxLib.IO;
using static FFXProjectEditor.FfxLib.Arena.ArenaDocument;

namespace FFXProjectEditor.FfxLib.Arena;

public sealed record ArenaHistoryTarget(int Section, int? Record = null, int Tab = 0);

public sealed class ArenaEditorSession
{
    public const string TextPath="new_uspc/help/mon_boku/mon_boku.sps2";
    public const string PagePath="new_uspc/help/mon_boku/gnm/mon_boku_page.sps2";
    public const string PricePath="jppc/help/mon_data/mon_data.bin";
    private Dictionary<string,byte[]> working,saved;
    private Dictionary<string,byte[]?> disk;
    private sealed record HistoryEntry(Dictionary<string,byte[]> Bytes, ArenaHistoryTarget? Target);
    private readonly Stack<HistoryEntry> undo=new(),redo=new();
    public string MasterPath {get;}
    public IReadOnlyList<ArenaBattleTarget> BattleTargets {get;}
    public string? LastBackup {get;private set;}
    public bool IsDirty=>!Equal(saved,working);
    public bool CanUndo=>undo.Count>0;
    public bool CanRedo=>redo.Count>0;
    public bool HasPage=>working.ContainsKey(PagePath);
    public bool NeedsCursorRepair=>HasPage && !ArenaRosterLayout.RepairCursorOrder((byte[])working[PagePath].Clone(),Document).SequenceEqual(working[PagePath]);
    public void RepairCursorOrder()=>Change((s,d)=>s[PagePath]=ArenaRosterLayout.RepairCursorOrder(s[PagePath],d));
    public bool HasPrices=>working.ContainsKey(PricePath);
    public event Action? Changed;
    public ArenaDocument Document=>new(working[TextPath]);
    public IReadOnlyList<ArenaEntry> Entries=>Document.Entries(working.GetValueOrDefault(PagePath));
    public IReadOnlyList<ArenaEntry> Donors=>Entries.Concat(Document.OriginalEntries()).DistinctBy(e=>e.Record).ToArray();
    public bool CanAdd=>HasPage && Document.Records.Count+11<=short.MaxValue;
    public bool CanRemove(int record)=>HasPage && Entries.Any(e=>e.Record==record);
    public void Remove(int record)
    {
        var entry=Entries.Single(e=>e.Record==record);
        Change((s,d)=>
        {
            if(ArenaLayout.CanRemove(s[PagePath],d,record))s[PagePath]=ArenaLayout.RemoveBesaidExtra(s[PagePath],d,record);
            else s[PagePath]=ArenaRosterLayout.Rebuild(s[PagePath],d,entry.Section,Entries.Where(e=>e.Section==entry.Section && e.Record!=record).Select(e=>e.Record).ToArray());
        },new(entry.Section,record));
    }
    public ArenaEditorSession(string master,byte[]? fallbackPage=null,byte[]? fallbackEvent=null)
    {
        MasterPath=Path.GetFullPath(master);working=new();disk=new();BattleTargets=ArenaBattleTargets.Read(MasterPath);
        foreach(string rel in new[]{TextPath,PagePath,PricePath,ArenaDirectBattlePatch.EventPath})
        {
            string path=Path.Combine(MasterPath,rel);byte[]? b=File.Exists(path)?File.ReadAllBytes(path):null;disk[rel]=b;
            if(b!=null)working[rel]=(byte[])b.Clone();
        }
        if(!working.ContainsKey(TextPath))throw new FileNotFoundException("The project has no localized Monster Arena text file.");
        if(!HasPage && fallbackPage!=null)working[PagePath]=(byte[])fallbackPage.Clone();
        if(!working.ContainsKey(ArenaDirectBattlePatch.EventPath)&&fallbackEvent!=null)working[ArenaDirectBattlePatch.EventPath]=(byte[])fallbackEvent.Clone();
        Validate(working);saved=Clone(working);
    }
    private static Dictionary<string,byte[]> Clone(Dictionary<string,byte[]> d)=>d.ToDictionary(p=>p.Key,p=>(byte[])p.Value.Clone());
    private static bool Equal(Dictionary<string,byte[]> a,Dictionary<string,byte[]> b)=>a.Count==b.Count && a.All(p=>b.TryGetValue(p.Key,out var v)&&p.Value.SequenceEqual(v));
    private static void Validate(Dictionary<string,byte[]> data)
    {
        var d=new ArenaDocument(data[TextPath]);var entries=d.Entries(data.GetValueOrDefault(PagePath));
        if(entries.Any(e=>ArenaBattleTargets.IsDirect(e.Battle)) && (!data.TryGetValue(ArenaDirectBattlePatch.EventPath,out var evt)||!ArenaDirectBattlePatch.IsPatched(evt)))
            throw new InvalidDataException("Direct BTL entries require the matching patched nagi0700.ebp event file.");
        if(data.TryGetValue(PagePath,out var page))ArenaLayout.Validate(page,d);
        if(data.TryGetValue(PricePath,out var price) && (price.Length<344*472 || price.Length%472!=0))throw new InvalidDataException("Unsupported Arena price table.");
    }
    private void Change(Action<Dictionary<string,byte[]>,ArenaDocument> action,ArenaHistoryTarget? target=null)
    {
        var next=Clone(working);var doc=new ArenaDocument(next[TextPath]);action(next,doc);next[TextPath]=doc.Write();Validate(next);
        if(Equal(next,working))return;undo.Push(new(Clone(working),target));redo.Clear();working=next;Changed?.Invoke();
    }
    public uint? Price(ushort id)=>id==249?8000u:HasPrices && id<working[PricePath].Length/472?U32(working[PricePath],id*472+404):null;
    public bool CanSetPrice(ushort id)=>id!=249 && HasPrices && id<working[PricePath].Length/472;
    public void SetPrice(ushort id,uint value,ArenaHistoryTarget? target=null)
    {
        if(!CanSetPrice(id))throw new InvalidOperationException("This price is fixed by the engine or its table is unavailable.");
        var entry=Entries.FirstOrDefault(e=>e.PriceReference==id || e.PaymentReference==id);
        Change((s,d)=>P32(s[PricePath],id*472+404,value),target??(entry==null?null:new(entry.Section,entry.Record,1)));
    }
    public void Rename(int section,string name)=>Change((s,d)=>d.Rename(section,name),new(section));
    public void Replace(int record,int donorRecord)
    {
        var donor=Donors.Single(e=>e.Record==donorRecord);var entry=Entries.Single(e=>e.Record==record);
        Change((s,d)=>d.SetReferences(record,donor.Monster,donor.PriceReference,donor.Capture,donor.Battle),new(entry.Section,record));
    }
    private void ValidateConfiguration(ArenaEntry entry)
    {
        if(entry.Monster>=1024 || entry.PriceReference>=1024 ||
            (!Donors.Any(e=>e.Battle==entry.Battle) && !BattleTargets.Any(t=>t.Selection==entry.Battle)) ||
            !(CanSetPrice(entry.PriceReference) || Donors.Any(e=>e.PriceReference==entry.PriceReference || e.PaymentReference==entry.PriceReference)))
            throw new ArgumentException("Choose a valid monster, battle, capture requirement and price source.");
        if(ArenaBattleTargets.IsDirect(entry.Battle) && !working.ContainsKey(ArenaDirectBattlePatch.EventPath))
            throw new InvalidOperationException("Direct battles require the Arena event file in this project or Original Game Files.");
    }
    public void ReplaceConfigured(int record,ArenaEntry configuration,uint? cost=null)
    {
        ValidateConfiguration(configuration);
        if(cost.HasValue&&!CanSetPrice(configuration.PriceReference))throw new InvalidOperationException("This monster has no editable price slot.");
        var entry=Entries.Single(e=>e.Record==record);
        Change((s,d)=>
        {
            if(ArenaBattleTargets.IsDirect(configuration.Battle))s[ArenaDirectBattlePatch.EventPath]=ArenaDirectBattlePatch.Apply(s[ArenaDirectBattlePatch.EventPath]);
            d.SetReferences(record,configuration.Monster,configuration.PriceReference,configuration.Capture,configuration.Battle);
            if(cost.HasValue)P32(s[PricePath],configuration.PriceReference*472+404,cost.Value);
        },new(entry.Section,record));
    }
    public void SetReferences(int record,ushort monster,ushort price,ushort capture,uint battle)
    {
        var current=Entries.Single(e=>e.Record==record);
        ApplyDraft(current.Section,null,current with {Monster=monster,PriceReference=price,Capture=capture,Battle=battle},null,0,0);
    }
    public void ApplyDraft(int section,string? name,ArenaEntry? entry,ushort? priceId,uint cost,int tab)
    {
        var current=entry==null?null:Entries.Single(e=>e.Record==entry.Record);
        if(entry!=null)
        {
            var donors=Donors;
            if(current!.Section!=section || (!donors.Any(e=>e.Battle==entry.Battle)&&!BattleTargets.Any(t=>t.Selection==entry.Battle)))
                throw new ArgumentException("Choose an available BTL target.");
            if(entry.Monster>=1024 || entry.PriceReference>=1024)throw new ArgumentException("Monster reference is outside the supported range.");
        }
        if(priceId.HasValue&&!CanSetPrice(priceId.Value))throw new InvalidOperationException("This price is fixed by the engine or its table is unavailable.");
        Change((s,d)=>
        {
            if(name!=null)d.Rename(section,name);
            if(entry!=null)
            {
                if(ArenaBattleTargets.IsDirect(entry.Battle))
                {
                    if(!s.TryGetValue(ArenaDirectBattlePatch.EventPath,out var evt))throw new InvalidOperationException("Direct BTL targets require jppc/event/obj/na/nagi0700/nagi0700.ebp in the project or configured Original Game Files.");
                    s[ArenaDirectBattlePatch.EventPath]=ArenaDirectBattlePatch.Apply(evt);
                }
                d.SetReferences(entry.Record,entry.Monster!=current!.Monster?entry.Monster:null,
                    entry.PriceReference!=current.PriceReference?entry.PriceReference:null,
                    entry.Capture!=current.Capture?entry.Capture:null,entry.Battle!=current.Battle?entry.Battle:null);
            }
            if(priceId.HasValue)P32(s[PricePath],priceId.Value*472+404,cost);
        },new(section,entry?.Record,tab));
    }
    public void AddBesaid(int donorRecord)
        =>Add(0,donorRecord);
    public int Add(int section,int donorRecord,ArenaEntry? configuration=null,uint? cost=null)
    {
        if(!CanAdd)throw new InvalidOperationException("A matching menu page is required, and the text record index must fit in the file format.");
        var donor=Donors.Single(e=>e.Record==donorRecord);int record=Document.Records.Count;
        if(configuration!=null)ValidateConfiguration(configuration);
        if(cost.HasValue&&(configuration==null||!CanSetPrice(configuration.PriceReference)))throw new InvalidOperationException("This monster has no editable price slot.");
        Change((s,d)=>
        {
            if(section==0 && donor.Section<13 && ArenaLayout.CanExpand(s[PagePath],d))s[PagePath]=ArenaLayout.AddBesaid(s[PagePath],d,donor);
            else
            {
                var rows=Entries.Where(e=>e.Section==section).Select(e=>e.Record).Append(record).ToArray();
                d.Records.AddRange(d.Records.Skip(donorRecord).Take(11).Select(r=>(byte[])r.Clone()).ToArray());
                s[PagePath]=ArenaRosterLayout.Rebuild(s[PagePath],d,section,rows);
            }
            if(configuration!=null)
            {
                if(ArenaBattleTargets.IsDirect(configuration.Battle))s[ArenaDirectBattlePatch.EventPath]=ArenaDirectBattlePatch.Apply(s[ArenaDirectBattlePatch.EventPath]);
                d.SetReferences(record,configuration.Monster,configuration.PriceReference,configuration.Capture,configuration.Battle);
                if(cost.HasValue)P32(s[PricePath],configuration.PriceReference*472+404,cost.Value);
            }
        },new(section,record));
        return record;
    }
    public ArenaHistoryTarget? Undo(){if(!undo.TryPop(out var next))return null;redo.Push(new(Clone(working),next.Target));working=next.Bytes;Changed?.Invoke();return next.Target;}
    public ArenaHistoryTarget? Redo(){if(!redo.TryPop(out var next))return null;undo.Push(new(Clone(working),next.Target));working=next.Bytes;Changed?.Invoke();return next.Target;}

    public void RestoreEntry(int record,byte[] originalText)
    {
        var current=Entries.Single(e=>e.Record==record);
        var original=new ArenaDocument(originalText).OriginalEntries().SingleOrDefault(e=>e.Record==record)
            ?? throw new InvalidOperationException("Added entries have no original counterpart. Restore the location to remove them.");
        Change((s,d)=>d.RestoreReferences(record,original),new(current.Section,record));
    }

    public void RestoreLocation(int section,byte[] originalText,byte[] originalPage)
    {
        if(section<0 || section>=16)throw new ArgumentOutOfRangeException(nameof(section));
        if(!HasPage)throw new InvalidOperationException("The matching Arena menu page is required to restore a location.");
        var original=new ArenaDocument(originalText);
        ArenaLayout.Validate(originalPage,original);
        var entries=original.Entries(originalPage).Where(e=>e.Section==section).ToArray();
        if(entries.Any(e=>e.Record>=1578))throw new InvalidDataException("This recovery location contains added entries with no stable original identity. Use an original game source.");
        Change((s,d)=>
        {
            d.Rename(section,original.Label(section));
            foreach(var entry in entries)d.RestoreReferences(entry.Record,entry);
            var records=entries.Select(e=>e.Record).ToArray();
            if(!d.Entries(s[PagePath]).Where(e=>e.Section==section).Select(e=>e.Record).SequenceEqual(records))
                s[PagePath]=ArenaRosterLayout.Rebuild(s[PagePath],d,section,records);
        },new(section,entries.FirstOrDefault()?.Record));
    }

    public void RestorePrice(ushort id,byte[] originalPrices,ArenaHistoryTarget? target=null)
    {
        if(originalPrices.Length<344*472 || originalPrices.Length%472!=0 || id>=originalPrices.Length/472)
            throw new InvalidDataException("The original Arena price table is incomplete.");
        SetPrice(id,U32(originalPrices,id*472+404),target);
    }
    public void Discard(){working=Clone(saved);undo.Clear();redo.Clear();Changed?.Invoke();}
    public byte[] Export(string relative)=>(byte[])working[relative].Clone();
    public void Save(string? destination=null,bool checkpoint=true)
    {
        string root=Path.GetFullPath(destination??MasterPath);
        if(checkpoint && !string.Equals(root,MasterPath,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Save As must not checkpoint the source project.");
        foreach(var p in disk)
        {
            string path=Path.Combine(MasterPath,p.Key);
            if(p.Value==null?File.Exists(path):!File.Exists(path)||!File.ReadAllBytes(path).SequenceEqual(p.Value))throw new IOException($"{Path.GetFileName(path)} changed outside the Arena editor. Reopen before saving.");
        }
        Validate(working);
        bool other=!string.Equals(root,MasterPath,StringComparison.OrdinalIgnoreCase);
        var changes=working.Where(p=>other || !p.Value.SequenceEqual(saved[p.Key])).ToList();
        // Any text edit depends on the matching page, including a supplied fallback.
        if(changes.Any(p=>p.Key==TextPath)&&HasPage&&disk[PagePath]==null&&!changes.Any(p=>p.Key==PagePath))changes.Add(new(PagePath,working[PagePath]));
        if(Document.Entries(working.GetValueOrDefault(PagePath)).Any(e=>ArenaBattleTargets.IsDirect(e.Battle)) && disk[ArenaDirectBattlePatch.EventPath]==null && !changes.Any(p=>p.Key==ArenaDirectBattlePatch.EventPath))
            changes.Add(new(ArenaDirectBattlePatch.EventPath,working[ArenaDirectBattlePatch.EventPath]));
        if(changes.Count>0)
        {
            string backup=Path.Combine(root,".zanarkand-backups","arena",DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..8]);
            foreach(var p in changes)
            {
                string target=Path.Combine(root,p.Key);if(!File.Exists(target))continue;
                string copy=Path.Combine(backup,p.Key);Directory.CreateDirectory(Path.GetDirectoryName(copy)!);File.Copy(target,copy);
            }
            MultiFileSaveTransaction.Save(changes.Select(p=>new FileReplacement(Path.Combine(root,p.Key),p.Value)).ToArray());LastBackup=backup;
        }
        if(checkpoint)
        {
            saved=Clone(working);foreach(string rel in disk.Keys.ToArray()){string p=Path.Combine(MasterPath,rel);disk[rel]=File.Exists(p)?File.ReadAllBytes(p):null;}
            undo.Clear();redo.Clear();Changed?.Invoke();
        }
    }
}
