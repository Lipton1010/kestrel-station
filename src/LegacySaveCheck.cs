using System.Text.Json;
using System.Text.Json.Nodes;

namespace Kestrel;

// Orchestrator verification seam: --check-legacy-saves <fixtures dir> <receipt>.
// Each fixture folder holds one radio-save.json from an earlier build. Fixtures are copied to a temp folder (never
// modified), loaded through RadioState.Load, saved and reloaded. Every pre-existing field must survive unchanged
// (except documented r13 relay-ID and evidence upgrades), case labs must be grandfathered exactly where the save had
// already done graded work in that case, and replaying a completed exercise must not change any streak.
internal static class LegacySaveCheck
{
    private static readonly string[] Preserved = ["Stage", "Route", "RouteStep", "SeasonStep", "SeasonAttribution", "SeasonDisposition",
        "SeasonReading", "SeasonPlayedToEnding", "SeasonRegister", "SeasonLoopReceipt", "SeasonFinaleChecks", "SeasonMysteryTitle",
        "SeasonFinale", "SeasonQuestions", "SeasonReplays", "CurrentStreak", "BestStreak", "FirstTryStreak", "RelayMonitorUnlocked",
        "DifficultyMode", "NotebookNotes", "Draft", "SeasonDraft", "Transcript", "FirstScript", "RouteEvidence", "RouteEnding"];

    internal static int Run(string fixtures, string receipt)
    {
        var lines = new List<string>();
        bool ok = true;
        string? previous = Environment.GetEnvironmentVariable("KESTREL_SAVE_DIR");
        try
        {
            foreach (string dir in Directory.GetDirectories(fixtures).OrderBy(d => d, StringComparer.Ordinal))
            {
                string name = Path.GetFileName(dir);
                string temp = Path.Combine(Path.GetTempPath(), "kestrel-legacy-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(temp);
                File.Copy(Path.Combine(dir, "radio-save.json"), Path.Combine(temp, "radio-save.json"));
                var original = JsonNode.Parse(File.ReadAllText(Path.Combine(dir, "radio-save.json")))!.AsObject();
                Environment.SetEnvironmentVariable("KESTREL_SAVE_DIR", temp);
                var problems = new List<string>();
                var state = RadioState.Load();
                if (!state.HasSave) problems.Add("save was not recognized (would start a new game)");
                int step = original["SeasonStep"]?.GetValue<int>() ?? 0;
                string reg = original["SeasonRegister"]?.GetValue<string>() ?? "", loop = original["SeasonLoopReceipt"]?.GetValue<string>() ?? "";
                int finaleChecks = original["SeasonFinaleChecks"]?.GetValue<int>() ?? 0;
                var expected = new List<string>();
                if (step > SeasonExercise.Register || reg.Length != 0) expected.Add(CaseIds.Case02);
                if (step > SeasonExercise.Loop || loop.Length != 0) expected.Add(CaseIds.Case03);
                if (step > SeasonExercise.Practice || finaleChecks > 0) expected.Add(CaseIds.Case04);
                if (!state.CaseLabsGrandfathered.OrderBy(x => x).SequenceEqual(expected.OrderBy(x => x)))
                    problems.Add($"grandfathered [{string.Join(",", state.CaseLabsGrandfathered)}] expected [{string.Join(",", expected)}]");
                // A case the player had already entered must never be re-locked behind a new lab.
                if (step != CaseIds.StartStep(CaseIds.CaseOf(step)) && SeasonDesk.GateClosed(state)) problems.Add("mid-case save is gated");
                if (state.ExtraCreditItems.Count != 0 || state.DossierFiling.Length != 0) problems.Add("legacy save gained items or a filing");
                int current = state.CurrentStreak, best = state.BestStreak, first = state.FirstTryStreak;
                foreach (string id in state.CompletedExercises.ToArray())
                {
                    state.RecordExercisePass(id, true);
                    state.RecordExerciseFailure(id, GradeOutcomeKind.RequirementNotMet);
                }
                if (state.CurrentStreak != current || state.BestStreak != best || state.FirstTryStreak != first)
                    problems.Add("replaying a completed exercise changed a streak");
                // Round trip through the real save path, then reload a second time (migration must be idempotent).
                var reloadedBefore = RadioState.Load();
                reloadedBefore.Save();
                var again = RadioState.Load();
                if (!again.CaseLabsGrandfathered.OrderBy(x => x).SequenceEqual(expected.OrderBy(x => x))) problems.Add("migration not idempotent");
                var saved = JsonNode.Parse(File.ReadAllText(Path.Combine(temp, "radio-save.json")))!.AsObject();
                foreach (string key in Preserved)
                {
                    if (!original.ContainsKey(key)) continue;
                    string before = original[key]?.ToJsonString() ?? "null", after = saved[key]?.ToJsonString() ?? "null";
                    bool evidenceUpgrade = key is "RouteEvidence" or "RouteEnding";
                    if (before != after && !evidenceUpgrade) problems.Add($"{key} changed {Clip(before)} -> {Clip(after)}");
                }
                var beforeDone = original["CompletedExercises"]?.AsArray().Select(n => n!.GetValue<string>()).ToHashSet() ?? [];
                var afterDone = saved["CompletedExercises"]?.AsArray().Select(n => n!.GetValue<string>()).ToHashSet() ?? [];
                beforeDone = beforeDone.Select(id => id == "relay.drum" ? "relay.latch" : id).ToHashSet();
                if (!beforeDone.SetEquals(afterDone)) problems.Add("CompletedExercises changed");
                ok &= problems.Count == 0;
                lines.Add($"{(problems.Count == 0 ? "PASS" : "FAIL")} {name}: step {step}, gate {(SeasonDesk.GateClosed(again) ? "closed" : "open")}, " +
                    $"grandfathered [{string.Join(",", again.CaseLabsGrandfathered)}], streak {again.CurrentStreak}/{again.BestStreak}/{again.FirstTryStreak}" +
                    (problems.Count == 0 ? "" : " :: " + string.Join("; ", problems)));
                try { Directory.Delete(temp, true); } catch (IOException) { }
            }
        }
        catch (Exception ex)
        {
            ok = false;
            lines.Add("ERROR " + ex);
        }
        finally { Environment.SetEnvironmentVariable("KESTREL_SAVE_DIR", previous); }
        lines.Insert(0, ok ? "PASS: legacy saves" : "FAIL: legacy saves");
        File.WriteAllLines(receipt, lines);
        return ok ? 0 : 1;
    }

    private static string Clip(string text) => text.Length <= 40 ? text : text[..37] + "...";
}
