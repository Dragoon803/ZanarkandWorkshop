using CommunityToolkit.Mvvm.ComponentModel;
using FFXProjectEditor.FfxLib.Arena;
using FFXProjectEditor.FfxLib.BattleFormation;
using FFXProjectEditor.FfxLib.Dictionaries;
using FFXProjectEditor.FfxLib.Monster;
using FFXProjectEditor.Utils.Encoding;
using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace FFXProjectEditor.Modules.MonsterArenaEditor;

public sealed record ArenaOption(int Id,string Label) { public override string ToString()=>Label; }
public sealed record ArenaRow(ArenaEntry Entry,string Label) { public override string ToString()=>Label; }
public sealed record ArenaLocation(int Id,string Label) { public override string ToString()=>Label; }

public sealed class MonsterArenaEditor_DataModel : ObservableObject
{
    public ArenaEditorSession Session {get;}
    private readonly string masterRoot;
    private readonly Dictionary<int,string> names=new();
    private readonly Dictionary<uint,string> battleLabels=new();
    private readonly Dictionary<uint,ushort[]> battleEnemies=new();
    public ObservableCollection<ArenaLocation> Locations {get;}=new();
    public ObservableCollection<ArenaRow> Monsters {get;}=new();
    public ObservableCollection<ArenaOption> MonsterOptions {get;}=new();
    public ObservableCollection<ArenaOption> AddMonsterOptions {get;}=new();
    public ObservableCollection<ArenaOption> BattleOptions {get;}=new();
    public ObservableCollection<ArenaOption> CaptureOptions {get;}=new();
    public ObservableCollection<ArenaRow> ExistingMonsters {get;}=new();
    public ObservableCollection<ArenaOption> PriceOptions {get;}=new();
    private ArenaLocation? location;
    private ArenaRow? selected,donor;
    private ArenaOption? monster,battle,capture,price;
    private string filter="",status="",locationName="",gil="";
    private bool refreshing;
    private ArenaHistoryTarget? historyTarget;
    private int activeTab;
    public event Action? NavigationRejected;
    public event Action? HistoryNavigated;
    public int ActiveTab {get=>activeTab;set{if(SetProperty(ref activeTab,value))Notify();}}
    public MonsterArenaEditor_DataModel(string master,byte[]? fallbackPage=null,byte[]? fallbackEvent=null)
    {
        masterRoot=master;
        Session=new(master,fallbackPage,fallbackEvent);LoadNames(master);LoadAddMonsterNames(master);
        foreach(var target in Session.BattleTargets)battleLabels[target.Selection]=BattleLabel(target);
        Session.Changed+=()=>{if(!refreshing)Refresh();};
        Refresh();AddMonster=AddMonsterOptions.FirstOrDefault(o=>o.Id==donor?.Entry.Monster);Status="Arena loaded. Prices are shared by monster ID.";
    }
    private string Name(int id)=>names.GetValueOrDefault(id,$"Monster {id}");
    private string BattleLabel(ArenaBattleTarget target)
    {
        string lineup;
        try
        {
            var formation=BattleFormationParser.Read(target.Path,includeCameras:false);
            battleEnemies[target.Selection]=formation.EnemyIds.Where(id=>id!=ushort.MaxValue).Distinct().ToArray();
            var enemies=formation.EnemyIds.Where(id=>id!=ushort.MaxValue).GroupBy(id=>id)
                .Select(group=>
                {
                    string name=group.Key>=0x1000?Name(group.Key-0x1000):$"Actor 0x{group.Key:X4}";
                    return group.Count()>1?$"{name} ×{group.Count()}":name;
                }).ToArray();
            lineup=enemies.Length==0?"No monsters in formation":string.Join(" + ",enemies);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException or OverflowException)
        {
            lineup="Unknown formation";
        }
        return $"{lineup} - {target.Folder}{(target.Direct?" · Debug":"")}";
    }
    private void LoadNames(string root)
    {
        foreach(var p in Monster_Dictionary.Instance)names[p.Key]=p.Value;
        for(int n=1;n<=3;n++)
        {
            string path=Path.Combine(root,$"new_uspc/battle/kernel/monster{n}.bin");if(!File.Exists(path))continue;
            var b=File.ReadAllBytes(path);
            if(b.Length<20)continue;
            int first=ArenaDocument.U16(b,8),last=ArenaDocument.U16(b,10),size=ArenaDocument.U16(b,12),table=ArenaDocument.I32(b,16);
            long end=(long)table+(last-first+1)*size;
            if(first>last || size<2 || table<20 || end>b.Length)continue;
            for(int id=first;id<=last;id++)
            {
                long offset=end+ArenaDocument.U16(b,table+(id-first)*size);if(offset<end || offset>=b.Length)continue;
                int z=Array.IndexOf(b,(byte)0,(int)offset);if(z<0)continue;
                string text=ArenaDocument.Decode(b[(int)offset..z]);if(!string.IsNullOrWhiteSpace(text))names[id]=text;
            }
        }
        foreach(var p in names.Where(p=>p.Key>=0&&p.Key<1024).OrderBy(p=>p.Value))MonsterOptions.Add(new(p.Key,$"{p.Value} - m{p.Key:D3}"));
    }
    public string Status {get=>status;set=>SetProperty(ref status,value);}
    private void LoadAddMonsterNames(string root)
    {
        // Match the Monster Editor's fixed slots and text precedence. Missing
        // project packages remain selectable under their native names.
        var kernels = new Dictionary<int, Monster_KernelFile>();
        var options = new List<(int Id, string Name)>();
        foreach (int id in Enumerable.Range(0, 361).Union(Monster_Dictionary.Instance.Keys.Select(id => (int)id)).Where(id => id >= 0 && id <= 999))
        {
            string name = Monster_Dictionary.Instance.TryGetValue((short)id, out var native) ? native : $"Unknown monster {id}";
            string package = Path.Combine(root, "jppc", "battle", "mon", $"_m{id:D3}", $"m{id:D3}.bin");
            if (File.Exists(package))
            {
                int split = id <= 100 ? 1 : id <= 180 ? 2 : 3;
                string localized = Path.Combine(root, "new_uspc", "battle", "kernel", $"monster{split}.bin");
                if (File.Exists(localized))
                {
                    if (!kernels.TryGetValue(split, out var kernel))
                        kernels[split] = kernel = Monster_KernelFile.Read(File.ReadAllBytes(localized));
                    name = FfxEncoding.DecodeEditableTextScript(kernel.GetGlobalEntry(id).NameScriptBytes, FfxEncoding.UsDecoder);
                }
                else
                {
                    var sheet = Monster_File.Read(File.ReadAllBytes(package)).StatSheetFile;
                    name = FfxEncoding.DecodeEditableTextScript(sheet.NameScriptBytes, FfxEncoding.JpDecoder);
                }
            }
            options.Add((id, name));
        }
        foreach (var option in options.OrderBy(o => o.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(o => o.Id))
            AddMonsterOptions.Add(new(option.Id, $"{option.Name}-m{option.Id:D3}"));
    }
    public string Filter {get=>filter;set{if(value==filter)return;Navigate(()=>{Apply();historyTarget=null;SetProperty(ref filter,value);RefreshLocations();RefreshRows();});}}
    public ArenaLocation? SelectedLocation {get=>location;set{if(refreshing||value==location)return;Navigate(()=>{Apply();historyTarget=null;location=Locations.FirstOrDefault(l=>l.Id==value?.Id);RefreshRows();OnPropertyChanged();});}}
    public ArenaRow? SelectedMonster {get=>selected;set{if(refreshing||value==selected)return;Navigate(()=>{Apply();selected=Monsters.FirstOrDefault(r=>r.Entry.Record==value?.Entry.Record);LoadFields();OnPropertyChanged();});}}
    public ArenaRow? Donor {get=>donor;set{SetProperty(ref donor,value);if(value!=null)AddMonster=AddMonsterOptions.FirstOrDefault(o=>o.Id==value.Entry.Monster);Notify();}}
    private ArenaOption? addMonster,addBattle,addCapture;
    private string addCaptureInfo="Select a monster to read its Arena ID.";
    public string AddCaptureInfo=>addCaptureInfo;
    public string AddArenaIdDisplay=>addCapture==null?"":addCapture.Id==ushort.MaxValue?"NONE":addCapture.Id.ToString();
    public string AddArenaIdNote=>addMonster==null?"Edit Arena ID in the monster's mxxx.bin file using Monster Editor.":$"Edit Arena ID in m{addMonster.Id:D3}.bin using Monster Editor.";
    public void RefreshAddCapture()
    {
        addCapture=null;
        addCaptureInfo="Select a monster to read its Arena ID.";
        if(addMonster!=null)
        {
            string file=$"m{addMonster.Id:D3}.bin";
            string path=Path.Combine(masterRoot,"jppc","battle","mon",$"_m{addMonster.Id:D3}",file);
            try
            {
                ushort id=Monster_File.Read(File.ReadAllBytes(path)).StatSheetFile.ArenaId;
                addCapture=new(id,$"Arena ID {id} from {file}");
                addCaptureInfo=addCapture.Label;
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or OverflowException)
            {
                addCaptureInfo=$"Cannot read {file}. Restore the monster file, then select it again.";
            }
        }
        OnPropertyChanged(nameof(AddCapture));OnPropertyChanged(nameof(AddCaptureInfo));OnPropertyChanged(nameof(AddArenaIdDisplay));OnPropertyChanged(nameof(AddArenaIdNote));Notify();
    }
    public ArenaOption? AddMonster
    {
        get=>addMonster;
        set
        {
            if(refreshing || !SetProperty(ref addMonster,value))return;
            var existing=Session.Donors.FirstOrDefault(e=>e.Monster==value?.Id);
            addBattle=existing!=null?BattleOptions.FirstOrDefault(o=>o.Id==existing.Battle):FindMonsterBattle(value?.Id);
            RefreshAddCapture();
            addGil=value==null?"":Session.Price((ushort)value.Id)?.ToString()??"";
            OnPropertyChanged(nameof(AddBattle));OnPropertyChanged(nameof(AddCapture));OnPropertyChanged(nameof(AddGil));
            OnPropertyChanged(nameof(NeedsNewReferences));Notify();
        }
    }
    public ArenaOption? AddBattle {get=>addBattle;set{if(refreshing)return;SetProperty(ref addBattle,value);Notify();}}
    private ArenaOption? FindMonsterBattle(int? monsterId)
    {
        if(monsterId==null)return null;
        int actorId=0x1000+monsterId.Value;
        var matches=Session.BattleTargets.Where(t=>battleEnemies.TryGetValue(t.Selection,out var enemies)&&enemies.Contains((ushort)actorId)).ToArray();
        // Prefer a fight containing only this monster; retain manual choice for ambiguous variants.
        var solo=matches.Where(t=>battleEnemies[t.Selection].Length==1).ToArray();
        if(solo.Length>0)matches=solo;
        return matches.Length==1?BattleOptions.FirstOrDefault(o=>o.Id==matches[0].Selection):null;
    }
    public ArenaOption? AddCapture=>addCapture;
    private string addGil="";
    public string AddGil {get=>addGil;set{SetProperty(ref addGil,value);Notify();}}
    public bool CanEditAddPrice=>addMonster!=null&&Session.CanSetPrice((ushort)addMonster.Id);
    public bool CanEnterAddPrice=>CanEditAddPrice&&!Session.Entries.Any(e=>e.PriceReference==addMonster!.Id||e.PaymentReference==addMonster.Id);
    public bool HasAddCaptureError=>addMonster!=null&&addCapture==null;
    public bool HasAddLayoutError=>!Session.HasPage;
    public bool HasAddPriceNote=>!string.IsNullOrEmpty(AddPriceNote);
    public string AddPriceNote
    {
        get
        {
            if(addMonster==null)return "";
            if(!CanEditAddPrice)return "This monster has no editable price slot.";
            if(!uint.TryParse(addGil,out _))return "Enter a whole gil amount from 0 to 4,294,967,295.";
            int count=Session.Entries.Count(e=>e.PriceReference==addMonster.Id||e.PaymentReference==addMonster.Id);
            return count==0?"":$"Price shared with {count} existing Arena {(count==1?"entry":"entries")}.";
        }
    }
    public bool NeedsNewReferences=>addMonster!=null&&!Session.Donors.Any(e=>e.Monster==addMonster.Id);
    private bool HasAddReferences=>addMonster!=null&&addBattle!=null&&addCapture!=null&&CanEditAddPrice&&uint.TryParse(addGil,out _);
    public bool CanReplace=>HasSelection&&HasAddReferences;
    private ArenaEntry AdditionConfiguration()
    {
        RefreshAddCapture(); // Use the latest saved Monster Editor value at commit time.
        return HasAddReferences
            ? new ArenaEntry(0,location?.Id??0,(ushort)addMonster!.Id,(ushort)addCapture!.Id,(uint)addBattle!.Id,(ushort)addMonster.Id,(ushort)addMonster.Id)
            : throw new InvalidOperationException("Choose a monster with a readable project file, a battle and a whole gil amount from 0 to 4,294,967,295.");
    }
    public ArenaOption? DisplayMonster {get=>monster;set{SetProperty(ref monster,value);Notify();}}
    public ArenaOption? Battle {get=>battle;set{SetProperty(ref battle,value);Notify();}}
    public ArenaOption? Capture {get=>capture;set{SetProperty(ref capture,value);Notify();}}
    public ArenaOption? PriceReference {get=>price;set
    {
        if(refreshing){price=value;return;}if(value==null||value.Id==price?.Id)return;
        Navigate(()=>{Apply();price=PriceOptions.FirstOrDefault(p=>p.Id==value.Id);OnPropertyChanged();gil=Session.Price((ushort)value.Id)?.ToString()??"";OnPropertyChanged(nameof(Gil));Notify();});
    }}
    public string LocationName {get=>locationName;set{SetProperty(ref locationName,value);Notify();}}
    public string Gil {get=>gil;set{SetProperty(ref gil,value);Notify();}}
    public bool HasSelection=>selected!=null;
    public bool CanEditPrice=>price!=null && Session.CanSetPrice((ushort)price.Id);
    public bool CanAdd=>location!=null && Session.CanAdd && HasAddReferences;
    public bool CanRemove=>selected!=null && Session.CanRemove(selected.Entry.Record);
    public bool CanRestoreEntry=>selected!=null && Session.Document.OriginalEntries().Any(e=>e.Record==selected.Entry.Record);
    public bool CanRestoreLocation=>location!=null && Session.HasPage;
    public bool CanRestore=>CanRestoreLocation;
    public string RecoverySectionName=>$"Arena Location — {location?.Label}";
    public string LocationHeading=>location==null?"No matching locations":$"{location.Label} · {Session.Entries.Count(e=>e.Section==location.Id)} monsters";
    public string SelectedHeading=>selected==null?"Select a monster":$"Editing {Name(selected.Entry.Monster)}";
    public bool HasPaymentException=>selected!=null && selected.Entry.PaymentReference!=selected.Entry.PriceReference;
    public bool HasDirectBattle=>battle!=null && Session.BattleTargets.Any(t=>t.Selection==(uint)battle.Id && t.Direct);
    public string BattleNote=>"Experimental: Save also updates the Arena script to launch this battle with the current party and a screen-shatter transition. Battle scripts may change which monsters appear. Names, prices, and capture requirements are unchanged.";
    public string RemoveNote=>"Remove this entry, even if it is the last one here. Shared prices and battles are kept. Undo restores it.";
    public string AddNote=>!Session.HasPage?"Menu layout missing. Configure Original Game Files or add the matching GNM page file to this project.":"Lists use seven monsters per page; use left/right in game for additional pages.";
    public string SharedPriceNote=>price==null?"":$"This price is shared by {Session.Entries.Count(e=>e.PriceReference==price.Id || e.PaymentReference==price.Id)} Arena entries. Editing it affects every entry using this monster's price.";
    public string PaymentNote=>selected==null?"":selected.Entry.PaymentReference!=selected.Entry.PriceReference?$"Existing payment exception: displayed price uses ID {selected.Entry.PriceReference}, payment uses ID {selected.Entry.PaymentReference} ({Session.Price(selected.Entry.PaymentReference)?.ToString()??"unknown"} gil). Changing the price source synchronizes the entry's price checks and payment.":"Name, battle, capture requirement, and price reference are separate. Replace Selected Monster updates all four together.";
    private bool Draft=>selected!=null && (monster?.Id!=selected.Entry.Monster || battle?.Id!=selected.Entry.Battle || capture?.Id!=selected.Entry.Capture || price?.Id!=selected.Entry.PriceReference || CanEditPrice&&gil!=Session.Price((ushort)price!.Id)?.ToString()) || location!=null&&locationName!=Session.Document.Label(location.Id);
    public bool IsDirty=>Session.IsDirty||Draft;
    public bool CanUndo=>Session.CanUndo||Draft;
    public bool CanRedo=>Session.CanRedo&&!Draft;
    public bool NeedsCursorRepair=>Session.NeedsCursorRepair;
    public void RepairCursorOrder(){Apply();Session.RepairCursorOrder();Status="Selection-arrow repair staged. Save to write it, or Undo to discard it.";Notify();}
    public void Notify()
    {
        if(addMonster!=null&&!CanEnterAddPrice)
        {
            string stored=Session.Price((ushort)addMonster.Id)?.ToString()??"";
            if(addGil!=stored){addGil=stored;OnPropertyChanged(nameof(AddGil));}
        }
        OnPropertyChanged(nameof(CanEnterAddPrice));
        OnPropertyChanged(nameof(HasAddCaptureError));OnPropertyChanged(nameof(HasAddLayoutError));OnPropertyChanged(nameof(HasAddPriceNote));
        OnPropertyChanged(nameof(CanEditAddPrice));OnPropertyChanged(nameof(AddPriceNote));OnPropertyChanged(nameof(NeedsCursorRepair));OnPropertyChanged(nameof(NeedsNewReferences));
        foreach(string p in new[]{nameof(IsDirty),nameof(CanUndo),nameof(CanRedo),nameof(CanAdd),nameof(CanReplace),nameof(CanRemove),nameof(CanEditPrice),nameof(SharedPriceNote),nameof(PaymentNote),nameof(HasSelection),nameof(AddNote),nameof(CanRestoreEntry),nameof(CanRestoreLocation),nameof(CanRestore),nameof(RecoverySectionName)})OnPropertyChanged(p);
        foreach(string p in new[]{nameof(LocationHeading),nameof(SelectedHeading),nameof(HasPaymentException),nameof(HasDirectBattle)})OnPropertyChanged(p);
    }
    public void Refresh(int? preferredSection=null,int? preferredRecord=null)
    {
        int section=preferredSection??location?.Id??0,record=preferredRecord??selected?.Entry.Record??44,donorId=donor?.Entry.Record??77;
        refreshing=true;
        try
        {
            RefreshLocations(section);
            ExistingMonsters.Clear();
            foreach(var e in Session.Donors)ExistingMonsters.Add(new(e,$"{Name(e.Monster)} - m{e.Monster:D3}"));
            foreach(var id in Session.Entries.Select(e=>e.Monster).Distinct().Where(id=>!MonsterOptions.Any(o=>o.Id==id)))MonsterOptions.Add(new(id,$"{Name(id)} - m{id:D3}"));
            foreach(var target in Session.BattleTargets.OrderBy(t=>battleLabels[t.Selection],StringComparer.CurrentCultureIgnoreCase).Where(t=>!BattleOptions.Any(o=>o.Id==t.Selection)))BattleOptions.Add(new((int)target.Selection,battleLabels[target.Selection]));
            foreach(var e in Session.Donors.DistinctBy(e=>e.Battle).Where(e=>!BattleOptions.Any(o=>o.Id==e.Battle)))BattleOptions.Add(new((int)e.Battle,$"{Name(e.Monster)} - {e.Battle}"));
            foreach(var e in Session.Donors.DistinctBy(e=>e.Capture).Where(e=>!CaptureOptions.Any(o=>o.Id==e.Capture)))CaptureOptions.Add(new(e.Capture,$"{Name(e.Monster)} - {e.Capture}"));
            foreach(var e in Session.Entries.DistinctBy(e=>e.Capture).Where(e=>!CaptureOptions.Any(o=>o.Id==e.Capture)))CaptureOptions.Add(new(e.Capture,$"Custom capture ID - {e.Capture}"));
            foreach(var id in Session.Donors.Concat(Session.Entries).SelectMany(e=>new[]{e.PriceReference,e.PaymentReference}).Distinct().OrderBy(id=>Name(id)).Where(id=>!PriceOptions.Any(o=>o.Id==id)))PriceOptions.Add(new(id,$"{Name(id)} - m{id:D3}"));
            SortOptions(MonsterOptions);SortOptions(BattleOptions);SortOptions(CaptureOptions);SortOptions(PriceOptions);
            donor=ExistingMonsters.FirstOrDefault(e=>e.Entry.Record==donorId);selected=ExistingMonsters.FirstOrDefault(e=>e.Entry.Record==record);
        }
        finally{refreshing=false;}
        RefreshRows();OnPropertyChanged(nameof(SelectedLocation));OnPropertyChanged(nameof(Donor));
        OnPropertyChanged(nameof(AddMonster));OnPropertyChanged(nameof(AddBattle));OnPropertyChanged(nameof(AddCapture));OnPropertyChanged(nameof(AddGil));
    }
    private static void SortOptions(ObservableCollection<ArenaOption> options)
    {
        var sorted=options.OrderBy(o=>o.Label,StringComparer.CurrentCultureIgnoreCase).ThenBy(o=>o.Id).ToArray();
        for(int i=0;i<sorted.Length;i++)
        {
            int previous=options.IndexOf(sorted[i]);
            if(previous!=i)options.Move(previous,i);
        }
    }
    private bool Matches(string text)=>string.IsNullOrWhiteSpace(filter)||text.Contains(filter.Trim(),StringComparison.OrdinalIgnoreCase);
    private void RefreshLocations(int? preferred=null)
    {
        int? section=preferred??location?.Id;
        bool wasRefreshing=refreshing;refreshing=true;
        try
        {
            Locations.Clear();
            for(int i=0;i<16;i++)
            {
                string label=Session.Document.Label(i);
                if(historyTarget?.Section==i||Matches(label)||Session.Entries.Any(e=>e.Section==i&&Matches(Name(e.Monster))))Locations.Add(new(i,label));
            }
            location=Locations.FirstOrDefault(l=>l.Id==section)??Locations.FirstOrDefault();
        }
        finally{refreshing=wasRefreshing;}
        OnPropertyChanged(nameof(SelectedLocation));
    }
    private void RefreshRows()
    {
        refreshing=true;
        try
        {
            int record=selected?.Entry.Record??-1;Monsters.Clear();
            var active=Session.Entries.Select(e=>e.Record).ToHashSet();
            foreach(var r in ExistingMonsters.Where(r=>active.Contains(r.Entry.Record) && r.Entry.Section==location?.Id && (historyTarget?.Section==r.Entry.Section||Matches(Session.Document.Label(r.Entry.Section))||Matches(Name(r.Entry.Monster)))))
                Monsters.Add(new(r.Entry,$"{Name(r.Entry.Monster)}    ·    {Session.Price(r.Entry.PriceReference)?.ToString()??"?"} gil"));
            selected=Monsters.FirstOrDefault(r=>r.Entry.Record==record)??Monsters.FirstOrDefault();
        }finally{refreshing=false;}
        LoadFields();OnPropertyChanged(nameof(SelectedMonster));
    }
    private void LoadFields()
    {
        refreshing=true;
        try
        {
            locationName=location==null?"":Session.Document.Label(location.Id);
            monster=MonsterOptions.FirstOrDefault(o=>o.Id==selected?.Entry.Monster);
            battle=BattleOptions.FirstOrDefault(o=>o.Id==selected?.Entry.Battle);capture=CaptureOptions.FirstOrDefault(o=>o.Id==selected?.Entry.Capture);
            price=PriceOptions.FirstOrDefault(o=>o.Id==selected?.Entry.PriceReference);gil=price==null?"":Session.Price((ushort)price.Id)?.ToString()??"";
            foreach(string p in new[]{nameof(LocationName),nameof(DisplayMonster),nameof(Battle),nameof(Capture),nameof(PriceReference),nameof(Gil)})OnPropertyChanged(p);
        }finally{refreshing=false;}
        Notify();
    }
    public void Apply()
    {
        if(refreshing||!Draft)return;
        bool rename=location!=null&&locationName!=Session.Document.Label(location.Id);
        uint cost=0;bool setPrice=CanEditPrice&&gil!=Session.Price((ushort)price!.Id)?.ToString();
        if(setPrice&&!uint.TryParse(gil,out cost))throw new ArgumentException("Enter a whole gil amount from 0 to 4,294,967,295.");
        if(rename)Session.Document.Rename(location!.Id,locationName); // validate before changing anything
        if(selected!=null&&(monster==null||price==null||capture==null||battle==null))throw new ArgumentException("Choose valid monster, price, capture and battle references.");
        refreshing=true;
        try
        {
            var entry=selected?.Entry;
            if(entry!=null)entry=entry with {Monster=(ushort)monster!.Id,PriceReference=(ushort)price!.Id,Capture=(ushort)capture!.Id,Battle=(uint)battle!.Id};
            Session.ApplyDraft(location!.Id,rename?locationName:null,entry,setPrice?(ushort)price!.Id:null,cost,ActiveTab);
        }finally{refreshing=false;}
        Refresh();Status="Changes applied. Save to write the linked Arena files.";
    }
    public void Replace(){var configuration=AdditionConfiguration();Apply();if(selected==null)return;Session.ReplaceConfigured(selected.Entry.Record,configuration,uint.Parse(addGil));Status="Monster, battle, capture requirement and price references updated together.";}
    public void Remove(){Apply();if(!CanRemove)throw new InvalidOperationException(RemoveNote);Session.Remove(selected!.Entry.Record);Status="Entry removed; remaining rows, dialogs and navigation rebuilt. Save to write files, or Undo to restore the entry.";}
    public void Add(){var configuration=AdditionConfiguration();Apply();if(!CanAdd)throw new InvalidOperationException(AddNote);var template=Session.Donors.FirstOrDefault(e=>e.Monster==configuration.Monster)??selected?.Entry??Session.Donors.First();int record=Session.Add(location!.Id,template.Record,configuration,uint.Parse(addGil));filter="";OnPropertyChanged(nameof(Filter));RefreshLocations();RefreshRows();selected=Monsters.First(r=>r.Entry.Record==record);LoadFields();OnPropertyChanged(nameof(SelectedMonster));Status="Entry added with graphics, dialogs and page navigation. Save to write files.";}
    public void Save(string? dest=null,bool checkpoint=true){Apply();Session.Save(dest,checkpoint);Status="Arena files saved.";Notify();}
    public void Undo(){if(Draft){LoadFields();Status="Unapplied field changes discarded.";}else History(false);}
    public void Redo(){if(!Draft)History(true);}
    private void History(bool forward)
    {
        ArenaHistoryTarget? target;
        refreshing=true;
        try{target=forward?Session.Redo():Session.Undo();}finally{refreshing=false;}
        NavigateToTarget(target);
        Status=forward?"Change redone.":"Change undone.";
    }
    public void NavigateToTarget(ArenaHistoryTarget? target)
    {
        historyTarget=target;
        Refresh(target?.Section,target?.Record??-1);
        if(target!=null)ActiveTab=target.Tab;
        HistoryNavigated?.Invoke();
    }
    public void Discard(){historyTarget=null;Session.Discard();Refresh();Status="Unsaved Arena changes discarded.";}
    private void Navigate(Action action)
    {
        try{action();}
        catch(Exception ex){Status="ERROR: "+ex.Message;Notify();NavigationRejected?.Invoke();}
    }
    public void Run(Action action){try{action();}catch(Exception ex){Status="ERROR: "+ex.Message;Notify();}}
}

