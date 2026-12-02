namespace Kestrel;

public sealed partial class RadioState
{
    public bool RouteFirstChoice => RouteStep == 3 && (_data.FirstDecision ??
        (Transcript.Contains($"You:\n{FirstDecisionLabel}\n\nStation:", StringComparison.Ordinal)
        || RouteEnding.StartsWith("You hold the switch", StringComparison.Ordinal)
        || RouteEnding.StartsWith("You release the packet", StringComparison.Ordinal)
        || RouteEnding.StartsWith("Iris counts down", StringComparison.Ordinal)
        || RouteEnding.StartsWith("Your copy puts", StringComparison.Ordinal)));
    public int SeasonStep { get => _data.SeasonStep; set => _data.SeasonStep = value; }
    public bool SeasonDraftInitialized { get => _data.SeasonDraftInitialized; set => _data.SeasonDraftInitialized = value; }
    public void RecordSeasonHelp(int step, int level) => _data.HelpHistory.Add(new HelpUse(Stage, level, $"season step {step}"));
    internal void RecordNudge(string encounter) => _data.HelpHistory.Add(new HelpUse(Stage, 1, $"nudge requested: {encounter}"));
    internal bool SeasonPlayedToEnding { get => _data.SeasonPlayedToEnding; set => _data.SeasonPlayedToEnding = value; }
    public int SeasonFinaleChecks { get => _data.SeasonFinaleChecks; set => _data.SeasonFinaleChecks = value; }
    public string SeasonDraft { get => _data.SeasonDraft; set => _data.SeasonDraft = value; }
    public string SeasonEvidence { get => _data.SeasonEvidence; set => _data.SeasonEvidence = value; }
    public string SeasonEnding { get => _data.SeasonEnding; set => _data.SeasonEnding = value; }
    public string SeasonChecker { get => _data.SeasonChecker; set => _data.SeasonChecker = value; }
    internal string SeasonLoopReceipt { get => _data.SeasonLoopReceipt; set => _data.SeasonLoopReceipt = value; }
    internal string SeasonPairingReceipt { get => _data.SeasonPairingReceipt; set => _data.SeasonPairingReceipt = value; }
    internal string SeasonFirstClue { get => _data.SeasonFirstClue; set => _data.SeasonFirstClue = value; }
    internal string SeasonSecondClue { get => _data.SeasonSecondClue; set => _data.SeasonSecondClue = value; }
    public string SeasonTool { get => _data.SeasonTool; set => _data.SeasonTool = value; }
    public string SeasonFinale { get => _data.SeasonFinale; set => _data.SeasonFinale = value; }
    internal string SeasonMysteryTitle { get => _data.SeasonMysteryTitle; set => _data.SeasonMysteryTitle = value; }
    public string SeasonRegister { get => _data.SeasonRegister; set => _data.SeasonRegister = value; }
    public string SeasonAttribution { get => _data.SeasonAttribution; set => _data.SeasonAttribution = value; }
    public string SeasonDisposition { get => _data.SeasonDisposition; set => _data.SeasonDisposition = value; }
    public string NotebookNotes { get => _data.NotebookNotes; set => _data.NotebookNotes = value; }
    // Shutdown deduction (added r1; absent in r0 saves, which load with these defaults).
    public int SeasonReplays { get => _data.SeasonReplays; set => _data.SeasonReplays = value; }
    public string SeasonQuestions { get => _data.SeasonQuestions; set => _data.SeasonQuestions = value; }
    public string SeasonReading { get => _data.SeasonReading; set => _data.SeasonReading = value; }
    internal List<string> ExtraCreditItems => _data.ExtraCreditItems;
    internal List<string> CaseLabsGrandfathered => _data.CaseLabsGrandfathered;
    internal List<string> CaseLabFailedRuns => _data.CaseLabFailedRuns;
    internal Dictionary<string, string> CaseLabDrafts => _data.CaseLabDrafts;
    internal string DossierFiling { get => _data.DossierFiling; set => _data.DossierFiling = value; }

