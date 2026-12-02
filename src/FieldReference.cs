namespace Kestrel;

internal sealed record FieldSelection(int Index, string? Passage, string RawReply, double ElapsedSeconds,
    bool ModelUsed, bool Abstained, bool Cancelled, string? Error);

internal static class FieldReference
{
    internal static async Task<string> AnswerAsync(string[] cards, string question, CancellationToken token)
    {
        if (cards.Length == 0) return Missing;
        // The model selects an existing passage. Only the game supplies the words shown to the player.
        var (candidates, prompt) = Prepare(cards, question);
        string reply = await LocalTutor.AskAsync(prompt, question, token);
        return Resolve(candidates, reply);
    }

    internal static async Task<FieldSelection> SelectAsync(string[] cards, string query, CancellationToken token)
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        FieldSelection Result(int index = 0, string raw = "", bool used = false, bool cancelled = false, string? error = null) =>
            new(index, index == 0 ? null : cards[index - 1], raw, timer.Elapsed.TotalSeconds,
                used, index == 0 && !cancelled && error == null, cancelled, error);
        try
        {
            token.ThrowIfCancellationRequested();
            if (cards.Length == 0) return Result();
            string raw = await LocalTutor.RawReplyAsync(Prompt(cards.Take(8)), query, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            string reply = raw.Trim();
            int index = reply.Length == 1 && reply[0] is >= '0' and <= '8' ? reply[0] - '0' : -1;
            if (index < 0 || index > cards.Length)
                return Result(raw: raw, used: true, error: "The tutor returned an invalid card number.");
            return Result(index, raw, used: true);
        }
        catch (OperationCanceledException) { return Result(cancelled: true); }
        catch (Exception ex) when (ex is IOException or HttpRequestException or TimeoutException or
            InvalidOperationException or System.ComponentModel.Win32Exception or System.Text.Json.JsonException or ArgumentException
            or KeyNotFoundException or FormatException)
        {
            return Result(error: ex.Message);
        }
    }

    private static bool ContainsTerm(string card, string word)
    {
        if (card.Contains(word, StringComparison.OrdinalIgnoreCase)) return true;
        if (word.Length >= 5 && word.EndsWith("ies", StringComparison.Ordinal))
            return card.Contains(word[..^3] + "y", StringComparison.OrdinalIgnoreCase);
        if (word.Length >= 5 && word.EndsWith("es", StringComparison.Ordinal) &&
            card.Contains(word[..^2], StringComparison.OrdinalIgnoreCase)) return true;
        if (word.Length >= 4 && word.EndsWith('s'))
            return card.Contains(word[..^1], StringComparison.OrdinalIgnoreCase);
        return false;
    }

    internal static (string[] Cards, string Prompt) Prepare(string[] cards, string question)
    {
        var words = System.Text.RegularExpressions.Regex.Matches(question.ToLowerInvariant(), @"[\p{L}0-9_]+|==|!=|<=|>=|=")
            .Select(m => m.Value).Distinct().ToArray();
        var candidates = cards.OrderByDescending(card => words.Sum(word =>
        {
            if (!ContainsTerm(card, word)) return 0d;
            int frequency = cards.Count(c => ContainsTerm(c, word));
            return Math.Log(1 + (double)cards.Length / frequency);
        })).Take(8).ToArray();
        return (candidates, Prompt(candidates));
    }

    private static string Prompt(IEnumerable<string> candidates) =>
        "Select the numbered notebook passage that answers the question. Select 0 when no passage answers it. Answer with one number.\n"
        + string.Join("\n", candidates.Select((s, i) => $"{i + 1}. {s}"));

    internal const string Missing = "I couldn’t find an answer in the pages you’ve uncovered. You can keep that question in your notes.";
    internal static string Resolve(string[] cards, string response) =>
        int.TryParse(response.Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int choice)
        && choice > 0 && choice <= cards.Length ? cards[choice - 1].Replace("```", "") : Missing;
}
