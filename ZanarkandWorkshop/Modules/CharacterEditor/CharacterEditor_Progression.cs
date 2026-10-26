using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using FFXProjectEditor.FfxLib.Character;

namespace FFXProjectEditor.Modules.CharacterEditor;

internal partial class CharacterEditor_DataModel
{
    public ObservableCollection<CharacterBaseField> ProgressionFields { get; } = new();
    public IEnumerable<CharacterBaseField> ApFields => ProgressionFields.Take(4);
    public IEnumerable<CharacterBaseField> BattleProgressionFields => ProgressionFields.Skip(4);
    public ObservableCollection<StartingAbilityOption> MembershipFlags { get; } = new();

    private void BuildProgressionFields()
    {
        ProgressionFields.Clear();
        MembershipFlags.Clear();
        if (SelectedCharacter is { } c)
        {
            string[] labels = ["Total AP", "AP", "Sphere Levels Available", "Sphere Levels Spent", "Battles Until Recovery", "Battle Count", "Enemies Defeated", "Deaths"];
            for (int i = 0; i < labels.Length; i++)
            {
                int field = i;
                CharacterBaseField? item = null;
                item = new(labels[i], CharacterBaseStatsSession.ProgressionMaximum(i), session.GetProgressionField(c.Id, i), value =>
                {
                    try
                    {
                        if (value is null) throw new ArgumentException("Enter a whole number.");
                        session.SetProgressionField(c.Id, field, value.Value);
                        RefreshState();
                    }
                    catch (ArgumentException ex) { item!.Refresh(session.GetProgressionField(c.Id, field)); Status = ex.Message; }
                });
                ProgressionFields.Add(item);
            }
            for (int i = 0; i < 2; i++)
            {
                int flag = i;
                MembershipFlags.Add(new(i, i == 0 ? "Join" : "Joined", session.GetMembership(c.Id, i), enabled =>
                { session.SetMembership(c.Id, flag, enabled); RefreshState(); }));
            }
        }
        OnPropertyChanged(nameof(ApFields));
        OnPropertyChanged(nameof(BattleProgressionFields));
    }
    private void RefreshProgressionFields()
    {
        if (SelectedCharacter is not { } c) return;
        for (int i = 0; i < ProgressionFields.Count; i++) ProgressionFields[i].Refresh(session.GetProgressionField(c.Id, i));
        foreach (var flag in MembershipFlags) flag.Refresh(session.GetMembership(c.Id, flag.Command));
    }
    public void RestoreProgression(string originalPath)
    {
        if (SelectedCharacter is not { } c) return;
        session.RestoreProgression(c.Id, File.ReadAllBytes(originalPath));
        RefreshFields();
        Status = "Original Progression staged for " + c.Name + ". Save to apply.";
    }
}