    /// <summary>One-time legacy migration: grandfather case labs where the save already did graded work in that case.</summary>
    private void MigrateCaseLabs()
    {
        if (_data.CaseLabMigration != 0) return;
        void Grandfather(string caseId, bool already)
        {
            if (already && !_data.CaseLabsGrandfathered.Contains(caseId)) _data.CaseLabsGrandfathered.Add(caseId);
        }
        Grandfather(CaseIds.Case02, SeasonStep > SeasonExercise.Register || SeasonRegister.Length != 0);
        Grandfather(CaseIds.Case03, SeasonStep > SeasonExercise.Loop || SeasonLoopReceipt.Length != 0);
        Grandfather(CaseIds.Case04, SeasonStep > SeasonExercise.Practice || SeasonFinaleChecks > 0);
        _data.CaseLabMigration = 1;
    }
    internal const string CompleteFiling = "complete-record";
    internal bool DossierOpen => SeasonStep == SeasonExercise.Complete && SeasonPlayedToEnding;
    internal bool TryFileDossier(string id)
    {
        if (!DossierOpen || DossierFiling == CompleteFiling || id == DossierFiling) return false;
        string ending;
        if (id == CompleteFiling && CaseProgress.CompleteRecordEarned(this))
            ending = CaseStory.CompleteRecord(SeasonKnown).Ending;
        else
        {
            if (DossierFiling.Length != 0) return false;
            var filing = CaseStory.StandardFilings(SeasonKnown).FirstOrDefault(f => f.Id == id);
            if (filing.Id == null) return false;
            ending = filing.Ending;
        }
        DossierFiling = id;
        if (!SeasonEvidence.Contains(ending, StringComparison.Ordinal))
            SeasonEvidence = string.Join("\n\n", new[] { SeasonEvidence, ending }.Where(s => s.Length != 0));
        return true;
    }

    internal IEnumerable<string> ItemEvidence => Cases.Select(CaseIds.ExtraFor)
        .Where(extra => CaseProgress.ExtraUnlocked(this, extra)).Select(CaseIds.ItemFor)
        .Where(id => CaseProgress.HasItem(this, id)).Select(id => CaseStory.Item(id).Evidence);

    public bool SeasonCaseClosed => SeasonStep == 2 && SeasonAttribution.Length != 0;
    internal SeasonStory.Known SeasonKnown => SeasonStory.Known.Of(this);

    internal string NotebookClues => string.Join("\n\n", new[] {
        Transcript, SeasonEvidence,
        SeasonAttribution.Length != 0 && !SeasonEvidence.Contains(SeasonStory.RidgeHandoff(Route, RouteFirstChoice), StringComparison.Ordinal)
            ? SeasonStory.RidgeHandoff(Route, RouteFirstChoice) : "",
        !SeasonEvidence.Contains(SeasonEnding, StringComparison.Ordinal) ? SeasonEnding : "",
        SeasonPlayedToEnding ? SeasonStory.FinaleCompleteFor(Route, RouteFirstChoice, SeasonAttribution == "iris",
            SeasonDisposition == "on air", SeasonMysteryTitle, true) : ""
    }.Where(text => !string.IsNullOrWhiteSpace(text)));

    internal string SeasonSceneKey => SeasonStep switch
    {
        SeasonExercise.Register => "season.register",
        SeasonExercise.Checker => "season.checker",
        SeasonExercise.Attribution => SeasonCaseClosed ? "season.case-closed" : "season.attribution",
        SeasonExercise.Loop => SeasonLoopReceipt.Length != 0 ? "season.pairing-handoff" : "season.loop",
        SeasonExercise.Function => "season.function",
        SeasonExercise.Disposition => SeasonReading.Length != 0 ? "season.disposition" : "season.reading",
        SeasonExercise.Practice => "season.practice",
        SeasonExercise.Finale => "season.finale",
        _ => "season.complete"
    };

    internal string[] SeasonDirectorEvidence() => [.. CaseCards(),
        .. SeasonStory.Strips(SeasonReplays).Split("\n\n", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries),
        .. SeasonStory.ParseQuestions(SeasonQuestions).Select(q => $"{q.Question} {q.Answer}")];

