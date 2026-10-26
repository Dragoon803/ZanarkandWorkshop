using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using FFXProjectEditor.FfxLib.Arena;
using FFXProjectEditor.Modules.MonsterArenaEditor;
using FFXProjectEditor.Services;
using System.IO;
using System;
using System.Linq;
using System.Threading.Tasks;
using FFXProjectEditor.Modules.MonEditor;

namespace FFXProjectEditor;

public partial class MonsterArenaEditor_Control : UserControl,IProjectEditorSave,IProjectEditorHistory
{
    private readonly MonsterArenaEditor_DataModel model;
    private bool recovering;
    public MonsterArenaEditor_Control():this(Project_Service.Instance.ProjectPath!){ }
    public MonsterArenaEditor_Control(string master)
    {
        byte[]? fallback=null;
        if(!File.Exists(Path.Combine(master,ArenaEditorSession.PagePath)))
        {
            string? source=VanillaReference_Service.ResolveProjectFile(Path.Combine(master,ArenaEditorSession.PagePath));
            if(source!=null)fallback=File.ReadAllBytes(source);
        }
        byte[]? fallbackEvent=null;
        if(!File.Exists(Path.Combine(master,ArenaDirectBattlePatch.EventPath)))
        {
            string? source=VanillaReference_Service.ResolveProjectFile(Path.Combine(master,ArenaDirectBattlePatch.EventPath));
            if(source!=null)fallbackEvent=File.ReadAllBytes(source);
        }
        DataContext=model=new(master,fallback,fallbackEvent);InitializeComponent();
        model.PropertyChanged+=(_,_) => (TopLevel.GetTopLevel(this) as Main_Window)?.RefreshSaveCommandState();
        // Reapply after the binding setter finishes; synchronous notification can
        // be ignored while a two-way binding is writing the rejected selection.
        model.NavigationRejected+=()=>Dispatcher.UIThread.Post(()=>
        {
            ArenaLocationList.SetCurrentValue(ListBox.SelectedItemProperty,model.SelectedLocation);
            ArenaMonsterList.SetCurrentValue(ListBox.SelectedItemProperty,model.SelectedMonster);
            ArenaFightPrice.SetCurrentValue(ComboBox.SelectedItemProperty,model.PriceReference);
            ArenaSearch.SetCurrentValue(TextBox.TextProperty,model.Filter);
        });
        model.HistoryNavigated+=()=>Dispatcher.UIThread.Post(()=>
        {
            var section=model.ActiveTab==1?FightPriceSection:MonsterSetupSection;
            section.IsExpanded=true;
            UpdateLayout();
            if(model.SelectedLocation!=null)ArenaLocationList.ScrollIntoView(model.SelectedLocation);
            if(model.SelectedMonster!=null)ArenaMonsterList.ScrollIntoView(model.SelectedMonster);
            section.BringIntoView();
        });
    }
    public bool HasPendingChanges=>model.IsDirty;
    public bool CanUndo=>model.CanUndo;
    public bool CanRedo=>model.CanRedo;
    public bool CanUndoAll=>model.IsDirty;
    public bool CanRestore=>model.CanRestore;
    public string RecoverySectionName=>model.RecoverySectionName;
    public void Save()=>model.Save();
    public void SaveToMaster(string masterPath,string metadataPath)=>model.Save(masterPath,false);
    public void Undo()=>model.Run(model.Undo);
    public void Redo()=>model.Run(model.Redo);
    public void UndoAll()=>model.Run(model.Discard);
    private void Undo_Click(object? s,RoutedEventArgs e)=>Undo();
    private void Redo_Click(object? s,RoutedEventArgs e)=>Redo();
    private void Discard_Click(object? s,RoutedEventArgs e)=>UndoAll();
    private void Replace_Click(object? s,RoutedEventArgs e)=>model.Run(model.Replace);
    private void Add_Click(object? s,RoutedEventArgs e)=>model.Run(model.Add);
    private void RepairCursor_Click(object? s,RoutedEventArgs e)=>model.Run(model.RepairCursorOrder);
    private void Remove_Click(object? s,RoutedEventArgs e)=>model.Run(model.Remove);
    private async void Save_Click(object? s,RoutedEventArgs e)
    {
        if(TopLevel.GetTopLevel(this) is Main_Window main)await main.SaveActiveEditorAsync();
        else model.Run(Save);
    }

