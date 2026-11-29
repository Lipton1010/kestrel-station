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
        }
        catch (Exception ex) { lines.Add("FAIL: " + ex.Message); }
        finally { LocalTutor.Shutdown(); File.WriteAllLines(path, lines); }
        return lines[^1].StartsWith("PASS", StringComparison.Ordinal) ? 0 : 1;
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
                (FieldNudge.Hints, "Both my choices lead to the same ending.", "condition selects each ending")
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
