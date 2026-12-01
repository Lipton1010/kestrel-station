using System.Text.RegularExpressions;

namespace Kestrel;

internal sealed record DirectorContext(string SceneKey, int TurnVersion, string[] UnlockedEvidence,
    string SourceCode = "", string Output = "", string Error = "", string ChecksSummary = "", string[]? FailedChecks = null,
    string Prediction = "", int HelpTier = 1, int MasteryStreak = 0, bool QuietMode = false, int LessonLevel = 0,
    GradeOutcomeKind OutcomeKind = GradeOutcomeKind.None, string FailureDetail = "", bool IsFirstFailure = false, string DifficultyMode = "Guided");

internal sealed record DirectorCard(string Id, string Text);

internal sealed record DirectorReply(string SceneKey, int TurnVersion, string? Text, string? CardId,
    DirectorCard[] Shortlist, FieldSelection Selection, bool UsedFallback = false)
{
    public bool IsCurrent(string sceneKey, int turnVersion) => SceneKey == sceneKey && TurnVersion == turnVersion;
}

internal sealed class FieldDirector
{
    internal const string Missing = "The records you’ve uncovered don’t answer that yet. Inspect the desk items or test a call on the receiver.";

    private sealed record Ladder(string Id, string Question, string Nudge, string Example)
    {
        public DirectorCard At(int tier) =>
            new(Id, tier == 3 ? Example : tier == 2 ? Nudge : Question);
    }

