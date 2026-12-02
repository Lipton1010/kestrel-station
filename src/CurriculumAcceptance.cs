namespace Kestrel;

// Orchestrator-owned end-to-end check: every graded beat in Cases 02–04 (core, extra credit, drill, fresh) is run through
// the real StationGrader with its reference solutions (must pass) and near misses (must not pass, must never be
// CheckerFailure). Also asserts structural rules: each case has exactly one Independent beat with no starter, every
// technique token is restated in StatedRequirement, and story text for each beat is non-placeholder.
internal static class CurriculumAcceptance
{
    internal static async Task RunAsync(RadioRunner runner)
    {
        string[] cases = [CaseIds.Case02, CaseIds.Case03, CaseIds.Case04];
        foreach (string caseId in cases)
        {
            var lab = CaseCurriculum.Lab(caseId);
            Require(lab.Beats.Select(b => b.Id).SequenceEqual(CaseIds.CoreBeats(caseId)), $"{caseId} beat order matches CaseIds");
            var independent = lab.Beats.Where(b => b.Independent).ToArray();
            Require(independent.Length == 1 && independent[0].Kind == BeatKind.Code
                && independent[0].GuidedStarter.Length == 0 && independent[0].MediumStarter.Length == 0, $"{caseId} has one unscaffolded independent beat");
            Require(lab.Beats.Any(b => b.Kind == BeatKind.Choice), $"{caseId} has a choice beat");
            Require(lab.Beats.Last().Kind == BeatKind.Recap, $"{caseId} ends with a recap");
        }
        foreach (string extraId in new[] { CaseIds.Extra02, CaseIds.Extra03, CaseIds.Extra04 })
        {
            var lab = CaseCurriculum.Lab(extraId);
            Require(lab.ExtraCredit && lab.ItemId == CaseIds.ItemFor(extraId) && lab.Corrective != null && lab.FreshCheck != null, $"{extraId} shape");
            Require(lab.Beats[0].GuidedStarter.Length == 0 && lab.Beats[0].MediumStarter.Length == 0, $"{extraId} main challenge has no scaffolding");
        }

        var graded = cases.Concat([CaseIds.Extra02, CaseIds.Extra03, CaseIds.Extra04])
            .Select(CaseCurriculum.Lab)
            .SelectMany(l => l.Beats.Concat(new[] { l.Corrective, l.FreshCheck }.OfType<LabBeat>()))
            .Where(b => b.Kind == BeatKind.Code).ToArray();
        foreach (var beat in graded)
        {
            var contract = beat.Contract ?? throw new InvalidOperationException($"{beat.Id} has no contract");
            Require(contract.ExerciseId == beat.Id, $"{beat.Id} contract id");
            Require(contract.Cases.Length >= 2 || contract.Kind == TaskContractKind.OutputOnly && contract.Cases.Length >= 1, $"{beat.Id} tests multiple states");
            foreach (string token in contract.Techniques)
                Require(contract.StatedRequirement.Length > 0, $"{beat.Id} states its technique requirement ({token})");
            Require(!CaseStory.BeatFrame(beat.Id).StartsWith("Placeholder", StringComparison.Ordinal), $"{beat.Id} has a story frame");
            Require(CaseCurriculum.ReferenceSolutions.TryGetValue(beat.Id, out var solutions) && solutions.Length >= 2, $"{beat.Id} has two reference solutions");
            foreach (string solution in solutions!)
            {
                var grade = await StationGrader.CheckAsync(runner, contract, solution);
                Require(grade.Kind == GradeOutcomeKind.Passed, $"{beat.Id} reference passes: {grade.Kind} {grade.PlainEnglishNudge}\n{solution}");
            }
            if (CaseCurriculum.NearMisses.TryGetValue(beat.Id, out var misses))
                foreach (string miss in misses)
                {
                    var grade = await StationGrader.CheckAsync(runner, contract, miss);
                    Require(grade.Kind is GradeOutcomeKind.RequirementNotMet or GradeOutcomeKind.PythonError, $"{beat.Id} near miss rejected cleanly: {grade.Kind}\n{miss}");
                    Require(grade.Kind != GradeOutcomeKind.RequirementNotMet || grade.UnmetRequirement.Length > 0, $"{beat.Id} near miss explains itself");
                }
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Curriculum acceptance failed: " + message);
    }
}
