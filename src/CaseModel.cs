namespace Kestrel;

// Shared case-lab model for the Cases 02–04 rebuild. Owned by the orchestrator (see
// verification/redesign-build/cases-02-04/ARCHITECTURE.md). Workers code against these
// types and IDs; change them only through the orchestrator.

internal enum BeatKind { Concept, Choice, Code, Recap }

internal sealed record ChoiceOption(string Text, bool Correct, string Why);

/// <summary>One step of a case lab, following the RelayDesk rhythm.</summary>
/// <param name="Id">Stable exercise ID (see <see cref="CaseIds"/>); also the CompletedExercises key.</param>
/// <param name="Concept">Concise concept framing shown when the idea is introduced (plain English, no story spoilers).</param>
/// <param name="Task">What the player must do, stated before submission. Must restate every graded requirement.</param>
/// <param name="Contract">Grader contract for Code beats; null for Concept/Choice/Recap.</param>
/// <param name="GuidedStarter">Starter shown in Guided mode (may contain comments/scaffold).</param>
/// <param name="MediumStarter">Starter shown in Medium mode (minimal or empty). Independent-transfer beats use "" in both modes.</param>
/// <param name="Independent">True for the no-scaffolding transfer beat of a case: no starter, no upfront hint tiles.</param>
/// <param name="SkillTag">Skill Map row this beat belongs to (see <see cref="CaseIds.Skills"/>).</param>
internal sealed record LabBeat(string Id, BeatKind Kind, string Title, string Concept, string Task,
    GraderContract? Contract, string GuidedStarter, string MediumStarter, ChoiceOption[] Choices,
    bool Independent, string SkillTag);

/// <summary>A whole lab: a case's core lab or an extra-credit challenge.</summary>
/// <param name="ItemId">Extra-credit only: item/clue awarded (see <see cref="CaseIds"/>); "" for core labs.</param>
/// <param name="Corrective">Extra-credit only: targeted corrective drill offered after a failed attempt.</param>
/// <param name="FreshCheck">Extra-credit only: a fresh equivalent check that awards the same item after the drill.</param>
internal sealed record CaseLabSpec(string CaseId, string Title, LabBeat[] Beats, bool ExtraCredit,
    string ItemId = "", LabBeat? Corrective = null, LabBeat? FreshCheck = null);

internal static class CaseIds
{
    public const string Case02 = "case02", Case03 = "case03", Case04 = "case04";
    public const string Extra02 = "extra02", Extra03 = "extra03", Extra04 = "extra04";

    // Extra-credit items (plus Chapter 01's existing Relay Monitor).
    public const string RelayMonitor = "relay-monitor", CarbonSeal = "carbon-seal",
        TimingSheet = "timing-sheet", WiringDossier = "wiring-dossier";
    public static readonly string[] CompleteRecordItems = [RelayMonitor, CarbonSeal, TimingSheet, WiringDossier];

    // Core beat IDs. Order is play order. Recap beats are not graded.
    public static readonly string[] Case02Beats = ["c2.tally", "c2.compare", "c2.gate", "c2.sort", "c2.report", "c2.poll", "c2.recap"];
    public static readonly string[] Case03Beats = ["c3.slips", "c3.filter", "c3.match", "c3.scope", "c3.tally", "c3.sets", "c3.parse", "c3.recap"];
    public static readonly string[] Case04Beats = ["c4.salvage", "c4.keys", "c4.catch", "c4.packet", "c4.record", "c4.request", "c4.dossier", "c4.recap"];

    // Extra-credit IDs: main challenge, corrective drill, fresh check.
    public static readonly string[] Extra02Beats = ["ec2.audit", "ec2.drill", "ec2.fresh"];
    public static readonly string[] Extra03Beats = ["ec3.correlate", "ec3.drill", "ec3.fresh"];
    public static readonly string[] Extra04Beats = ["ec4.diagnostic", "ec4.drill", "ec4.fresh"];