    private static readonly Ladder Contact = new("contact",
        "What words will Python send from inside the quotes? Inspect the brass plate for a clue, then try a hail of your own.",
        "Edit the text inside the quotation marks in print(). Keep the matching quotes and parentheses, then run your new hail.",
        "A print call sends the text between the quotes. Try this on a different channel:\nprint(\"Weather desk, checking in\")");
    private static readonly Ladder Echo = new("echo",
        "The receiver just echoed its buffered call. Inspect the brass plate and look at the words inside the quotes. What could you send instead?",
        "The output still matches the buffered hail. Change the string inside print() so the receiver sends your own words.",
        "Change the message inside the quotes. On a weather channel, print(\"Wind gauge online\") sends a different message from print(\"Wind gauge idle\").");
    private static readonly Ladder Date = new("date",
        "What two pieces of information need to reach the station? How many nonblank lines did Python send?",
        "Use two separate output lines. Identify yourself on one and ask for the date at the station on the other. Compare the actual lines with the tests.",
        "Two print calls normally send two lines. On a weather channel:\nprint(\"Wind from the west\")\nprint(\"Pressure is falling\")");
    private static readonly Ladder Identity = new("identity",
        "Look at the two lines that went out. Which one tells the station who called?",
        "Keep the date question and use the other line to report your name, role, or call sign.",
        "A weather monitor could label its readings on separate lines:\nprint(\"North lookout reporting\")\nprint(\"Cloud base is dropping\")");
    private static readonly Ladder DateRequest = new("date-request",
        "Which line asks about the calendar the station is using right now?",
        "Keep your identification on one line. Use the other to ask for the day, month, or year the station is recording now.",
        "A question can be printed as text with matching quotes:\nprint(\"How strong is the wind?\")");
    private static readonly Ladder Gap = new("discrepancy",
        "Which of the two years is later? What would tell you how far apart they are?",
        "Subtract the earlier year from the later year. Enter the result in the gap check or print the difference in Python. You can also skip to the signals.",
        "To work out the gap between two weather surveys, subtract the earlier year:\nprint(2024 - 2017)");
    private static readonly Ladder Operator = new("operator",
        "What does Iris have time to tell you? Compare what the final print sends with the one request you want her to hear.",
        "Use the operator circuit to ask for a single reading about her location or a voice on the line. Check which stored request the final print reads.",
        "To send the newer note on a weather channel:\nold_note = \"Check battery\"\nnew_note = \"Check antenna\"\nprint(new_note)");
    private static readonly Ladder Archive = new("archive",
        "Which single page would you like from the drum? Does the request in your output name that page?",
        "Ask for one archive reading about maintenance or the final sign-off. Compare the printed request with the values assigned above it.",
        "To read a newer weather card:\nfirst_card = \"Rainfall summary\"\nsecond_card = \"Pressure chart\"\nprint(second_card)");
    private static readonly Ladder Stale = new("stale",
        "Which name does the final print read? Trace it back to the line that assigned its value.",
        "Changing a stored request only affects the output if print() reads that name. Look at the name inside the final parentheses.",
        "A print call reads the value of the name inside its parentheses:\nold_note = \"Check battery\"\nnew_note = \"Check antenna\"\nprint(new_note)");
    private static readonly Ladder Syntax = new("syntax",
        "Look at the line number in the error message (or open the traceback). Count the opening and closing quotes and parentheses on that line.",
        "Check the line Python flagged. Match each opening quote and parenthesis with its closing partner.",
        "This weather message has matching quotes and parentheses:\nprint(\"Fog rolling in\")");
    private static readonly Ladder Name = new("name",
        "Which name did Python fail to find? Is it assigned earlier, spelled the same way, and meant to be read without quotes?",
        "Match the missing name in the traceback to an assignment above it. If the words are meant as literal text, enclose them in quotes.",
        "Assign a value before reading its name:\nvisibility = \"Clear\"\nprint(visibility)");
    private static readonly Ladder Comment = new("comment",
        "The output is empty. Which lines start with #, and does Python execute those lines?",
        "Python ignores comments that start with #. Add an executable print call below the comment and run it.",
        "The first line is a note. The second sends a weather report:\n# Log a reading\nprint(\"Gusts at the ridge\")");
    private static readonly Ladder Error = new("error",
        "Which line does the traceback flag? What value reaches that line just before Python stops?",
        "Open the traceback, find the last reported error, and inspect the line it names before you run again.",
        "Trace the value on a separate line to inspect it:\npulse_count = 6\nprint(pulse_count)");
    private static readonly Ladder Signals = new("signals",
        "Which lead do you want to follow, the voice or the page?",
        "Talking to the operator keeps the voice on the line while the archive page rolls past. Retrieving the archive saves the page while the operator’s call drops. Either opens a lead.",
        "In a weather log, a live call can answer a new question. A paper chart preserves a reading for later.");
    private static readonly Ladder Decision = new("decision",
        "Who will hear the reading if you keep the channel open? What is lost if you ground it?",
        "Holding the line lets dispatch hear both voices. Grounding the line silences the valley speaker and leaves Iris off the dispatch log. Choose which consequence you can accept.",
        "A nearby weather desk could relay a disputed report with both accounts, or silence the relay and keep the exchange private.");
    private static readonly Ladder ArchiveDecision = new("archive-decision",
        "Who could challenge the record if you published it? Whose privacy would change?",
        "Publishing lets former crew challenge the packet and exposes three home addresses. Sealing protects those addresses and limits access to the custodian.",
        "A weather club might open its notebooks for public review or let only its keeper see the volunteers’ addresses.");
    private static readonly Ladder Checkpoint = new("checkpoint",
        "Which lead appears on your incident slip?",
        "The receiver decision is recorded. Enter the records room to follow the lead on the slip.",
        "A weather desk might carry a discrepancy from a radio report into the gauge ledger for comparison.");
    private static readonly Ladder Register = new("register",
        "If the register number changes, which value should your print call read?",
        "Store the result of input() and print that value on one line. Try the register in Desk Evidence, then check whether the same code follows changed input.",
        "On a weather desk:\nstation_code = input()\nprint(station_code)\nTry typing WIND-4, then MIST-9.");
    private static readonly Ladder Checker = new("checker",
        "Which part of the first condition lets an issued fare take the same branch as a punched pass?",
        "Trace ISSUED bus fare through the or condition. Keep PUNCHED as boarding evidence, ISSUED for the unused branch, and UNMATCHED for the unknown branch.",
        "At a library, a RESERVED book and a COLLECTED book are different. Test the prefix of COLLECTED atlas and RESERVED map against separate branches.");
    private static readonly Ladder Attribution = new("attribution",
        "Whose words and whose count would each report preserve?",
        "Iris can revise her own sentence in a private draft without public certification. Ada can certify the count for the public file without Iris’s name.",
        "A witness can approve a private statement. A clerk can instead certify an anonymized total for public review.");
    private static readonly Ladder CaseClosed = new("case-closed",
        "What does the case slip carry into the next investigation?",
        "Your attribution is filed and the checker is saved. Open Case 03 to investigate the shutdown.",
        "A report can carry a verified count forward while keeping its underlying testimony private.");
    private static readonly Ladder Loop = new("loop",
        "Which lines run once for each record? Does the print include the original row?",
        "Indent print inside the for loop. Print BOARDED alongside the whole current record so a changed transfer number and stamp stay visible.",
        "A weather log can preserve each original reading:\nfor reading in [\"north 18\", \"east 23\"]:\n    print(\"LOGGED\", reading)");
    private static readonly Ladder PairingHandoff = new("pairing-handoff",
        "What information survived in both printed trays?",
        "Your loop kept each transfer number and stamp. Continue to pairing to compare the two halves.",
        "Keep both the gauge identifier and the reading when carrying rows into another tool.");
    private static readonly Ladder Function = new("function",
        "When should a dock number count? What stops a repeated dock slip counting twice?",
        "In confirmed_count, check that the same transfer appears in boat before counting it. Also check whether that transfer has already been counted. A dock-only or mismatched stub counts zero.",
        "A library counts matched desk and shelf scans once. If desk has A7, A7, B9 and shelf has A7, C2, only A7 counts.");
    private static readonly Ladder Reading = new("reading",
        "Which observation shows a response to something written tonight? Which compares both strips?",
        "Replay both strips and ask the copper line a fresh question. Pin the observation that bears on each voice: a new reply or matching timings. File the transfer and count from your tool.",
        "If a time signal repeats the same cough at the same offset, compare the two recordings. A reply to a newly typed phrase tests the separate live channel.");
    private static readonly Ladder Disposition = new("disposition",
        "What happens to the broadcast and the separate emergency phone under each decision?",
        "Keeping it on air disconnects the all-clear feed and tests a fresh dispatch reading. Decommissioning archives the broadcast, tests the copper phone, then pulls the exhibit fuse.",
        "A museum can keep a display working with the faulty recording disconnected, or archive the display while retaining its separate emergency phone.");
    private static readonly Ladder Practice = new("practice",
        "How does your saved checker handle an unchecked slip and a record you typed yourself?",
        "Run the earned checker on all three unchecked slips. Type a custom record to check the same rules against changed input.",
        "Try a library classifier on READY blue atlas, WAITING red map, and an unfamiliar stamp.");
    private static readonly Ladder Finale = new("finale",
        "What will change when the player types a different clue or chooses the other decision?",
        "Set both test clue fields to values your inspect function handles. Give each clue its own printed finding and each decision its own ending, then run all four tests.",
        "In a greenhouse mystery, inspect(\"dry\") could return \"A cracked tray\" and inspect(\"wet\") could return \"A leaking pipe\". Venting the room and calling the keeper can each print a different ending.");
    private static readonly Ladder Findings = new("findings",
        "Which branch of inspect handles each test clue? What does each return?",
        "Trace the two test values through inspect(clue). Make each return distinct text, then print the returned finding.",
        "Compare clue == \"frost\" with clue == \"mist\" and return a different greenhouse observation for each.");
    private static readonly Ladder Endings = new("endings",
        "What does the script print for decision 1? What changes for decision 2?",
        "Follow the decision branch for each input. Give each branch its own ending text and check what Python prints.",
        "If choice is \"1\", print a caretaker locking the greenhouse. For \"2\", print a gardener opening the vents.");
    private static readonly Ladder Complete = new("complete",
        "Which path would you like to play through first?",
        "Use Play it to walk through either path. Save My mystery as a .py file to run it in ordinary Python.",
        "Run a saved greenhouse story twice, choosing a different decision on the second run.");

