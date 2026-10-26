using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using System.Collections.Generic;
using System.Linq;

namespace FFXProjectEditor.Modules.MonEditor;

internal sealed class ReplaceLootAbilities_Window : Window
{
    private readonly ComboBox _ability;
    private readonly CheckBox _weapons = new() { Content = "Weapon" };
    private readonly CheckBox _armors = new() { Content = "Armor" };
    private readonly List<CheckBox> _characters = new();
    private readonly List<CheckBox> _slots = new();
    private readonly Button _replace = new() { Content = "Replace", IsEnabled = false };

    internal ushort SelectedAbility => ((AutoAbilityDropOption)_ability.SelectedItem!).Value;
    internal bool ReplaceWeapons => _weapons.IsChecked == true;
    internal bool ReplaceArmors => _armors.IsChecked == true;
    internal bool[] SelectedCharacters => _characters.Select(box => box.IsChecked == true).ToArray();
    internal bool[] SelectedSlots => _slots.Select(box => box.IsChecked == true).ToArray();

    internal ReplaceLootAbilities_Window(IReadOnlyList<AutoAbilityDropOption> abilities, int slotCount)
    {
        Title = "Replace Multiple";
        Width = 560;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _ability = new ComboBox
        {
            ItemsSource = abilities.Where(option => option.IsKnown).ToArray(),
            PlaceholderText = "Select auto ability",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            MaxDropDownHeight = 360
        };
        _ability.SelectionChanged += (_, _) => UpdateReplaceButton();
        _weapons.IsCheckedChanged += (_, _) => UpdateReplaceButton();
        _armors.IsCheckedChanged += (_, _) => UpdateReplaceButton();

        var content = new StackPanel { Spacing = 14 };
        content.Children.Add(new TextBlock
        {
            Text = "Replaces the selected ability slots for each selected character on the current monster.",
            TextWrapping = TextWrapping.Wrap
        });
        content.Children.Add(new TextBlock { Text = "Auto Ability", FontWeight = FontWeight.Bold });
        content.Children.Add(_ability);
        content.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 24,
            Children = { _weapons, _armors }
        });
        content.Children.Add(CreateSelectionSection("Characters",
            new[] { "Tidus", "Yuna", "Auron", "Kimahri", "Wakka", "Lulu", "Rikku" }, _characters));
        var slotNames = new List<string>();
        for (int slot = 0; slot < slotCount; slot++)
            slotNames.Add($"Ability {slot + 1}");
        content.Children.Add(CreateSelectionSection("Slots", slotNames, _slots));
        content.Children.Add(new TextBlock
        {
            Text = "Changes can be undone and are written to disk when you save the monster.",
            TextWrapping = TextWrapping.Wrap
        });

        var cancel = new Button { Content = "Cancel" };
        cancel.Click += (_, _) => Close(false);
        _replace.Click += (_, _) => Close(true);
        content.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 10, Children = { _replace, cancel }
        });
        Content = new Border { Padding = new Thickness(22), Child = content };
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                Close(false);
            }
        };
    }

    private StackPanel CreateSelectionSection(string title, IEnumerable<string> names, List<CheckBox> boxes)
    {
        var selectAll = new Button { Content = "Select All" };
        var clearAll = new Button { Content = "Clear All" };
        selectAll.Click += (_, _) =>
        {
            foreach (CheckBox box in boxes) box.IsChecked = true;
        };
        clearAll.Click += (_, _) =>
        {
            foreach (CheckBox box in boxes) box.IsChecked = false;
        };
        var choices = new WrapPanel();
        foreach (string name in names)
        {
            var box = new CheckBox { Content = name, Width = 120 };
            box.IsCheckedChanged += (_, _) => UpdateReplaceButton();
            boxes.Add(box);
            choices.Children.Add(box);
        }
        return new StackPanel
        {
            Spacing = 6,
            Children =
            {
                new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 10,
                    Children =
                    {
                        new TextBlock { Text = title, FontWeight = FontWeight.Bold, Width = 120,
                            VerticalAlignment = VerticalAlignment.Center },
                        selectAll, clearAll
                    }
                },
                choices
            }
        };
    }

    private void UpdateReplaceButton()
    {
        _replace.IsEnabled = _ability.SelectedItem is AutoAbilityDropOption &&
            (ReplaceWeapons || ReplaceArmors) &&
            _characters.Any(box => box.IsChecked == true) &&
            _slots.Any(box => box.IsChecked == true);
    }
}
