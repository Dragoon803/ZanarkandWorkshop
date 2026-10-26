using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using FFXProjectEditor.FfxLib.Character;

namespace FFXProjectEditor.Modules.CharacterEditor;

public sealed record OverdriveModeChoice(int Id, string Name) { public string Display => $"{Name}"; }

internal partial class CharacterEditor_DataModel
{
    public ObservableCollection<CharacterBaseField> OverdriveFields { get; } = new();
    public ObservableCollection<CharacterBaseField> OverdriveCounters { get; } = new();
    public ObservableCollection<StartingAbilityOption> UnlockedOverdriveModes { get; } = new();
    public ObservableCollection<OverdriveModeChoice> OverdriveModeOptions { get; } = new();
    public bool HasOverdriveLearning => SelectedCharacter is { Id: < 8 };
    private bool refreshingOverdrive;
    public OverdriveModeChoice? SelectedOverdriveMode
    {
        get => SelectedCharacter is { } c ? OverdriveModeOptions.FirstOrDefault(o => o.Id == session.GetOverdriveField(c.Id, 0)) : null;
        set
        {
            if (refreshingOverdrive || value is null || SelectedCharacter is not { } c) return;
            session.SetOverdriveField(c.Id, 0, value.Id);
            OnPropertyChanged(nameof(SelectedOverdriveMode));
            RefreshState();
        }
    }
    private void BuildOverdriveFields()
    {
        refreshingOverdrive = true;
        try
        {
            OverdriveFields.Clear(); OverdriveCounters.Clear(); UnlockedOverdriveModes.Clear(); OverdriveModeOptions.Clear();
            if (SelectedCharacter is { } c)
            {
                foreach (var option in CharacterBaseStatsSession.OverdriveModes.Select((name, i) => new OverdriveModeChoice(i, name)).OrderBy(o => o.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(o => o.Id))
                    OverdriveModeOptions.Add(option);
                int current = (int)session.GetOverdriveField(c.Id, 0);
                if (!OverdriveModeOptions.Any(o => o.Id == current)) OverdriveModeOptions.Add(new(current, $"Stored mode {current}"));
                CharacterBaseField Create(int field, string label, uint max)
                {
                    CharacterBaseField? result = null;
                    result = new(label, max, session.GetOverdriveField(c.Id, field), value =>
                    {
                        try
                        {
                            if (value is null) throw new ArgumentException("Enter a whole number.");
                            session.SetOverdriveField(c.Id, field, value.Value);
                            RefreshState();
                        }
                        catch (ArgumentException ex) { result!.Refresh(session.GetOverdriveField(c.Id, field)); Status = ex.Message; }
                    });
                    return result;
                }
                OverdriveFields.Add(Create(1, "Starting Overdrive", 255));
                OverdriveFields.Add(Create(2, "Max Overdrive Capacity", 255));
                OverdriveFields.Add(Create(3, "Overdrives Used", uint.MaxValue));
                if (c.Id < 8)
                    for (int i = 0; i < CharacterBaseStatsSession.OverdriveModes.Length; i++)
                    {
                        int mode = i;
                        string name = CharacterBaseStatsSession.OverdriveModes[i];
                        UnlockedOverdriveModes.Add(new(i, name, session.GetOverdriveMode(c.Id, i), enabled =>
                        { session.SetOverdriveMode(c.Id, mode, enabled); RefreshState(); }));
                        if (i < 17) OverdriveCounters.Add(Create(4 + i, name, ushort.MaxValue));
                    }
            }
            OnPropertyChanged(nameof(SelectedOverdriveMode));
            OnPropertyChanged(nameof(HasOverdriveLearning));
        }
        finally { refreshingOverdrive = false; }
    }
    private void RefreshOverdriveFields()
    {
        if (SelectedCharacter is not { } c) return;
        for (int i = 0; i < OverdriveFields.Count; i++) OverdriveFields[i].Refresh(session.GetOverdriveField(c.Id, i + 1));
        for (int i = 0; i < OverdriveCounters.Count; i++) OverdriveCounters[i].Refresh(session.GetOverdriveField(c.Id, i + 4));
        foreach (var option in UnlockedOverdriveModes) option.Refresh(session.GetOverdriveMode(c.Id, option.Command));
        refreshingOverdrive = true;
        try
        {
            int current = (int)session.GetOverdriveField(c.Id, 0);
            if (!OverdriveModeOptions.Any(o => o.Id == current))
                OverdriveModeOptions.Add(new(current, $"Stored mode {current}"));
            OnPropertyChanged(nameof(SelectedOverdriveMode));
        }
        finally { refreshingOverdrive = false; }
    }
    public void RestoreOverdriveSettings(string originalPath)
    {
        if (SelectedCharacter is not { } c) return;
        session.RestoreOverdriveSettings(c.Id, File.ReadAllBytes(originalPath));
        BuildOverdriveFields();
        RefreshFields();
        Status = "Original Overdrive settings staged for " + c.Name + ". Save to apply.";
    }
}