    // Retain the existing history section IDs after consolidating the old tabs.
    private void Setup_Focused(object? sender,Avalonia.Input.GotFocusEventArgs e)=>model.ActiveTab=0;
    private void Price_Focused(object? sender,Avalonia.Input.GotFocusEventArgs e)=>model.ActiveTab=1;
    public Task RestoreOriginalAsync(Window owner)=>Restore(owner,"location");
    private async void RestoreEntry_Click(object? s,RoutedEventArgs e)
    {if(TopLevel.GetTopLevel(this) is Window owner)await Restore(owner,"entry");}
    private async void RestorePrice_Click(object? s,RoutedEventArgs e)
    {if(TopLevel.GetTopLevel(this) is Window owner)await Restore(owner,"price");}
    private async Task Restore(Window owner,string scope)
    {
        if(recovering || (scope=="price"?!model.CanEditPrice:scope=="entry"?!model.CanRestoreEntry:!model.CanRestoreLocation))return;
        recovering=true;
        bool enabled=IsEnabled;
        try
        {
            int section=model.SelectedLocation!.Id;
            int? record=model.SelectedMonster?.Entry.Record;
            ushort price=(ushort)(model.PriceReference?.Id??0);
            model.Apply();
            model.NavigateToTarget(new(section,record,model.ActiveTab));
            IsEnabled=false;
            if(!await RecoverySource_Util.EnsureConfiguredAsync(owner))return;
            string[] relatives=scope=="price"?[ArenaEditorSession.PricePath]:scope=="entry"?[ArenaEditorSession.TextPath]:[ArenaEditorSession.TextPath,ArenaEditorSession.PagePath];
            var paths=relatives.Select(p=>Path.Combine(model.Session.MasterPath,p)).ToArray();
            var originals=paths.Select(p=>VanillaReference_Service.ResolveProjectFile(p)??throw new IOException("Original Game Files is missing a required Arena recovery file.")).ToArray();
            var verifications=paths.Select(VanillaReference_Service.VerifyProjectFile).ToArray();
            string title=scope=="price"?$"Fight Price (ID {price})":scope=="entry"?$"Entry — {model.SelectedMonster!.Label}":$"Location — {model.SelectedLocation.Label}";
            string detail=scope=="price"?"Restore this shared fight price. "+model.SharedPriceNote
                :scope=="entry"?"Restore the selected original entry's displayed monster, battle, capture/unlock, price source and payment reference. Shared gil amounts and the location roster are preserved."
                :"Restore this location's name and roster from Original Game Files, removing added entries here and restoring removed original entries. Linked text and menu pages are updated together. Other locations, shared gil amounts and the direct-battle event patch are preserved.";
            if(!await AiRevertConfirmationWindow.Show(owner,"Restore Original Arena "+title,
                detail+" Confirming immediately saves all pending Arena changes."+VanillaReference_Service.BuildRestoreTrustNotice(verifications),
                string.Join(Environment.NewLine,originals),verifications.Any(v=>v.RequiresWarning)?"Restore Unverified and Save":"Restore and Save","A successful save clears Undo and Redo."))return;
            var bytes=paths.Select((p,i)=>File.ReadAllBytes(VanillaReference_Service.ResolveAuthorizedProjectFile(p,verifications[i].RequiresWarning))).ToArray();
            if(scope=="price")model.Session.RestorePrice(price,bytes[0],new(section,record,1));
            else if(scope=="entry")model.Session.RestoreEntry(record!.Value,bytes[0]);
            else model.Session.RestoreLocation(section,bytes[0],bytes[1]);
            if(owner is Main_Window main)
            {
                if(!await main.SaveActiveEditorAsync()){model.Status="Recovery is pending; save was cancelled or failed. Undo or retry Save.";return;}
            }
            else model.Save();
            model.Status="Original Arena "+title+" restored and saved.";
        }
        catch(Exception ex){model.Status="ERROR: "+ex.Message;}
        finally{IsEnabled=enabled;recovering=false;}
    }
}
