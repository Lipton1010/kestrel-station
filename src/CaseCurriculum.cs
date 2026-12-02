namespace Kestrel;

// Cases 02–04 curriculum data: concept framing, tasks, starters, grader contracts and choices for every
// beat ID in CaseIds. Owned by the pedagogy track (Gemini). Story framing comes from CaseStory.BeatFrame /
// BeatPayoff (narrative track) so the two files can be written in parallel.
// STUB: placeholder beats so the UI track can compile and navigate before the real data lands.
internal static class CaseCurriculum
{
    public static CaseLabSpec Lab(string caseId)
    {
        string[] ids = CaseIds.CoreBeats(caseId);
        bool extra = caseId.StartsWith("extra", StringComparison.Ordinal);
        LabBeat Placeholder(string id) => new(id, id.EndsWith(".recap", StringComparison.Ordinal) ? BeatKind.Recap : BeatKind.Concept,
            id, "Placeholder concept for " + id, "Placeholder task for " + id, null, "", "", [], false, "");
        if (extra)
            return new(caseId, "Extra credit " + caseId, [Placeholder(ids[0])], true, CaseIds.ItemFor(caseId),
                Placeholder(ids[1]), Placeholder(ids[2]));
        return new(caseId, "Lab " + caseId, ids.Select(Placeholder).ToArray(), false);
    }

    /// <summary>Graded beat IDs that must all be in CompletedExercises for the core lab to count as complete.</summary>
    public static string[] RequiredBeats(string caseId) =>
        Lab(caseId).Beats.Where(b => b.Kind is BeatKind.Code or BeatKind.Choice).Select(b => b.Id).ToArray();
}
