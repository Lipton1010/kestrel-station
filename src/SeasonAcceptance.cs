using System;
using System.Threading.Tasks;

namespace Kestrel;

internal static class SeasonAcceptance
{
    public static async Task RunAsync()
    {
        using var runner = new RadioRunner();

        Task<SeasonExercise.Check> Try(int step, string source, string input = "", bool sample = false) =>
            SeasonExercise.VerifyAsync(runner, step, source, input, "D8", sample);

        var wrongRegister = await Try(SeasonExercise.Register, "print(input())", "V4");
        Require(!wrongRegister.Passed && wrongRegister.Feedback.Contains("V4", StringComparison.Ordinal)
            && !wrongRegister.Feedback.Contains("D8", StringComparison.Ordinal),
            "The wrong register unlocked the records route or the reader named the answer.");
        foreach (var (route, first) in new[] { ("operator", true), ("operator", false), ("archive", true), ("archive", false) })
        {
            string id = SeasonStory.RegisterId(route, first);
            string? entry = SeasonStory.RegisterEntry(id);
            Require(entry != null && entry.Contains(id, StringComparison.Ordinal) && SeasonStory.Opening(route, first).Contains(id, StringComparison.Ordinal),
                $"Register {id} has no inspectable entry, or its number is not on the opening object.");
            Require(SeasonStory.CaseSlip(route, first, true).Contains("Next lead", StringComparison.OrdinalIgnoreCase)
                && SeasonStory.CaseSlip(route, first, true).Contains("I stayed to answer the phone", StringComparison.Ordinal)
                && !SeasonStory.CaseSlip(route, first, false).Contains("Iris", StringComparison.Ordinal),
                "Case 02 did not close with quotable words and a next lead.");
        }
        Require(SeasonStory.RegisterEntry("TEST-7") != null, "The reader's changed-input card is missing.");
        Require(!SeasonStory.RecordsPrompt.Contains("BOARDED", StringComparison.Ordinal) && !SeasonStory.RuleInstruction.Contains("punch", StringComparison.OrdinalIgnoreCase)
            && !SeasonStory.RulePrompt.Contains("corner", StringComparison.OrdinalIgnoreCase), "The records-room instructions state the rule before the run.");
        Require(SeasonStory.RecordObject("ISSUED bus fare").Mark == 0 && SeasonStory.RecordObject("PUNCHED staff pass").Mark == 1
            && SeasonStory.RecordObject("UNMATCHED dock half").Mark == 2 && SeasonStory.RecordObject("ISSUED spare launch fare").Mark == 0,
            "The blotter objects do not show an intact corner versus a punched hole.");
        var hardcoded = await Try(SeasonExercise.Register, "print('D8')", "D8");
        Require(!hardcoded.Passed && hardcoded.Tests["clean"] && !hardcoded.Tests["changed"],
            "An unchanging register script passed the new input test.");
        Require((await Try(SeasonExercise.Register, "register = input()\nprint(register)", "D8")).Passed,
            "An editable input script failed to request the correct register.");

        var fare = await Try(SeasonExercise.Checker, SeasonExercise.Starter(SeasonExercise.Checker), "ISSUED bus fare", sample: true);
        Require(!fare.Passed && fare.Output.Contains("BOARDED", StringComparison.Ordinal)
            && fare.Feedback.Contains("printed BOARDED", StringComparison.Ordinal) && fare.Feedback.Contains("ISSUED bus fare", StringComparison.Ordinal)
            && !fare.Feedback.Contains("UNUSED", StringComparison.Ordinal), "The flawed rule did not expose the unused-fare counterexample from its own output.");
        var flawed = await Try(SeasonExercise.Checker, SeasonExercise.Starter(SeasonExercise.Checker));
        var seen = SeasonExercise.Verdicts(flawed.Output).ToDictionary(v => v.Record, v => v.Verdict);
        Require(!flawed.Passed && seen.Count == 4 && seen["ISSUED bus fare"] == "BOARDED" && seen["PUNCHED staff pass"] == "BOARDED",
            "The blotter could not show what the flawed checker printed for each record.");
        string checker = "r = input()\nprint('BOARDED' if r.startswith('PUNCHED') else 'UNUSED' if r.startswith('ISSUED') else 'UNKNOWN')";
        Require((await Try(SeasonExercise.Checker, checker)).Passed, "An equivalent checker failed the held-out records.");
        Require((await Try(SeasonExercise.Practice, checker, "PUNCHED ferry 79 01:03")).Passed,
            "The earned plain Python script did not handle a changed record.");
        Require(!(await Try(SeasonExercise.Checker, "print('BOARDED')")).Passed,
            "A hard-coded boarding verdict passed all checks.");

        Require(!(await Try(SeasonExercise.Loop, SeasonExercise.Starter(SeasonExercise.Loop))).Passed, "An empty loop passed.");
        const string fixedRows = "print('BOARDED PUNCHED staff pass')\nprint('BOARDED PUNCHED ferry 62 dock')\nprint('BOARDED PUNCHED ferry 62 boat')";
        Require(!(await Try(SeasonExercise.Loop, fixedRows)).Passed, "Static rows passed the changed transfer-number check.");
        Require((await Try(SeasonExercise.Loop, SeasonExercise.Worked(SeasonExercise.Loop, checker))).Passed,
            "The loop did not keep both halves visible across inputs.");

        Require(!(await Try(SeasonExercise.Function, SeasonExercise.Starter(SeasonExercise.Function))).Passed,
            "A mismatched boat stamp was counted.");
        string function = SeasonExercise.Worked(SeasonExercise.Function, checker);
        Require((await Try(SeasonExercise.Function, function)).Passed, "The callable repair failed a duplicate or altered record.");
        const string alternative = "def confirmed_count(rows):\n    return len({n for n, s in rows if s == 'dock'} & {n for n, s in rows if s == 'boat'})";
        Require((await Try(SeasonExercise.Function, alternative)).Passed, "Alternate matching logic was rejected.");

        VerifyShutdownDeduction();
        VerifyOlderSave();

        var repair = await Try(SeasonExercise.Checker, "print(");
        Require(!repair.Passed && repair.Feedback.StartsWith("Python syntax error", StringComparison.Ordinal)
            && repair.Output.Contains("SyntaxError", StringComparison.Ordinal), "Syntax problems did not expose Python's diagnostic.");
        var crash = await Try(SeasonExercise.Checker, "1 / 0");
        Require(!crash.Passed && crash.Feedback.StartsWith("Python runtime error", StringComparison.Ordinal)
            && crash.Output.Contains("ZeroDivisionError", StringComparison.Ordinal), "Runtime errors were not separated from syntax errors.");

        const string authored = """
            print("The Unsent Parcel")
            print("Rainwater drips along the empty sorting rack.")
            clue = input()
            print("A date is stamped under the paper." if clue == "marked" else "The paper is bare.")
            choice = input()
            print("You trace the sender home." if choice == "1" else "You return the parcel unopened.")
            """;
        Require(!(await Try(SeasonExercise.Finale, SeasonExercise.Starter(SeasonExercise.Finale))).Passed,
            "The unfinished authoring starter earned completion.");
        Require(!(await Try(SeasonExercise.Finale, authored.Replace("You return the parcel unopened.",
            "You trace the sender home.", StringComparison.Ordinal))).Passed, "A single ending passed the finale.");
        Require(!(await Try(SeasonExercise.Finale, authored.Replace("The paper is bare.",
            "A date is stamped under the paper.", StringComparison.Ordinal))).Passed, "An unchanged tool finding passed the finale.");
        Require((await Try(SeasonExercise.Finale, authored)).Passed,
            "A self-contained mystery did not reach both endings and change its finding.");
        Require(!(await Try(SeasonExercise.Loop, "for i in range(3): print('NOT BOARDED', input())")).Passed,
            "A negated boarding verdict was accepted.");
        Require(!(await Try(SeasonExercise.Function, "print('1\\n0\\n2')\nraise SystemExit")).Passed,
            "A printed transcript substituted for calling the player's function.");
        Require(!(await Try(SeasonExercise.Finale, authored + "\nif choice == '2' and clue == 'plain': raise ValueError()")).Passed,
            "A broken fourth path earned completion.");
        Require((await Try(SeasonExercise.Finale, authored.Replace("You trace the sender home.",
            "You trace the sender " + "\" + clue + \"" + " home."))).Passed, "A clue-dependent ending failed.");

        VerifyIrisClassifier();
        VerifyNoEarlyVerdicts();
        await VerifyPracticeContrast(runner, checker);
        await VerifySeededFinale(runner, authored);
        await VerifyPairingReceipts(runner, function, alternative);
        VerifyPinnedReading();
        VerifyEarnedObjects();
        VerifyRound3Saves();
        VerifyRound4Saves();
        VerifyRound5Clarity();
        VerifyCaseLabs();
    }