    internal (string Step, string Question) SeasonResume => SeasonStep switch
    {
        SeasonExercise.Register => ("Case 02 · The records room", "Which number opens the register?"),
        SeasonExercise.Checker => ("Case 02 · The record checker", "Which records establish that somebody boarded?"),
        SeasonExercise.Attribution when SeasonCaseClosed => ("Case 02 · Closed", SeasonStory.CaseTwoNextLead(Route, RouteFirstChoice)),
        SeasonExercise.Attribution => ("Case 02 · Attribution", "Whose account will your report carry?"),
        SeasonExercise.Loop when SeasonLoopReceipt.Length != 0 => ("Case 03 · Loop checked", "Read both sets of printed rows, then continue to the pairing."),
        SeasonExercise.Loop => ("Case 03 · The shutdown", "What do the original rows say about the ferry crossing?"),
        SeasonExercise.Function => ("Case 03 · Match the strips", "What happens when the two slips carry different numbers?"),
        SeasonExercise.Disposition when SeasonReading.Length > 0 => ("Case 03 · Reading filed", "What should happen to the demonstration desk?"),
        SeasonExercise.Disposition => ("Case 03 · Read the voices", "Which voice can answer a question written tonight?"),
        SeasonExercise.Practice => ("Finale · Test your checker", "Does your checker follow the evidence on a new record?"),
        SeasonExercise.Finale => ("Finale · Write a mystery", "What will the next player find, and what can they choose?"),
        _ => ("Finale · Mystery completed", "Play your tested mystery or save it as a Python file.")
    };

    internal string[] CaseCards() => new[] {
        "The station plate reads FIELD STATION · CLOSED 2011.",
        Stage >= 1 ? "The station replied: Kestrel Station receiving. Identify yourself." : "",
        Stage >= 3 ? "The station replied: Night log. 14 November 1998." : "",
        RelayMonitorUnlocked ? RelayClue : "", RouteEvidence, RouteEnding,
        SeasonStep > 0 ? SeasonStory.Opening(Route, RouteFirstChoice) : "",
        SeasonStep > 0 ? SeasonStory.Corroboration(Route, RouteEvidence, SeasonKnown) : "",
        SeasonRegister.Length != 0 ? SeasonStory.RegisterEntry(SeasonRegister) ?? "" : "",
        SeasonAttribution.Length != 0 ? SeasonStory.CaseSlip(Route, RouteFirstChoice, SeasonAttribution == "iris", SeasonKnown) : "",
        SeasonReading.Length != 0 ? SeasonStory.ReadingRecordFor(SeasonReading, SeasonReplays, SeasonStory.ParseQuestions(SeasonQuestions)) + "\n\n" +
            SeasonStory.Closing(Route, RouteFirstChoice, SeasonAttribution == "iris", SeasonKnown)
            : SeasonStep >= 6 ? SeasonStory.Playback : "",
        SeasonEnding
    }.Where(s => !string.IsNullOrWhiteSpace(s)).Concat(ItemEvidence).ToArray();

    private sealed partial class SaveData
    {
        public bool? FirstDecision { get; set; }
        public int SeasonStep { get; set; }
        public bool SeasonDraftInitialized { get; set; }
        public int SeasonFinaleChecks { get; set; }
        public bool SeasonPlayedToEnding { get; set; }
        public string SeasonDraft { get; set; } = "";
        public string SeasonEvidence { get; set; } = "";
        public string SeasonEnding { get; set; } = "";
        public string SeasonChecker { get; set; } = "";
        public string SeasonLoopReceipt { get; set; } = "";
        public string SeasonPairingReceipt { get; set; } = "";
        public string SeasonFirstClue { get; set; } = SeasonExercise.DefaultFirstClue;
        public string SeasonSecondClue { get; set; } = SeasonExercise.DefaultSecondClue;
        public string SeasonTool { get; set; } = "";
        public string SeasonFinale { get; set; } = "";
        public string SeasonMysteryTitle { get; set; } = "";
        public string SeasonRegister { get; set; } = "";
        public string SeasonAttribution { get; set; } = "";
        public string SeasonDisposition { get; set; } = "";
        public string NotebookNotes { get; set; } = "";
        public int SeasonReplays { get; set; }
        public string SeasonQuestions { get; set; } = "";
        public string SeasonReading { get; set; } = "";
        // Cases 02–04 rebuild (all default safely for legacy saves; SaveVersion unchanged).
        public List<string> ExtraCreditItems { get; set; } = [];
        public List<string> CaseLabsGrandfathered { get; set; } = [];
        public List<string> CaseLabFailedRuns { get; set; } = [];
        public Dictionary<string, string> CaseLabDrafts { get; set; } = [];
        public int CaseLabMigration { get; set; }
        public string DossierFiling { get; set; } = "";
    }
}