    private readonly Func<string[], string, CancellationToken, Task<FieldSelection>> select;

    public FieldDirector() : this(FieldReference.SelectAsync) { }

    internal FieldDirector(Func<string[], string, CancellationToken, Task<FieldSelection>> select) => this.select = select;

    private static Ladder TaskCard(string scene) => scene switch
    {
        "radio.date" => Date,
        "radio.discrepancy" => Gap,
        "radio.choice" => Signals,
        "radio.continue" => new("continue", "What did the green lamp just confirm?", "Contact is established. Press Continue when you’re ready to date the transmission.", "A weather desk first checks that a channel answers, then asks when a reading was made."),
        "radio.route.operator" => Operator,
        "radio.route.archive" => Archive,
        "radio.decision" => Decision,
        "radio.decision.archive" => ArchiveDecision,
        "radio.checkpoint" => Checkpoint,
        "season.register" => Register,
        "season.checker" => Checker,
        "season.attribution" => Attribution,
        "season.case-closed" => CaseClosed,
        "season.loop" => Loop,
        "season.pairing-handoff" => PairingHandoff,
        "season.function" => Function,
        "season.reading" => Reading,
        "season.disposition" => Disposition,
        "season.practice" => Practice,
        "season.finale" => Finale,
        "season.complete" => Complete,
        _ when scene.StartsWith("relay.") => new("relay", "What changes when the input flips?", "Use the Boolean value supplied by the station. Check the result for both input states.", "If storm_watch is True, not storm_watch evaluates to False. The stored storm_watch value stays True."),
        _ => Contact
    };

