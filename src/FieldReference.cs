namespace Kestrel;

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

    internal static (string[] Cards, string Prompt) Prepare(string[] cards, string question)
    {
        var words = System.Text.RegularExpressions.Regex.Matches(question.ToLowerInvariant(), @"[\p{L}0-9_]+|==|=")
            .Select(m => m.Value).Distinct().ToArray();
        var candidates = cards.OrderByDescending(card => words.Sum(word =>
        {
            if (!card.Contains(word, StringComparison.OrdinalIgnoreCase)) return 0d;
            int frequency = cards.Count(c => c.Contains(word, StringComparison.OrdinalIgnoreCase));
            return Math.Log(1 + (double)cards.Length / frequency);
        })).Take(8).ToArray();
        var index = string.Join("\n", candidates.Select((s, i) => $"{i + 1}. {s}"));
        return (candidates, "Select the numbered notebook passage that answers the question. Select 0 when no passage answers it. Answer with one number.\n" + index);
    }

    internal const string Missing = "I couldn’t find an answer in the pages you’ve uncovered. You can keep that question in your notes.";
    internal static string Resolve(string[] cards, string response) =>
        int.TryParse(response.Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int choice)
        && choice > 0 && choice <= cards.Length ? cards[choice - 1].Replace("```", "") : Missing;
}