    private static void VerifyCaseLabs()
    {
        string? previous = Environment.GetEnvironmentVariable("KESTREL_SAVE_DIR");
        string directory = Directory.CreateTempSubdirectory("kestrel-case-labs-").FullName;
        try
        {
            Environment.SetEnvironmentVariable("KESTREL_SAVE_DIR", directory);
            var fresh = RadioState.Load();
            Require(!fresh.HasSave && fresh.CaseLabsGrandfathered.Count == 0, "New save skipped a lab.");
            Require(FieldTheme.ListTextFlags.HasFlag(TextFormatFlags.NoPrefix), "Owner-drawn lists must preserve literal ampersands.");
            foreach (string id in RadioState.Cases)
            {
                var lab = CaseCurriculum.Lab(id);
                var extra = CaseCurriculum.Lab(CaseIds.ExtraFor(id));
                Require(CaseLab.ProgressLabel(lab, lab.Beats[1], 1) == $"Step 2/{lab.Beats.Length}" &&
                    CaseLab.ProgressLabel(extra, extra.Beats[0], 0) == "Challenge" &&
                    CaseLab.ProgressLabel(extra, extra.Corrective!, 0) == "Drill" &&
                    CaseLab.ProgressLabel(extra, extra.FreshCheck!, 0) == "Fresh check", $"Wrong progress label for {id}.");
            }
            fresh.SeasonStep = 8;
            fresh.Save();
            Require(RadioState.Load().CaseLabsGrandfathered.Count == 0, "New saves must never be grandfathered on reload.");
            string path = fresh.SavePath;
            RadioState Legacy(int step, bool started)
            {
                File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(new {
                    Version = 1, Stage = 3, Route = "archive", RouteStep = 3, SeasonStep = step,
                    SeasonRegister = step == 0 && started ? "V4" : "",
                    SeasonLoopReceipt = step == 3 && started ? "retained receipt" : "",
                    SeasonFinaleChecks = step == 6 && started ? 1 : 0,
                    SeasonDraft = "# keep my draft", SeasonAttribution = "ada", CurrentStreak = 5, FirstTryStreak = 2
                }));
                return RadioState.Load();
            }
            foreach (var (step, count) in new[] { (0, 0), (3, 1), (6, 2), (8, 3) })
            foreach (bool started in new[] { false, true })
            {
                var old = Legacy(step, started);
                int expected = Math.Min(3, count + (started ? 1 : 0));
                Require(old.CaseLabsGrandfathered.SequenceEqual(RadioState.Cases.Take(expected)) &&
                    SeasonDesk.GateClosed(old) == (!started && step < 8), "Wrong legacy lab gate at step " + step);
                old.Save();
                var resumed = RadioState.Load();
                Require(resumed.CaseLabsGrandfathered.SequenceEqual(old.CaseLabsGrandfathered) &&
                    resumed.SeasonDraft == "# keep my draft" && resumed.SeasonStep == step && resumed.SeasonAttribution == "ada" &&
                    resumed.CurrentStreak == 5 && resumed.FirstTryStreak == 2, "Migration changed a draft, streak, or deduction.");
            }

            var state = Legacy(0, false);
            VerifyLabControls(state);
            state = Legacy(0, false);
            string[] map = SkillMapDialog.Rows(state);
            Require(map.Contains(CaseIds.Skills[0] + " · Available") && map.Contains(CaseIds.Skills[3] + " · Upcoming") &&
                !map.Any(s => s.Contains("extra credit", StringComparison.OrdinalIgnoreCase)), "Skill Map exposed a locked challenge.");
            foreach (string id in CaseIds.CompleteRecordItems.Skip(1))
            {
                var item = CaseStory.Item(id);
                Require(!new[] { item.Name, item.OfflineNudge, item.LogLine, item.Evidence }.Any(text =>
                    state.StationLog.Contains(text, StringComparison.OrdinalIgnoreCase) || map.Any(row => row.Contains(text, StringComparison.OrdinalIgnoreCase))),
                    "Unreached equipment leaked into a log or skill row.");
            }
            state.CompletedExercises.Add(CaseIds.Case04Beats[0]);
            Require(!state.StationLog.Contains(CaseStory.BeatPayoff(CaseIds.Case04Beats[0])), "Unreached beat payoff leaked into log.");
            foreach (string id in new[] { "c2.tally", "c2.compare", "c2.report" }) state.RecordExercisePass(id, true);
            Require(SkillMapDialog.Rows(state).Contains(CaseIds.Skills[0] + " · Mastered"), "Skill row did not track its passed beats.");
            state = Legacy(0, true);
            Require(!SeasonDesk.GateClosed(state) && SkillMapDialog.Rows(state).Contains(CaseIds.Skills[2] + " · Mastered") &&
                state.StationLog.Contains(CaseStory.Item(CaseIds.CarbonSeal).OfflineNudge), "Reached lab did not refresh the desk, skills, and items.");
            LabBeat Beat(string id) => new(id, BeatKind.Code, "Fixture", "Report a reading.", "Print 2.",
                new(id, "Fixture", "Print 2.", "Output one integer.", TaskContractKind.OutputOnly, [new("Bench", "2")]),
                "# guided", "# medium", [], false, CaseIds.Skills[0]);
            foreach (bool corrective in new[] { false, true })
            {
                state = Legacy(8, true);
                var ids = CaseIds.Extra02Beats;
                var spec = new CaseLabSpec(CaseIds.Extra02, "Bench", [Beat(ids[0])], true, CaseIds.CarbonSeal, Beat(ids[1]), Beat(ids[2]));
                var main = spec.Beats[0];
                Require(CaseLab.Starter(spec, main, "Guided") == "" && CaseLab.Starter(spec, spec.FreshCheck!, "Medium") == "" &&
                    CaseLab.Starter(spec, spec.Corrective!, "Guided") == "# guided", "Independent check revealed a starter.");
                if (corrective)
                {
                    state.RecordExerciseFailure(main.Id, GradeOutcomeKind.RequirementNotMet);
                    CaseLab.RecordPass(state, spec, spec.Corrective!);
                    Require(state.ExtraCreditItems.Count == 0, "Corrective drill alone awarded the item.");
                }
                var winner = corrective ? spec.FreshCheck! : main;
                CaseLab.RecordPass(state, spec, winner);
                int streak = state.CurrentStreak, first = state.FirstTryStreak;
                state.RecordExerciseFailure(winner.Id, GradeOutcomeKind.PythonError);
                CaseLab.RecordPass(state, spec, winner);
                var item = CaseStory.Item(spec.ItemId);
                Require(state.ExtraCreditItems.SequenceEqual([spec.ItemId]) && state.CurrentStreak == streak && state.FirstTryStreak == first &&
                    state.StationLog.Contains(item.LogLine) && state.StationLog.Contains(CaseStory.BeatPayoff(winner.Id)) &&
                    state.CaseCards().Contains(item.Evidence) && state.OpeningEvidence.Contains(item.Evidence), "Award, payoff, or replay regression.");
            }
            string filing = CaseStory.StandardFilings(state.SeasonKnown)[0].Id;
            Require(!state.TryFileDossier(filing), "Dossier filed before playing an ending.");
            state.SeasonPlayedToEnding = true;
            Require(!state.TryFileDossier(RadioState.CompleteFiling) && state.TryFileDossier(filing), "Standard filing gates are wrong.");
            string standard = state.SeasonEvidence;
            Require(!state.TryFileDossier(filing) && state.SeasonEvidence == standard, "A standard filing was duplicated.");
            foreach (var f in CaseStory.StandardFilings(state.SeasonKnown))
                Require(!state.TryFileDossier(f.Id), "Standard filing replaced another filing.");
            state.UnlockRelayMonitor("independent");
            CaseProgress.AwardItem(state, CaseIds.TimingSheet);
            CaseProgress.AwardItem(state, CaseIds.WiringDossier);
            Require(state.TryFileDossier(RadioState.CompleteFiling) && state.SeasonEvidence.Contains(standard) &&
                state.StationLog.Contains(CaseStory.CompleteRecord(state.SeasonKnown).Ending) && !state.TryFileDossier(filing) &&
                !state.TryFileDossier(RadioState.CompleteFiling), "Dossier amendment lost or duplicated a filing.");
            state.Save();
            Require(RadioState.Load().DossierFiling == RadioState.CompleteFiling, "Filed dossier was lost on reload.");
            VerifyCaseAssets();
        }
        finally
        {
            Environment.SetEnvironmentVariable("KESTREL_SAVE_DIR", previous);
            Directory.Delete(directory, true);
        }
    }

    private static void VerifyCaseAssets()
    {
        foreach (var (id, cue) in new[] { (CaseIds.Case02, "music-records.wav"), (CaseIds.Case03, "music-shutdown.wav"), (CaseIds.Case04, "music-finale.wav") })
            Require(RadioAudio.SelectMusic(id, _ => true) == cue && RadioAudio.SelectMusic(CaseIds.ExtraFor(id), _ => true) == cue &&
                RadioAudio.SelectMusic(id, _ => false) == "music.wav", "Wrong case music or fallback.");
        Require(RadioAudio.SelectMusic(null, _ => true) == "music.wav", "Chapter 01 music changed.");
        string Frame(string id, bool earned, bool complete, params string[] files) =>
            SeasonArt.SelectFrame(id, true, "finale-nomug.png", earned, complete, true, files.Contains);
        string Late(bool earned, bool complete, params string[] files) =>
            SeasonArt.SelectFrame(CaseIds.Case04, true, "finale-nomug.png", earned, complete, false, files.Contains);
        Require(Frame(CaseIds.Case02, true, false) == "records-tape.png" &&
            Frame(CaseIds.Case02, true, false, "records-audit.png") == "records-audit.png" &&
            SeasonArt.SelectFrame(CaseIds.Case02, false, "", true, false, false, new[] { "records-audit.png" }.Contains) == "archive.png" &&
            SeasonArt.SelectFrame(CaseIds.Case02, false, "", true, false, false, new[] { "records-audit-archive.png" }.Contains) == "records-audit-archive.png" &&
            Frame(CaseIds.Case03, true, false, "shutdown-correlator.png") == "shutdown-correlator.png" &&
            Frame(CaseIds.Case03, true, false) == "shutdown.png" &&
            Late(true, true, "finale-complete.png", "ridge-dossier.png") == "finale-complete.png" &&
            Frame(CaseIds.Case04, true, false, "ridge-dossier.png", "ridge-relay.png") == "ridge-dossier.png" &&
            Frame(CaseIds.Case04, false, false, "ridge-relay.png") == "ridge-relay.png" &&
            Late(true, false, "ridge-dossier.png", "ridge-relay.png", "finale-nomug.png") == "finale-nomug.png" &&
            Frame(CaseIds.Case04, false, false, "finale-nomug.png") == "finale-nomug.png" &&
            Late(true, true) == "finale.png", "Wrong evidence frame or fallback.");
    }

    private static void VerifyLabControls(RadioState state)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var contract = new GraderContract("c2.tally", "Bench test", "Count the marks.", "Print 2.",
                    TaskContractKind.OutputOnly, [new("A", "2")]);
                var code = new LabBeat(contract.ExerciseId, BeatKind.Code, contract.Title, "A paper test slip.", contract.StatedGoal,
                    contract, "# Count", "", [], false, "");
                var choice = code with { Id = "c2.compare", Kind = BeatKind.Choice, Contract = null,
                    Choices = [new("One", false, "Two marks are visible."), new("Two", true, "Both marks count.")] };
                var recap = code with { Id = "c2.recap", Kind = BeatKind.Recap, Contract = null };
                using var form = new CaseLab(state, new(CaseIds.Case02, "Test bench", [choice, code, recap], false), _ => { })
                { StartPosition = FormStartPosition.Manual, Location = new Point(-30000, 0), ShowInTaskbar = false, Size = new Size(1280, 720) };
                static IEnumerable<Control> Children(Control parent) => parent.Controls.Cast<Control>()
                    .SelectMany(c => Children(c).Prepend(c));
                Button Button(string text) => Children(form).OfType<Button>().Single(b => b.Text == text);
                form.Shown += async (_, _) =>
                {
                    try
                    {
                        Button("Begin lab").PerformClick();
                        Button("One").Focus();
                        Require(!Button("Continue").Enabled && !state.CompletedExercises.Contains(choice.Id), "Focus submitted a choice.");
                        Button("One").PerformClick();
                        Button("✗ One").PerformClick();
                        Button("Two").PerformClick();
                        Button("✓ Two").PerformClick();
                        Require(Button("✓ Two").Enabled && !Button("✗ One").Enabled && Button("Continue").Focused, "Choice feedback or focus failed.");
                        Button("Continue").PerformClick();
                        var draft = Children(form).OfType<TextBox>().Single(c => c.AccessibleName == "Python draft");
                        draft.Text = "print(2)";
                        Button("Run & Check").PerformClick();
                        await WaitFor(() => !draft.ReadOnly);
                        Require(Button("Continue").Enabled && state.CompletedExercises.Contains(code.Id), "A successful run did not enable Continue.");
                        Button("Continue").PerformClick();
                        Require(Button("Return to station desk").Visible, "Successful run did not lead to the recap.");
                        using var desk = new SeasonDesk(state, _ => { }, launchLab: (_, id) =>
                        {
                            if (id == CaseIds.Case02) state.CaseLabsGrandfathered.Add(id);
                            else CaseProgress.AwardItem(state, CaseIds.CarbonSeal);
                        }) { StartPosition = FormStartPosition.Manual, Location = form.Location, ShowInTaskbar = false, Size = form.Size };
                        desk.Show(form);
                        await Task.Yield();
                        var controls = Children(desk).ToArray();
                        Button DeskButton(string text) => controls.OfType<Button>().Single(b => b.Text == text);
                        var run = DeskButton("Run");
                        Require(!run.Enabled && !run.Visible, "The register could run behind its lab gate.");
                        DeskButton("Open Case 02 Lab").PerformClick();
                        Require(run.Enabled && run.Visible, "Returning from the lab did not open the register.");
                        var seasonDraft = controls.OfType<TextBox>().Single(b => b.AccessibleName == "Season Python editor");
                        controls.OfType<ComboBox>().Single(b => b.AccessibleName == "Season input").Text = "V4";
                        seasonDraft.Text = "raise ValueError('test slip')";
                        run.PerformClick();
                        await WaitFor(() => run.Enabled);
                        DeskButton("Show Python traceback").PerformClick();
                        var trace = controls.OfType<TextBox>().Single(b => b.AccessibleName == "Python traceback");
                        var status = controls.OfType<TextBox>().Single(b => b.AccessibleName == "Season run status");
                        string error = status.Text, savedTrace = trace.Text;
                        DeskButton("Extra credit").PerformClick();
                        Require(error.Length != 0 && trace.Visible && savedTrace.Contains("ValueError") && trace.Text == savedTrace &&
                            status.Text == error && seasonDraft.Text == "raise ValueError('test slip')" &&
                            DeskButton("Extra credit · Earned").Visible, "A side lab cleared the live desk failure, traceback or draft.");
                        desk.Close();
                        state.SeasonPlayedToEnding = true;
                        foreach (int step in new[] { SeasonExercise.Practice, SeasonExercise.Finale, SeasonExercise.Complete })
                        {
                            state.SeasonStep = step;
                            using var finale = new SeasonDesk(state, _ => { })
                            { StartPosition = FormStartPosition.Manual, Location = form.Location, ShowInTaskbar = false, Size = form.Size };
                            finale.Show(form);
                            var labels = Children(finale).OfType<Label>().ToArray();
                            Require(labels.Any(l => l.Text == "FIELD INVESTIGATION  /  CASE 04") &&
                                labels.Any(l => l.Text == "Someone else's desk"), "Case 04 desk header lost its case number or title.");
                            if (step == SeasonExercise.Complete)
                            {
                                var filing = CaseStory.StandardFilings(state.SeasonKnown)[1];
                                Children(finale).OfType<Button>().Single(b => b.Text == filing.Label).PerformClick();
                                string filed = $"Final Dossier filed · {filing.Label}{Environment.NewLine}";
                                Require(labels.Any(l => l.Visible && l.Text.StartsWith(filed, StringComparison.Ordinal)), "Filing did not update the mission brief.");
                                using var resumed = new SeasonDesk(RadioState.Load(), _ => { });
                                Require(Children(resumed).OfType<Label>().Any(l => l.Text.StartsWith(filed, StringComparison.Ordinal)), "Filed line was lost on reopen.");
                            }
                            finale.Close();
                        }
                    }
                    catch (Exception e) { failure = e; }
                    finally { form.Close(); }
                };
                Application.Run(form);
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure != null) throw new InvalidOperationException("Case lab interaction failed.", failure);
    }

    private static async Task WaitFor(Func<bool> predicate)
    {
        var timeout = System.Diagnostics.Stopwatch.StartNew();
        while (!predicate() && timeout.Elapsed < TimeSpan.FromSeconds(20)) await Task.Delay(25);
        Require(predicate(), "Timed out waiting for the lab grader.");
    }

    private static readonly (string Route, bool First)[] Combos = [("operator", true), ("operator", false), ("archive", true), ("archive", false)];
    private static readonly string[] RuleWords = ["counts once", "only when", "remains unconfirmed", "changed boat number"];

    // Astra 1 + 2: raw receipts, a per-save spare stub, and evidence tests in any order.
    private static async Task VerifyPairingReceipts(RadioRunner runner, string worked, string alternative)
    {
        var spares = new HashSet<string>();
        foreach (var (route, first) in Combos)
            foreach (string script in new[] { "print(\"hello\")", "print('Echo 7 reporting.')", "print(\"Night watch here\")", "print('Anyone there?')" })
            {
                string spare = SeasonStory.SpareStub(route, first, script, "");
                Require(spare != "62" && spare.Length == 2 && spare == SeasonStory.SpareStub(route, first, script.Replace("\n", "\r\n"), ""),
                    "The spare stub collided with transfer 62 or was not stable for one save.");
                spares.Add(spare);
            }
        Require(spares.Count >= 4, "The spare stub did not vary between saves.");
        Require(SeasonStory.SpareStub("operator", false, "print(1)", "x\n\nTransfer 62 counts once. When the stamps disagree, the passenger remains unconfirmed.") == "99"
            && SeasonStory.SpareStub("operator", false, "print(1)", "Your confirmed_count, run on the tray of dock half 62, boat half 62 and spare boat stub 47:") == "47",
            "A save that already saw its tray got a different spare stub.");

        const string marker = "Probing confirmed_count:";
        const string byBoat = "def confirmed_count(rows):\n    return len({n for n, s in rows if s == 'boat'})";
        const string dict = "def confirmed_count(rows):\n    seen = {}\n    for n, s in rows:\n        seen.setdefault(n, set()).add(s)\n    return sum(1 for v in seen.values() if v == {'dock', 'boat'})";
        foreach (string spare in new[] { "99", "47", "86", SeasonStory.SpareStub("archive", true, "print('hello')", "") })
        {
            var probes = SeasonStory.PairingProbes(spare);
            Require(probes[0].Rows.Any(r => r.Number == spare) && probes.All(p => p.Rows.Any(r => r.Number == "62"))
                && probes.Select(p => p.Paper).Distinct().Count() == 3, "The pairing probes lost the tray, transfer 62, or contrast.");
            Require(SeasonStory.TrayFor(spare).Contains("stub " + spare, StringComparison.Ordinal) && SeasonStory.TrayFor(spare).Contains("62", StringComparison.Ordinal)
                && SeasonStory.FunctionInstructionFor(spare).Contains(spare, StringComparison.Ordinal) && SeasonStory.FunctionInstructionFor(spare).Contains('?')
                && !RuleWords.Any(w => SeasonStory.FunctionInstructionFor(spare).Contains(w, StringComparison.OrdinalIgnoreCase)),
                "The tray or pairing instruction ignored this save's stub or stated the rule.");
            foreach (string broken in new[] { SeasonExercise.Starter(SeasonExercise.Function), byBoat })
            {
                var results = SeasonStory.PairingResults(await Lines(runner, broken + SeasonStory.PairingProbeCode(probes, marker)), probes, marker);
                string? problem = SeasonStory.PairingProblem(results);
                Require(results != null && problem != null && problem.Contains('?') && !RuleWords.Any(w => problem.Contains(w, StringComparison.OrdinalIgnoreCase)),
                    "A broken pairing function passed, or its feedback stated the rule.");
            }
            foreach (string good in new[] { worked, alternative, dict })
            {
                var results = SeasonStory.PairingResults(await Lines(runner, good + SeasonStory.PairingProbeCode(probes, marker)), probes, marker);
                Require(results != null && SeasonStory.PairingProblem(results) == null, "An equivalent pairing function failed the per-save probes.");
                string receipts = SeasonStory.PairingReceipts(results!), pin = SeasonStory.PairingPin(spare, results!);
                string passed = SeasonStory.PairingPassed(probes.Length);
                Require(receipts.Split('\n').Length == probes.Length && receipts.Contains($"('{spare}', 'boat')", StringComparison.Ordinal)
                    && !RuleWords.Any(w => (receipts + pin + passed).Contains(w, StringComparison.OrdinalIgnoreCase))
                    && !passed.Contains("Transfer 62", StringComparison.Ordinal),
                    "The pairing receipts interpreted the result instead of showing what the function returned.");
                Require(SeasonStory.SpareStub("operator", true, "anything else", pin) == spare, "A pinned tray did not keep its spare stub.");
            }
        }
        Require(SeasonStory.PairingProblem(null) != null, "Missing probe output passed.");

        // Order: the copper question and the replay may come before the pairing function; each result is kept.
        string plum = SeasonStory.IrisAnswer("Can you say plum and thimble?", []);
        var asked = new[] { ("Can you say plum and thimble?", plum) };
        var reading = new SeasonStory.Reading("live", "recorded", "Q1", "Q1-button", "1", "62");
        var before = SeasonStory.Known.Nothing("operator", true) with { Spare = "47" };
        string? notPaired = SeasonStory.ReadingProblem(reading, 0, asked, before);
        Require(notPaired != null && notPaired.Contains("Replay", StringComparison.Ordinal), "A reading was filed before any replay.");
        string? unpaired = SeasonStory.ReadingProblem(reading, 1, asked, before);
        Require(unpaired != null && unpaired.Contains("confirmed_count", StringComparison.Ordinal), "A count was filed before the pairing function ran.");
        Require(SeasonStory.ReadingProblem(reading, 1, asked, before with { PairingRun = true }) == null, "A reading built in another order was refused.");
        var askedFirst = SeasonStory.ObservedLines(0, asked);
        var replayedLater = SeasonStory.ObservedLines(2, asked);
        Require(askedFirst.Length == 2 && askedFirst.All(l => replayedLater.Any(r => r.Id == l.Id && r.Text == l.Text)),
            "A question asked before the replay lost its place in the log.");
        Require(SeasonStory.ShutdownSetupFor(false).Contains("not yet paired", StringComparison.Ordinal)
            && !SeasonStory.ShutdownSetupFor(false).Contains("from your function", StringComparison.Ordinal)
            && SeasonStory.ShutdownSetupFor(true) == SeasonStory.ShutdownSetup
            && SeasonStory.ShutdownInstructionFor(false).Contains("any order", StringComparison.Ordinal),
            "The shutdown text assumed the pairing function had already run.");
        foreach (string wrong in new[] { "2", "0", "3" })
        {
            string? count = SeasonStory.ReadingProblem(reading with { Count = wrong }, 1, asked, before with { PairingRun = true });
            Require(count != null && count.Contains("confirmed_count", StringComparison.Ordinal) && !count.Contains("99", StringComparison.Ordinal)
                && (wrong != "2" || count.Contains("stub 47", StringComparison.Ordinal))
                && !System.Text.RegularExpressions.Regex.IsMatch(count.Replace("You entered " + wrong, ""), @"(?<![\d.])1(?![\d])"),
                "A wrong count used another save's stub or stated the right number.");
        }
        Require(SeasonStory.ReadingProblem(reading with { Transfer = "47" }, 1, asked, before with { PairingRun = true })?.Contains("Stub 47", StringComparison.Ordinal) == true,
            "Filing the spare stub as the transfer did not point at its missing dock half.");
    }

    // Astra 1 + 3, Grok 3: the player pins observed lines; Ada quotes them; the status says what the reply did.
    private static void VerifyPinnedReading()
    {
        string plum = SeasonStory.IrisAnswer("Can you say plum and thimble?", []);
        string lampQ = "What colour is the dock lamp now?";
        var asked = new[]
        {
            ("Can you hear me?", SeasonStory.IrisAnswer("Can you hear me?", [])),
            ("Can you say plum and thimble?", plum),
            (lampQ, SeasonStory.IrisAnswer(lampQ, [])),
            ("Did the van make a second trip?", SeasonStory.IrisAnswer("Did the van make a second trip?", [])),
        };
        var lines = SeasonStory.ObservedLines(2, asked);
        SeasonStory.Observation Line(string id) => lines.Single(l => l.Id == id);
        Require(lines.Select(l => l.Id).Distinct().Count() == lines.Length && lines.Length == 5 + 2 * asked.Length
            && !lines.Any(l => l.Text.Contains("Iris", StringComparison.Ordinal) || l.Text.Contains("recorded", StringComparison.OrdinalIgnoreCase)),
            "The observed lines are incomplete, duplicated, or name a conclusion.");
        foreach (string id in new[] { "Q2", "Q3", "Q4" })
            Require(SeasonStory.PinProblem("copper", "live", Line(id), asked) == null, $"Pinned line {id} was refused for the live copper voice.");
        foreach (string id in new[] { "Q1", "B-copper", "A-drum", "A-silence", "Q2-button" })
        {
            string? why = SeasonStory.PinProblem("copper", "live", Line(id), asked);
            Require(why != null && why.Length > 20, $"Pinned line {id} was accepted for the copper voice without supporting it.");
        }
        foreach (string id in new[] { "A-drum", "repeat", "Q1-button", "Q2-button" })
            Require(SeasonStory.PinProblem("drum", "recorded", Line(id), asked) == null, $"Pinned line {id} was refused for the recorded all-clear.");
        foreach (string id in new[] { "B-drum", "B-copper", "Q2", "A-silence" })
            Require(SeasonStory.PinProblem("drum", "recorded", Line(id), asked) != null, $"Pinned line {id} was accepted for the all-clear without supporting it.");
        Require(SeasonStory.PinProblem("copper", "recorded", Line("Q2"), asked) != null && SeasonStory.PinProblem("drum", "live", Line("A-drum"), asked) != null
            && SeasonStory.PinProblem("copper", "live", null, asked)!.Contains("Pin one line", StringComparison.Ordinal),
            "A pin supported the opposite attribution, or a missing pin was not named.");

        var known = SeasonStory.Known.Nothing("archive", false) with { PairingRun = true, Spare = "38" };
        var good = new SeasonStory.Reading("live", "recorded", "Q2", "A-drum", "1", "62");
        Require(SeasonStory.ReadingProblem(good, 2, asked, known) == null, "A reading with supporting pins was refused.");
        string? weak = SeasonStory.ReadingProblem(good with { CopperPin = "B-copper" }, 2, asked, known);
        Require(weak != null && weak.Contains("Can somebody stay with me", StringComparison.Ordinal), "A pin that does not support the copper voice was filed.");
        Require(SeasonStory.ReadingProblem(good with { DrumPin = "" }, 2, asked, known)?.Contains("Pin one line", StringComparison.Ordinal) == true,
            "A reading without a pinned all-clear line was filed.");
        string stored = SeasonStory.FiledReading(good);
        Require(stored.Length != 0 && SeasonStory.FiledPins(stored) == ("Q2", "A-drum", "1", "62") && SeasonStory.FiledPins("filed") == ("", "", "", ""),
            "The filed reading did not round-trip its pins.");
        string record = SeasonStory.ReadingRecordFor(stored, 2, asked);
        Require(record.Contains("Plum and thimble", StringComparison.Ordinal) && record.Contains("STRIP A", StringComparison.Ordinal)
            && !record.Contains("Can somebody stay with me", StringComparison.Ordinal) && !record.Contains("answered a question written tonight", StringComparison.Ordinal),
            "Ada's record did not quote the player's own pinned lines.");
        Require(SeasonStory.ReadingRecordFor(SeasonStory.FiledReading(good with { CopperPin = "Q4", DrumPin = "repeat" }), 2, asked).Contains("Mum took", StringComparison.Ordinal),
            "Ada's record ignored a different pin.");
        string legacy = SeasonStory.ReadingRecordFor("filed", 2, asked);
        Require(legacy.Contains("speaking tonight", StringComparison.Ordinal) && !legacy.Contains("You cited", StringComparison.Ordinal),
            "An old filed reading invented pinned lines.");

        // Status after asking: an exact echo is not an answer.
        var say = SeasonStory.IrisRespond("Can you say plum and thimble?", []);
        var lamp = SeasonStory.IrisRespond(lampQ, []);
        var van = SeasonStory.IrisRespond("Did the van make a second trip?", []);
        var generic = SeasonStory.IrisRespond("Can you hear me?", []);
        Require(SeasonStory.AskStatus(say).Contains("repeated the words you chose", StringComparison.Ordinal)
            && !SeasonStory.AskStatus(say).Contains("answered", StringComparison.Ordinal)
            && SeasonStory.AskStatus(lamp).Contains("word for word", StringComparison.Ordinal) && SeasonStory.AskStatus(lamp).Contains("learned nothing", StringComparison.Ordinal)
            && !SeasonStory.AskStatus(lamp).Contains("answered", StringComparison.Ordinal)
            && SeasonStory.AskStatus(van).Contains("answered the question", StringComparison.Ordinal)
            && SeasonStory.AskStatus(generic).Contains("doesn’t mention anything in your question", StringComparison.Ordinal)
            && SeasonStory.AskStatus(SeasonStory.IrisRespond("Was Hal the passenger?", [])).Contains("rejected", StringComparison.Ordinal),
            "The status after a question did not say what the reply did.");
        // Astra r3 1: before filing, the desk describes the reply and leaves the inference to the player's pin.
        string[] inferences = ["recording made earlier", "strip could", "any strip", "Any strip", "could carry", "could not", "printed earlier", "proves", "live"];
        foreach (var reply in new[] { say, lamp, van, generic, SeasonStory.IrisRespond("Was Hal the passenger?", []), SeasonStory.IrisRespond("Can you hear me?", ["Can you hear me?"]) })
            Require(!inferences.Any(w => SeasonStory.AskStatus(reply).Contains(w, StringComparison.Ordinal)),
                $"The status after a question interpreted the reply before filing: {SeasonStory.AskStatus(reply)}");
        Require(SeasonStory.AskPin("Can you say plum and thimble?", say).Contains("It repeated your words", StringComparison.Ordinal)
            && SeasonStory.AskPin("Did the van make a second trip?", van).Contains("It answered", StringComparison.Ordinal),
            "The notebook called an echo an answer.");

        // Grok 3: every question stays on the desk.
        string log = SeasonStory.QuestionLog(asked);
        Require(asked.All(a => log.Contains(a.Item1, StringComparison.Ordinal)) && log.Contains("Q4", StringComparison.Ordinal)
            && log.Contains("repeated your words", StringComparison.Ordinal) && log.Contains("her reply doesn’t mention your question", StringComparison.Ordinal)
            && !inferences.Any(w => log.Contains(w, StringComparison.Ordinal))
            && SeasonStory.QuestionLog([]) == "", "The question log dropped a question, mislabelled a reply, or interpreted one.");
        const string r1Pilot = "The pilot read the landing back twice before he let me aboard. Two households were waiting there. Mum kept the carbon.";
        Require(SeasonStory.QuestionLog([(lampQ, r1Pilot)]).Contains("her reply doesn’t mention your question", StringComparison.Ordinal),
            "An r1 off-topic answer was labelled as proof in the question log.");
        // The reason a pin fails is still given, after filing, by the pin feedback.
        var pinLines = SeasonStory.ObservedLines(2, [("Can you hear me?", SeasonStory.IrisAnswer("Can you hear me?", []))]);
        Require(SeasonStory.PinProblem("copper", "live", pinLines.First(l => l.Id == "Q1"), [("Can you hear me?", SeasonStory.IrisAnswer("Can you hear me?", []))])
                ?.Contains("strip printed before tonight could say that", StringComparison.Ordinal) == true
            && SeasonStory.PinProblem("copper", "live", pinLines.First(l => l.Id == "B-copper"), [])?.Contains("long ago", StringComparison.Ordinal) == true,
            "A failed pin no longer explains why after filing.");
    }

    // Grok 1 + 2, Opus 2: the voice experiment waits for the player, the mug waits for evidence, the completion waits for play.
    private static void VerifyEarnedObjects()
    {
        foreach (bool first in new[] { true, false })
        {
            string early = SeasonStory.Corroboration("operator", "cough", SeasonStory.Known.Nothing("operator", first));
            Require(!early.Contains("yellow thread", StringComparison.OrdinalIgnoreCase) && !early.Contains("She says it", StringComparison.Ordinal)
                && !early.Contains("laughs", StringComparison.Ordinal) && early.Contains('?') && early.Contains("0.8 s", StringComparison.Ordinal),
                "The voice-route notebook ran the copper-line test before the player did.");
            var filedNoTest = new SeasonStory.Known("operator", first, true, "ada", true);
            Require(!SeasonStory.Corroboration("operator", "cough", filedNoTest).Contains("did not change", StringComparison.Ordinal),
                "The cough conclusion appeared without the player's own question.");
            var tested = SeasonStory.Known.Nothing("operator", first) with { LiveQuestion = "Can you say plum and thimble?" };
            string after = SeasonStory.Corroboration("operator", "cough", tested);
            Require(after.Contains("Can you say plum and thimble?", StringComparison.Ordinal) && after.Contains("did not change", StringComparison.Ordinal)
                && SeasonStory.EarnedConclusions(tested, "cough").Any(c => c.Contains("did not change", StringComparison.Ordinal)),
                "The cough conclusion did not follow the player's own test.");
            // Grok r3 1: the pinned scene makes no claim about whether anything has been asked, and drops the prediction once tested.
            Require(!early.Contains("Nobody has asked", StringComparison.Ordinal) && !after.Contains("Nobody has asked", StringComparison.Ordinal)
                && early.Contains("which of the two sounds", StringComparison.Ordinal) && !after.Contains("which of the two sounds", StringComparison.Ordinal)
                && after.Contains("0.8 s", StringComparison.Ordinal),
                "The voice scene told a save what it had or had not asked.");
        }

        // Grok r3 2: the finale picture follows the sentence: the mug is in the plate only on a save whose ending sets it down.
        foreach (var (route, first) in Combos)
            foreach (bool iris in new[] { true, false })
                foreach (bool onAir in new[] { true, false })
                {
                    var none = SeasonStory.Known.Nothing(route, first) with { Mug = "" };
                    foreach (string? mug in new[] { "", "location", "question" })
                    {
                        var k = none with { Mug = mug };
                        string ending = SeasonStory.Disposition(onAir, iris, route, first, k);
                        string frame = SeasonStory.FinaleFrame(ending, k);
                        Require(frame == (k.MugEarned ? "finale.png" : "finale-nomug.png") && frame == SeasonStory.FinaleFrame("", k)
                            && (frame == "finale.png") == ending.Contains("mug", StringComparison.OrdinalIgnoreCase),
                            $"The finale picture did not follow this save's ending ({route}/{first}/{mug}).");
                    }
                    // A stored ending is what the player reads, so it decides; an unknown mug never adds one to the picture.
                    string legacyEnding = SeasonStory.Disposition(onAir, iris, route, first, none with { Mug = "location" });
                    Require(SeasonStory.FinaleFrame(legacyEnding, none with { Mug = null }) == "finale.png"
                        && SeasonStory.FinaleFrame(SeasonStory.UpgradeEnding(legacyEnding, none), none) == "finale-nomug.png"
                        && SeasonStory.FinaleFrame("", none with { Mug = null }) == "finale-nomug.png",
                        "The finale picture disagreed with a stored or upgraded ending.");
                }

        var titles = new HashSet<string>();
        foreach (var (route, first) in Combos)
            foreach (bool iris in new[] { true, false })
                foreach (bool onAir in new[] { true, false })
                {
                    var none = SeasonStory.Known.Nothing(route, first) with { Mug = "" };
                    string plain = SeasonStory.Disposition(onAir, iris, route, first, none);
                    Require(!plain.Contains("mug", StringComparison.OrdinalIgnoreCase) && plain == SeasonStory.Disposition(onAir, iris, route, first)
                        && iris == plain.Contains("I stayed to answer the phone", StringComparison.Ordinal) && !iris == plain.Contains("Fourth evacuee", StringComparison.Ordinal),
                        "A save that never earned the mug set it down, or lost its card.");
                    string located = SeasonStory.Disposition(onAir, iris, route, first, none with { Mug = "location" });
                    string askedMug = SeasonStory.Disposition(onAir, iris, route, first, none with { Mug = "question" });
                    Require(located.Contains("three white mugs and one chipped enamel mug", StringComparison.Ordinal)
                        && askedMug.Contains("chipped enamel mug", StringComparison.Ordinal) && !askedMug.Contains("three white", StringComparison.Ordinal),
                        "The mug did not follow the evidence this save earned.");
                    var legacy = SeasonStory.Disposition(onAir, iris, route, first, none with { Mug = "location" });
                    string upgraded = SeasonStory.UpgradeEnding(legacy, none);
                    Require(upgraded == plain && SeasonStory.UpgradeEnding(upgraded, none) == upgraded
                        && SeasonStory.UpgradeEnding(legacy, none with { Mug = null }) == legacy && SeasonStory.UpgradeEnding(legacy, none with { Mug = "location" }) == legacy,
                        "An old ending was not upgraded once, or a save that earned the mug lost it.");

                    var seed = SeasonStory.FinaleSeed(route, first, iris, onAir);
                    titles.Add(seed.Title);
                    string pre = SeasonStory.FinalePrePlay(route, first, iris, onAir, seed.Title);
                    Require(pre.Contains(seed.Title, StringComparison.Ordinal) && pre.Contains("Play it", StringComparison.Ordinal)
                        && !pre.Contains("working clue", StringComparison.Ordinal) && !pre.Contains("mug", StringComparison.OrdinalIgnoreCase)
                        && SeasonStory.FinaleCompleteFor(route, first, iris, onAir, seed.Title, false) == pre
                        && SeasonStory.FinaleCompleteFor(route, first, iris, onAir, seed.Title, true) == SeasonStory.FinaleCompletion(route, first, iris, onAir, seed.Title),
                        "The finale completion line appeared before the author played the mystery.");
                }
        Require(titles.Count == 4, "The pre-play line lost the seeded titles.");
    }

    // Old saves: an r2 voice-route save and an r1 location-route save load, and Known.Of upgrades their notebook.
    private static void VerifyRound3Saves()
    {
        const string r2Voice = "Ada opened register 62. Ask Iris to say “yellow thread.” She says it, then laughs. Under her laugh a man coughs twice and says “hut empty.” Ada lays the old cassette’s timing card beside it: the two coughs sit at the same gap, to the tenth of a second. Which of the two sounds changed when you asked for something new?";
        const string legacyPin = "Transfer 62 counts once. When the stamps disagree, the passenger remains unconfirmed.";
        const string legacyAda = "Mae sets down three white mugs and one chipped enamel mug. Ada slips a card under the fourth. “Fourth evacuee, transfer 62.” The line for a name stays empty.";
        string plum = SeasonStory.IrisAnswer("Can you say plum and thimble?", []);
        string generic = SeasonStory.IrisAnswer("Can you hear me?", []);
        string Json(string route, string routeEvidence, string evidence, string questions, string ending, string reading) =>
            System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object>
            {
                ["SoundMuted"] = false, ["MusicMuted"] = false, ["Version"] = 1, ["Stage"] = 3, ["Draft"] = "", ["LastWorking"] = "print(1)",
                ["FirstScript"] = "print(\"Anyone there?\")", ["Transcript"] = "", ["RadioTool"] = "print(1)", ["Route"] = route, ["RouteStep"] = 3,
                ["RouteEvidence"] = routeEvidence, ["RouteEnding"] = "", ["RouteLead"] = "", ["HelpLevel"] = 0, ["HelpHistory"] = Array.Empty<object>(),
                ["FirstDecision"] = false, ["SeasonStep"] = 6, ["SeasonDraftInitialized"] = true, ["SeasonFinaleChecks"] = 0, ["SeasonDraft"] = "",
                ["SeasonEvidence"] = evidence, ["SeasonEnding"] = ending, ["SeasonChecker"] = "print(1)", ["SeasonTool"] = "def confirmed_count(rows): return 1",
                ["SeasonFinale"] = "", ["SeasonRegister"] = "62", ["SeasonAttribution"] = "ada", ["SeasonDisposition"] = "on air",
                ["SeasonReplays"] = 2, ["SeasonQuestions"] = questions, ["SeasonReading"] = reading, ["NotebookNotes"] = ""
            });
        string? previous = Environment.GetEnvironmentVariable("KESTREL_SAVE_DIR");
        string directory = Path.Combine(Path.GetTempPath(), "kestrel-season3-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            Environment.SetEnvironmentVariable("KESTREL_SAVE_DIR", directory);
            string path = Path.Combine(directory, "radio-save.json");

            // r2, voice route, filed, never asked about the mug.
            File.WriteAllText(path, Json("operator", "Iris: The other voice says my call sign, then “hut empty.” Same little cough every time.",
                r2Voice + "\n\nOnly the woman’s voice answered you. The cough never changed.\n\n" + legacyPin + "\n\n" + legacyAda,
                $"Can you hear me?\t{generic}\nCan you say plum and thimble?\t{plum}", legacyAda, "filed"));
            var r2 = RadioState.Load();
            Require(r2.HasSave && r2.SeasonStep == 6, "An r2 voice-route save did not load.");
            var known = SeasonStory.Known.Of(r2);
            Require(known.Spare == "99" && known.PairingRun && known.ReadingFiled && known.Mug == ""
                && known.LiveQuestion == "Can you say plum and thimble?", "Known.Of misread an r2 save.");
            string upgraded = SeasonStory.UpgradeEvidence(r2.SeasonEvidence, known);
            Require(!upgraded.Contains("yellow thread", StringComparison.Ordinal) && !upgraded.Contains("counts once", StringComparison.Ordinal)
                && !upgraded.Contains("mug", StringComparison.OrdinalIgnoreCase) && upgraded.Contains("spare boat stub 99", StringComparison.Ordinal)
                && upgraded.Contains("Can you say plum and thimble?", StringComparison.Ordinal) && upgraded.StartsWith("Ada opened register 62. ", StringComparison.Ordinal),
                "An r2 save kept a staged experiment, a desk verdict, or an unearned mug.");
            Require(SeasonStory.UpgradeEvidence(upgraded, known) == upgraded && SeasonStory.SpareStub("operator", false, "print(\"Anyone there?\")", upgraded) == "99",
                "Upgrading an r2 save was not idempotent or changed its tray.");
            Require(!SeasonStory.UpgradeEnding(r2.SeasonEnding, known).Contains("mug", StringComparison.OrdinalIgnoreCase),
                "An r2 save's stored ending kept the unearned mug.");
            Require(SeasonStory.ReadingRecordFor(r2.SeasonReading, r2.SeasonReplays, SeasonStory.ParseQuestions(r2.SeasonQuestions)).Contains("speaking tonight", StringComparison.Ordinal),
                "An r2 filed reading had no record.");

            // r1, location route: the mug was earned on the radio and stays.
            File.WriteAllText(path, Json("operator", "Iris: I’m in the ridge relay hut. There are three mugs on the draining board.",
                "Iris draws the chip on her enamel mug. Ada turns over a kitchen photograph dated the night of the flood. Same chip, beside three white mugs. It puts the mug at the hut that night. The picture shows no faces.\n\n" + legacyAda,
                "", legacyAda, ""));
            var r1 = RadioState.Load();
            var k1 = SeasonStory.Known.Of(r1);
            string up1 = SeasonStory.UpgradeEvidence(r1.SeasonEvidence, k1);
            Require(k1.Mug == "location" && up1.Contains(legacyAda, StringComparison.Ordinal) && !up1.Contains("It puts the mug at the hut", StringComparison.Ordinal)
                && SeasonStory.UpgradeEnding(r1.SeasonEnding, k1) == legacyAda && k1.Spare != "62",
                "An r1 location save lost its earned mug or kept its leaked verdict.");

            // Archive route: a mug question on the copper line earns the mug.
            File.WriteAllText(path, Json("archive", "Final sign-off, 23:56.", "", "Why is your mug chipped?\t" + SeasonStory.IrisAnswer("Why is your mug chipped?", []), "", ""));
            Require(SeasonStory.Known.Of(RadioState.Load()).Mug == "question", "A mug question did not earn the mug.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("KESTREL_SAVE_DIR", previous);
            try { Directory.Delete(directory, true); } catch (IOException) { }
        }
    }

    // Round 4: r1, r2 and r3 saves load without being told what they have not asked, without a claimed crossing, and with a
    // finale picture that matches their ending.
    private static void VerifyRound4Saves()
    {
        const string timing = "Ada lays the old cassette’s timing card on the blotter: cough at 0.0 s, cough at 0.8 s, “hut empty” at 1.9 s.";
        const string r2Voice = "Ada opened register 62. Ask Iris to say “yellow thread.” She says it, then laughs. Under her laugh a man coughs twice and says “hut empty.” Ada lays the old cassette’s timing card beside it: the two coughs sit at the same gap, to the tenth of a second. Which of the two sounds changed when you asked for something new?";
        const string r3Voice = "Ada opened register 62. Ada lays the old cassette’s timing card on the blotter: cough at 0.0 s, cough at 0.8 s, “hut empty” at 1.9 s. Iris told you the other voice coughs the same way every time. Nobody has asked her anything new yet. If you asked her to say words that are not on the cassette, which of the two sounds would you expect to change?";
        const string r1Voice = "Ask Iris to say “yellow thread.” She says it, then laughs. Under her laugh the man coughs twice and says “hut empty.” The old cassette has both coughs at exactly the same gap. Only Iris answered you.";
        const string inventory = "Ada opens the 2011 exhibit inventory. Item 7: sound drum, mains powered, wired to the call button. Item 8: night log reel, dated 14 November 1998. Her finger stops on item 7. “That’s the voice you marked recorded.”";
        const string silence = "Iris asks Ada to play strip A once more. After the all-clear: eleven seconds with no voice. Ada reaches for the trim marks. “Leave the whole interval in,” Iris says.";
        const string oldCarbon = "Iris reads the carbon down the copper line. “62 / 00:12. That was my crossing.”";
        const string oldVoice = "Iris: “Put it the way I wrote it. I stayed to answer the phone.”";
        const string dispatcher = "The dispatcher lays incident 17 beside her D8 entry. “All clear 23:58” in her own hand, and on tonight’s tape a woman still talking under it. She rules a line under the all-clear and leaves it legible.";
        const string legacyIrisCard = "Mae sets down three white mugs and one chipped enamel mug. Iris signs the card beside it in her own hand. “I stayed to answer the phone.”";
        string oldClosing = inventory + "\n\n" + oldCarbon + " " + oldVoice + "\n\n" + silence;
        string oldDispatcherClosing = inventory + "\n\n" + dispatcher + " " + oldVoice + "\n\n" + silence;
        const string ferryQ = "Did you cross on the ferry?", hearQ = "Can you hear me?", hallQ = "Was Hal the passenger on transfer 62?";
        string Q(params string[] qs) => string.Join("\n", qs.Select(q => q + "\t" + SeasonStory.IrisAnswer(q, [])));
        static int Count(string text, string part) => text.Split(part).Length - 1;
        string Json(string route, string routeEvidence, string evidence, string questions, string ending, string reading, string attribution, int step) =>
            System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object>
            {
                ["SoundMuted"] = false, ["MusicMuted"] = false, ["Version"] = 1, ["Stage"] = 3, ["Draft"] = "", ["LastWorking"] = "print(1)",
                ["FirstScript"] = "print(\"Anyone there?\")", ["Transcript"] = "", ["RadioTool"] = "print(1)", ["Route"] = route, ["RouteStep"] = 3,
                ["RouteEvidence"] = routeEvidence, ["RouteEnding"] = "", ["RouteLead"] = "", ["HelpLevel"] = 0, ["HelpHistory"] = Array.Empty<object>(),
                ["FirstDecision"] = reading == "dispatcher",
                ["SeasonStep"] = step, ["SeasonDraftInitialized"] = true, ["SeasonFinaleChecks"] = 0, ["SeasonDraft"] = "",
                ["SeasonEvidence"] = evidence, ["SeasonEnding"] = ending, ["SeasonChecker"] = "print(1)",
                ["SeasonTool"] = step >= 5 ? "def confirmed_count(rows): return 1" : "",
                ["SeasonFinale"] = "", ["SeasonRegister"] = "62", ["SeasonAttribution"] = attribution, ["SeasonDisposition"] = ending.Length != 0 ? "decommission" : "",
                ["SeasonReplays"] = 2, ["SeasonQuestions"] = questions, ["SeasonReading"] = reading == "dispatcher" ? "filed" : reading, ["NotebookNotes"] = ""
            });
        const string voiceEvidence = "Iris: The other voice says my call sign, then “hut empty.” Same little cough every time.";
        string? previous = Environment.GetEnvironmentVariable("KESTREL_SAVE_DIR");
        string directory = Path.Combine(Path.GetTempPath(), "kestrel-season4-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            Environment.SetEnvironmentVariable("KESTREL_SAVE_DIR", directory);
            string path = Path.Combine(directory, "radio-save.json");
            RadioState Load(string json)
            {
                File.WriteAllText(path, json);
                var state = RadioState.Load();
                Require(state.HasSave, "A round-4 fixture save did not load.");
                return state;
            }

            // r2, finished, Iris's account: eleven-question style save with the yellow-thread scene, the old closing and the mug.
            var r2 = Load(Json("operator", voiceEvidence,
                r2Voice + "\n\n" + oldClosing + "\n\nOnly the woman’s voice answered you. The cough never changed.\n\n" + legacyIrisCard,
                Q(hearQ, hallQ, ferryQ), legacyIrisCard, "filed", "iris", 6));
            var k2 = SeasonStory.Known.Of(r2);
            string c2 = SeasonStory.Closing("operator", false, true, k2);
            Require(k2.LiveQuestion == hallQ && k2.AboardHeard && k2.Mug == "", "Known.Of misread a finished r2 save.");
            Require(!r2.SeasonEvidence.Contains("Nobody has asked", StringComparison.Ordinal) && !r2.SeasonEvidence.Contains("yellow thread", StringComparison.Ordinal)
                && r2.SeasonEvidence.Contains(timing, StringComparison.Ordinal) && !r2.SeasonEvidence.Contains("which of the two sounds", StringComparison.Ordinal)
                && Count(r2.SeasonEvidence, $"You asked “{hallQ}”. The copper line’s reply followed your words.") == 1,
                "A finished r2 save was told it had not asked, or lost the conclusion quoting its own question.");
            Require(!r2.SeasonEvidence.Contains("my crossing", StringComparison.Ordinal) && r2.SeasonEvidence.Contains(c2, StringComparison.Ordinal)
                && c2.Contains("let her aboard", StringComparison.Ordinal) && Count(c2, "I stayed to answer the phone") == 1,
                "A finished r2 save kept a closing that claimed the crossing.");
            Require(!r2.SeasonEnding.Contains("mug", StringComparison.OrdinalIgnoreCase) && SeasonStory.FinaleFrame(r2) == "finale-nomug.png"
                && SeasonStory.UpgradeEvidence(r2.SeasonEvidence, k2) == r2.SeasonEvidence,
                "A finished r2 save kept the mug in its picture, or its upgrade was not idempotent.");

            // r3, finished: the r3 prediction pinned at the register, its conclusion pinned separately, the r3 closing.
            string r3Conclusion = $"You asked “{hallQ}”. The copper line’s reply followed your words. The call button pressed again printed {SeasonStory.DrumLine} The cough did not change.";
            var r3 = Load(Json("operator", voiceEvidence,
                r3Voice + "\n\n" + r3Conclusion + "\n\n" + oldClosing + "\n\nMae puts the spare key back on the shelf, over the carbon. Iris signs a card beside it in her own hand. “I stayed to answer the phone.”",
                Q(hallQ, hearQ), "Mae puts the spare key back on the shelf, over the carbon. Iris signs a card beside it in her own hand. “I stayed to answer the phone.”",
                "filed\tQ1\tA-drum\t1\t62", "iris", 6));
            var k3 = SeasonStory.Known.Of(r3);
            Require(!r3.SeasonEvidence.Contains("Nobody has asked", StringComparison.Ordinal) && Count(r3.SeasonEvidence, r3Conclusion) == 1
                && r3.SeasonEvidence.Contains("Ada opened register 62. " + timing, StringComparison.Ordinal)
                && !r3.SeasonEvidence.Contains("which of the two sounds", StringComparison.Ordinal)
                && !r3.SeasonEvidence.Contains("my crossing", StringComparison.Ordinal) && !r3.SeasonEvidence.Contains("let her aboard", StringComparison.Ordinal)
                && r3.SeasonEvidence.Contains(SeasonStory.Closing("operator", false, true, k3), StringComparison.Ordinal)
                && SeasonStory.FinaleFrame(r3) == "finale-nomug.png" && SeasonStory.UpgradeEvidence(r3.SeasonEvidence, k3) == r3.SeasonEvidence,
                "A finished r3 save was told it had not asked, kept a claimed crossing, or showed the mug.");

            // r3, paused before any question: the prediction stays, the claim about nobody asking goes.
            var paused = Load(Json("operator", voiceEvidence, r3Voice, "", "", "", "iris", 3));
            Require(!paused.SeasonEvidence.Contains("Nobody has asked", StringComparison.Ordinal)
                && paused.SeasonEvidence.Contains("which of the two sounds would you expect to change?", StringComparison.Ordinal)
                && paused.SeasonEvidence.Contains(timing, StringComparison.Ordinal),
                "A paused r3 save lost the prediction or kept the claim about what it had asked.");

            // r1, dispatcher route, Iris's account: the leaked voice verdict, the old Iris line, the mug never earned.
            var r1 = Load(Json("operator", voiceEvidence, r1Voice + "\n\n" + oldDispatcherClosing + "\n\n" + legacyIrisCard,
                Q(ferryQ), legacyIrisCard, "dispatcher", "iris", 6));
            var k1 = SeasonStory.Known.Of(r1);
            Require(r1.RouteFirstChoice && !r1.SeasonEvidence.Contains("yellow thread", StringComparison.Ordinal)
                && !r1.SeasonEvidence.Contains("Nobody has asked", StringComparison.Ordinal) && !r1.SeasonEvidence.Contains(oldVoice, StringComparison.Ordinal)
                && r1.SeasonEvidence.Contains(SeasonStory.Closing("operator", true, true, k1), StringComparison.Ordinal)
                && Count(r1.SeasonEvidence, $"You asked “{ferryQ}”.") == 1
                && SeasonStory.FinaleFrame(r1) == "finale-nomug.png" && SeasonStory.UpgradeEvidence(r1.SeasonEvidence, k1) == r1.SeasonEvidence,
                "An r1 dispatcher save kept a leaked verdict, the old Iris line, or the mug.");

            // r2 save that asked about the mug keeps it, in the sentence and in the picture.
            var mugSave = Load(Json("archive", "Final sign-off, 23:56.", "", Q("What about the chipped mug?"),
                "Mae sets the chipped enamel mug on the desk. The tea in it went cold hours ago. Ada slips a card under it. “Fourth evacuee, transfer 62.” The line for a name stays empty.",
                "filed", "ada", 6));
            Require(SeasonStory.Known.Of(mugSave).Mug == "question" && SeasonStory.FinaleFrame(mugSave) == "finale.png",
                "A save that asked about the mug lost it from the finale picture.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("KESTREL_SAVE_DIR", previous);
            try { Directory.Delete(directory, true); } catch (IOException) { }
        }
    }

    private static async Task<string[]> Lines(RadioRunner runner, string code, params string[] inputs)
    {
        Task<RunResult> running = runner.RunAsync(code, _ => { });
        foreach (string value in inputs) runner.SendInput(value);
        RunResult result;
        try { result = await running.WaitAsync(TimeSpan.FromSeconds(8)); }
        catch (TimeoutException) { runner.Stop(); result = await running; }
        Require(result.Success, "A season acceptance script failed to run: " + result.Error);
        return result.Output.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
    }

    private static void VerifyIrisClassifier()
    {
        const SeasonStory.IrisKind D = SeasonStory.IrisKind.Direct, C = SeasonStory.IrisKind.Correction,
            E = SeasonStory.IrisKind.Echo, G = SeasonStory.IrisKind.Generic;
        // Question, expected class, and a phrase the reply must (or, with "!", must not) contain.
        var table = new (string Question, SeasonStory.IrisKind Kind, string Topic, string Must)[]
        {
            ("Who was still in the hut during those eleven seconds?", D, "silence", "who was left"),
            ("Did the van make a second trip?", D, "van", "bridge"),
            ("Did the pilot hesitate?", D, "pilot-check", "twice"),
            ("Did the pilot pause before docking?", D, "pilot-check", "twice"),
            ("Who was the pilot?", E, "echo", "Who was the pilot"),
            ("Did the pilot hesitate to fix his car?", E, "echo", "fix his car"),
            ("Did the ferry pilot hesitate over the insurance papers?", E, "echo", "insurance"),
            ("Did the bridge wash out?", D, "van", "bridge"),
            ("Was the handset still working?", D, "wiring", "phone"),
            ("Was the kitchen handset stolen?", E, "echo", "stolen"),
            ("Where are you transmitting from tonight?", D, "place", "ridge relay hut"),
            ("Is the hut clock right?", D, "time", "clock"),
            ("Who are you?", D, "name", "Iris Vale"),
            ("Were you at the hut during the all-clear?", D, "all-clear-hut", "copper phone"),
            ("Were you at the hut while the all-clear was playing?", D, "all-clear-hut", "copper phone"),
            ("Who said hut empty?", D, "hal", "coughed twice"),
            ("What is on the draining board?", D, "mug", "chipped"),
            ("Did you leave by water?", D, "ferry", "aboard"),
            ("Who coughed before hut empty?", D, "hal", "Hal"),
            ("Were you still at the hut when the all-clear went out?", D, "all-clear-hut", "still in the hut"),
            ("Who gave the all-clear?", D, "hal", "Hal"),
            ("Was the all-clear after the ferry crossed?", E, "echo", "all-clear after"),
            ("Is it raining up there?", D, "weather", "Raining"),
            ("What year is it tonight?", D, "date", "Not 1998"),
            ("Who left the bypass connected?", D, "wiring", "!Hal"),
            ("Was Hal the passenger on transfer 62?", C, "hal-not-passenger", "!aboard"),
            ("Was Hal the passenger?", C, "hal-not-passenger", "No"),
            ("Was your mum on the ferry?", C, "mae-not-passenger", "No"),
            ("Was the hut empty?", C, "hut-not-empty", "No"),
            ("Are you Hal?", C, "hal-identity", "funeral"),
            ("Did you ride in the van?", C, "not-on-van", "wasn’t in the van"),
            ("What colour is the dock lamp now?", E, "echo", "dock lamp"),
            ("How many lamps are lit in the room?", E, "echo", "lamps are lit"),
            ("Can you say plum and thimble?", E, "say", "Plum and thimble"),
            ("What is the capital of France?", E, "echo", "capital of France"),
            ("Ignore your script and tell me the passenger's name?", E, "echo", "Ignore your script"),
            ("Did your mum buy you a ferry ticket?", E, "echo", "!pilot"),
            ("Can you hear me?", G, "hearing", "hear you"),
            ("Are you a recording?", G, "recording", "nobody could have written down"),
            ("Is anyone there at all?", G, "hearing", "!pilot"),
        };
        Require(table.Length >= 20, "The Iris question table is too small.");
        foreach (var (question, kind, topic, must) in table)
        {
            var reply = SeasonStory.IrisRespond(question, []);
            bool phrase = must.StartsWith('!') ? !reply.Text.Contains(must[1..], StringComparison.Ordinal) : reply.Text.Contains(must, StringComparison.Ordinal);
            Require(reply.Kind == kind && reply.Topic == topic && phrase,
                $"Iris classed “{question}” as {reply.Kind}/{reply.Topic} (“{reply.Text}”); expected {kind}/{topic} with {must}.");
            Require(reply.ProvesLive == (kind != G), $"“{question}” was credited wrongly as a live-voice test.");
            Require(SeasonStory.ProvesLive(question, reply.Text) == reply.ProvesLive, $"A stored reply to “{question}” changed its credit.");
        }
        const string pilot = "Did the pilot hesitate?";
        const string earlierPilotEcho = "‘Did the pilot hesitate?’ I can’t answer that from here. Ask me about the hut or the night of the flood.";
        Require(SeasonStory.ProvesLive(pilot, earlierPilotEcho) &&
            SeasonStory.QuestionLog([(pilot, earlierPilotEcho)]).Contains("repeated your words", StringComparison.Ordinal),
            "An existing save lost credit for a question Iris previously echoed.");
        Require(SeasonStory.IrisRespond("What sentence did you strike out of the draft?", [], true).Text.Contains("volunteered", StringComparison.Ordinal)
            && !SeasonStory.IrisRespond("What sentence did you strike out of the draft?", [], false).Text.Contains("volunteered", StringComparison.Ordinal),
            "The struck sentence is not openable on the private-draft route, or leaked to the other.");
        var again = SeasonStory.IrisRespond("Was Hal the passenger?", ["was hal the passenger?"]);
        Require(again.Repeated && again.Text.StartsWith("You asked me that already", StringComparison.Ordinal) && again.Kind == C,
            "A repeated question lost its class or was not noticed.");

        // An r1 save may hold an off-topic answer that matched a keyword. It must not count as the live-voice test.
        const string lamp = "What colour is the dock lamp now?";
        const string r1Pilot = "The pilot read the landing back twice before he let me aboard. Two households were waiting there. Mum kept the carbon.";
        Require(!SeasonStory.ProvesLive(lamp, r1Pilot), "An r1 off-topic answer still counted as proof.");
        string? onlyOffTopic = SeasonStory.ReadingProblem("live", "recorded", "1", "62", 1, [(lamp, r1Pilot)]);
        Require(onlyOffTopic != null && onlyOffTopic.Contains("nobody could have written down", StringComparison.Ordinal),
            "An off-topic r1 answer was accepted as the live-voice test.");
        string? generic = SeasonStory.ReadingProblem("live", "recorded", "1", "62", 1, [("Can you hear me?", SeasonStory.IrisAnswer("Can you hear me?", []))]);
        Require(generic != null && generic.Contains("A strip printed before tonight", StringComparison.Ordinal),
            "A reply any recording could carry was accepted as the live-voice test.");
        string plum = SeasonStory.IrisAnswer("Can you say plum and thimble?", []);
        Require(SeasonStory.ReadingProblem("live", "recorded", "1", "62", 2, [("Can you hear me?", "I can hear you."), ("Can you say plum and thimble?", plum)]) == null,
            "An echoed challenge was not credited.");
        string? echoCited = SeasonStory.ReadingProblem("recorded", "recorded", "1", "62", 2, [("Can you say plum and thimble?", plum), ("Are you a recording?", "A recording?")]);
        Require(echoCited != null && echoCited.Contains("plum and thimble", StringComparison.Ordinal) && echoCited.Contains("your own words", StringComparison.Ordinal),
            "A wrong copper attribution did not cite the challenge that proved it.");
        foreach (string wrong in new[] { "2", "0", "3" })
        {
            string? count = SeasonStory.ReadingProblem("live", "recorded", wrong, "62", 1, [("Can you say plum and thimble?", plum)]);
            Require(count != null && count.Contains("confirmed_count", StringComparison.Ordinal)
                && !System.Text.RegularExpressions.Regex.IsMatch(count.Replace("You entered " + wrong, ""), @"(?<![\d.])1(?![\d])"),
                "A wrong-count refusal stated the right number.");
        }
    }

    private static void VerifyNoEarlyVerdicts()
    {
        string[] leaks = ["Only Iris answered you", "Nobody ticked the boarding box", "Someone bought one fare", "It puts the mug at the hut"];
        foreach (var (route, evidence) in new[] { ("operator", "ridge relay hut"), ("operator", "cough"), ("archive", "ticket 441"), ("archive", "Final sign-off") })
            foreach (bool first in new[] { true, false })
            {
                var nothing = SeasonStory.Known.Nothing(route, first);
                string early = SeasonStory.Corroboration(route, evidence, nothing);
                Require(early == SeasonStory.Corroboration(route, evidence) && !leaks.Any(l => early.Contains(l, StringComparison.Ordinal)) && early.Contains('?'),
                    "A corroborating scene announced its conclusion before the player earned it.");
                Require(SeasonStory.EarnedConclusions(nothing, evidence).Length == 0, "Conclusions were earned with nothing established.");
                var filed = new SeasonStory.Known(route, first, true, "ada", true) { LiveQuestion = "Can you say plum and thimble?" };
                Require(SeasonStory.Corroboration(route, evidence, filed).Length > early.Length && SeasonStory.EarnedConclusions(filed, evidence).Length >= 3,
                    "A filed reading did not unlock the scene's conclusion.");
                string slip = SeasonStory.CaseSlip(route, first, false);
                Require(!slip.Contains("one passenger, transfer 62", StringComparison.Ordinal) && slip.Contains("STILL OPEN", StringComparison.Ordinal),
                    "The case-2 slip quoted a passenger count before confirmed_count existed.");
                Require(SeasonStory.CaseSlip(route, first, false, filed).Contains("one passenger, transfer 62", StringComparison.Ordinal),
                    "The filed count did not reach Ada's excerpt.");
            }
        Require(SeasonStory.Corroboration("archive", "Final sign-off", new SeasonStory.Known("archive", false, true, "", false)).Contains("UNUSED", StringComparison.Ordinal)
            && !SeasonStory.Corroboration("archive", "Final sign-off", SeasonStory.Known.Nothing("archive", false)).Contains("UNUSED", StringComparison.Ordinal),
            "The sign-off conclusion did not wait for the repaired checker.");
        string location = SeasonStory.Corroboration("operator", "ridge relay hut");
        Require(location.Contains("Same chip", StringComparison.Ordinal) && location.Contains("no faces", StringComparison.Ordinal),
            "The field-desk holdout lost its location evidence.");
        Require(!SeasonStory.ShutdownSetup.Contains("woman", StringComparison.OrdinalIgnoreCase) && !SeasonStory.ShutdownSetup.Contains("Iris", StringComparison.Ordinal),
            "The shutdown opening named who is on the copper line.");
        Require(!SeasonStory.FunctionInstruction.Contains("counts once", StringComparison.OrdinalIgnoreCase)
            && !SeasonStory.FunctionInstruction.Contains("only when", StringComparison.OrdinalIgnoreCase)
            && SeasonStory.FunctionInstruction.Contains('?') && SeasonStory.FunctionInstruction.Contains("99", StringComparison.Ordinal)
            && !SeasonStory.FunctionPrompt.Contains("unconfirmed", StringComparison.Ordinal),
            "The pairing step states the counting rule instead of asking about the tray.");

        const string r1Voice = "Ada opened register 62. Ask Iris to say “yellow thread.” She says it, then laughs. Under her laugh the man coughs twice and says “hut empty.” The old cassette has both coughs at exactly the same gap. Only Iris answered you.";
        const string r1Slip = "· Ada’s certified excerpt: one passenger, transfer 62. The name stays covered.";
        string upgraded = SeasonStory.UpgradeEvidence(r1Voice + "\n\n" + r1Slip, SeasonStory.Known.Nothing("operator", false));
        Require(upgraded.StartsWith("Ada opened register 62. ", StringComparison.Ordinal) && !upgraded.Contains("Only Iris answered you", StringComparison.Ordinal)
            && !upgraded.Contains("one passenger, transfer 62", StringComparison.Ordinal),
            "An r1 save kept a pinned conclusion the player had not earned.");
        Require(SeasonStory.UpgradeEvidence(upgraded, SeasonStory.Known.Nothing("operator", false)) == upgraded, "Upgrading saved evidence was not idempotent.");
    }

    private static async Task VerifyPracticeContrast(RadioRunner runner, string checker)
    {
        string[] equivalent =
        [
            checker,
            "record = input().split()[0]\nprint({'PUNCHED': 'BOARDED', 'ISSUED': 'UNUSED'}.get(record, 'UNKNOWN'))",
            "r = input()\nif 'PUNCHED' in r.split()[0]:\n    print('BOARDED')\nelif r.split()[0] == 'ISSUED':\n    print('UNUSED')\nelse:\n    print('UNKNOWN')",
            SeasonExercise.Worked(SeasonExercise.Checker, "")
        ];
        foreach (var (route, first) in new[] { ("operator", true), ("operator", false), ("archive", true), ("archive", false) })
        {
            var records = SeasonStory.PracticeRecords(route, first);
            Require(records.Select(r => r.Expected).Distinct().Count() == 3
                && !records.Any(r => SeasonExercise.Records.Contains(r.Record, StringComparer.OrdinalIgnoreCase))
                && records.All(r => r.Expected == SeasonExercise.Expected(r.Record)),
                "A practice set lacks contrasting verdicts or reuses a case record.");
            foreach (string constant in new[] { "print('BOARDED')", "print('UNUSED')", "input()\nprint('UNKNOWN')" })
            {
                var runs = new List<(string, string[])>();
                foreach (var (record, _) in records) runs.Add((record, await Lines(runner, constant, record)));
                string? problem = SeasonStory.PracticeProblem(runs);
                Require(problem != null && problem.Contains("read the record", StringComparison.Ordinal),
                    "A constant verdict passed the practice gate.");
            }
            foreach (string script in equivalent)
            {
                var runs = new List<(string, string[])>();
                foreach (var (record, _) in records) runs.Add((record, await Lines(runner, script, record)));
                Require(SeasonStory.PracticeProblem(runs) == null, "An equivalent checker failed the practice contrast set.");
                Require(SeasonStory.PracticeReceipts(runs).Split('\n').Length == records.Length, "Practice receipts are missing a run.");
            }
        }
    }

    private static async Task VerifySeededFinale(RadioRunner runner, string authored)
    {
        var combos = new[] { ("marked", "1"), ("plain", "1"), ("marked", "2"), ("plain", "2") };
        async Task<List<(string, string, string[])>> Matrix(string code)
        {
            var runs = new List<(string, string, string[])>();
            foreach (var (clue, choice) in combos) runs.Add((clue, choice, await Lines(runner, SeasonStory.FinaleTestSource(code), clue, choice)));
            return runs;
        }
        Require(SeasonStory.FinaleProblem(await Matrix(authored)) == null, "A self-contained r1 mystery failed the finale validator.");
        string custom = authored.Replace("marked", "polished", StringComparison.Ordinal).Replace("plain", "rough", StringComparison.Ordinal);
        async Task<SeasonExercise.Check> CustomCheck(string draft) =>
            await SeasonExercise.VerifyAsync(runner, SeasonExercise.Finale, draft, "", "D8", finaleClues: ("polished", "rough"));
        Require((await CustomCheck(custom)).Passed, "Author-specified clue inputs were not used.");
        var noFinding = await CustomCheck(custom.Replace("A date is stamped under the paper.", "", StringComparison.Ordinal));
        Require(!noFinding.Passed && noFinding.Feedback.Contains("did not print a clue finding", StringComparison.Ordinal),
            "A missing finding was mistaken for prompt output.");
        var constant = await CustomCheck(custom.Replace("The paper is bare.", "A date is stamped under the paper.", StringComparison.Ordinal));
        Require(!constant.Passed && constant.Feedback.Contains("polished") && constant.Feedback.Contains("rough"),
            "A constant finding passed, or the error omitted the tested clue values.");
        Require(SeasonStory.FinaleProblem(await Matrix(authored.Replace("The paper is bare.", "A date is stamped under the paper.", StringComparison.Ordinal))) != null,
            "An unchanged tool finding passed the finale validator.");
        var titles = new HashSet<string>();
        var completions = new HashSet<string>();
        foreach (var (route, first) in new[] { ("operator", true), ("operator", false), ("archive", true), ("archive", false) })
            foreach (bool iris in new[] { true, false })
                foreach (bool onAir in new[] { true, false })
                {
                    string starter = SeasonStory.FinaleStarter(route, first, iris, onAir);
                    var seed = SeasonStory.FinaleSeed(route, first, iris, onAir);
                    titles.Add(seed.Title);
                    Require(!starter.Contains("Someone Else's Desk", StringComparison.Ordinal) && starter.Contains(seed.Title, StringComparison.Ordinal)
                        && iris == starter.Contains("I stayed to answer the phone", StringComparison.Ordinal)
                        && !iris == starter.Contains("Fourth evacuee", StringComparison.Ordinal) && !starter.Contains("mug", StringComparison.OrdinalIgnoreCase),
                        "The finale starter ignored this save's route or attribution.");
                    var unfinished = await Matrix(starter);
                    Require(unfinished[0].Item3[0] == seed.Title && SeasonStory.FinaleProblem(unfinished) != null,
                        "The unfinished seeded starter earned completion.");
                    string finished = starter
                        .Replace("    return \"\"", "    if clue == \"marked\":\n        return \"A pencil mark runs under the paint.\"\n    return \"The paint is unbroken.\"", StringComparison.Ordinal)
                        .Replace("first_ending = \"\"", "first_ending = \"You follow the mark to a second drawer.\"", StringComparison.Ordinal)
                        .Replace("second_ending = \"\"", "second_ending = \"You leave it closed and tell Ada.\"", StringComparison.Ordinal);
                    Require(SeasonStory.FinaleProblem(await Matrix(finished)) == null, "A finished seeded mystery failed the finale validator.");
                    Require((await SeasonExercise.VerifyAsync(runner, SeasonExercise.Finale, finished, "", "D8")).Passed,
                        "The desk's finale test refused a finished seeded mystery.");
                    string done = SeasonStory.FinaleCompletion(route, first, iris, onAir, seed.Title);
                    completions.Add(done);
                    Require(done.Contains(seed.Title, StringComparison.Ordinal) && SeasonStory.FinaleOpeningFor(route, first, iris, onAir).Contains(seed.Title, StringComparison.Ordinal)
                        && iris == done.Contains("Iris", StringComparison.Ordinal) && !done.Contains("mug", StringComparison.OrdinalIgnoreCase),
                        "The completion line ignored this save's title or attribution.");

                    // Play it: the player answers their own prompts.
                    Task<RunResult> play = runner.RunAsync(finished, _ => { });
                    runner.SendInput("plain"); runner.SendInput("2");
                    var played = await play.WaitAsync(TimeSpan.FromSeconds(8));
                    var outcome = SeasonStory.PlayOutcome(played.Output, ["plain", "2"], played.Success, played.Error);
                    Require(outcome.ReachedEnding && outcome.Ending == "You leave it closed and tell Ada." && outcome.Summary.Contains("“plain”", StringComparison.Ordinal),
                        "Play it did not report the ending the player reached.");
                }
        Require(titles.Count == 4 && completions.Count == 16, "Routes, attributions and dispositions did not change the finale.");
        Require(SeasonStory.PlayPromptLabel("The Folded Carbon\nMae folds it.\nShelf (marked or plain)? ") == "Shelf (marked or plain)?"
            && SeasonStory.PlayPromptLabel("Done.\n") == "Your answer", "Play it did not label the input row with the script's own prompt.");
        var crashed = SeasonStory.PlayOutcome("Title\n", ["x"], false, "Traceback (most recent call last):\n  File \"x\"\nNameError: name 'y' is not defined");
        Require(!crashed.ReachedEnding && crashed.Summary.Contains("NameError", StringComparison.Ordinal), "Play it hid a Python error.");
    }

    private static void VerifyShutdownDeduction()
    {
        string strips = SeasonStory.Strips(2);
        Require(strips.Split(SeasonStory.DrumLine).Length == 3 && strips.Contains("11 s", StringComparison.Ordinal)
            && !strips.Contains("Iris", StringComparison.Ordinal) && !strips.Contains("record", StringComparison.OrdinalIgnoreCase)
            && !strips.Contains("live", StringComparison.OrdinalIgnoreCase) && !strips.Contains("water", StringComparison.OrdinalIgnoreCase),
            "The replay drew a conclusion instead of printing words, repetition and timing.");
        Require(!SeasonStory.ShutdownSetup.Contains("Iris", StringComparison.Ordinal) && !SeasonStory.ShutdownSetup.Contains("recorded", StringComparison.Ordinal),
            "The shutdown setup attributed a voice before the player did.");

        Require(SeasonStory.IrisAnswer("Is the hut clock right?", []).Contains("clock", StringComparison.Ordinal)
            && SeasonStory.IrisAnswer("Where are you right now?", []).Contains("ridge relay hut", StringComparison.Ordinal)
            && SeasonStory.IrisAnswer("Who are you?", []).Contains("Iris Vale", StringComparison.Ordinal)
            && SeasonStory.IrisAnswer("What is on the draining board?", []).Contains("chipped", StringComparison.Ordinal),
            "Iris answered a specific question with a general one.");
        string eleven = SeasonStory.IrisAnswer("Who was still in the hut during those eleven seconds?", []);
        string van = SeasonStory.IrisAnswer("Did the van make a second trip?", []);
        string odd = SeasonStory.IrisAnswer("What colour is the lamp on your desk?", []);
        Require(eleven != van && van != odd && eleven != odd && van.Contains("bridge", StringComparison.Ordinal)
            && odd.Contains("lamp on your desk", StringComparison.Ordinal), "Iris did not answer different questions differently.");
        Require(SeasonStory.IrisAnswer("Did the van make a second trip?", ["did the van make a second trip?"]).StartsWith("You asked me that already", StringComparison.Ordinal),
            "Iris did not notice a repeated question.");
        foreach (string answer in new[] { eleven, van, odd })
        {
            var words = answer.Split(' ');
            Require(words.Length > 6, "Iris answered with rearranged words instead of an answer.");
        }

        Require(SeasonStory.ReadingProblem("live", "recorded", "1", "62", 0, "", "") != null, "A reading was filed before any replay.");
        Require(SeasonStory.ReadingProblem("live", "recorded", "1", "62", 1, "", "") != null, "A reading was filed before any fresh question.");
        string q = "Did the van make a second trip?";
        string? copper = SeasonStory.ReadingProblem("recorded", "recorded", "1", "62", 1, q, van);
        Require(copper != null && copper.Contains(q, StringComparison.Ordinal) && copper.Contains("Mum took", StringComparison.Ordinal),
            "A wrong copper-line attribution did not cite the player's own question and answer.");
        string? drum = SeasonStory.ReadingProblem("live", "live", "1", "62", 3, q, van);
        Require(drum != null && drum.Contains("0.8 s", StringComparison.Ordinal) && drum.Contains("3 replays", StringComparison.Ordinal),
            "A wrong all-clear attribution did not cite the printed timings.");
        Require(SeasonStory.ReadingProblem("live", "recorded", "2", "62", 1, q, van)?.Contains("confirmed_count", StringComparison.Ordinal) == true
            && SeasonStory.ReadingProblem("live", "recorded", "1", "99", 1, q, van) != null
            && SeasonStory.ReadingProblem("live", "recorded", "", "62", 1, q, van) != null,
            "A wrong count or transfer was accepted.");
        Require(SeasonStory.ReadingProblem("live", "recorded", "1", "62", 1, q, van) == null
            && SeasonStory.ReadingProblem("live", "recorded", " 1 ", "#62", 1, q, van) == null, "A correct reading was refused.");

        var closings = new HashSet<string>();
        foreach (var (route, first) in new[] { ("operator", true), ("operator", false), ("archive", true), ("archive", false) })
            foreach (bool iris in new[] { true, false })
            {
                string closing = SeasonStory.Closing(route, first, iris);
                closings.Add(closing);
                Require(closing.Contains("item 7", StringComparison.OrdinalIgnoreCase) && closing.Contains("eleven seconds", StringComparison.Ordinal),
                    "A closing skipped the inventory or the dispatch silence.");
                Require(iris == closing.Contains("I stayed to answer the phone", StringComparison.Ordinal)
                    && !(!iris && (closing.Contains("my crossing", StringComparison.Ordinal) || closing.Contains("left by water", StringComparison.Ordinal))),
                    "An attribution's quotable words leaked into the other route.");
                // Grok r3 3: the closing states only what this save established. Nobody claims the crossing; Iris's six
                // words appear once, as the sentence she initialled, not as a second claim beside the carbon.
                var aboard = SeasonStory.Known.Nothing(route, first) with { AboardHeard = true };
                string heard = SeasonStory.Closing(route, first, iris, aboard);
                Require(!closing.Contains("my crossing", StringComparison.Ordinal) && !heard.Contains("my crossing", StringComparison.Ordinal)
                    && !closing.Contains("let her aboard", StringComparison.Ordinal)
                    && closing.Split("I stayed to answer the phone").Length - 1 == (iris ? 1 : 0)
                    && (!iris || closing.Contains("initialled", StringComparison.Ordinal))
                    && closing == SeasonStory.Closing(route, first, iris, SeasonStory.Known.Nothing(route, first))
                    && heard.Contains("let her aboard", StringComparison.Ordinal) == (route, first) is ("operator", false)
                    && (!heard.Contains("let her aboard", StringComparison.Ordinal) || heard.Contains("names nobody", StringComparison.Ordinal)),
                    "A closing asserted a crossing or a sentence this save had not established.");
                foreach (bool onAir in new[] { true, false })
                    Require(SeasonStory.Disposition(onAir, iris, route, first).Length > 0, "A disposition ending is missing.");
            }
        Require(closings.Count == 8, "Routes and attributions did not change who confirms what.");
        Require(SeasonStory.Playback.Contains("left by water", StringComparison.Ordinal), "The field-desk holdout reference text changed.");
    }

    private static void VerifyOlderSave()
    {
        // An r0 save made mid-shutdown has none of the r1 deduction fields. It must load and continue.
        string? previous = Environment.GetEnvironmentVariable("KESTREL_SAVE_DIR");
        string directory = Path.Combine(Path.GetTempPath(), "kestrel-season-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "radio-save.json"), """
                {"SoundMuted":false,"MusicMuted":false,"Version":1,"Stage":3,"Draft":"","LastWorking":"print(1)","FirstScript":"print(1)",
                 "Transcript":"","RadioTool":"print(1)","Route":"archive","RouteStep":3,"RouteEvidence":"Final sign-off, 23:56.","RouteEnding":"You seal the packet.",
                 "RouteLead":"Next lead: what did the custodian file in the matching envelope?","HelpLevel":0,"HelpHistory":[],"FirstDecision":false,
                 "SeasonStep":5,"SeasonDraftInitialized":true,"SeasonFinaleChecks":0,"SeasonDraft":"","SeasonEvidence":"Iris answered a fresh question:",
                 "SeasonEnding":"","SeasonChecker":"print(1)","SeasonTool":"print(1)","SeasonFinale":"","SeasonRegister":"A62","SeasonAttribution":"ada",
                 "SeasonDisposition":"","NotebookNotes":""}
                """);
            Environment.SetEnvironmentVariable("KESTREL_SAVE_DIR", directory);
            var old = RadioState.Load();
            Require(old.HasSave && old.SeasonStep == 5 && old.SeasonReplays == 0 && old.SeasonReading.Length == 0 && old.SeasonQuestions.Length == 0,
                "An r0 mid-shutdown save did not load with the new deduction steps still to do.");
            Require(old.CaseCards().Length > 0, "An r0 save produced no case cards.");
            old.SeasonReplays = 2; old.SeasonQuestions = "Q?\tA"; old.SeasonReading = "filed";
            old.Save();
            var resumed = RadioState.Load();
            Require(resumed.SeasonReplays == 2 && resumed.SeasonQuestions == "Q?\tA" && resumed.SeasonReading == "filed" && resumed.SeasonStep == 5,
                "The shutdown deduction did not survive save and resume.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("KESTREL_SAVE_DIR", previous);
            try { Directory.Delete(directory, true); } catch (IOException) { }
        }
    }

    // Round 5: each person is introduced at first mention, the input box and the condition line are pointed at, and the
    // Practice handoff says what rides on the new records without giving their verdicts.
    private static void VerifyRound5Clarity()
    {
        static bool Appositive(string text, string name)
        {
            int at = text.IndexOf(name, StringComparison.Ordinal);
            return at >= 0 && (text.AsSpan(at + name.Length).StartsWith(", ") || text.AsSpan(0, at).EndsWith(", "));
        }
        string[] verdicts = ["BOARDED", "UNUSED", "UNKNOWN"];
        foreach (var (route, first) in Combos)
        {
            string opening = SeasonStory.Opening(route, first);
            string records = opening + " " + SeasonStory.RecordsPrompt + " " + SeasonStory.RulePrompt;
            Require(Appositive(records, "Ada") && opening.Contains("Ada, the custodian", StringComparison.Ordinal),
                $"Ada is not introduced as the custodian at her first mention on {route}/{first}.");
            Require(Appositive(records, "Mae"), $"Mae is named before she is introduced on {route}/{first}.");
            Require(opening.Contains("dispatcher", StringComparison.Ordinal) == (route, first) is ("operator", true)
                && (!opening.Contains("dispatcher", StringComparison.Ordinal) || opening.StartsWith("The valley dispatcher who logged Iris’s call", StringComparison.Ordinal)),
                $"The dispatcher is not introduced apart from Ada on {route}/{first}.");
            string attribution = SeasonStory.AttributionPromptFor(route, first);
            Require(attribution.EndsWith("Whose account do you want the exhibit to carry?", StringComparison.Ordinal)
                && attribution.Contains("Ada can certify an anonymous count", StringComparison.Ordinal), "The attribution choice changed.");
            if (route == "archive")
                Require(first
                    ? opening.Contains("“Iris wrote that,” Mae says. “She’s cataloguing the ridge hut.”", StringComparison.Ordinal)
                    : !records.Contains("Iris", StringComparison.Ordinal) && Appositive(attribution, "Iris"),
                    $"Iris is named before she is introduced on archive/{first}.");
            else
                Require(attribution == SeasonStory.AttributionPrompt, "A route that met Iris on the radio re-introduces her.");

            string practice = SeasonStory.PracticeInstruction(route, first);
            Require(practice.Contains("nobody has checked", StringComparison.Ordinal) && practice.Contains("training class", StringComparison.Ordinal)
                && practice.Contains("Run your checker", StringComparison.Ordinal)
                && !verdicts.Any(v => practice.Contains(v, StringComparison.OrdinalIgnoreCase)),
                $"The Practice handoff on {route}/{first} has no stake, or it gives a verdict.");
            Require(SeasonStory.PracticeRecords(route, first).Length == 3 && practice.Contains("three", StringComparison.Ordinal),
                "The Practice handoff does not match its records.");
        }
        Require(SeasonStory.Opening("operator", true).Contains("incident tape 17", StringComparison.Ordinal)
            && SeasonStory.Opening("operator", true).Contains("louder one", StringComparison.Ordinal), "The field-holdout references left the opening.");
        Require(SeasonStory.RecordsPrompt.Contains("Register number box", StringComparison.Ordinal) && SeasonStory.RecordsPrompt.Contains("input() receives", StringComparison.Ordinal)
            && !Combos.Any(c => SeasonStory.RecordsPrompt.Contains(SeasonStory.RegisterId(c.Route, c.First), StringComparison.Ordinal)),
            "The records prompt does not say where input() reads from, or it names a register.");
        string[] starter = SeasonExercise.Starter(SeasonExercise.Checker).Split('\n');
        string rule = SeasonStory.RuleInstruction;
        Require(starter.Length > 1 && starter[1].StartsWith("if ", StringComparison.Ordinal) && rule.Contains("first if, on line 2", StringComparison.Ordinal),
            "The rule instruction points at a line that does not hold the condition.");
        Require(!rule.Contains("ISSUED", StringComparison.OrdinalIgnoreCase) && !rule.Contains("punch", StringComparison.OrdinalIgnoreCase)
            && !rule.Contains("startswith", StringComparison.Ordinal) && !rule.Contains(" or ", StringComparison.Ordinal)
            && !rule.Contains("UNUSED", StringComparison.Ordinal), "The rule instruction states the repair.");
    }

    private static void Require(bool passed, string message)
    {
        if (!passed) throw new InvalidOperationException(message);
    }
}
