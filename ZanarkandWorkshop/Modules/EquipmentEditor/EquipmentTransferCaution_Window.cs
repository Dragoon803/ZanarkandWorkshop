using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using System.Threading.Tasks;

namespace FFXProjectEditor.Modules.EquipmentEditor;

internal sealed class EquipmentTransferCaution_Window : Window
{
    private EquipmentTransferCaution_Window(string message, string title)
    {
        Title = title;
        Width = 610;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var cancel = new Button { Content = "Cancel", MinWidth = 80 };
        var proceed = new Button { Content = "Continue", MinWidth = 110 };
        cancel.Click += (_, _) => Close(false);
        proceed.Click += (_, _) => Close(true);
        Content = new Border
        {
            Padding = new Thickness(22),
            Child = new StackPanel
            {
                Spacing = 14,
                Children =
                {
                    new TextBlock { Text = Title, FontSize = 20, FontWeight = FontWeight.Bold },
                    new Border
                    {
                        Padding = new Thickness(12),
                        Background = new SolidColorBrush(Color.Parse("#33240F")),
                        BorderBrush = new SolidColorBrush(Color.Parse("#D99A2B")),
                        BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3),
                        Child = new TextBlock
                        {
                            Text = message, Foreground = new SolidColorBrush(Color.Parse("#FFBE55")),
                            FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap
                        }
                    },
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
                        Spacing = 8, Children = { cancel, proceed }
                    }
                }
            }
        };
        Opened += (_, _) => cancel.Focus();
        KeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; Close(false); } };
    }

    internal static Task<bool> Confirm(Window owner, string message, string title = "Transfer equipped gear?") =>
        new EquipmentTransferCaution_Window(message, title).ShowDialog<bool>(owner);
}