    // Skill Map rows added by this phase (spoiler-free names).
    public static readonly string[] Skills = [
        "Input, Types & Formatting",       // c2.tally, c2.compare, c2.report
        "Comparisons & Branching",         // c2.gate, c2.sort
        "While Loops",                     // c2.poll
        "Lists & For Loops",               // c3.slips, c3.filter
        "Functions & Scope",               // c3.match, c3.scope
        "Dictionaries, Tuples & Sets",     // c3.tally, c3.sets
        "String & List Operations",        // c3.parse
        "Errors & Exceptions",             // c4.salvage, c4.keys, c4.catch
        "Modules & Structured Data",       // c4.packet, c4.request
        "Classes & Objects",               // c4.record, c4.dossier
    ];

    public static string[] CoreBeats(string caseId) => caseId switch
    {
        Case02 => Case02Beats, Case03 => Case03Beats, Case04 => Case04Beats,
        Extra02 => Extra02Beats, Extra03 => Extra03Beats, Extra04 => Extra04Beats, _ => []
    };

    /// <summary>SeasonStep at which each case's investigation begins (lab gate location).</summary>
    public static int StartStep(string caseId) => caseId switch
    {
        Case02 => SeasonExercise.Register, Case03 => SeasonExercise.Loop, Case04 => SeasonExercise.Practice, _ => -1
    };

    public static string CaseOf(int seasonStep) => seasonStep < SeasonExercise.Loop ? Case02
        : seasonStep < SeasonExercise.Practice ? Case03 : Case04;

    public static string ExtraFor(string caseId) => caseId switch
    {
        Case02 => Extra02, Case03 => Extra03, Case04 => Extra04, _ => ""
    };

    public static string ItemFor(string extraId) => extraId switch
    {
        Extra02 => CarbonSeal, Extra03 => TimingSheet, Extra04 => WiringDossier, _ => ""
    };
}

/// <summary>Shared progress queries for gating labs, extra credit, notebook pages, Skill Map rows and the Station Log.</summary>
internal static class CaseProgress
{
    public static bool Grandfathered(RadioState s, string caseId) => s.CaseLabsGrandfathered.Contains(caseId);

    /// <summary>The case's story has reached its lab (the lab may be opened). Case 02 opens after Chapter 01's route closes.</summary>
    public static bool LabReached(RadioState s, string caseId) => caseId switch
    {
        CaseIds.Case02 => s.RouteStep >= 3,
        CaseIds.Case03 => s.RouteStep >= 3 && s.SeasonStep >= SeasonExercise.Loop,
        CaseIds.Case04 => s.RouteStep >= 3 && s.SeasonStep >= SeasonExercise.Practice,
        _ => false
    };

    public static bool LabPassed(RadioState s, string caseId) =>
        CaseCurriculum.RequiredBeats(caseId) is { Length: > 0 } ids && ids.All(s.CompletedExercises.Contains);

    /// <summary>Lab requirement satisfied for story progression (passed or grandfathered).</summary>
    public static bool LabComplete(RadioState s, string caseId) => Grandfathered(s, caseId) || LabPassed(s, caseId);

    /// <summary>Skill unlocked for notebook pages / Skill Map "Mastered": the player passed or was grandfathered past the lab.</summary>
    public static bool ExtraUnlocked(RadioState s, string extraId) => extraId switch
    {
        CaseIds.Extra02 => LabReached(s, CaseIds.Case02) && LabComplete(s, CaseIds.Case02),
        CaseIds.Extra03 => LabReached(s, CaseIds.Case03) && LabComplete(s, CaseIds.Case03),
        CaseIds.Extra04 => LabReached(s, CaseIds.Case04) && LabComplete(s, CaseIds.Case04),
        _ => false
    };

    public static bool HasItem(RadioState s, string itemId) =>
        itemId == CaseIds.RelayMonitor ? s.RelayMonitorUnlocked : s.ExtraCreditItems.Contains(itemId);

    public static int CompleteRecordCount(RadioState s) => CaseIds.CompleteRecordItems.Count(id => HasItem(s, id));

    public static bool CompleteRecordEarned(RadioState s) => CompleteRecordCount(s) == CaseIds.CompleteRecordItems.Length;

    /// <summary>Idempotent award; returns true only the first time.</summary>
    public static bool AwardItem(RadioState s, string itemId)
    {
        if (itemId.Length == 0 || itemId == CaseIds.RelayMonitor || s.ExtraCreditItems.Contains(itemId)) return false;
        s.ExtraCreditItems.Add(itemId);
        return true;
    }
}
