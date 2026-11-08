using System;
using UnityEditor;
using UnityEngine;

public static class BeachHighlightValidation
{
    [MenuItem("Beach/Validation/Combat Highlights")]
    private static void RunMenu() => Run();

    public static int Run()
    {
        int checks = 0;
        void Check(bool pass, string detail)
        {
            if (!pass) throw new InvalidOperationException(detail);
            checks++;
        }

        var state = new BeachHighlightState();
        Check(state.Impact(1f, 1, true, false) == BeachHighlightCue.None, "The first ordinary kill stays silent.");
        Check(state.Impact(2f, 2, true, false) == BeachHighlightCue.None, "Two ordinary kills stay silent.");
        Check(state.Impact(3f, 3, true, false) == BeachHighlightCue.TripleKill, "Three quick kills start the first streak.");
        Check(state.IsSteady(3f), "A highlight steadies the weapon.");
        Check(state.Impact(4f, 3, true, true) == BeachHighlightCue.None, "Penetration can score a fourth kill without a competing precision callout.");
        Check(state.Impact(4f, 3, true, true) == BeachHighlightCue.Rampage, "Two distinct penetration kills can upgrade a streak.");
        Check(state.Impact(5f, 4, true, false) == BeachHighlightCue.None, "The longest streak does not repeatedly announce.");
        Check(state.Active(10f) == BeachHighlightCue.Rampage, "The rampage has time to breathe.");
        Check(!state.IsSteady(10.3f), "The handling and rampage expire together.");
        Check(state.Impact(11f, 5, true, false) == BeachHighlightCue.None, "A break in kills restarts the streak.");
        state.Reset();
        Check(state.Impact(12f, 7, false, true) == BeachHighlightCue.None, "Charging without a kill cannot announce.");
        Check(state.Impact(12.2f, 8, true, true) == BeachHighlightCue.Precision, "A verified full-charge one-shot can announce on its own.");
        Check(state.Impact(15f, 9, true, true) == BeachHighlightCue.None, "Precision callouts have a cooldown.");
        state.Reset();
        for (int i = 0; i < 9; i++) state.Impact(16f, 10, false, false);
        state.Impact(16.12f, 11, false, false);
        state.Impact(16.25f, 10, false, false);
        state.Impact(16.3f, 12, false, false);
        Check(!state.IsSteady(16.3f), "Pellets or delayed damage from the same shot count once.");
        state.Impact(16.41f, 13, false, false);
        Check(state.IsSteady(16.5f) && state.Active(16.5f) == BeachHighlightCue.None, "Four hits steady the gun without interrupting the music.");
        Check(!state.IsSteady(18.1f), "Steadiness from accurate fire expires.");
        state.TakeHit(20f);
        state.TakeHit(21.5f);
        state.TakeHit(22.9f);
        Check(state.IsSteady(22.9f) && state.Active(22.9f) == BeachHighlightCue.None, "Successive damage grants a quiet recovery window.");
        state.TakeHit(23f);
        Check(!state.IsSteady(25f), "Extra damage does not indefinitely extend the recovery window.");
        state.Reset();
        Check(state.Active(22.9f) == BeachHighlightCue.None && !state.IsSteady(22.9f), "Leaving combat clears momentum immediately.");

        const string path = "BeachCombat/Highlights/";
        var baseMusic = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/CoastalOperations/Combat.ogg");
        var stem = Resources.Load<AudioClip>(path + "CombatDrums");
        Check(baseMusic != null && stem != null && stem.samples == baseMusic.samples && stem.frequency == baseMusic.frequency,
            "The imported drum stem loops on the same sample as the score.");
        foreach (string cue in new[] { "Precision", "TripleKill", "Rampage" })
        {
            var clip = Resources.Load<AudioClip>(path + cue);
            Check(clip != null && clip.channels == 1 && clip.length > 0.4f && clip.length < 2.1f, cue + " is a short imported voice clip.");
        }
        var shader = Resources.Load<Shader>(path + "HighlightEdges");
        Check(shader != null && shader.isSupported && !ShaderUtil.ShaderHasError(shader), "The edge overlay compiles on the editor GPU.");
        Debug.Log($"Combat highlight validation passed ({checks} checks).");
        return checks;
    }
}