    private static Ladder Observe(DirectorContext c)
    {
        bool Contains(string text, string fragment) => text.Contains(fragment, StringComparison.OrdinalIgnoreCase);
        bool Failed(string key) => c.FailedChecks?.Contains(key) == true;
        if (c.SceneKey == "season.loop" && (Contains(c.Error, "IndentationError") || Contains(c.Error, "TabError"))) return Loop;
        if (c.SceneKey == "season.finale" && Failed("findings")) return Findings;
        if (c.SceneKey == "season.finale" && Failed("endings")) return Endings;
        if (Regex.IsMatch(c.Error, @"(?m)^NameError: name '(false|true)' is not defined"))
        {
            string hint = RadioDesk.ExplainPythonError(c.Error);
            return new("boolean-case", hint, hint, hint);
        }
        if (Contains(c.Error, "NameError")) return Name;
        if (Contains(c.Error, "SyntaxError") || Contains(c.Error, "IndentationError") || Contains(c.Error, "TabError")) return Syntax;
        if (c.Error.Length != 0) return Error;
        if (string.IsNullOrWhiteSpace(c.Output) && c.SourceCode.Split('\n').Any(line => line.TrimStart().StartsWith('#')) &&
            (Failed("words") || Failed("lines") || Failed("new"))) return Comment;
        return c.SceneKey switch
        {
            "radio.contact" when Failed("hail") && !Failed("words") => Echo,
            "radio.date" when !Failed("lines") && Failed("identity") => Identity,
            "radio.date" when !Failed("lines") && Failed("date") => DateRequest,
            "radio.route.operator" or "radio.route.archive" when Failed("new") && Contains(c.Output, "date") => Stale,
            _ => TaskCard(c.SceneKey)
        };
    }

    internal static string ImmediateFirstFailHint(DirectorContext c) =>
        c.FailureDetail.Length > 0 ? c.FailureDetail : c.OutcomeKind == GradeOutcomeKind.PythonError
        ? RadioDesk.ExplainPythonError(c.Error) : Observe(c).Nudge;

    internal static DirectorCard FixedHint(DirectorContext context) => TaskCard(context.SceneKey).At(context.HelpTier);

