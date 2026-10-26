using System;
using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Input;

namespace FFXProjectEditor.Modules.CharacterEditor;

// A model refresh is not a user equipment/transfer request. Commit only a popup
// choice or a closed-dropdown keyboard selection, never a binding notification.
internal static class EquipmentSelectionCommit
{
    private sealed record OpenSelection(object? Context, object? Item);
    private static readonly ConditionalWeakTable<ComboBox, OpenSelection> opened = new();
    public static void Opened(object? sender)
    {
        if (sender is not ComboBox box) return;
        opened.Remove(box);
        opened.Add(box, new(box.DataContext, box.SelectedItem));
    }
    public static void Closed(object? sender, Action<object> commit)
    {
        if (sender is not ComboBox box || !opened.TryGetValue(box, out var initial)) return;
        opened.Remove(box);
        if (ReferenceEquals(initial.Context, box.DataContext) && box.SelectedItem is { } item && !Equals(initial.Item, item)) commit(item);
    }
    public static void KeyUp(object? sender, KeyEventArgs e, Action<object> commit)
    {
        if (sender is ComboBox { IsDropDownOpen: false, SelectedItem: { } item } &&
            e.Key is Key.Up or Key.Down or Key.Home or Key.End) commit(item);
    }
}
