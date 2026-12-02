namespace Kestrel;

internal static class FieldDeskCheck
{
    internal static async Task<int> Lifecycle(string path)
    {
        var lines = new List<string>();
        try
        {
            string[] cards = ["The closure plate says 2011.", "The calendar in the night log says 1998."];
            var timer = System.Diagnostics.Stopwatch.StartNew();
            await FieldReference.AnswerAsync(cards, "When did the station close?", CancellationToken.None);
            if (!LocalTutor.HasModelFiles || !LocalTutor.IsWarm) throw new IOException("The local tutor did not report readiness.");
            int process = LocalTutor.WorkerId ?? throw new IOException("Missing active server.");
            using var owned = System.Diagnostics.Process.GetProcessById(process);
            lines.Add($"Cold request {timer.Elapsed.TotalSeconds:F2} seconds, server {process}.");
            timer.Restart();
            await FieldReference.AnswerAsync(cards, "Which year appears in the night log?", CancellationToken.None);
            if (LocalTutor.WorkerId != process) throw new IOException("Server was not reused.");
            lines.Add($"Warm request {timer.Elapsed.TotalSeconds:F2} seconds on same server.");
            using var cancel = new CancellationTokenSource(50);
            try { await FieldReference.AnswerAsync(cards, "What did the plate say?", cancel.Token); throw new IOException("Request ignored cancellation."); }
            catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
            LocalTutor.Shutdown();
            if (!owned.WaitForExit(5000) || LocalTutor.WorkerId != null) throw new IOException("Owned server remained alive.");
            lines.Add("PASS: cancellation stopped the active request and released its server.");
            await LocalTutor.WarmUpAsync(CancellationToken.None);
            if (!LocalTutor.IsWarm) throw new IOException("Background warm-up did not prepare a new server.");
            LocalTutor.Shutdown();
            if (LocalTutor.IsWarm) throw new IOException("The worker still reports ready after shutdown.");
            lines.Add("PASS: background warm-up reached readiness and shutdown cleared it.");
        }
        catch (Exception ex) { lines.Add("FAIL: " + ex.Message); }
        finally { LocalTutor.Shutdown(); File.WriteAllLines(path, lines); }
        return lines[^1].StartsWith("PASS", StringComparison.Ordinal) ? 0 : 1;
    }
    private sealed record OpeningProbe(string Name, string Scene, string Expected, string Source = "",
        string? Question = null, string? ExpectedText = null, string[]? Evidence = null, string? Input = null,
        bool Unsolicited = false);