    internal Task<DirectorReply> CoachAsync(DirectorContext c, CancellationToken token, bool unsolicited = false)
    {
        if (c.IsFirstFailure && c.OutcomeKind is GradeOutcomeKind.PythonError or GradeOutcomeKind.RequirementNotMet)
        {
            var card = new DirectorCard("first-failure", ImmediateFirstFailHint(c));
            return ChooseAsync(c, [card], card.Text, card, token);
        }
        if (token.IsCancellationRequested || unsolicited && (!c.IsFirstFailure && c.DifficultyMode == "Medium" || c.QuietMode || c.MasteryStreak >= 2))
            return Task.FromResult(new DirectorReply(c.SceneKey, c.TurnVersion, null, null, [],
                new FieldSelection(0, null, "", 0, false, false, token.IsCancellationRequested, null)));
        var observed = Observe(c);
        var task = TaskCard(c.SceneKey);
        DirectorCard[] cards = observed == task || c.HelpTier == 3 || c.Error.Length > 0
            ? [observed.At(c.HelpTier)] : [observed.At(c.HelpTier), task.At(c.HelpTier)];
        string Limit(string value, int max) => value.Length <= max ? value : value[..max];
        string query = observed.Id switch
        {
            "echo" => "I ran the buffered hail unchanged and only got an echo. What should I notice?",
            "stale" => "My two variables are assigned but the receiver is repeating the earlier date question. Which name is being read?",
            "syntax" => "Python stopped with a SyntaxError. How do I check the matching quotation marks and parentheses?",
            "name" => "Python reported NameError. Why did it stop?",
            "comment" => "My starter is a comment with # and sends nothing. What should I notice?",
            "date" => "How do I send two separate lines, one for identification and one for the current date?",
            "identity" => "My date question is there but the station still needs my identification. What should I notice?",
            "date-request" => "My identification is there but the station needs a question about its current date. What should I notice?",
            "discrepancy" => "How can I find how many years separate the two records?",
            _ => observed.Nudge
        };
        query += $"\nScene: {c.SceneKey}\nChecks: {c.ChecksSummary}\nPrediction: {Limit(c.Prediction, 180)}" +
            $"\nOutput: {Limit(c.Output, 320)}\nDiagnostic: {Limit(c.Error, 480)}\nSource: {Limit(c.SourceCode, 420)}";
        return ChooseAsync(c, cards, query, cards[0], token);
    }

