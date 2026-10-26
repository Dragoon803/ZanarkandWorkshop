using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using FFXProjectEditor.FfxLib.Shop;
using FFXProjectEditor.Modules.ShopEditor;
using FFXProjectEditor.Modules.CharacterEditor;
using FFXProjectEditor.Modules.Main;
using FFXProjectEditor.Modules.MonEditor;
using FFXProjectEditor.Services;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace FFXProjectEditor;

public partial class ShopEditor_Control : UserControl, IProjectEditorSave, IProjectEditorHistory
{
    private readonly ShopEditor_DataModel model;
    private bool selecting;
    public ShopEditor_Control() : this(Project_Service.Instance.ProjectPath!) { }
    public ShopEditor_Control(string master)
    {
        DataContext = model = new(master);
        InitializeComponent();
        GotFocus += (_, _) =>
        {
            try { model.RefreshProjectNames(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { model.Status = "ERROR: Could not refresh project names: " + ex.Message; }
        };
        model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(model.Selected))
            {
                bool previous = selecting; selecting = true;
                try { ShopList.SetCurrentValue(ListBox.SelectedItemProperty, model.Selected); }
                finally { selecting = previous; }
            }
            (TopLevel.GetTopLevel(this) as Main_Window)?.RefreshSaveCommandState();
        };
        model.HistoryNavigated += target => Dispatcher.UIThread.Post(() =>
        {
            if (target.PriceTable != null)
            {
                bool item = target.PriceTable == ShopEditorSession.ItemPrices;
                var expander = item ? ItemPricesExpander : AbilityPricesExpander;
                expander.IsExpanded = true;
                UpdateLayout();
                var list = item ? ItemPricesList : AbilityPricesList;
                if (target.PriceId >= 0 && list.ContainerFromIndex(target.PriceId) is Control row) row.BringIntoView();
                else expander.BringIntoView();
            }
            else
            {
                UpdateLayout();
                if (model.Selected != null) ShopList.ScrollIntoView(model.Selected);
                if (model.IsEquipmentShop)
                {
                    if (model.SelectedOffer != null) EquipmentOfferList.ScrollIntoView(model.SelectedOffer);
                    EquipmentDetailsScroll.Offset = default;
                }
                else
                {
                    MerchandiseExpander.IsExpanded = true;
                    UpdateLayout();
                    if (model.SelectedOffer != null && OfferSlots.ContainerFromIndex(model.SelectedOffer.Slot) is Control slot)
                        slot.BringIntoView();
                }
            }
        });
    }
    public bool HasPendingChanges => model.IsDirty;
    public bool CanUndo => model.CanUndo;
    public bool CanRedo => model.CanRedo;
    public bool CanUndoAll => model.IsDirty;
    public bool CanRestore => model.ActiveTab == 1 ? model.HasItemPrices || model.HasAbilityPrices : model.Selected != null;
    public string RecoverySectionName => model.ActiveTab == 1 ? "Prices" : model.Selected?.Label +
        (model.IsEquipmentShop ? " Stock, Equipment and Shop Rate" : " Stock and Shop Rate");
    public void Save() => model.Save();
    public void SaveToMaster(string masterPath, string metadataPath) => model.Save(masterPath, false);
    public void Undo() => model.History(false);
    public void Redo() => model.History(true);
    public void UndoAll() => model.Discard();
    private void Undo_Click(object? sender, RoutedEventArgs e) => Undo();
    private void MoveOfferUp_Click(object? sender, RoutedEventArgs e) => model.MoveSelectedOffer(-1);
    private void MoveOfferDown_Click(object? sender, RoutedEventArgs e) => model.MoveSelectedOffer(1);
    private void UpdatePrices_Click(object? sender, RoutedEventArgs e) => model.UpdatePrices();
    private void Redo_Click(object? sender, RoutedEventArgs e) => Redo();
    private void UndoAll_Click(object? sender, RoutedEventArgs e) => UndoAll();
    private async void Save_Click(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is Main_Window window) await window.SaveActiveEditorAsync();
        else model.Edit(Save);
    }
    private async void Shop_Changed(object? sender, SelectionChangedEventArgs e)
    {
        if (selecting || model == null || ShopList == null || ShopList.SelectedItem is not ShopListItem next || next == model.Selected) return;
        selecting = true;
        ShopList.SetCurrentValue(ListBox.SelectedItemProperty, model.Selected);
        ShopList.IsEnabled = false;
        try
        {
            Func<Task<bool>>? save = TopLevel.GetTopLevel(this) is Main_Window main ? main.SaveActiveEditorAsync : null;
            bool navigated = await model.TryNavigateAsync(next, () => TopLevel.GetTopLevel(this) is Window owner
                ? PendingChanges_Window.Show(owner, "Changing shops requires saving or discarding all pending shop, equipment, and price changes.")
                : Task.FromResult(PendingChangesDecision.Cancel), save);
            if (navigated) ShopList.SetCurrentValue(ListBox.SelectedItemProperty, next);
        }
        catch (Exception ex) { model.Status = "ERROR: " + ex.Message; }
        finally { ShopList.IsEnabled = true; selecting = false; }
    }
    private void Choice_Opened(object? sender, EventArgs e) => EquipmentSelectionCommit.Opened(sender);
    private void SelectOffer(object? sender)
    {
        if (sender is ComboBox { DataContext: GearChoiceField choice } &&
            model.Offers.FirstOrDefault(row => ReferenceEquals(row.Choice, choice)) is { } row)
            model.SelectedOffer = row;
    }
    private void Offer_Focused(object? sender, GotFocusEventArgs e) => SelectOffer(sender);
    private void Offer_Opened(object? sender, EventArgs e)
    {
        SelectOffer(sender);
        EquipmentSelectionCommit.Opened(sender);
    }
    private void Choice_Closed(object? sender, EventArgs e) => EquipmentSelectionCommit.Closed(sender, item => Commit(sender, item));
    private void Choice_KeyUp(object? sender, Avalonia.Input.KeyEventArgs e) => EquipmentSelectionCommit.KeyUp(sender, e, item => Commit(sender, item));
    private static void Commit(object? sender, object item)
    { if (sender is ComboBox { DataContext: GearChoiceField field } && item is GearValueOption option) field.Selected = option; }
    public async Task RestoreOriginalAsync(Window owner)
    {
        if (!CanRestore) return;
        if (model.ActiveTab == 1) await RestoreAllPrices(owner);
        else await Restore(owner, ShopEditorSession.PathFor(model.Selected!.Key));
    }
    private async Task RestoreAllPrices(Window owner)
    {
        try
        {
            if (!await RecoverySource_Util.EnsureConfiguredAsync(owner)) return;
            var paths = new[] { ShopEditorSession.ItemPrices, ShopEditorSession.AbilityPrices }
                .Where(model.Session.Has).Select(relative => Path.Combine(model.Session.MasterPath, relative)).ToArray();
            var verifications = paths.Select(path =>
            {
                if (VanillaReference_Service.ResolveProjectFile(path) == null)
                    throw new IOException("Original Game Files does not contain " + Path.GetFileName(path) + ". No prices were restored.");
                return VanillaReference_Service.VerifyProjectFile(path);
            }).ToArray();
            if (!await AiRevertConfirmationWindow.Show(owner, "Restore Original Prices",
                "Restore original item and auto ability base prices only. Shop stock and equipment properties are preserved. " +
                "Prices for added auto ability IDs are retained. Confirming immediately saves all pending shop, equipment, and price changes." +
                VanillaReference_Service.BuildRestoreTrustNotice(verifications),
                string.Join(Environment.NewLine, paths.Select(path => VanillaReference_Service.ResolveProjectFile(path))),
                verifications.Any(file => file.RequiresWarning) ? "Restore Unverified and Save" : "Restore and Save",
                "A successful save clears Undo and Redo.")) return;
            var originals = paths.Select((path, i) => new
            {
                Relative = Path.GetRelativePath(model.Session.MasterPath, path).Replace('\\', '/'),
                Bytes = File.ReadAllBytes(VanillaReference_Service.ResolveAuthorizedProjectFile(path, verifications[i].RequiresWarning))
            }).ToDictionary(file => file.Relative, file => file.Bytes);
            model.Session.RestorePriceTables(originals);
            model.Save();
            model.Status = "Original prices restored and saved.";
        }
        catch (Exception ex) { model.Status = "ERROR: " + ex.Message; }
    }
    private async void RestoreItemPrices_Click(object? sender, RoutedEventArgs e)
    { if (TopLevel.GetTopLevel(this) is Window owner) await Restore(owner, ShopEditorSession.ItemPrices); }
    private async void RestoreAbilityPrices_Click(object? sender, RoutedEventArgs e)
    { if (TopLevel.GetTopLevel(this) is Window owner) await Restore(owner, ShopEditorSession.AbilityPrices); }
    private async void RestoreEquipment_Click(object? sender, RoutedEventArgs e)
    { if (model.HasGear && TopLevel.GetTopLevel(this) is Window owner) await Restore(owner, ShopEditorSession.Equipment); }
    private async Task Restore(Window owner, string relative)
    {
        try
        {
            if (!await RecoverySource_Util.EnsureConfiguredAsync(owner)) return;
            string path = Path.Combine(model.Session.MasterPath, relative);
            string original = VanillaReference_Service.ResolveProjectFile(path) ?? throw new IOException("Original Game Files does not contain this shop file.");
            var verification = VanillaReference_Service.VerifyProjectFile(path);
            bool prices = relative == ShopEditorSession.ItemPrices || relative == ShopEditorSession.AbilityPrices;
            bool gear = relative == ShopEditorSession.Equipment;
            bool equipmentShop = relative == ShopEditorSession.EquipmentShops;
            string equipmentPath = Path.Combine(model.Session.MasterPath, ShopEditorSession.Equipment);
            var restoreFiles = new System.Collections.Generic.List<RecoveryFileVerification> { verification };
            if (equipmentShop)
            {
                if (!model.Session.Has(ShopEditorSession.Equipment))
                    throw new IOException("The project's shop_arms.bin is required to restore this shop's equipment.");
                if (VanillaReference_Service.ResolveProjectFile(equipmentPath) == null)
                    throw new IOException("Original Game Files does not contain shop_arms.bin. No shop data was restored.");
                restoreFiles.Add(VanillaReference_Service.VerifyProjectFile(equipmentPath));
            }
            string scope = prices ? (relative == ShopEditorSession.ItemPrices ? "Item Prices" : "Auto Ability Prices")
                : gear ? "Selected Shop Equipment" : RecoverySectionName;
            if (!await AiRevertConfirmationWindow.Show(owner, "Restore Original " + scope,
                (prices ? "Restore all base prices in this table." : gear ? "Restore the selected equipment template's supported properties. Every shop using this template is affected."
                    : equipmentShop ? "Restore the selected shop's original stock, shop rate, and all supported properties of its originally stocked equipment. Other shops using those equipment templates are also affected."
                    : "Restore the selected shop's 16 stock references and percentage.") +
                " Confirming immediately saves all pending shop, equipment, and price changes." + VanillaReference_Service.BuildRestoreTrustNotice(restoreFiles),
                original, restoreFiles.Any(file => file.RequiresWarning) ? "Restore Unverified and Save" : "Restore and Save", "A successful save clears Undo and Redo.")) return;
            byte[] bytes = File.ReadAllBytes(VanillaReference_Service.ResolveAuthorizedProjectFile(path, verification.RequiresWarning));
            byte[]? equipmentBytes = equipmentShop ? File.ReadAllBytes(
                VanillaReference_Service.ResolveAuthorizedProjectFile(equipmentPath, restoreFiles[1].RequiresWarning)) : null;
            if (prices) model.Session.RestorePrices(relative, bytes);
            else if (gear) model.Session.RestoreGear(model.Selected!.Key, model.SelectedOffer!.Slot, bytes);
            else model.Session.RestoreShop(model.Selected!.Key, bytes, equipmentBytes);
            int selectedSlot = model.SelectedOffer?.Slot ?? -1;
            model.Navigate(model.Selected);
            if (selectedSlot >= 0) model.SelectedOffer = model.Offers[selectedSlot];
            model.Save(); model.Status = "Original " + scope + " restored and saved.";
        }
        catch (Exception ex) { model.Status = "ERROR: " + ex.Message; }
    }
}