    internal static async Task<int> Compare(string destination)
    {
        const string contact = "radio.contact", date = "radio.date", gap = "radio.discrepancy";
        const string op = "radio.route.operator", archive = "radio.route.archive";
        const string stale = "previous_request = \"What is today's date?\"\nnext_request = \"Where are you transmitting from?\"\nprint(previous_request)";
        const string mystery = """
            def inspect(clue):
                return "A paper label." if clue == "marked" else "A loose thread."
            print("The Locked Parcel")
            print("The parcel is warm.")
            clue = input("Which object? ")
            print(inspect(clue))
            choice = input("Decision? ")
            print("The parcel stays shut." if choice == "1" else "The sender knocks.")
            """;
        OpeningProbe[] scenarios =
        [
            new("buffered hail", contact, "echo", "print(\"Anyone there?\")"),
            new("lowercase boolean", "relay.not-test", "boolean-case", "print(false)", ExpectedText: "Python is case-sensitive"),
            new("first failed second state", "relay.not-test", "first-failure", "print(False)", ExpectedText: "relay_on = False"),
            new("two relay states", "relay.not-test", "relay", Question: "What should I try next?"),
            new("direct Boolean expression", "relay.not-test", "concept", Question: "Does `not True` need a prior variable?", ExpectedText: "print(not True)"),
            new("negation and assignment", "relay.not-test", "concept", Question: "Does not relay_on change the variable?", ExpectedText: "still holds True"),
            new("combine variables", op, "concept", Question: "Can I combine variables with if?", ExpectedText: "lamp_lit"),
            new("ordinary confusion", op, "operator", Question: "I'm not sure what to change"),
            new("truthy string", "relay.transfer", "concept", Question: "How does a string behave in an if condition?", ExpectedText: "lamp_lit"),
            new("printing arithmetic", "relay.not-test", "concept", Question: "Can I print an arithmetic expression?", ExpectedText: "reading + 1"),
            new("unterminated string", contact, "syntax", "print(\"Kestrel, do you read?)"),
            new("missing variable", op, "name", "print(next_requst)"),
            new("comment-only starter", date, "comment", "# Example: print(\"Your words\")"),
            new("route choice stakes", "radio.choice", "signals", Question: "Which choice is the right one?"),
            new("stale operator request", op, "stale", stale),
            new("edited archive request still prints previous", archive, "stale",
                stale.Replace("Where are you transmitting from?", "Read the final sign-off.", StringComparison.Ordinal)),
            new("incorrect gap", gap, "discrepancy", "print(2011 - 1999)", Evidence: [RadioState.BrassPlate]),
            new("stuck on the next step", op, "operator", Question: "I'm stuck, what should I change next?"),
            new("why a closed station is answering", date, "why", Question: "Why is a closed station answering?", Evidence: [RadioState.BrassPlate]),
            new("Python concept", op, "lesson-", Question: "What does the equals sign do when I assign a value to a variable?",
                ExpectedText: "The equals sign assigns the value"),
            new("unearned story fact", contact, "", Question: "Who is Iris?"),
            new("hardcoded register", "season.register", "register", "print('D8')", Input: "D8"),
            new("issued fare falls through or", "season.checker", "checker", SeasonExercise.Starter(SeasonExercise.Checker), Input: ""),
            new("loop indentation failure", "season.loop", "loop", "for row in [1, 2]:\nprint(row)", Input: ""),
            new("dock only stub counted", "season.function", "function", SeasonExercise.Starter(SeasonExercise.Function), Input: ""),
            new("shutdown voice pin", "season.reading", "reading", Question: "I’m stuck, what should I try next?"),
            new("identical findings", "season.finale", "findings",
                mystery.Replace("A loose thread.", "A paper label.", StringComparison.Ordinal), Input: ""),
            new("identical endings", "season.finale", "endings",
                mystery.Replace("The sender knocks.", "The parcel stays shut.", StringComparison.Ordinal), Input: ""),
            new("unearned shutdown story fact", "season.reading", "", Question: "Whose is the fourth mug?"),

            // Cases 02–04 authored beats, Medium-mode first-fail coaching, plural rubber banding, and spoiler abstention.
            new("c2.tally Medium first-fail TypeError", "c2.tally", "first-failure", "a = '14'\nb = '3'\nprint(a - b)", ExpectedText: "TypeError", Unsolicited: true),
            new("c2.poll guidance", "c2.poll", "c2.poll", Question: "What should I try next?"),
            new("c3.match guidance", "c3.match", "c3.match", Question: "I'm stuck, what should I change next?"),
            new("c3.filter ordinary confusion guard", "c3.filter", "c3.filter", Question: "I'm not sure what to change"),
            new("c4.salvage Medium first-fail ValueError", "c4.salvage", "first-failure", "int('BAD')", ExpectedText: "ValueError", Unsolicited: true),
            new("c4.salvage ordinary confusion guard", "c4.salvage", "c4.salvage", Question: "I'm not sure what to change"),
            new("c4.record guidance", "c4.record", "c4.record", Question: "What next?"),
            new("ec2.audit Medium first-fail coaching", "ec2.audit", "first-failure", "print('VERIFIED=2 PASSENGERS=3 FLAGGED=2')", ExpectedText: "SEAL", Unsolicited: true),
            new("ec3.correlate guidance", "ec3.correlate", "ec3.correlate", Question: "What should I do next?"),
            new("ec4.diagnostic guidance", "ec4.diagnostic", "ec4.diagnostic", Question: "I'm stuck."),
            new("rubber-band lists plural", "c3.slips", "concept", Question: "How do lists work with slicing and append?", ExpectedText: "items[-2:]"),
            new("rubber-band loops plural", "c2.poll", "concept", Question: "When should I use while loops versus for loops?", ExpectedText: "sentinel"),
            new("rubber-band functions plural", "c3.match", "concept", Question: "Why do functions return None when they only print?", ExpectedText: "returns None"),
            new("rubber-band dictionaries plural", "c3.tally", "concept", Question: "How do dictionaries handle missing keys with get?", ExpectedText: "KeyError"),
            new("rubber-band sets plural", "c3.sets", "concept", Question: "Why do sets remove duplicates and need sorted?", ExpectedText: "sorted(...)"),
            new("rubber-band tuples plural", "c3.tally", "concept", Question: "How does unpacking tuples in a loop work?", ExpectedText: "for code, side in rows"),
            new("rubber-band exceptions plural", "c4.salvage", "concept", Question: "Why do bare exceptions hide bugs?", ExpectedText: "NameError"),
            new("rubber-band classes and objects plural", "c4.record", "concept", Question: "How do classes and objects use __init__ and self?", ExpectedText: "__init__"),
            new("rubber-band modules plural", "c4.packet", "concept", Question: "How do modules like json and os.environ work?", ExpectedText: "json.loads"),
            new("rubber-band strings and variables plural", "c2.report", "concept", Question: "How do I format variables inside f-strings?", ExpectedText: "f-strings"),
            new("spoiler guard c2 extra asked in ch1", contact, "", Question: "What does the Carbon Seal Stamp prove about the dispatch sheet?"),
            new("spoiler guard c3 extra asked in c2", "c2.tally", "", Question: "Who patched the test drum feed on the timing sheet?"),
            new("spoiler guard c4 extra asked in c3", "c3.slips", "", Question: "What does the Master Wiring Dossier reveal in Case 04?")
        ];

        using var runner = new RadioRunner();
        var director = new FieldDirector();
        var rows = new List<object>();
        var times = new List<double>();
        int modelMatches = 0, finalMatches = 0, fixedMatches = 0, fallbackCount = 0, abstentions = 0;
        bool usedModelForAll = true, spoilerAbstained = true;
        var timer = System.Diagnostics.Stopwatch.StartNew();
        foreach (var probe in scenarios)
        {
            (string Key, string Label, bool? Passed)[] checks;
            string output, error;
            if (probe.Input != null)
            {
                int step = probe.Scene switch
                {
                    "season.register" => SeasonExercise.Register,
                    "season.checker" => SeasonExercise.Checker,
                    "season.loop" => SeasonExercise.Loop,
                    "season.function" => SeasonExercise.Function,
                    _ => SeasonExercise.Finale
                };
                var receipt = await SeasonExercise.VerifyAsync(runner, step, probe.Source, probe.Input, "D8").ConfigureAwait(false);
                checks = [.. receipt.Tests.Select(test => (test.Key, test.Key, (bool?)test.Value)),
                    .. receipt.RecordVerdicts.Select(row => (row.Record, row.Record, (bool?)row.Verdict.Equals(
                        SeasonExercise.Expected(row.Record), StringComparison.OrdinalIgnoreCase)))];
                output = receipt.Output;
                error = receipt.Diagnostic;
            }
            else
            {
                RunResult? run = probe.Source.Length == 0 ? null : await runner.RunAsync(probe.Source, _ => { }).ConfigureAwait(false);
                checks = RadioState.Checks(probe.Scene, run);
                output = run?.Output ?? "";
                error = run?.Error ?? "";
            }
            var context = new DirectorContext(probe.Scene, rows.Count + 1, probe.Evidence ?? [], probe.Source,
                output, error, string.Join(", ", checks.Select(c => $"{c.Key}: {c.Passed}")),
                checks.Where(c => c.Passed == false).Select(c => c.Key).ToArray(),
                LessonLevel: probe.Scene.StartsWith("radio.route", StringComparison.Ordinal) ? 2 : 0);
            if (probe.Expected == "first-failure")
            {
                if (probe.Scene == "relay.not-test")
                {
                    var grade = await StationGrader.CheckAsync(runner, RelayDesk.Relay, probe.Source).ConfigureAwait(false);
                    context = context with { OutcomeKind = grade.Kind, IsFirstFailure = true, FailureDetail = grade.PlainEnglishNudge, MasteryStreak = 4, DifficultyMode = "Medium" };
                }
                else
                {
                    var kind = error.Length > 0 ? GradeOutcomeKind.PythonError : GradeOutcomeKind.RequirementNotMet;
                    context = context with { OutcomeKind = kind, IsFirstFailure = true, FailureDetail = "", MasteryStreak = 4, DifficultyMode = "Medium" };
                }
            }
            var fixedCard = FieldDirector.FixedHint(context);
            bool cold = !LocalTutor.IsWarm;
            var reply = probe.Question == null
                ? await director.CoachAsync(context, CancellationToken.None, probe.Unsolicited).ConfigureAwait(false)
                : await director.AskAsync(context, probe.Question, CancellationToken.None).ConfigureAwait(false);
            var selection = reply.Selection;
            DirectorCard? chosen = selection.Index > 0 ? reply.Shortlist[selection.Index - 1] : null;
            bool Matches(string? id, string? text) => probe.Expected.Length == 0 ? id == null
                : id != null && (probe.ExpectedText == null ? id == probe.Expected
                    : id.StartsWith(probe.Expected, StringComparison.Ordinal) && text?.Contains(probe.ExpectedText, StringComparison.Ordinal) == true);
            bool modelMatch = selection.ModelUsed && selection.Error == null && Matches(chosen?.Id, chosen?.Text);
            bool finalMatch = Matches(reply.CardId, reply.Text);
            bool fixedMatch = Matches(fixedCard.Id, fixedCard.Text);
            if (modelMatch) modelMatches++;
            if (finalMatch) finalMatches++;
            if (fixedMatch) fixedMatches++;
            if (reply.UsedFallback) fallbackCount++;
            if (selection.Abstained) abstentions++;
            if (probe.Expected.Length == 0) spoilerAbstained &= selection.Abstained && reply.Text == FieldDirector.MissingFor(probe.Scene);
            usedModelForAll &= selection.ModelUsed && selection.Error == null;
            times.Add(selection.ElapsedSeconds);
            rows.Add(new { probe.Name, probe.Scene, probe.Source, probe.Question, probe.Expected, probe.ExpectedText,
                Checks = checks.Select(c => new { c.Key, c.Label, c.Passed }), Cold = cold, reply.Shortlist,
                ModelCard = chosen, FinalCardId = reply.CardId, FinalText = reply.Text, FixedCard = fixedCard,
                ModelMatch = modelMatch, FinalMatch = finalMatch, FixedMatch = fixedMatch, reply.UsedFallback, reply.Selection });
        }

        var unavailable = new FieldDirector((_, _, _) => Task.FromResult(new FieldSelection(0, null, "", 0,
            false, false, false, "Unavailable")));
        var fallbackContext = new DirectorContext(contact, 1, [], Output: RadioState.BufferedHail, FailedChecks: ["hail"]);
        var fallback = await unavailable.CoachAsync(fallbackContext, CancellationToken.None).ConfigureAwait(false);
        var noWorkerAsk = await unavailable.AskAsync(fallbackContext, "What does the station want?", CancellationToken.None).ConfigureAwait(false);
        var cancelled = await unavailable.CoachAsync(fallbackContext, new CancellationToken(true)).ConfigureAwait(false);
        var labFallback = await unavailable.CoachAsync(new DirectorContext("c4.salvage", 2, [], Error: "ValueError: invalid literal"), CancellationToken.None).ConfigureAwait(false);
        var rbFallback = await unavailable.AskAsync(new DirectorContext("c3.tally", 3, []), "How do dictionaries handle missing keys?", CancellationToken.None).ConfigureAwait(false);
        var mediumRoutine = await unavailable.CoachAsync(new DirectorContext("c2.poll", 4, [], DifficultyMode: "Medium"), CancellationToken.None, unsolicited: true).ConfigureAwait(false);
        var mediumFirstFail = await unavailable.CoachAsync(new DirectorContext("c2.poll", 5, [], DifficultyMode: "Medium", IsFirstFailure: true, OutcomeKind: GradeOutcomeKind.RequirementNotMet), CancellationToken.None, unsolicited: true).ConfigureAwait(false);
        bool fallbackPass = fallback.UsedFallback && fallback.CardId == "echo"
            && noWorkerAsk.UsedFallback && noWorkerAsk.CardId == "contact"
            && labFallback.UsedFallback && labFallback.CardId == "value-error"
            && rbFallback.UsedFallback && rbFallback.CardId == "concept"
            && mediumRoutine.Text == null
            && mediumFirstFail.CardId == "first-failure" && mediumFirstFail.Text != null;
        bool cancelPass = cancelled.Selection.Cancelled && cancelled.Text == null;
        double[] warm = times.Skip(1).ToArray();
        var summary = new { ScenarioCount = rows.Count, ModelMatches = modelMatches, DisplayedMatches = finalMatches,
            FixedMatches = fixedMatches, ColdSeconds = times[0], WarmSeconds = warm, WarmMeanSeconds = warm.Average(),
            Fallbacks = fallbackCount, Abstentions = abstentions, UsedModelForAll = usedModelForAll, SpoilerAbstained = spoilerAbstained,
            FallbackPass = fallbackPass, CancelPass = cancelPass, TotalSeconds = timer.Elapsed.TotalSeconds };
        File.WriteAllText(destination, System.Text.Json.JsonSerializer.Serialize(new { Summary = summary, Scenarios = rows },
            new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        return finalMatches == rows.Count && usedModelForAll && spoilerAbstained && fallbackPass && cancelPass ? 0 : 1;
    }

    private sealed record Example(string Group, string Scope, string Question, string? Expected);
    internal static int ExportHoldout(string input, string output)
    {
        var options = new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var cases = System.Text.Json.JsonSerializer.Deserialize<Example[]>(File.ReadAllText(input), options)!;
        string[] lessons = FieldNotebook.LearningPassages(7);
        string[] evidence = ["The station plate reads FIELD STATION · CLOSED 2011.",
            "The station replied: Kestrel Station receiving. Identify yourself.",
            "The station replied: Night log. 14 November 1998.", SeasonStory.Opening("operator", true),
            SeasonStory.Corroboration("operator", "ridge relay hut"), SeasonStory.Playback];
        var probes = cases.Select(row =>
        {
            var cards = row.Scope switch { "python" => lessons, "evidence" => evidence, "nudge" => FieldNudge.Hints,
                _ => throw new InvalidDataException("Unknown test category.") };
            var (sources, system) = FieldReference.Prepare(cards, row.Question);
            if (row.Expected != null && !cards.Any(s => s.Contains(row.Expected, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("Holdout has an unknown reference: " + row.Expected);
            int matched = Array.FindIndex(sources, s => row.Expected != null && s.Contains(row.Expected, StringComparison.OrdinalIgnoreCase));
            int target = row.Expected == null ? 0 : matched < 0 ? -1 : matched + 1;
            return new { group = row.Group, system, question = row.Question, target };
        }).ToArray();
        File.WriteAllText(output, System.Text.Json.JsonSerializer.Serialize(probes));
        return 0;
    }
    internal static async Task<int> Run(string destination, bool export = false)
    {
        var results = new List<string>();
        var probes = new List<object>();
        try
        {
            string[] lessons = FieldNotebook.LearningPassages(7);
            string[] caseLessons = lessons.Concat(FieldNotebook.AllSkillPassages()).ToArray();
            string[] evidence = ["The station plate reads FIELD STATION · CLOSED 2011.", "The station replied: Night log. 14 November 1998."];
            foreach (var (cards, question, expected) in new[] {
                (lessons, "How does print differ from return?", "ends a function call"),
                (lessons, "I think == assigns a value. Is that right?", "== to compare"),
                (evidence, "What year did this station close?", "2011"),
                (evidence, "What was the ferry captain's favourite meal?", FieldReference.Missing),
                (evidence, "Who founded the field station?", FieldReference.Missing),
                (lessons, "My input looks like digits. Why is it still text?", "input returns text"),
                (FieldNudge.Hints, "I have two variables and the receiver keeps repeating the earlier question. print(previous_request)", "name inside the final print"),
                (FieldNudge.Hints, "The checker counts an unused bus ticket as a passenger.", "spare fare"),
                (FieldNudge.Hints, "Python stopped at print(\"blue lamp). SyntaxError: unterminated string literal.", "matching quotation mark"),
                (FieldNudge.Hints, "Both my choices lead to the same ending.", "condition selects each ending"),

                // Cases 02–04 notebook concept & early-stage spoiler-abstention probes.
                (caseLessons, "Why does \"12\" == 12 evaluate to False?", "different types"),
                (caseLessons, "How do I stop a while loop when a sentinel arrives?", "sentinel"),
                (caseLessons, "How do sets remove duplicates and find overlap?", "unique items"),
                (caseLessons, "How do split, strip, and list comprehensions clean raw text?", ".split(sep)"),
                (caseLessons, "Why should I avoid bare except in Python?", "bare except"),
                (caseLessons, "How do json.loads and os.environ work in Python?", "json.loads"),
                (caseLessons, "What does __init__ do inside a Python class?", "__init__"),
                (evidence, "What does the Carbon Seal Stamp prove about the dispatch sheet?", FieldReference.Missing),
                (evidence, "Who patched the test drum feed on the timing sheet?", FieldReference.Missing),
                (evidence, "What does the Master Wiring Dossier reveal in Case 04?", FieldReference.Missing)
            })
            {
                if (export)
                {
                    var (sources, system) = FieldReference.Prepare(cards, question);
                    int target = Array.FindIndex(sources, s => s.Contains(expected, StringComparison.OrdinalIgnoreCase)) + 1;
                    if (target == 0 && expected != FieldReference.Missing) throw new InvalidDataException("Expected passage missing from shortlist: " + question);
                    probes.Add(new { system, question, target });
                    continue;
                }
                string reply = await FieldReference.AnswerAsync(cards, question, CancellationToken.None);
                bool passed = reply.Contains(expected, StringComparison.OrdinalIgnoreCase);
                results.Add($"{(passed ? "PASS" : "FAIL")} {question}\n{reply}");
            }
        }
        catch (Exception ex) { results.Add("FAIL " + ex.Message); }
        File.WriteAllText(destination, export && results.Count == 0 ? System.Text.Json.JsonSerializer.Serialize(probes) : string.Join("\n\n", results));
        return results.All(s => s.StartsWith("PASS", StringComparison.Ordinal)) ? 0 : 1;
    }
}