    internal Task<DirectorReply> AskAsync(DirectorContext c, string question, CancellationToken token)
    {
        var task = TaskCard(c.SceneKey).At(2);
        var observation = Observe(c).At(2);
        bool Is(string pattern) => Regex.IsMatch(question, pattern, RegexOptions.IgnoreCase);
        bool pythonNot = Is(@"`not`|\bnot\s+(?:True|False|[a-z]+_[a-z0-9_]+)\b|\bnegat(?:e|ion)\b|\bflip(?:ping)?\b.*\bbool");
        string? concept = pythonNot && Is(@"\b(mutate|change|overwrite|reassign|store|modify)\b") ?
            "Good connection. With storm_watch = True, not storm_watch computes False. The name storm_watch still holds True until you assign another value." :
            (pythonNot || Is(@"\b(true|false)\b")) && Is(@"\b(not|false|true)\b.*\b(variable|name|assign|directly|itself)\b|\b(need|require|assign|declare)\b.*\bvariable\b.*\b(not|false|true)\b") ?
            "Yes, you can use the built-in Booleans directly. print(not True) works, as does print(not (5 > 3)). A variable like wind_clear = True lets you reuse a reading." :
            Is(@"\b(if|conditions?|truthiness)\b.*\b(variables?|booleans?|false|strings?)\b|\b(variables?|booleans?|false|strings?)\b.*\b(if|conditions?|truthiness)\b|""False"".*\bFalse\b") ?
            "That connects values to decisions. With lamp_lit = \"False\", an if condition runs because the string has characters. With lamp_lit = False, it skips that branch." :
            Is(@"\b(print|variables?)\b.*\b(arithmetic|expression|add|subtract|math)\b|\b(arithmetic|expression)\b.*\bprint\b") ?
            "Yes. print(reading + 1) computes and prints a new result while reading keeps its stored value." : null;
        if (concept != null)
        {
            var card = new DirectorCard("concept", concept + " Back at this desk: " + task.Text);
            return ChooseAsync(c, [card], question, card, token);
        }
        bool guidance = Is(@"^\s*(?:(?:i['’]m|i am|i)\s+)?(?:not sure(?: what to change)?|what to change|not working|don[’']t know)\s*[?!.]*\s*$") || Is(@"^\s*(?:(?:i['’]m|i am) stuck[,.! ]*)?(?:what(?:['’]s| is)? next|what (?:should|do|can) i (?:do|try|change)(?: next| now)?|what does the station want|which (?:choice|option) (?:is (?:the )?right(?: one)?|should i (?:pick|choose))|i don['’]t understand what this decision is asking me|how (?:should|do|can) i compare (?:the|this) evidence)\s*[?!.]*\s*$")
            || Is(@"^\s*(?:i['’]m|i am) stuck[.! ]*$");
        bool whyQuestion = c.SceneKey is "radio.contact" or "radio.date" &&
            Is(@"\bwhy\b[^?]*(?:closed station|station[^?]*answer|station[^?]*reply)");
        var why = new DirectorCard("why", c.SceneKey == "radio.contact"
            ? "An echo is still just the buffered call. A fresh hail tests for a live reply."
            : "The receiver establishes that a voice answered. Compare the station’s current log date with the evidence you’ve inspected.");
        var sources = c.UnlockedEvidence.Select((card, i) => new DirectorCard($"evidence-{i}", card))
            .Concat(FieldNotebook.LearningPassages(c.LessonLevel)
                .Where(card => !Regex.IsMatch(card, @"(?m)^(?:print\(|[a-z_]+\s*=)"))
                .Select((card, i) => new DirectorCard($"lesson-{i}", card))).ToArray();
        var priorities = whyQuestion ? new[] { why, task, observation } : new[] { task, observation };
        // Use the active task as the referent of short questions such as “what next?”
        bool choice = task.Id is "signals" or "decision" or "archive-decision" or "attribution" or "disposition";
        string query = guidance && choice
            ? "What happens under each choice, and what do I give up with each option? " + TaskCard(c.SceneKey).Question
            : guidance ? $"{question} I’m asking for the next action on this lead: {TaskCard(c.SceneKey).Question}"
            : whyQuestion ? "What does the reply establish, and what can I check about the station’s current date?" : question;
        var ranked = FieldReference.Prepare(sources.Select(card => card.Text).ToArray(), question).Cards
            .Select(passage => sources.First(card => card.Text == passage));
        var cards = priorities.Concat(ranked).DistinctBy(card => card.Text).Take(8).ToArray();
        return ChooseAsync(c, guidance ? [task] : cards, query, guidance ? task : whyQuestion ? why : null, token);
    }

    internal static string MissingFor(string scene) => scene switch
    {
        "radio.contact" or "radio.date" => Missing,
        "radio.route.operator" or "radio.route.archive" or "season.register" or "season.checker" or "season.loop"
            or "season.function" or "season.practice" or "season.finale" =>
                "The records you’ve uncovered don’t answer that yet. Check the evidence on this desk or try your next test.",
        _ => "The records you’ve uncovered don’t answer that yet. Review the evidence on this desk."
    };

    private async Task<DirectorReply> ChooseAsync(DirectorContext c, DirectorCard[] cards, string query,
        DirectorCard? fallback, CancellationToken token)
    {
        var selected = token.IsCancellationRequested
            ? new FieldSelection(0, null, "", 0, false, false, true, null)
            : await select(cards.Select(card => card.Text).ToArray(), query, token).ConfigureAwait(false);
        if (selected.Cancelled || token.IsCancellationRequested)
            return new(c.SceneKey, c.TurnVersion, null, null, cards, selected with { Cancelled = true });

        var picked = selected.Index > 0 && selected.Index <= cards.Length ? cards[selected.Index - 1] : null;
        var card = picked ?? fallback;
        return new(c.SceneKey, c.TurnVersion, card?.Text ?? MissingFor(c.SceneKey), card?.Id, cards, selected, picked == null && fallback != null);
    }
}
