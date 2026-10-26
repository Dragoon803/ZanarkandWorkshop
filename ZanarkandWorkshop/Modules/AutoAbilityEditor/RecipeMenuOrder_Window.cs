using System;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace FFXProjectEditor.Modules.AutoAbilityEditor;

internal sealed record RecipeMenuEntry(ushort Id, string Name)
{
    public override string ToString() => $"{Name}   ·   0x{Id:X4}";
}

internal sealed class RecipeMenuOrder_Window : Window
{
    internal RecipeMenuOrder_Window(AutoAbilityEditor_DataModel model)
    {
        Title = "Change Menu Order";
        Width = 620; Height = 680; MinWidth = 480; MinHeight = 420;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var weapons = new ObservableCollection<RecipeMenuEntry>(model.GetRecipeMenuOrder(1));
        var armor = new ObservableCollection<RecipeMenuEntry>(model.GetRecipeMenuOrder(2));
        var list = new ListBox
        {
            Name = "MenuOrderList", ItemsSource = weapons,
            SelectedIndex = weapons.Count > 0 ? 0 : -1,
            // This small list must support moving an offscreen selection. A virtualizing
            // panel can retain invalid row bounds during Move + ScrollIntoView.
            ItemsPanel = new FuncTemplate<Panel>(() => new StackPanel())
        };
        var tabs = new TabControl
        {
            Name = "MenuOrderTabs",
            Items = { new TabItem { Header = "Weapons" }, new TabItem { Header = "Armor" } },
            SelectedIndex = 0
        };
        var up = new Button { Name = "MoveRecipeUp", Content = "↑", Width = 44 };
        var down = new Button { Name = "MoveRecipeDown", Content = "↓", Width = 44 };
        ToolTip.SetTip(up, "Move selected ability up");
        ToolTip.SetTip(down, "Move selected ability down");
        ObservableCollection<RecipeMenuEntry> Active() => tabs.SelectedIndex == 0 ? weapons : armor;
        void UpdateButtons()
        {
            up.IsEnabled = list.SelectedIndex > 0;
            down.IsEnabled = list.SelectedIndex >= 0 && list.SelectedIndex < Active().Count - 1;
        }
        void Move(int step)
        {
            int from = list.SelectedIndex, to = from + step;
            if (from < 0 || to < 0 || to >= Active().Count) return;
            var entry = Active()[from];
            Active().Move(from, to);
            list.SelectedItem = entry;
            list.UpdateLayout();
            var scroll = list.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
            var viewport = scroll?.GetVisualDescendants().OfType<ScrollContentPresenter>().FirstOrDefault();
            var container = list.ContainerFromIndex(to);
            if (scroll != null && viewport != null && container != null &&
                container.TranslatePoint(new Point(0, container.Bounds.Height / 2), viewport) is Point center)
            {
                double offset = scroll.Offset.Y + center.Y - viewport.Bounds.Height / 2;
                scroll.Offset = new Vector(scroll.Offset.X,
                    Math.Clamp(offset, 0, Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height)));
            }
            UpdateButtons();
        }
        up.Click += (_, _) => Move(-1);
        down.Click += (_, _) => Move(1);
        list.SelectionChanged += (_, _) => UpdateButtons();
        tabs.SelectionChanged += (_, e) =>
        {
            if (!ReferenceEquals(e.Source, tabs)) return;
            list.ItemsSource = Active();
            list.SelectedIndex = Active().Count > 0 ? 0 : -1;
            UpdateButtons();
        };
        var error = new TextBlock { Name = "MenuOrderError", TextWrapping = TextWrapping.Wrap, Foreground = Brushes.OrangeRed };
        var save = new Button { Name = "SaveMenuOrder", Content = "Save", MinWidth = 80 };
        var cancel = new Button { Name = "CancelMenuOrder", Content = "Cancel", MinWidth = 80 };
        cancel.Click += (_, _) => Close(false);
        save.Click += (_, _) =>
        {
            try
            {
                model.SaveMenuOrder(weapons.Select(entry => entry.Id).ToArray(), armor.Select(entry => entry.Id).ToArray());
                Close(true);
            }
            catch (Exception ex) { error.Text = ex.Message; }
        };
        var top = new StackPanel { Spacing = 12 };
        top.Children.Add(new TextBlock { Text = "Change Menu Order", FontSize = 22, FontWeight = FontWeight.Bold });
        top.Children.Add(new TextBlock
        {
            Text = "Move an ability with ↑ or ↓. Saving groups its recipes together, keeping their order within the group. All recipes are included, regardless of materials owned.",
            TextWrapping = TextWrapping.Wrap
        });
        top.Children.Add(tabs);
        var middle = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 10) };
        middle.Children.Add(list);
        var arrows = new StackPanel { Spacing = 8, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Children = { up, down } };
        Grid.SetColumn(arrows, 1); middle.Children.Add(arrows);
        var bottom = new StackPanel { Spacing = 10 };
        bottom.Children.Add(error);
        bottom.Children.Add(new TextBlock { Text = "Save also saves any pending Auto Ability edits. Cancel leaves your edits and menu order unchanged.", TextWrapping = TextWrapping.Wrap });
        bottom.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 10, Children = { cancel, save } });
        var layout = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto"), Margin = new Thickness(20) };
        layout.Children.Add(top);
        Grid.SetRow(middle, 1); layout.Children.Add(middle);
        Grid.SetRow(bottom, 2); layout.Children.Add(bottom);
        Content = layout;
        KeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; Close(false); } };
        UpdateButtons();
    }
}
