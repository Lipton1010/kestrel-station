using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Kestrel;

internal static class Acceptance
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    public static async Task RunAsync()
    {
        using var runner = new RadioRunner();
        const string prompt = "Fréquence ? ";
        var promptSeen = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var streamed = new StringBuilder();
        var inputRun = runner.RunAsync("signal = input('Fréquence ? ')\nprint(f'Reçu : {signal}')", chunk =>
        {
            streamed.Append(chunk);
            if (streamed.ToString().Contains(prompt, StringComparison.Ordinal))
                promptSeen.TrySetResult();
        });
        await promptSeen.Task.WaitAsync(Timeout).ConfigureAwait(false);
        runner.SendInput("éclair");
        var input = await inputRun.WaitAsync(Timeout).ConfigureAwait(false);
        Require(input.Success && !input.Stopped && input.Error.Length == 0, "UTF-8 input run did not exit cleanly.");
        Require(input.Output.Contains("Reçu : éclair", StringComparison.Ordinal), "UTF-8 input did not round-trip.");
        Require(input.Output == streamed.ToString(), "Streamed output differed from captured output.");

        var failed = await RunAsync(runner, "print('before error')\n1 / 0").ConfigureAwait(false);
        Require(!failed.Success && !failed.Stopped, "A Python exception was reported as success or stop.");
        Require(failed.Output.Contains("before error", StringComparison.Ordinal), "Output before a Python exception was lost.");
        Require(failed.Error.Contains("ZeroDivisionError", StringComparison.Ordinal), "Python traceback was missing.");

        await VerifyStopAsync(runner, "input()", "waiting for input").ConfigureAwait(false);
        await VerifyStopAsync(runner, "while True: pass", "in a loop").ConfigureAwait(false);

        var restarted = await RunAsync(runner, "print('signal' in globals())").ConfigureAwait(false);
        Require(restarted.Success && restarted.Output.Trim() == "False", "Rerunning did not start with fresh Python state.");

        var flood = await RunAsync(runner, "import sys\nprint('x' * 200000)\nprint('y' * 200000, file=sys.stderr)").ConfigureAwait(false);
        Require(flood.Success && flood.Output.Contains("[Output truncated]", StringComparison.Ordinal)
            && flood.Error.Contains("[Output truncated]", StringComparison.Ordinal)
            && flood.Output.Length < 70_000 && flood.Error.Length < 70_000, "Output limits failed while draining Python pipes.");

        await VerifyStoryAsync(runner).ConfigureAwait(false);
        await VerifyDirectorAsync().ConfigureAwait(false);
        VerifyLegacyOpening();
        await SeasonAcceptance.RunAsync().ConfigureAwait(false);
        Require(FieldReference.Resolve(["one"], "invented evidence") == FieldReference.Missing && FieldReference.Resolve(["one"], "2") == FieldReference.Missing && FieldReference.Resolve(["one"], "1") == "one", "Field desk displayed an unverified answer.");
    }

    private static async Task VerifyStopAsync(RadioRunner runner, string source, string activity)
    {
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var blocked = runner.RunAsync($"print('ready')\n{source}", _ => ready.TrySetResult());
        await ready.Task.WaitAsync(Timeout).ConfigureAwait(false);
        runner.Stop();
        var stopped = await blocked.WaitAsync(Timeout).ConfigureAwait(false);
        Require(stopped.Stopped && !stopped.Success, $"Stopping Python {activity} did not return a stopped result.");
        Require(stopped.Output.Contains("ready", StringComparison.Ordinal), "Stopping discarded earlier output.");
    }

    private static async Task VerifyStoryAsync(RadioRunner runner)
    {
        const string contact = "print('This is Rowan')";
        const string dateQuestion = "print(\"What is today's date?\")";
        const string unfinished = "print('This is Rowan'";
        const string firstClue = "Kestrel Station receiving. Identify yourself.";
        const string dateClue = "Night log. 14 November 1998.";
        var state = RadioState.Load();
        Require(state.Stage == 0 && state.Draft == "print(\"Anyone there?\")" && state.FirstScript.Length == 0,
            "The isolated save did not start at the first script.");
        Require(state.OpeningEvidence.Length == 0, "Fresh state unlocked desk or route evidence.");
        Require(state.Inspect(0) == RadioState.BrassPlate && state.Inspect(1) == RadioState.NightLog &&
            state.Inspect(2) == RadioState.SignalMeter && state.OpeningEvidence.Length == 3,
            "Inspection did not award exactly the three desk cards.");
        state.Inspect(0);
        Require(state.OpeningEvidence.Length == 3, "Inspecting the same item duplicated evidence.");
        state.ChooseRoute("operator");
        state.FinishRoute(true);
        Require(state.Route == "" && state.RouteStep == 0 && state.RouteEnding == "",
            "A branch opened before the date was earned.");

        var failure = await RunAsync(runner, unfinished).ConfigureAwait(false);
        state.Apply(unfinished, failure);
        Require(!failure.Success && state.Stage == 0, "A Python failure unlocked the first clue.");

        const string arithmetic = "print(2 + 2)";
        state.Apply(arithmetic, await RunAsync(runner, arithmetic).ConfigureAwait(false));
        Require(state.Stage == 0, "A number established verbal contact.");
        const string buffered = "print(\"Anyone there?\")";
        string echo = state.Apply(buffered, await RunAsync(runner, buffered).ConfigureAwait(false));
        Require(state.Stage == 0 && state.Transcript.Length == 0 && echo.Contains("Static", StringComparison.Ordinal),
            "The buffered hail established contact instead of echoing as static.");
        var firstResult = await RunAsync(runner, contact).ConfigureAwait(false);
        state.Apply(contact, firstResult);
        Require(firstResult.Success && state.Stage == 1 && state.Transcript.Contains(firstClue, StringComparison.Ordinal),
            "The first transmission did not unlock the station’s reply.");
        Require(state.LastWorking == contact && state.FirstScript == contact,
            "The successful transmission was not recorded as the first and last working script.");
        Require(RadioState.Checks("radio.contact", firstResult).All(row => row.Passed == true),
            "The changed hail did not clear both live checks.");
        string firstTranscript = state.Transcript;
        state.Apply(contact, await RunAsync(runner, contact).ConfigureAwait(false));
        Require(state.Transcript == firstTranscript, "Repeating the first transmission duplicated the clue in the transcript.");

        state.Draft = unfinished;
        state.HelpLevel = 2;
        state.Save();
        state = RadioState.Load();
        Require(state.Stage == 1 && state.Draft == unfinished && state.LastWorking == contact && state.FirstScript == contact
            && state.HelpLevel == 2 && state.Transcript.Contains(firstClue, StringComparison.Ordinal),
            "Reopening lost the draft, working script, help level, or first clue.");

        Require(state.InspectedEvidence.SequenceEqual(new[] { RadioState.BrassPlate, RadioState.NightLog, RadioState.SignalMeter }),
            "Inspected cards did not survive a save and reload.");
        state.Continue();
        Require(state.Stage == 2 && state.HelpLevel == 0 && state.Draft.StartsWith("# Example: print(", StringComparison.Ordinal) && state.FirstScript == contact,
            "Continuing did not open a fresh date exercise with the first script available.");
        var incompleteDate = await RunAsync(runner, dateQuestion).ConfigureAwait(false);
        state.Apply(dateQuestion, incompleteDate);
        var partialDateChecks = RadioState.Checks("radio.date", incompleteDate);
        Require(partialDateChecks.Single(row => row.Key == "date").Passed == true &&
            partialDateChecks.Single(row => row.Key == "lines").Passed == false,
            "Live checks did not credit the date question independently of the required two lines.");
        Require(incompleteDate.Success && state.Stage == 2 && !state.Transcript.Contains(dateClue, StringComparison.Ordinal),
            "The date exercise accepted a transmission without Rowan's identification.");
        const string unrelated = "print('red herring')\nprint('purple cloud')";
        var unrelatedResult = await RunAsync(runner, unrelated).ConfigureAwait(false);
        state.Apply(unrelated, unrelatedResult);
        Require(unrelatedResult.Success && state.Stage == 2 && state.Transcript == firstTranscript,
            "The date exercise accepted unrelated output or altered the transcript.");

        foreach (string invalid in new[] { "42", "", "Hello World", "The station is closed", "Nobody is here", "Night watch is boring" })
        {
            string script = $"print(\"{invalid}\")\n{dateQuestion}";
            Require(state.Apply(script, await RunAsync(runner, script).ConfigureAwait(false)) != dateClue &&
                state.Stage == 2 && state.Transcript == firstTranscript, $"Irrelevant identification accepted: {invalid}");
        }

        foreach (string question in new[] { "What day is trash pickup?", "What's the date of the next broadcast?",
                     "What date did the station close?", "What day is the radio swap?" })
        {
            string wrongQuestion = $"print('Paul')\nprint(\"{question}\")";
            string feedback = state.Apply(wrongQuestion, await RunAsync(runner, wrongQuestion).ConfigureAwait(false));
            Require(state.Stage == 2 && state.Transcript == firstTranscript && !state.CanClarifyDate,
                $"An unrelated or ambiguous question unlocked the date: {question}");
            Require(feedback.Contains("current date", StringComparison.Ordinal),
                $"An ambiguous date question did not receive clarification: {question}");
        }

        const string ambiguous = "print('Paul')\nprint('Date?')";
        var ambiguousResult = await RunAsync(runner, ambiguous).ConfigureAwait(false);
        string clarificationPrompt = state.Apply(ambiguous, ambiguousResult);
        Require(ambiguousResult.Success && state.CanClarifyDate && state.Stage == 2 && state.Transcript == firstTranscript &&
            clarificationPrompt.Contains("current date", StringComparison.Ordinal),
            "An ambiguous date request did not offer confirmation without awarding the clue.");
        state.Draft += "\n# edited";
        state.ConfirmDateQuestion();
        Require(!state.CanClarifyDate && state.Stage == 2, "An edited transmission could still be confirmed.");

        state.Apply(ambiguous, ambiguousResult);
        const string failedAmbiguity = ambiguous + "\n1 / 0";
        var failedAmbiguousResult = await RunAsync(runner, failedAmbiguity).ConfigureAwait(false);
        state.Apply(failedAmbiguity, failedAmbiguousResult);
        Require(!failedAmbiguousResult.Success && !state.CanClarifyDate && state.Stage == 2,
            "A failed run left a date request available for confirmation.");

        state.Apply(ambiguous, ambiguousResult);
        var beforeClarification = RadioState.Load();
        Require(!beforeClarification.CanClarifyDate, "A pending clarification persisted outside the current session.");
        Require(state.ConfirmDateQuestion() == dateClue && state.Stage == 3 && !state.CanClarifyDate &&
            state.LastWorking == ambiguous && state.RadioTool == ambiguous &&
            state.Transcript.Contains(ambiguousResult.Output.TrimEnd('\r', '\n'), StringComparison.Ordinal),
            "Confirmation did not award the clue for the original successful transmission.");
        string confirmedTranscript = state.Transcript;
        state.ConfirmDateQuestion();
        Require(state.Transcript == confirmedTranscript, "Confirming twice duplicated the date clue.");
        state.Save();
        var confirmed = RadioState.Load();
        Require(confirmed.Stage == 3 && confirmed.LastWorking == ambiguous && confirmed.RadioTool == ambiguous && confirmed.Transcript == confirmedTranscript &&
            !confirmed.CanClarifyDate, "The confirmed transmission did not restore cleanly from the save.");

        Require(confirmed.DateGapPending && confirmed.CheckDateGap("13") && confirmed.DateGapDeduced,
            "The typed deduction did not accept the correct year gap.");
        Require(state.DateGapPending, "Clarifying the date skipped the deduction.");
        state.SkipDateGap();
        Require(!state.DateGapPending && !state.DateGapDeduced, "Skipping falsely credited a solved deduction.");

        state = beforeClarification;
        state.Continue();
        string date = $"{contact}\n{dateQuestion}";
        var dateResult = await RunAsync(runner, date).ConfigureAwait(false);
        state.Apply(date, dateResult);
        Require(dateResult.Success && state.Stage == 3 && state.Transcript.Contains(dateClue, StringComparison.Ordinal),
            "The station did not reply with the date after receiving both lines.");
        Require(state.DateGapPending && !state.DateGapDeduced, "The date reply silently skipped the deduction.");
        state.ChooseRoute("operator");
        Require(state.RouteStep == 0 && !state.CheckDateGap("14"), "A route or wrong gap bypassed deduction.");
        state.Save();
        state = RadioState.Load();
        Require(state.DateGapPending, "Reloading a new save silently finished the deduction.");
        const string difference = "print(2011 - 1998)";
        state.Apply(difference, await RunAsync(runner, difference).ConfigureAwait(false));
        Require(state.DateGapDeduced && !state.DateGapPending && state.RadioTool == date,
            "A correct Python calculation did not finish the deduction or displaced the exported tool.");
        Require(state.OpeningEvidence.Contains("The station replied: " + dateClue), "The successful date reply was not earned evidence.");
        string dateTranscript = state.Transcript;
        foreach (string identity in new[] { "Night watch at the field station", "Field station night watch here",
                     "Night shift operator checking in.", "This is Rowan." })
        {
            string alternative = $"messages = [\"What is the date?\", '{identity}']\nprint(*messages, sep=chr(10))";
            var result = await RunAsync(runner, alternative).ConfigureAwait(false);
            Require(result.Success && state.Apply(alternative, result) == dateClue && state.LastWorking == alternative,
                $"An equivalent identification failed: {identity}");
        }
        foreach (string question in new[] { "What's today's date?", "What’s today’s date?",
                     "COULD YOU TELL ME TODAY’S DATE?", "When does your calendar say it is?",
                     "What year are you transmitting from?", "Could you read us the date from your night log?" })
        {
            string alternative = $"lines = [\"{question}\", 'Paul']\nprint('\\n'.join(lines))";
            var result = await RunAsync(runner, alternative).ConfigureAwait(false);
            Require(result.Success && state.Apply(alternative, result) == dateClue && state.LastWorking == alternative,
                $"A date paraphrase in reverse order failed: {question}");
        }
        state.Apply(date, await RunAsync(runner, date).ConfigureAwait(false));
        state.Apply(arithmetic, await RunAsync(runner, arithmetic).ConfigureAwait(false));
        Require(state.LastWorking == date && state.RadioTool == date, "An experiment replaced the earned two-line tool.");
        Require(state.Transcript == dateTranscript, "Repeating the date request duplicated the clue in the transcript.");

        state.Save();
        state = RadioState.Load();
        Require(state.Stage == 3 && state.LastWorking == date && state.Transcript.Contains(dateClue, StringComparison.Ordinal),
            "Reopening lost the completed date exercise.");
        await VerifyRoutesAsync(runner, state).ConfigureAwait(false);
    }

    private static void VerifyLegacyOpening()
    {
        string saveRoot = Environment.GetEnvironmentVariable("KESTREL_SAVE_DIR")!;
        string directory = Path.Combine(saveRoot, "legacy-opening");
        Directory.CreateDirectory(directory);
        try
        {
            Environment.SetEnvironmentVariable("KESTREL_SAVE_DIR", directory);
            foreach (int stage in Enumerable.Range(0, 4))
            {
                const string draft = "print('saved')";
                string[] variants =
                [
                    JsonSerializer.Serialize(new { Version = 1, Stage = stage, Draft = draft, LastWorking = draft }),
                    JsonSerializer.Serialize(new { Version = 1, Stage = stage, Draft = draft, LastWorking = draft,
                        NotebookNotes = "r5 note", SeasonStep = 0, MusicMuted = true }),
                    JsonSerializer.Serialize(new { Version = 1, Stage = stage, Draft = draft, LastWorking = draft,
                        SeasonDraftInitialized = false, SeasonReplays = 1, SeasonQuestions = "[]" })
                ];
                foreach (string variant in variants)
                {
                    File.WriteAllText(Path.Combine(directory, "radio-save.json"), variant);
                    var state = RadioState.Load();
                    Require(state.HasSave && state.Stage == stage && state.Draft == draft && state.LastWorking == draft &&
                        state.DateGapDeduced == (stage == 3) && !state.DateGapPending && state.InspectedEvidence.Length == 0 &&
                        (stage != 3 || state.RadioTool == draft), "A previous opening-save shape lost progress or reopened the deduction.");
                }
            }
        }
        finally { Environment.SetEnvironmentVariable("KESTREL_SAVE_DIR", saveRoot); }
    }

    private static async Task VerifyDirectorAsync()
    {
        var context = new DirectorContext("radio.route.operator", 4, [],
            "previous_request = \"What is today's date?\"\nnext_request = \"Where are you?\"\nprint(previous_request)",
            "What is today's date?", FailedChecks: ["new", "reading"]);
        var offline = new FieldDirector((_, _, _) => Task.FromResult(new FieldSelection(0, null, "", 0, false, false, false, "Unavailable")));
        var stale = await offline.CoachAsync(context, CancellationToken.None).ConfigureAwait(false);
        Require(stale.UsedFallback && stale.CardId == "stale" && stale.Text!.Contains("final print", StringComparison.Ordinal) &&
            stale.IsCurrent(context.SceneKey, 4) && !stale.IsCurrent(context.SceneKey, 5) && !stale.IsCurrent("radio.route.archive", 4),
            "Offline coaching did not trace the stale variable or reject an old turn.");
        var example = await offline.CoachAsync(context with { HelpTier = 3 }, CancellationToken.None).ConfigureAwait(false);
        Require(example.Text!.Contains("print(new_note)", StringComparison.Ordinal) &&
            !example.Text.Contains("previous_request", StringComparison.Ordinal) && !example.Text.Contains("next_request", StringComparison.Ordinal) &&
            stale.Shortlist.All(card => !card.Text.Contains("old_note", StringComparison.Ordinal)),
            "A worked example copied the active puzzle or leaked into a lower help tier.");
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        var aborted = await offline.CoachAsync(context, cancelled.Token).ConfigureAwait(false);
        Require(aborted.Selection.Cancelled && aborted.Text == null && !aborted.UsedFallback, "Cancelled coaching showed a fallback.");
        var quiet = await offline.CoachAsync(context with { QuietMode = true }, CancellationToken.None, unsolicited: true).ConfigureAwait(false);
        var mastery = await offline.CoachAsync(context with { MasteryStreak = 2 }, CancellationToken.None, unsolicited: true).ConfigureAwait(false);
        Require(quiet.Text == null && mastery.Text == null, "Quiet or mastery did not suppress unsolicited coaching.");
        var zero = new FieldDirector((_, _, _) => Task.FromResult(new FieldSelection(0, null, "0", 0, true, true, false, null)));
        var spoiler = await zero.AskAsync(new DirectorContext("radio.contact", 5, []),
            "Who made Iris’s voice appear in the log?", CancellationToken.None).ConfigureAwait(false);
        Require(spoiler.Text == FieldDirector.Missing && spoiler.Selection.Abstained &&
            spoiler.Shortlist.Length <= 8 && spoiler.Shortlist.All(card =>
                !card.Text.Contains("Iris", StringComparison.OrdinalIgnoreCase) &&
                !card.Text.Contains("2011", StringComparison.Ordinal) && !card.Text.Contains("1998", StringComparison.Ordinal)),
            "An unearned route fact or uninspected date entered the opening shortlist.");
        foreach (var (scene, ask, card) in new[]
        {
            ("radio.route.operator", "I'm stuck, what should I change next?", "operator"),
            ("radio.discrepancy", "What next?", "discrepancy"),
            ("radio.choice", "Which choice is the right one?", "signals"),
            ("radio.checkpoint", "What next?", "checkpoint"),
            ("season.register", "What next?", "register"),
            ("season.reading", "How do I compare the evidence?", "reading"),
            ("season.attribution", "I don't understand what this decision is asking me", "attribution"),
            ("season.complete", "What next?", "complete")
        })
        {
            var step = new DirectorContext(scene, 6, []);
            int calls = 0;
            var picker = new FieldDirector((cards, _, _) =>
            {
                calls++;
                Require(cards.Length is > 0 and <= 8, "Invalid shortlist size.");
                int index = calls == 1 ? 1 : 0;
                return Task.FromResult(new FieldSelection(index, index == 0 ? null : cards[0],
                    index.ToString(), 0, true, index == 0, false, null));
            });
            var next = await picker.AskAsync(step, ask, CancellationToken.None).ConfigureAwait(false);
            var unknown = await picker.AskAsync(step, "Who founded the station?", CancellationToken.None).ConfigureAwait(false);
            Require(calls == 2 && next.CardId == card && !next.UsedFallback && unknown.CardId == null &&
                unknown.Selection.Abstained && unknown.Text == FieldDirector.MissingFor(scene), $"Invalid ask routing for {scene}.");
        }
    }

    private static async Task VerifyRoutesAsync(RadioRunner runner, RadioState baseline)
    {
        string directory = Environment.GetEnvironmentVariable("KESTREL_SAVE_DIR")
            ?? throw new InvalidOperationException("Branch acceptance requires an isolated save directory.");
        string path = Path.Combine(directory, "radio-save.json");
        string legacy = JsonSerializer.Serialize(new
        {
            Version = 1, Stage = 3, baseline.Draft, baseline.LastWorking, baseline.FirstScript, baseline.Transcript
        });
        var readings = new HashSet<string>();
        var endings = new HashSet<string>();
        foreach (var (route, question, evidenceWord, firstChoice) in new[]
        {
            ("operator", "Can you send your coordinates?", "ridge relay hut", true),
            ("operator", "Who else is on frequency?", "call sign", false),
            ("archive", "I'd like the breaker fault report.", "ticket 441", true),
            ("archive", "Read the final entry.", "23:56", false)
        })
        {
            File.WriteAllText(path, legacy);
            var state = RadioState.Load();
            Require(state.Stage == 3 && state.HasSave && state.RouteStep == 0 && state.Route == ""
                && state.RadioTool == baseline.RadioTool && state.Draft == baseline.Draft && state.Transcript == baseline.Transcript,
                "A pre-route save lost its draft, date tool, or evidence.");
            state.ChooseRoute("unknown");
            Require(state.Route == "" && state.RouteStep == 0, "An unknown branch changed the story.");
            state.ChooseRoute(route);
            state.ChooseRoute(route == "operator" ? "archive" : "operator");
            string starter = state.Draft;
            Require(state.Route == route && state.RouteStep == 1 && starter.Contains("previous_request = ", StringComparison.Ordinal)
                && starter.Contains("next_request = ", StringComparison.Ordinal)
                && state.RouteHint.Contains("print(next_request)", StringComparison.Ordinal),
                "Branch selection did not provide a two-request repair exercise and a worked hint.");
            state.FinishRoute(firstChoice);
            Require(state.RouteStep == 1, "A branch decision bypassed the evidence.");

            var staleResult = await RunAsync(runner, starter).ConfigureAwait(false);
            string staleFeedback = state.Apply(starter, staleResult);
            Require(staleResult.Success && staleResult.Output.Trim() == "What is today's date?" &&
                state.RouteStep == 1 && state.RouteEvidence == "" && state.Transcript == baseline.Transcript &&
                state.LastWorking == baseline.LastWorking && staleFeedback.Contains("old date question", StringComparison.Ordinal),
                "Running the unchanged starter did not expose the stale question without awarding evidence.");
            string updatedRequest = string.Join("\n", new[] { starter.Split('\n')[0], $"next_request = \"{question}\"", "print(previous_request)" });
            state.Apply(updatedRequest, await RunAsync(runner, updatedRequest).ConfigureAwait(false));
            Require(state.RouteStep == 1 && state.Draft == updatedRequest,
                "Editing the new request without repairing what Python prints awarded evidence.");

            string failed = state.Draft + "\n1 / 0";
            state.Apply(failed, await RunAsync(runner, failed).ConfigureAwait(false));
            const string irrelevant = "print('a crate of spare pencils')";
            state.Apply(irrelevant, await RunAsync(runner, irrelevant).ConfigureAwait(false));
            Require(state.RouteStep == 1 && state.RouteEvidence == "" && state.Transcript == baseline.Transcript
                && state.RadioTool == baseline.RadioTool, "An invalid branch transmission changed the evidence or date tool.");
            state.Save();
            state = RadioState.Load();
            Require(state.Route == route && state.RouteStep == 1 && state.Draft == irrelevant,
                "Resuming a branch lost the last edited script.");

            string source = firstChoice ? updatedRequest.Replace("print(previous_request)", "print(next_request)", StringComparison.Ordinal)
                : $"print(\"{question}\")";
            state.Apply(source, await RunAsync(runner, source).ConfigureAwait(false));
            Require(state.RouteStep == 2 && readings.Add(state.RouteEvidence)
                && state.RouteEvidence.Contains(evidenceWord, StringComparison.Ordinal)
                && state.Transcript.Contains(state.RouteEvidence, StringComparison.Ordinal)
                && state.LastWorking == source && state.RadioTool == baseline.RadioTool,
                "An alternate branch request did not produce its distinct evidence.");
            string evidenceTranscript = state.Transcript;
            state.Save();
            state = RadioState.Load();
            Require(state.RouteStep == 2 && state.Transcript == evidenceTranscript && state.FirstDecisionLabel.Length > 0
                && state.SecondDecisionLabel.Length > 0, "Resuming after the evidence lost the active decision.");
            state.Apply(source, await RunAsync(runner, source).ConfigureAwait(false));
            Require(state.Transcript == evidenceTranscript, "Repeating a branch request duplicated the evidence.");
            string decision = firstChoice ? state.FirstDecisionLabel : state.SecondDecisionLabel;
            string ending = state.FinishRoute(firstChoice);
            Require(state.RouteStep == 3 && state.RouteEnding == ending && endings.Add(ending)
                && state.Transcript.Contains(decision, StringComparison.Ordinal) && state.RoutePrompt.StartsWith("Next lead:", StringComparison.Ordinal),
                "A route decision did not produce its distinct ending and next lead.");

            string finishedTranscript = state.Transcript;
            state.FinishRoute(!firstChoice);
            state.Save();
            state = RadioState.Load();
            Require(state.RouteStep == 3 && state.RouteEnding == ending && state.Transcript == finishedTranscript
                && state.RadioTool == baseline.RadioTool, "A completed route changed or was lost after saving.");
        }

        const string formerStarter = "channel = \"operator\"\nrequest = \"\"\nprint(f\"{channel}: {request}\")";
        File.WriteAllText(path, JsonSerializer.Serialize(new
        {
            Version = 1, Stage = 3, Route = "operator", RouteStep = 1, Draft = formerStarter,
            baseline.LastWorking, baseline.FirstScript, baseline.Transcript, baseline.RadioTool
        }));
        var resumed = RadioState.Load();
        Require(resumed.RouteStep == 1 && resumed.Draft == formerStarter, "An old route starter draft was overwritten.");
        const string oldProgram = "channel = \"operator\"\nrequest = \"Where are you?\"\nprint(f\"{channel}: {request}\")";
        resumed.Apply(oldProgram, await RunAsync(runner, oldProgram).ConfigureAwait(false));
        Require(resumed.RouteStep == 2, "A valid transmission produced by an old route starter was rejected.");
    }

    private static Task<RunResult> RunAsync(RadioRunner runner, string source) =>
        runner.RunAsync(source, _ => { }).WaitAsync(Timeout);

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}

