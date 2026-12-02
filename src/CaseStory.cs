namespace Kestrel;

// Cases 02–04 narrative layer: lab framing, per-beat story obstacles and payoffs, extra-credit items, the
// Final Dossier filing and the earned "Complete Record" (Best) ending. Owned by the narrative track (Grok).
// Every string must be safe to show at the stage it unlocks (no early spoilers). Existing SeasonStory.cs text
// stays authoritative for the existing desk steps; this file only ADDS.
// STUB: placeholder text so other tracks can compile.
internal static class CaseStory
{
    /// <summary>In-world framing for the lab gate on the SeasonDesk and the lab's header (caseId: case02/03/04, extra02/03/04).</summary>
    public static string LabIntro(string caseId) => "Placeholder lab intro for " + caseId;

    /// <summary>Story obstacle this beat solves (1–3 sentences), shown above the concept text.</summary>
    public static string BeatFrame(string beatId) => "Placeholder frame for " + beatId;

    /// <summary>Station Log line recorded once the beat passes (record-first, past tense, spoiler-safe at that stage).</summary>
    public static string BeatPayoff(string beatId) => "Placeholder payoff for " + beatId;

    /// <summary>Recap payoff for a completed core lab: what the station desk gains.</summary>
    public static string Recap(string caseId) => "Placeholder recap for " + caseId;

    /// <summary>Extra-credit item: display name, Station Log clue once earned, spoiler-free offline nudge before earned,
    /// and the evidence card text carried into Case 04.</summary>
    public static (string Name, string LogLine, string OfflineNudge, string Evidence) Item(string itemId) =>
        (itemId, "Placeholder log line for " + itemId, "Placeholder nudge for " + itemId, "Placeholder evidence for " + itemId);

    /// <summary>Final Dossier filing options at Case 04's resolution. Standard options are always available and shaped by
    /// prior choices; the Complete Record option is listed separately.</summary>
    public static (string Id, string Label, string Ending)[] StandardFilings(SeasonStory.Known known) =>
        [("standard", "File the dossier", "Placeholder standard ending")];

    /// <summary>Label + ending for the earned Complete Record filing (all CaseIds.CompleteRecordItems recovered).</summary>
    public static (string Label, string Ending) CompleteRecord(SeasonStory.Known known) =>
        ("File the Complete Record", "Placeholder complete record ending");

    /// <summary>Spoiler-free note shown when the Complete Record option is locked (e.g. "2 of 4 verified pieces").</summary>
    public static string CompleteRecordLocked(int recovered, int total) => $"Complete Record · {recovered} of {total} verified pieces recovered";
}
