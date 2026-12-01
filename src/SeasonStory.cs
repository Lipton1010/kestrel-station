using System;
using System.Collections.Generic;
using System.Linq;

namespace Kestrel;

internal static class SeasonStory
{
    public static string RegisterId(string route, bool first) => (route, first) switch
    {
        ("operator", true) => "D8",
        ("operator", false) => "62",
        ("archive", true) => "V4",
        _ => "A62"
    };

    public static string Opening(string route, bool first) => (route, first) switch
    {
        ("operator", true) => "The valley dispatcher who logged Iris’s call sets incident tape 17 on the blotter. Ada, the custodian of the records annex, threads it. On the tape Iris says “Wait. I’m still here.” Over her last word a man says “Hut empty.” The dispatcher touches the entry she signed. “I wrote down the louder one.” On the box she has pencilled the flood dispatch register, D8.",
        ("operator", false) => "Ada, the custodian of the records annex, shows you the spare key Iris told you about. It belonged to Iris’s mother, Mae, and has worn a groove in the shelf. Under it lies blue carbon paper stamped 62 / 00:12. The destination went away with the top sheet. Iris turns on the desk lamp. “Mum kept it all those years. You can look up transfer 62. Let me read anything that goes out with my name on it.”",
        ("archive", true) => "Mae, the former driver who called the desk, waits while Ada, the custodian of the records annex, posts a fresh copy with the addresses inked out. Only then does Mae unfold mileage page V4. One trip down the ridge. The next entry is a bridge closure. In the space for a return journey someone has pencilled one word: FERRY. “Iris wrote that,” Mae says. “She’s cataloguing the ridge hut.”",
        _ => "Ada, the custodian who signed for your packet, compares the torn edge of your receipt with the envelope. An exact fit. She opens it on the blotter between you. Inside is the dock half of a boarding slip, one passenger, no name. The jacket number is A62. Ada shuts the door before turning the addresses face up."
    };

    // ───────────────────────── What the player has established ─────────────────────────
    // Wording that states a conclusion is gated on this. Observations are always available.

    /// <summary>What this save has established by the player's own runs and filings.</summary>
    public sealed record Known(string Route, bool First, bool CheckerRepaired, string Attribution, bool ReadingFiled)
    {
        public bool PrivateDraft => Attribution == "iris";
        /// <summary>The paired-slip count exists only once the player has filed a reading that rests on confirmed_count.</summary>
        public bool CountFiled => ReadingFiled;
        /// <summary>The oldest question this save asked whose reply proves the copper line heard it; "" when none yet.</summary>
        public string LiveQuestion { get; init; } = "";
        /// <summary>
        /// How this save earned the chipped mug: "location" (the radio's location lead), "question" (a mug question on the
        /// copper line), or "" (never). Null when the caller did not supply the evidence (older Known.From overload).
        /// </summary>
        public string? Mug { get; init; }
        public bool MugEarned => Mug is "location" or "question";
        /// <summary>The spare boat stub on this save's tray. "99" for saves that already played the r1/r2 tray.</summary>
        public string Spare { get; init; } = "99";
        /// <summary>The player's confirmed_count has passed the pairing probes (SeasonTool is stored).</summary>
        public bool PairingRun { get; init; }
        /// <summary>The player heard Iris, on the copper line, say the ferry pilot let her aboard (a proving ferry reply).</summary>
        public bool AboardHeard { get; init; }
        public static Known Nothing(string route, bool first) => new(route, first, false, "", false);
        /// <summary>Build from the season fields in a save. Older overload: no question, mug or tray detail.</summary>
        public static Known From(string route, bool first, int seasonStep, string seasonChecker, string seasonAttribution, string seasonReading) =>
            new(route, first, seasonChecker.Length != 0 || seasonStep >= 2, seasonAttribution, seasonReading.Length != 0);

        /// <summary>Build from every save field the season wording depends on. Prefer <see cref="Of"/>.</summary>
        public static Known From(string route, bool first, int seasonStep, string seasonChecker, string seasonAttribution, string seasonReading,
            string seasonTool, string seasonQuestions, string routeEvidence, string firstScript, string seasonEvidence)
        {
            var asked = ParseQuestions(seasonQuestions);
            bool located = route == "operator" && routeEvidence.Contains("ridge relay hut", StringComparison.OrdinalIgnoreCase);
            bool mugAsked = asked.Any(a => IrisClassify(a.Question.Trim(), null).Topic == "mug");
            return From(route, first, seasonStep, seasonChecker, seasonAttribution, seasonReading) with
            {
                LiveQuestion = asked.FirstOrDefault(a => ProvesLive(a.Question, a.Answer)).Question ?? "",
                Mug = located ? "location" : mugAsked ? "question" : "",
                Spare = SpareStub(route, first, firstScript, seasonEvidence),
                PairingRun = seasonTool.Length != 0,
                AboardHeard = asked.Any(a => IrisClassify(a.Question.Trim(), null).Topic == "ferry" && ProvesLive(a.Question, a.Answer))
            };
        }

        /// <summary>Everything this save has established, read straight from the save.</summary>
        public static Known Of(RadioState radio) => From(radio.Route, radio.RouteFirstChoice, radio.SeasonStep, radio.SeasonChecker,
            radio.SeasonAttribution, radio.SeasonReading, radio.SeasonTool, radio.SeasonQuestions, radio.RouteEvidence, radio.FirstScript,
            radio.SeasonEvidence);
    }

    /// <summary>The SeasonQuestions save field ("question\tanswer" per line, oldest first) as pairs.</summary>
    public static (string Question, string Answer)[] ParseQuestions(string seasonQuestions) =>
        seasonQuestions.Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split('\t', 2)).Where(p => p.Length == 2).Select(p => (p[0], p[1])).ToArray();

    /// <summary>The corroborating scene as observations only. Kept for callers (and the field-desk holdout) that have no progress.</summary>
    public static string Corroboration(string route, string evidence) => CorroborationObservation(route, evidence);

    /// <summary>The corroborating scene, with its conclusion appended only once this save has earned it.</summary>
    public static string Corroboration(string route, string evidence, Known known)
    {
        string observed = CorroborationObservation(route, evidence, known);
        string? earned = CorroborationConclusion(route, evidence, known);
        return earned == null ? observed : observed + " " + earned;
    }

    private static string CorroborationKind(string route, string evidence) => route == "operator"
        ? evidence.Contains("ridge relay hut", StringComparison.OrdinalIgnoreCase) ? "location" : "voice"
        : evidence.Contains("441", StringComparison.Ordinal) ? "maintenance" : "signoff";

    private static string CorroborationObservation(string route, string evidence, Known? known = null) => CorroborationKind(route, evidence) switch
    {
        "location" => "Iris draws the chip on her enamel mug. Ada turns over a kitchen photograph dated the night of the flood. Same chip, beside three white mugs. The picture shows mugs and no faces. Does a mug on a shelf put a person in the room?",
        "voice" => VoiceObservationFor(known),
        "maintenance" => "Ada follows ticket 441 with a finger on the wiring sheet. The test drum feeds the valley speaker. A separate copper pair runs straight to the telephone. The repair box has no signature. If one circuit failed, what could the other still carry?",
        _ => "Ada holds the sign-off sideways to the lamp. The second “plus one” is printed backwards: the page was folded while the ink was wet. The fare column has one entry. The BOARDED column beside it is blank. Does a blank box mean nobody boarded, or that nobody wrote it down?"
    };

    private static string? CorroborationConclusion(string route, string evidence, Known known) => CorroborationKind(route, evidence) switch
    {
        "location" when known.ReadingFiled => "Your filed reading puts the fourth mug’s owner on the copper line tonight.",
        "voice" when known.LiveQuestion.Length != 0 => VoiceConclusion(known.LiveQuestion),
        "maintenance" when known.ReadingFiled => "The drum could tell the valley the hut was empty while the phone was still carrying a voice.",
        "signoff" when known.CheckerRepaired => "Your checker calls an issued fare UNUSED: a fare is a reservation, not a boarding.",
        _ => null
    };

    // The voice route's register scene: what is on the blotter and a prediction to make. The experiment is the player's.
    // It makes no claim about whether anything has been asked yet: the text is pinned and must stay true as the save goes on.
    private const string VoiceTimingCard = "Ada lays the old cassette’s timing card on the blotter: cough at 0.0 s, cough at 0.8 s, “hut empty” at 1.9 s. Iris told you the other voice coughs the same way every time.";
    private const string VoicePrediction = " If you asked her to say words that are not on the cassette, which of the two sounds would you expect to change?";
    private const string VoiceObservation = VoiceTimingCard + VoicePrediction;
    // Round 3 pinned this, and pasted it over finished r2 saves that had already asked their questions.
    private const string R3VoiceObservation = "Ada lays the old cassette’s timing card on the blotter: cough at 0.0 s, cough at 0.8 s, “hut empty” at 1.9 s. Iris told you the other voice coughs the same way every time. Nobody has asked her anything new yet. If you asked her to say words that are not on the cassette, which of the two sounds would you expect to change?";

    /// <summary>The timing card, plus the prediction only while this save has no live question of its own.</summary>
    private static string VoiceObservationFor(Known? known) =>
        known is { LiveQuestion.Length: > 0 } ? VoiceTimingCard : VoiceObservation;

    private static string VoiceConclusion(string liveQuestion) =>
        $"You asked “{liveQuestion}”. The copper line’s reply followed your words. The call button pressed again printed {DrumLine} The cough did not change.";

    /// <summary>Conclusions this save has earned, in the order the player earned them. Each is safe to pin once.</summary>
    public static string[] EarnedConclusions(Known known, string evidence)
    {
        var lines = new List<string>();
        if (known.CheckerRepaired)
            lines.Add("Your checker printed UNUSED for an issued fare and BOARDED only for punched records. A fare alone never counts a passenger.");
        if (known.ReadingFiled)
        {
            lines.Add($"Your filed count: one passenger on transfer 62, from your confirmed_count on the tray. Stub {known.Spare} has no dock half and stays unconfirmed.");
            lines.Add("You filed the copper-line voice as speaking tonight and the all-clear as a recording.");
        }
        string? scene = CorroborationConclusion(known.Route, evidence, known);
        if (scene != null) lines.Add(scene);
        return lines.ToArray();
    }

    /// <summary>
    /// Rewrites conclusions that r1 builds pinned into SeasonEvidence before the player earned them.
    /// Safe to call on every load; text already in the new wording is unchanged.
    /// </summary>
    public static string UpgradeEvidence(string evidence, Known known)
    {
        if (evidence.Length == 0) return evidence;
        foreach (var (old, kind) in LeakedR1)
        {
            if (!evidence.Contains(old, StringComparison.Ordinal)) continue;
            string replacement = kind switch
            {
                "location" => Corroboration("operator", "ridge relay hut", known),
                "voice" => Corroboration("operator", "", known),
                _ => Corroboration("archive", "", known)
            };
            evidence = evidence.Replace(old, replacement, StringComparison.Ordinal);
        }
        if (!known.ReadingFiled)
            evidence = evidence.Replace(R1AdaQuote, CaseSlipQuote(false, known), StringComparison.Ordinal);
        // r2 pinned the yellow-thread experiment as if the player had run it, and the desk's pairing verdict as a fact.
        // r3 replaced that experiment with a prediction claiming nobody had asked Iris anything, even on saves that had.
        string conclusion = known.LiveQuestion.Length != 0 ? VoiceConclusion(known.LiveQuestion) : "";
        if (conclusion.Length != 0)
            evidence = evidence.Replace(R2VoiceConclusion, conclusion, StringComparison.Ordinal);
        foreach (string old in new[] { R2VoiceObservation, R3VoiceObservation })
        {
            if (!evidence.Contains(old, StringComparison.Ordinal)) continue;
            // A save that already asked keeps the timing card and, once, the conclusion that quotes its own question.
            string replacement = VoiceObservationFor(known);
            if (conclusion.Length != 0 && !evidence.Contains(conclusion, StringComparison.Ordinal)) replacement += " " + conclusion;
            evidence = evidence.Replace(old, replacement, StringComparison.Ordinal);
        }
        if (conclusion.Length != 0)
            evidence = evidence.Replace(VoiceObservation, VoiceTimingCard, StringComparison.Ordinal);
        evidence = evidence.Replace(LegacyPairingPin, $"Your confirmed_count passed the desk’s pairing probes on the tray of dock half 62, boat half 62 and spare boat stub {known.Spare}. (Its receipts from that run were not kept.)", StringComparison.Ordinal);
        // r0–r3 closings had Iris claim the crossing and restate her sentence as if the player had reconciled the two.
        evidence = evidence.Replace(LegacyIrisCarbon, IrisCarbon(known), StringComparison.Ordinal)
            .Replace(LegacyIrisVoice, IrisVoice, StringComparison.Ordinal);
        return UpgradeEnding(evidence, known);
    }

    /// <summary>
    /// Rewrites a stored disposition ending (SeasonEnding, or the copy pinned in SeasonEvidence) so the chipped mug appears
    /// only on saves that earned it. Needs a Known built by the full <see cref="Known.From(string, bool, int, string, string, string, string, string, string, string, string)"/>
    /// or <see cref="Known.Of"/>; with the older overload (Mug unknown) the text is unchanged. Idempotent.
    /// </summary>
    public static string UpgradeEnding(string ending, Known known)
    {
        if (known.Mug == null || known.MugEarned || ending.Length == 0) return ending;
        foreach (bool iris in new[] { true, false })
            ending = ending.Replace(LegacyCard(iris), Card(iris, known.Route, known.First, known), StringComparison.Ordinal);
        return ending;
    }

    private const string R2VoiceObservation = "Ask Iris to say “yellow thread.” She says it, then laughs. Under her laugh a man coughs twice and says “hut empty.” Ada lays the old cassette’s timing card beside it: the two coughs sit at the same gap, to the tenth of a second. Which of the two sounds changed when you asked for something new?";
    private const string R2VoiceConclusion = "Only the woman’s voice answered you. The cough never changed.";
    private const string LegacyPairingPin = "Transfer 62 counts once. When the stamps disagree, the passenger remains unconfirmed.";

    private static readonly (string Old, string Kind)[] LeakedR1 =
    [
        ("Iris draws the chip on her enamel mug. Ada turns over a kitchen photograph dated the night of the flood. Same chip, beside three white mugs. It puts the mug at the hut that night. The picture shows no faces.", "location"),
        ("Ask Iris to say “yellow thread.” She says it, then laughs. Under her laugh the man coughs twice and says “hut empty.” The old cassette has both coughs at exactly the same gap. Only Iris answered you.", "voice"),
        ("Ada holds the sign-off sideways to the lamp. The second “plus one” is backwards. Both marks came from the same wet entry. Someone bought one fare. Nobody ticked the boarding box.", "signoff")
    ];
    private const string R1AdaQuote = "Ada’s certified excerpt: one passenger, transfer 62. The name stays covered.";

    public const string RecordsPrompt = "Ada wheels the register reader over. Which number is written on the object in front of you? Type it in the Register number box beside Run, not in the editor: that box is what input() receives. Have Python print what input() returns.";
    public const string RulePrompt = "Behind the register entry Ada finds four records clipped together and lays them on the blotter. Mae, who drove the valley van the night of the flood, asks a small question. “Would you count me on a bus because I bought the ticket?”";
    public const string RuleInstruction = "Run all records and compare each printed verdict with its record. In the starter, the test after the first if, on line 2, decides which records print BOARDED. Find the disagreement, change the checker and run again.";
    public const string FareReaction = "Mae turns the fare under the lamp. “I bought this ticket. That tells you I paid. It doesn’t tell you I got on.”";
    public const string FareRepair = "Line 2 sends an issued fare to BOARDED, so the UNUSED branch never gets it. An issued fare only shows payment. Change the first condition and run the records again.";
    public const string FareResolved = "Mae slides the fare away from the punched passes. “Good. I bought my daughter a seat. That didn’t get her across the bridge.”";
    // Kept for older saves and reference text; no longer shown before the player runs the checker.
    public const string Counterexample = "The spare fare still has its corner. A punched pass has a hole right through it. A rule that admits both would put somebody on a van they never boarded. Try the unused fare again after your repair.";
    public const string AttributionPrompt = "Iris offers to read your draft alone. Ada can certify an anonymous count for the public file. Whose account do you want the exhibit to carry?";
    /// <summary>The attribution prompt for this route. The sealed-archive route has not met Iris yet, so it says who she is.</summary>
    public static string AttributionPromptFor(string route, bool first) => (route, first) == ("archive", false)
        ? "Iris, who is cataloguing the ridge hut, offers to read your draft alone. Ada can certify an anonymous count for the public file. Whose account do you want the exhibit to carry?"
        : AttributionPrompt;
    public static string Attribution(bool privateDraft) => privateDraft
        ? "Iris reads your draft alone. She strikes out one sentence so hard the nib tears the paper. Under it she writes “I stayed to answer the phone.” She initials those six words. “You can use that much.”"
        : "Ada covers the passenger’s name with a strip of card before she makes the excerpt. The stamp leaves a dent you can feel from the back. “I’ll certify the count. That’s as far as the paper takes me.”";

    public static string RidgeHandoff(string route, bool first) => (route, first) switch
    {
        ("operator", true) => "Iris is sorting the drawers at the ridge hut. “Ring the copper extension when you need me. I’ll be by the phone.”",
        ("operator", false) => "Iris leaves the records annex for the ridge relay hut to finish cataloguing. Before she goes, she taps the extension on Ada’s desk. “Ring this when you need me. I’ll answer on the copper phone at the hut.”",
        _ => ""
    };

    public static string CaseTwoClosing(bool privateDraft, string route, bool first)
    {
        string handoff = RidgeHandoff(route, first);
        if ((route, first) == ("operator", true))
        {
            string choice = privateDraft
                ? Attribution(true).Replace("Iris reads your draft alone.", "Ada takes the draft up to the ridge hut, where Iris reads it alone.", StringComparison.Ordinal)
                : Attribution(false);
            return choice + "\n\n" + handoff;
        }
        return Attribution(privateDraft) + (handoff.Length == 0 ? "" : "\n\n" + handoff);
    }

    public static string? RegisterEntry(string id) => id.ToUpperInvariant() switch
    {
        "D8" => "FLOOD DISPATCH REGISTER · D8 · 14 NOV 1998\n23:40  Ridge hut microphone out (water). Ticket 441.\n23:56  Ridge: three staff passes returned. One fare issued.\n23:58  Valley speaker, from ridge: “Hut empty.” Entered: ALL CLEAR.\n23:58  Van 3 down the ridge road.\n23:59  Copper line 2 still open. See incident 17.\n" + Clipped,
        "62" => "FERRY TRANSFER REGISTER · No. 62\nDock stamp    15 Nov 1998 · 00:12 (valley clock)\nBoat stamp    15 Nov 1998 · 00:12\nPassengers    1\nLanding       lower landing · two households waiting\nName          ______ (not entered)\n" + Clipped,
        "V4" => "MILEAGE BOOK · VAN 3 · PAGE V4\n23:58  Ridge hut to valley. 3 passengers (staff).\n00:05  Bridge closed. Road register R-14.\n        Return journey: (blank). Pencil: FERRY\n        See dock register, transfer 62.\n" + Clipped,
        "A62" => "FERRY JACKET · A62\nContents      dock half of transfer 62\nStamp         15 Nov 1998 · 00:12 · one passenger\nName          (none)\nBoat half     not in jacket. See dock register.\n" + Clipped,
        "TEST-7" => "TEST-7 · reader calibration card\n“If this prints, the reader follows what you type.”",
        _ => null
    };
    private const string Clipped = "Clipped behind the entry: a bus fare, a staff pass, ferry slip 62 and a loose dock half.";

    public static string RegisterObject(string route, bool first) => (route, first) switch
    {
        ("operator", true) => "tape box",
        ("operator", false) => "carbon",
        ("archive", true) => "mileage page",
        _ => "jacket"
    };

    /// <summary>What the physical record looks like: a title, one detail, and its mark (0 corner intact, 1 punched, 2 torn).</summary>
    public static (string Title, string Detail, int Mark) RecordObject(string record)
    {
        string r = record.Trim();
        switch (r)
        {
            case "ISSUED bus fare": return ("BUS FARE · VAN 3", "issued 23:56", 0);
            case "PUNCHED staff pass": return ("STAFF PASS", "returned 23:56", 1);
            case "PUNCHED ferry slip 62 15 November 00:12": return ("FERRY SLIP 62", "15 Nov · 00:12", 1);
            case "UNMATCHED dock half": return ("DOCK HALF", "dock stamp only", 2);
        }
        string word = r.Split(' ', 2)[0];
        string rest = r.Length > word.Length ? r[word.Length..].Trim() : r;
        if (rest.Length > 22) rest = rest[..22];
        int mark = word.Equals("PUNCHED", StringComparison.OrdinalIgnoreCase) ? 1 : word.Equals("ISSUED", StringComparison.OrdinalIgnoreCase) ? 0 : 2;
        return (rest.ToUpperInvariant(), mark == 2 ? "no matching half" : mark == 1 ? "stamped" : "issued", mark);
    }
    public static string MarkName(int mark) => mark switch { 0 => "corner intact", 1 => "punched through", _ => "torn, no other half" };

    /// <summary>The case-2 closing slip as it reads when case 2 closes (checker repaired, no count filed yet).</summary>
    public static string CaseSlip(string route, bool first, bool privateDraft) =>
        CaseSlip(route, first, privateDraft, new Known(route, first, true, privateDraft ? "iris" : "ada", false));

    /// <summary>The case-2 slip, worded for what this save has established. The count appears only after a filed reading.</summary>
    public static string CaseSlip(string route, bool first, bool privateDraft, Known known)
    {
        string id = RegisterId(route, first);
        string fact = id switch
        {
            "D8" => "Register D8 shows the all-clear entered at 23:58 while copper line 2 was still open.",
            "62" => "Register 62 records one passenger at 00:12, with no name entered.",
            "V4" => "Mileage page V4 shows one trip down, a bridge closure, and a blank return.",
            _ => "Jacket A62 holds a dock half stamped one passenger, no name. Its boat half is not in the jacket."
        };
        string checker = known.CheckerRepaired
            ? "Your checker printed UNUSED for an issued fare and BOARDED only for punched records."
            : "Your checker has not yet told an issued fare from a punched one.";
        string open = known.CountFiled
            ? "· Your filed reading: a dock half and a boat half agree on transfer 62."
            : "· Did anyone cross after the bridge closed? No dock half and boat half have been paired yet.";
        return $"CASE 02 · THE RECORDS ROOM · CLOSED\n\nESTABLISHED\n· {fact}\n· {checker}\n\nYOU CAN QUOTE\n· {CaseSlipQuote(privateDraft, known)}\n\nSTILL OPEN\n{open}\n\nNEXT LEAD\n· {CaseTwoNextLead(route, first)}";
    }

    public static string CaseTwoNextLead(string route, bool first) => (route, first) switch
    {
        ("operator", true) => "Why did the valley hear an all-clear while copper line 2 was still open?",
        ("operator", false) => "Could the missing half of the ferry slip confirm the crossing recorded on the carbon?",
        ("archive", true) => "What can the ferry slips tell us about the return trip missing from the mileage page?",
        _ => "Can Ada find a boat half that matches the dock half in jacket A62?"
    };

    private static string CaseSlipQuote(bool privateDraft, Known known) => privateDraft
        ? "Iris, in her own hand: “I stayed to answer the phone.” Nothing else in her name."
        : known.CountFiled
            ? "Ada’s certified excerpt: one passenger, transfer 62, confirmed by a matching dock and boat half. The name stays covered."
            : "Ada’s certified excerpt: the passenger count exactly as the dock stamp gives it. The name stays covered.";

    public const string ShutdownPrompt = "The van passes are in one tray. Two ferry slips sit in another, on opposite sides of midnight from the passes. Mae puts a finger on the clock face. “The bridge went before twelve. My daughter was still up there after.” Lay the records side by side.";
    public const string LoopPrompt = "One ferry slip came from the dock, one from the boat. Read every row. Keep the transfer numbers visible. Could two sightings of one number be a single journey?";
    public const string FunctionPrompt = "Ada slips in a spare boat stub with a different number. Mae turns it over. “Somebody tore this off a boat. Does that mean somebody crossed?”";
    /// <summary>Instruction for the pairing (Function) step. Asks; does not state the counting rule.</summary>
    public const string FunctionInstruction = "On the tray: dock 62, boat 62, and boat stub 99 with no dock half. How many people does that paper show crossing? Now picture it the other way round: a dock half with no boat half. Change the test call to try that, compare what confirmed_count returns with what the paper shows, and repair it.";
    public const string ShutdownSetup = "Ada threads two strips through the desk reader. One is the valley dispatch cassette from 14 November 1998. The other is the strip the demonstration desk printed tonight when its call button rang. Beside them the copper extension’s line is open; its meter jumps in short bursts, the way it does for speech. The paired ferry slips from your function lie on the tray.";
    public const string ShutdownInstruction = "Replay the strips as often as you like and ask the copper line a question of your own. Then file your reading: which voice is speaking tonight, which is a recording, and what the paired slips confirm.";
    public const string DecideInstruction = "Your reading is filed. Now decide what happens to the desk itself.";
    /// <summary>The r1/r2 tray (spare stub 99). New code uses <see cref="TrayFor"/>.</summary>
    public const string Tray = "TRAY · dock half 62 (00:12) · boat half 62 (00:12) · spare boat stub 99 (no dock half)";
    public const string DrumLine = "0.0 s cough · 0.8 s cough · 1.9 s “Hut empty.”";

    // ───────────────────────── The tray and the pairing function ─────────────────────────
    // Transfer 62 is the story's crossing and never changes. The spare boat stub and the second probe pair vary per save.

    private static readonly string[] SparePool = ["23", "31", "38", "44", "47", "53", "58", "71", "84", "86", "93", "96"];

    /// <summary>
    /// The spare boat stub for this save. A number already pinned in the notebook wins; saves that played the r1/r2 tray keep
    /// 99; otherwise a stable hash of the route and the player's first radio script picks one (never 62).
    /// </summary>
    public static string SpareStub(string route, bool first, string firstScript, string seasonEvidence)
    {
        var pinned = System.Text.RegularExpressions.Regex.Match(seasonEvidence, @"spare boat stub (\d{2})\b");
        if (pinned.Success) return pinned.Groups[1].Value;
        if (seasonEvidence.Contains(LegacyPairingPin, StringComparison.Ordinal)) return "99";
        return SparePool[Fnv($"{route}|{first}|{firstScript.Replace("\r", "")}") % (uint)SparePool.Length];
    }

    private static uint Fnv(string text)
    {
        uint h = 2166136261;
        foreach (char c in text) { h ^= c; h *= 16777619; }
        return h;
    }

    public static string TrayFor(string spare) =>
        $"TRAY · dock half 62 (00:12) · boat half 62 (00:12) · spare boat stub {spare} (no dock half)";

    /// <summary>The pairing step's instruction for this save's tray. Asks; does not state the counting rule.</summary>
    public static string FunctionInstructionFor(string spare) =>
        $"On the tray: dock 62, boat 62, and boat stub {spare} with no dock half. How many people does that paper show crossing? Now picture it the other way round: a dock half with no boat half. Change the test call to try that, compare what confirmed_count returns with what the paper shows, and repair it.";

    /// <summary>One set of slips the desk hands the player's confirmed_count, and what that paper shows by hand.</summary>
    public sealed record PairingProbe(string Label, (string Number, string Stamp)[] Rows, int Paper)
    {
        public string Call => "confirmed_count([" + string.Join(", ", Rows.Select(r => $"('{r.Number}', '{r.Stamp}')")) + "])";
    }

    /// <summary>
    /// The probes for this save's tray, in order: the story tray itself, a duplicated dock half, a mismatched pair, the
    /// reversed case (dock half only), and two genuine pairs. Numbers other than 62 come from this save's spare.
    /// </summary>
    public static PairingProbe[] PairingProbes(string spare)
    {
        int at = Array.IndexOf(SparePool, spare);
        string other = spare == "99" ? "79" : SparePool[(at < 0 ? 0 : at + 5) % SparePool.Length];
        return
        [
            new("the tray", [("62", "dock"), ("62", "boat"), (spare, "boat")], 1),
            new("a second dock half for 62", [("62", "dock"), ("62", "boat"), ("62", "dock")], 1),
            new($"dock 62 with boat {spare}", [("62", "dock"), (spare, "boat")], 0),
            new($"dock {spare} with no boat half", [(spare, "dock"), ("62", "boat")], 0),
            new($"62 and {other} on both halves", [("62", "dock"), ("62", "boat"), (other, "dock"), (other, "boat")], 2),
        ];
    }

    /// <summary>Python to append to the player's source: prints the marker, then one line per probe call.</summary>
    public static string PairingProbeCode(IReadOnlyList<PairingProbe> probes, string marker) =>
        $"\nprint({Py(marker)})\n" + string.Join("\n", probes.Select(p => $"print({p.Call})")) + "\n";

    /// <summary>Reads the probe output back (lines after the last marker). Null when the marker or a line is missing.</summary>
    public static (PairingProbe Probe, string Returned)[]? PairingResults(IReadOnlyList<string> lines, IReadOnlyList<PairingProbe> probes, string marker)
    {
        int at = -1;
        for (int i = 0; i < lines.Count; i++) if (lines[i].Trim() == marker) at = i;
        if (at < 0 || lines.Count - at - 1 < probes.Count) return null;
        return probes.Select((p, i) => (p, lines[at + 1 + i].Trim())).ToArray();
    }

    /// <summary>Raw receipts: each call and what it returned. No interpretation.</summary>
    public static string PairingReceipts(IReadOnlyList<(PairingProbe Probe, string Returned)> results) =>
        string.Join("\n", results.Select(r => $"{r.Probe.Call}  →  {(r.Returned.Length == 0 ? "(nothing)" : r.Returned)}    · {r.Probe.Label}"));

    /// <summary>
    /// Null when every call returned what its paper shows by hand. Otherwise names the first call that differs and asks the
    /// player to lay that paper out; never states the counting rule or the expected number.
    /// </summary>
    public static string? PairingProblem(IReadOnlyList<(PairingProbe Probe, string Returned)>? results)
    {
        if (results == null) return "The desk could not read a count for every set of slips. Keep confirmed_count returning a number, and check the probes ran.";
        foreach (var (probe, returned) in results)
            if (!int.TryParse(returned, out int n) || n != probe.Paper)
                return $"{probe.Call} returned {(returned.Length == 0 ? "nothing" : returned)} ({probe.Label}). Lay those slips out by hand. How many people does that paper show crossing?";
        return null;
    }

    /// <summary>Status line after the probes pass. Neutral: what ran, where the receipts are.</summary>
    public static string PairingPassed(int probes) =>
        $"confirmed_count ran on {probes} sets of slips, including the tray. Its receipts are below. Read them against the paper.";

    /// <summary>The notebook pin for a passed pairing run: the tray and the raw receipts, in the player's terms.</summary>
    public static string PairingPin(string spare, IReadOnlyList<(PairingProbe Probe, string Returned)> results) =>
        $"Your confirmed_count, run on the tray of dock half 62, boat half 62 and spare boat stub {spare}:\n" + PairingReceipts(results);

    public static string Strips(int replays) => replays <= 0 ? "" :
        $"REPLAY {replays}\nSTRIP A · valley dispatch cassette · 14 Nov 1998\n  All-clear: {DrumLine} · then 11 s with no voice\n" +
        $"STRIP B · demonstration desk · printed tonight\n  {DrumLine}\n  copper line, 2.4 s: “Can somebody stay with me?”" +
        (replays > 1 ? $"\nReplays 1–{replays}: every timing printed the same." : "");

    /// <summary>The shutdown opening. Before the pairing function has run, the slips on the tray are not yet paired.</summary>
    public static string ShutdownSetupFor(bool pairingRun) => pairingRun ? ShutdownSetup
        : ShutdownSetup.Replace("The paired ferry slips from your function lie on the tray.", "The ferry slips lie on the tray, not yet paired.", StringComparison.Ordinal);

    /// <summary>The shutdown instruction when the strips, the copper line and the pairing function are open together.</summary>
    public static string ShutdownInstructionFor(bool pairingRun) => pairingRun
        ? "Replay the strips as often as you like and ask the copper line a question of your own, in either order. Then file your reading: pin one line you observed to each voice, and enter what your confirmed_count returned for the tray."
        : "Replay the strips, ask the copper line a question of your own, and run confirmed_count on the tray, in any order. Then file your reading: pin one line you observed to each voice, and enter what your confirmed_count returned for the tray.";

    // ───────────────────────── Observed lines the player can pin to a voice ─────────────────────────

    /// <summary>
    /// One line the player has observed this shutdown. Id is stable across loads (questions are append-only). About is the
    /// sound the line records: "copper", "drum" or "" (neither, e.g. the silence).
    /// </summary>
    public sealed record Observation(string Id, string About, string Text);

    /// <summary>
    /// Every line the player has observed so far, in the order they appear on the desk: the replayed strips (once replayed),
    /// then for each question the copper line's reply and the call button pressed after it. List all of them in both pin
    /// pickers; do not pre-filter by voice.
    /// </summary>
    public static Observation[] ObservedLines(int replays, IReadOnlyList<(string Question, string Answer)> asked)
    {
        var lines = new List<Observation>();
        if (replays > 0)
        {
            lines.Add(new("A-drum", "drum", $"STRIP A · 1998 cassette: {DrumLine}"));
            lines.Add(new("A-silence", "", "STRIP A · 1998 cassette: 11 s with no voice after “Hut empty.”"));
            lines.Add(new("B-drum", "drum", $"STRIP B · printed tonight: {DrumLine}"));
            lines.Add(new("B-copper", "copper", "STRIP B · printed tonight, copper line, 2.4 s: “Can somebody stay with me?”"));
            if (replays > 1) lines.Add(new("repeat", "drum", $"Replays 1–{replays}: every timing printed the same."));
        }
        for (int i = 0; i < asked.Count; i++)
        {
            var (q, a) = asked[i];
            lines.Add(new($"Q{i + 1}", "copper", $"You asked “{q}” · copper line: “{a}”"));
            lines.Add(new($"Q{i + 1}-button", "drum", $"After “{q}”, call button pressed again: {DrumLine}"));
        }
        return lines.ToArray();
    }

    /// <summary>A short label for a pin picker (the line, clipped).</summary>
    public static string ObservationLabel(Observation line) => line.Text.Length <= 90 ? line.Text : line.Text[..89].TrimEnd() + "…";

    /// <summary>
    /// Null when the pinned line supports the attribution ("live" or "recorded") for that voice ("copper" or "drum").
    /// Otherwise a reason, quoting the line, that does not name the right line.
    /// </summary>
    public static string? PinProblem(string voice, string attribution, Observation? pin, IReadOnlyList<(string Question, string Answer)> asked)
    {
        string who = voice == "copper" ? "the copper-line voice" : "the all-clear";
        if (pin == null) return $"Pin one line you observed to {who}.";
        string quoted = $"“{Clip(pin.Text, 14)}”";
        if (pin.About == "")
            return $"{quoted} comes after the all-clear has finished. It doesn’t show how either voice was made. Pin a line where {who} itself sounds.";
        if (pin.About != voice)
            return $"{quoted} is about {(pin.About == "copper" ? "the copper line" : "the all-clear")}, not {who}. Pin a line where {who} itself sounds.";
        if (voice == "copper")
        {
            if (pin.Id == "B-copper")
                return $"{quoted} is printed on tonight’s strip, but a strip can play back something said long ago. What did the copper line do that a strip printed earlier could not?";
            int index = int.TryParse(pin.Id.AsSpan(1), out int n) ? n - 1 : -1;
            if (index < 0 || index >= asked.Count) return "That question is not in this shutdown’s log. Pin a line from the desk.";
            var (q, a) = asked[index];
            bool proves = ProvesLive(q, a);
            if (attribution == "live")
                return proves ? null : $"{quoted}: a strip printed before tonight could say that. Pin a reply that could only follow your own words.";
            return proves
                ? $"{quoted} followed words you wrote tonight. It can’t show the copper line is a recording."
                : $"{quoted} could come from a strip or a person. It doesn’t show the copper line is a recording.";
        }
        bool repeats = pin.Id is "A-drum" or "repeat" || pin.Id.EndsWith("-button", StringComparison.Ordinal);
        if (attribution == "recorded")
            return repeats ? null
                : $"{quoted} is tonight’s strip on its own. Which line shows the same sound existed before tonight, or stayed the same after you spoke?";
        return $"{quoted} shows the same timings as the 1998 cassette. It can’t show the all-clear is speaking tonight.";
    }

    /// <summary>What the player filed: an attribution for each voice, the line pinned to each, the count and transfer.</summary>
    public sealed record Reading(string Copper, string Drum, string CopperPin, string DrumPin, string Count, string Transfer);

    /// <summary>Value for the SeasonReading save field once a reading is filed (non-empty, so "filed" checks still work).</summary>
    public static string FiledReading(Reading reading) =>
        string.Join('\t', "filed", reading.CopperPin, reading.DrumPin, reading.Count.Trim(), reading.Transfer.Trim().TrimStart('#'));

    /// <summary>Parses SeasonReading. A pre-r3 save stored just "filed": the pins come back empty.</summary>
    public static (string CopperPin, string DrumPin, string Count, string Transfer) FiledPins(string seasonReading)
    {
        var p = seasonReading.Split('\t');
        string At(int i) => p.Length > i ? p[i] : "";
        return (At(1), At(2), At(3), At(4));
    }

    /// <summary>
    /// Null when the reading holds. Every evidence test is order-independent: the strips, the copper question and the pairing
    /// function may be done in any order; each must be done before filing. Pins must support their voice's attribution.
    /// </summary>
    public static string? ReadingProblem(Reading reading, int replays, IReadOnlyList<(string Question, string Answer)> asked, Known known)
    {
        string? voices = ReadingProblem(reading.Copper, reading.Drum, "1", "62", replays, asked);
        if (voices != null) return voices;
        var lines = ObservedLines(replays, asked);
        Observation? Find(string id) => lines.FirstOrDefault(l => l.Id == id);
        string? pin = PinProblem("copper", reading.Copper, Find(reading.CopperPin), asked)
            ?? PinProblem("drum", reading.Drum, Find(reading.DrumPin), asked);
        if (pin != null) return pin;
        if (!known.PairingRun)
            return "Run your confirmed_count on the tray first. The count you file should be what your function returns, not a guess from the desk.";
        return CountProblem(reading.Count, reading.Transfer, known.Spare);
    }

    private static string? CountProblem(string count, string transfer, string spare)
    {
        if (count.Trim().Length == 0 || transfer.Trim().Length == 0) return "Enter a passenger count and a transfer number.";
        bool number = int.TryParse(count.Trim(), out int n);
        if (!number || n != 1)
            return !number
                ? "Enter the count as a number. What does your confirmed_count return for the slips on the tray?"
                : n > 1
                    ? $"You entered {n}. On the tray, 62 is on a dock half and on a boat half; stub {spare} has a boat half only. What does your confirmed_count return for that tray?"
                    : $"You entered {n}. Which number on the tray appears on both a dock half and a boat half? What does your confirmed_count return when one does?";
        string t = transfer.Trim().TrimStart('#');
        if (t != "62")
            return t == spare ? $"Stub {spare} has no dock half on the tray. Which number appears on both halves?"
                : "Read the numbers on the tray. Which one appears on a dock half and a boat half?";
        return null;
    }

    /// <summary>
    /// Ada's record of a filed reading, quoting the lines the player pinned. For a pre-r3 save (no pins) it restates only
    /// what the player chose. Replaces the fixed ReadingRecord.
    /// </summary>
    public static string ReadingRecordFor(string seasonReading, int replays, IReadOnlyList<(string Question, string Answer)> asked)
    {
        var (copperPin, drumPin, count, transfer) = FiledPins(seasonReading);
        var lines = ObservedLines(replays, asked);
        string? Quote(string id) => lines.FirstOrDefault(l => l.Id == id)?.Text;
        string? copper = Quote(copperPin), drum = Quote(drumPin);
        if (count.Length == 0) count = "1";
        if (transfer.Length == 0) transfer = "62";
        if (copper == null || drum == null)
            return $"Your reading, in Ada’s hand: the copper-line voice is speaking tonight; the all-clear is a recording; {count} passenger on transfer {transfer}, from your confirmed_count. (Filed before the desk kept which lines you cited.)";
        return $"Your reading, in Ada’s hand.\nCopper-line voice: speaking tonight. You cited: {copper}\nAll-clear: a recording. You cited: {drum}\nPaired slips: {count} passenger on transfer {transfer}, from your confirmed_count.";
    }

    // ───────────────────────── Asking the copper line: what the desk says about the reply ─────────────────────────

    /// <summary>
    /// The status line after a question. Distinguishes an echo (she repeated the player's words, which a recording made
    /// earlier could not, but told them nothing else) from a direct answer, a correction and a generic reply.
    /// </summary>
    public static string AskStatus(IrisReply reply)
    {
        string again = reply.Repeated ? "You had asked that before. " : "";
        // What the reply did, in the player's terms. What that proves is the player's to pin; the reason a pin fails is given
        // only by PinProblem, after they file.
        return again + (reply.Kind, reply.Topic) switch
        {
            (IrisKind.Echo, "say") => "She repeated the words you chose. She told you nothing else. Compare the call button.",
            (IrisKind.Echo, _) => "She repeated your question word for word, then said she can’t answer it. You learned nothing about the question itself. Compare the call button.",
            (IrisKind.Correction, _) => "She rejected part of your question in its own terms. Compare her reply with the call button.",
            (IrisKind.Direct, _) => "She answered the question you just wrote. Compare her reply with the call button.",
            _ => "Her reply doesn’t mention anything in your question. Compare the call button."
        };
    }

    /// <summary>The notebook pin for one question, worded for what the reply did.</summary>
    public static string AskPin(string question, IrisReply reply)
    {
        string verb = reply.Kind switch
        {
            IrisKind.Echo => "It repeated your words",
            IrisKind.Generic => "It said",
            _ => "It answered"
        };
        return $"You asked the copper line “{question}”. {verb}: “{reply.Text}” The call button, pressed again: {DrumLine}";
    }

    /// <summary>
    /// The full question log for the shutdown desk, oldest first: every question, the reply, what kind of reply it was, and
    /// the call button after it. Empty when nothing has been asked.
    /// </summary>
    public static string QuestionLog(IReadOnlyList<(string Question, string Answer)> asked)
    {
        if (asked.Count == 0) return "";
        var text = new System.Text.StringBuilder($"QUESTIONS THIS SHUTDOWN · {asked.Count}");
        for (int i = 0; i < asked.Count; i++)
        {
            var (q, a) = asked[i];
            string kind = !ProvesLive(q, a) ? NoMention : IsStoredEcho(q.Trim(), WithoutRepeatPrefix(a))
                ? "repeated your words" : IrisClassify(q.Trim(), null).Kind switch
            {
                IrisKind.Echo => "repeated your words",
                IrisKind.Generic => NoMention,
                IrisKind.Correction => "rejected a premise",
                _ => "answered"
            };
            text.Append($"\n\nQ{i + 1}  “{q}”\n  copper line, 1.2 s later ({kind}): “{a}”\n  call button, pressed again: {DrumLine}");
        }
        return text.ToString();
    }

    private const string NoMention = "her reply doesn’t mention your question";

    // ───────────────────────── Iris on the copper line ─────────────────────────
    // Conservative: Iris answers only when the question is clearly about one thing she knows.
    // Anything else gets the honest fallback that repeats the player's own words.

    /// <summary>
    /// Direct: answers this question. Correction: rejects a false premise in this question.
    /// Echo: repeats the player's words back honestly. Generic: a reply any pre-recorded strip could carry.
    /// </summary>
    public enum IrisKind { Direct, Correction, Echo, Generic }

    public sealed record IrisReply(string Text, IrisKind Kind, string Topic, bool Repeated)
    {
        /// <summary>True when the reply shows knowledge of this particular question (its words or its content).</summary>
        public bool ProvesLive => Kind != IrisKind.Generic;
    }

    private sealed record IrisTopic(string Id, string[] Words, string[] Phrases, bool Weak, string Answer);

    private static readonly IrisTopic[] IrisTopics =
    [
        new("silence", ["silence", "silent", "eleven", "seconds", "quiet", "alone", "stay", "stayed", "staying", "behind", "wait", "waited"],
            ["who was left", "left behind", "still in the hut", "still up there"], false,
            "I was on the phone the whole time, reading the landing back to the pilot. Somebody should have asked who was left. Nobody did."),
        new("mug", ["mug", "mugs", "cup", "cups", "enamel", "chip", "chipped", "kitchen", "tea", "draining", "sink", "washed", "wash"], [], false,
            "It’s chipped on the rim. Mum dropped it in the van the week before. It’s in my hand now and the tea’s gone cold."),
        new("ferry", ["ferry", "boat", "water", "pilot", "landing", "62", "transfer", "crossing", "crossed", "cross", "dock", "aboard", "passenger", "passengers", "households", "carbon"], [], false,
            "The pilot read the landing back twice before he let me aboard. Two households were waiting there. Mum kept the carbon."),
        new("van", ["van", "bus", "bridge", "trip", "drive", "drove", "driving", "fare", "ticket", "road", "mileage"], [], false,
            "Mum took the three of them down. She’d bought me a fare so she could come back for me. Then the bridge went."),
        new("hal", ["hal", "cough", "coughs", "coughed", "coughing", "voice", "man", "drum", "engineer", "tape", "funeral"], [], false,
            "That’s Hal. He always coughed twice before he said it. I went to his funeral in 2010."),
        new("wiring", ["bypass", "wire", "wires", "wiring", "connected", "connect", "feed", "speaker", "microphone", "mic", "repair", "repaired", "fault", "441", "circuit", "fuse"], [], false,
            "I don’t know who left it connected. I know the hut microphone was dead and this phone wasn’t. That’s all I can tell you honestly."),
        new("date", ["date", "year", "calendar", "day"], [], false,
            "Tonight’s date? It’s on the calendar by the phone, this year’s. Not 1998, if that’s what you’re asking."),
        new("time", ["time", "clock", "oclock", "late"], ["o'clock"], false,
            "The hut clock says ten to nine, and it runs slow. Rain’s on the roof."),
        new("weather", ["weather", "rain", "raining", "cold", "wet", "wind", "windy", "storm", "roof"], [], false,
            "Raining. Hold on. Hear that on the roof? It’s been at it since six."),
        new("name", ["name", "yourself"], ["who are you", "who is this", "who's this", "who am i talking", "who am i speaking"], false,
            "Iris Vale. I washed the mugs up here when I was sixteen."),
        new("draft", ["draft", "strike", "struck", "sentence", "initialled", "initialed"], ["crossed out", "cross out", "you wrote", "did you write"], false, ""),
        // Place words are weak: "hut" or "where" alone answers with the place, but never wins over a more specific topic.
        new("place", ["where", "hut", "ridge", "room", "location", "place", "standing"], [], true,
            "The ridge relay hut. I’m cataloguing the drawers. The copper extension is on the wall by the draining board."),
        new("hearing", ["hear", "hello", "hi", "listening", "anyone", "anybody"], ["are you there", "you still there"], true,
            "I can hear you. Your line clicks when you stop talking.")
    ];

    // Words that carry no topic of their own. Any other word Iris has no answer for makes her fall back to echoing.
    private static readonly HashSet<string> NeutralWords = new(StringComparer.Ordinal)
    {
        "a", "an", "the", "and", "or", "but", "if", "so", "of", "to", "in", "on", "at", "by", "for", "from", "with", "without", "about", "into",
        "onto", "over", "under", "up", "down", "out", "off", "near", "than", "then", "that", "this", "these", "those", "there", "here", "it", "its",
        "is", "are", "was", "were", "be", "been", "being", "am", "do", "does", "did", "done", "have", "has", "had", "can", "could", "will",
        "would", "should", "may", "might", "must", "i", "me", "my", "you", "your", "yours", "we", "us", "our", "they", "them", "their", "he",
        "him", "his", "she", "her", "who", "whom", "whose", "what", "which", "when", "why", "how", "not", "no", "yes", "still", "really", "now",
        "just", "only", "ever", "never", "again", "also", "too", "very", "much", "many", "more", "some", "any", "all", "both", "each", "every",
        "other", "another", "one", "two", "three", "first", "second", "last", "next", "same", "s", "t", "d", "ll", "m", "re", "ve", "tonight",
        "today", "night", "evening", "right", "okay", "ok", "please", "iris", "mae", "ada", "mum", "mother", "mom", "people", "person",
        "someone", "somebody", "nobody", "everyone", "thing", "something", "anything", "nothing", "tell", "told", "say", "said", "ask", "asked",
        "know", "knew", "think", "remember", "happen", "happened", "go", "went", "gone", "going", "get", "got", "come", "came", "take", "took",
        "make", "made", "see", "saw", "heard", "look", "keep", "kept", "give", "gave", "put", "let", "leave", "left", "phone", "line", "copper",
        "extension", "receiver", "talking", "talk", "speaking", "speak", "transmitting", "calling", "station", "kestrel", "flood", "1998",
        "valley", "after", "before", "during", "while", "long", "board", "buy", "bought", "back", "around", "real", "inside", "outside",
        "yet", "since", "exactly", "sure", "true", "lot", "way", "home", "live", "alive", "dead", "doing", "like", "well", "oh", "clear", "empty"
    };

    /// <summary>Iris's reply to a fresh question, with whether it proves she heard this question.</summary>
    public static IrisReply IrisRespond(string question, IEnumerable<string> earlier, bool? privateDraft = null)
    {
        string q = question.Trim();
        var reply = IrisClassify(q, privateDraft);
        return earlier.Any(e => e.Trim().Equals(q, StringComparison.OrdinalIgnoreCase))
            ? reply with { Text = "You asked me that already. " + reply.Text, Repeated = true }
            : reply;
    }

    /// <summary>A live answer keyed on the player's words. A repeated question is noticed, as a person would.</summary>
    public static string IrisAnswer(string question, IEnumerable<string> earlier) => IrisRespond(question, earlier).Text;

    /// <summary>
    /// Whether a stored question and answer count as the live-voice test. Reclassifies the question, so answers saved by
    /// older builds that matched an unrelated keyword do not count.
    /// </summary>
    public static bool ProvesLive(string question, string storedAnswer)
    {
        var reply = IrisClassify(question.Trim(), null);
        if (!reply.ProvesLive) return false;
        string stored = WithoutRepeatPrefix(storedAnswer);
        if (reply.Kind == IrisKind.Echo)
            return stored == reply.Text || stored.Contains(EchoOf(question.Trim()).TrimEnd('…'), StringComparison.OrdinalIgnoreCase);
        // Earlier builds echoed some questions that Iris can now answer directly.
        return reply.Topic == "draft" || stored == reply.Text || IsStoredEcho(question.Trim(), stored);
    }

    private static string EchoOf(string q) => (q.Length > 48 ? q[..48].TrimEnd() + "…" : q).TrimEnd('?');
    private static string WithoutRepeatPrefix(string answer)
    {
        const string prefix = "You asked me that already. ";
        return answer.StartsWith(prefix, StringComparison.Ordinal) ? answer[prefix.Length..] : answer;
    }
    private static bool IsStoredEcho(string question, string answer) =>
        answer.StartsWith($"‘{EchoOf(question)}?’ ", StringComparison.Ordinal);

    private static IrisReply IrisClassify(string q, bool? privateDraft)
    {
        string lower = q.ToLowerInvariant().Replace('’', '\'');
        var words = System.Text.RegularExpressions.Regex.Matches(lower, @"[\p{L}0-9]+").Select(m => m.Value).ToList();
        var set = words.ToHashSet();
        bool Has(params string[] w) => w.Any(set.Contains);
        bool Re(string pattern) => System.Text.RegularExpressions.Regex.IsMatch(lower, pattern);

        // Asked to say something: repeating the player's own words is the plainest live proof.
        var say = System.Text.RegularExpressions.Regex.Match(q.Replace('’', '\''),
            @"\b(?:say|repeat)\s+(?:the\s+words?\s+|this\s*:?\s*|back\s+)?[""“‘']?(?<w>[^""”’'?]{2,40}?)[""”’']?\s*(?:back(?:\s+to\s+me)?|for\s+me|please|again)?\s*\?*\s*$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (say.Success && say.Groups["w"].Value.Any(char.IsLetter) && !Re(@"^\s*(what|who|why|when|where|did|does|do)\b"))
        {
            string w = say.Groups["w"].Value.Trim().TrimEnd('.', ',', '!');
            return new($"“{char.ToUpperInvariant(w[0])}{w[1..]}.” There. Why those words?", IrisKind.Echo, "say", false);
        }

        // Questions a pre-recorded message could answer just as well: they prove nothing either way.
        if (Re(@"\b(are|is)\s+(you|this|that|it)\s+(just\s+|really\s+|a\s+)*(recording|recorded|tape|machine|real|live|alive|human|person|ghost)\b"))
            return new("A recording? I’m stood by the draining board with the receiver in my hand. Ask me something nobody could have written down.", IrisKind.Generic, "recording", false);

        // False premises get a no, not another question's answer.
        if (Re(@"\b(are\s+you|is\s+(this|that)|am\s+i\s+(talking|speaking)\s+to)\s+hal\b"))
            return new("Hal? No. Hal’s been dead since 2010. I went to his funeral.", IrisKind.Correction, "hal-identity", false);
        if (Re(@"\b(are\s+you|is\s+(this|that))\s+(mae|your\s+mum|your\s+mother)\b"))
            return new("Mae’s my mum. I’m Iris.", IrisKind.Correction, "mae-identity", false);
        bool ferryWord = Has("ferry", "boat", "pilot", "landing", "62", "transfer", "crossing", "crossed", "aboard", "passenger", "water");
        if (Has("hal") && ferryWord && !Has("funeral"))
            return new("Hal? No. Hal wasn’t on any boat that night. Don’t put him on transfer 62.", IrisKind.Correction, "hal-not-passenger", false);
        if (Has("mum", "mae", "mother", "mom") && ferryWord && Has("on", "aboard", "cross", "crossed", "take", "took", "passenger", "ride", "rode"))
            return new("Mum? No. Mum was on the far side of the bridge by then. She never got back across.", IrisKind.Correction, "mae-not-passenger", false);
        if (Re(@"\b(you|iris)\b.*\b(on|in|ride|rode|take|took|catch|caught)\b.*\b(van|bus)\b") && !ferryWord)
            return new("No. I wasn’t in the van. Mum took the three of them down without me.", IrisKind.Correction, "not-on-van", false);
        if (Re(@"^\s*(was|is|were)\b.*\bhut\b.*\bempty\b") || Re(@"^\s*(was|is|were)\b.*\bempty\b.*\bhut\b"))
            return new("No. I was in it, on the phone. Whoever said otherwise wasn’t there.", IrisKind.Correction, "hut-not-empty", false);
        if (Re(@"^were you (?:still )?(?:at|in|inside) the (?:ridge )?hut (?:when|as|while|during) (?:the )?all[- ]clear(?: (?:went out|sounded|was broadcast|was playing|played))?\?$"))
            return new("Yes. I was still in the hut, on the copper phone. The all-clear went out while I was talking.", IrisKind.Direct, "all-clear-hut", false);
        if (Re(@"^who (?:said|gave|called|read|spoke) (?:the )?(?:all[- ]clear|[""“]?hut empty[.!""”]*)\?$"))
            return new("That’s Hal. He always coughed twice before he said it. I went to his funeral in 2010.", IrisKind.Direct, "hal", false);

        if (Re(@"^did (?:the )?(?:ferry |boat )?pilot (?:hesitate|pause|wait)(?: (?:before |when )(?:docking|landing|boarding|he docked|he landed|he let you aboard))?\?$") ||
            Re(@"^what did (?:the )?(?:ferry |boat )?pilot (?:say|read back)(?: (?:to you|about the landing))?\?$"))
            return new("He read the landing back twice before he went ahead. He wanted to be sure he’d heard it right.", IrisKind.Direct, "pilot-check", false);
        if (Re(@"^who (?:was|is) (?:the )?(?:ferry |boat )?pilot\?$"))
            return new($"‘{EchoOf(q)}?’ I never caught his name.", IrisKind.Echo, "echo", false);
        // These paraphrases carry a specific meaning. The new words alone don't route a question.
        string? paraphrase = Re(@"^did (?:the )?bridge (?:wash out|give way|go down)(?: that night)?\?$") ? "van"
            : Re(@"^(?:was|is) (?:the )?(?:copper )?handset (?:still )?working\?$") ? "wiring"
            : null;

        // Ordinary topics. Strong topics need exactly one match; weak ones answer only on their own.
        var hits = IrisTopics.Where(t => t.Words.Any(set.Contains) || t.Phrases.Any(p => lower.Contains(p, StringComparison.Ordinal))).ToList();
        if (hits.Any(t => t.Id == "draft")) hits.RemoveAll(t => t.Id == "ferry");
        var strong = hits.Where(t => !t.Weak).ToList();
        var vocabulary = IrisTopics.SelectMany(t => t.Words).ToHashSet(StringComparer.Ordinal);
        bool Known(string w) => NeutralWords.Contains(w) || vocabulary.Contains(w);
        bool unknownWord = words.Any(w => !Known(w) && !(w.Length > 3 && w.EndsWith('s') && Known(w[..^1])));
        IrisTopic? chosen = paraphrase != null ? IrisTopics.First(t => t.Id == paraphrase)
            : Re(@"\ball[- ]clear\b") ? null
            : unknownWord ? null : strong.Count == 1 ? strong[0] : strong.Count == 0 && hits.Count >= 1 ? hits[0] : null;
        if (chosen != null)
        {
            if (chosen.Id == "draft")
                return new(privateDraft switch
                {
                    true => "Your draft said I volunteered to be left behind. I didn’t volunteer for anything. I stayed to answer the phone.",
                    false => "I never saw your draft. Ada did the paperwork, and she kept my name off it.",
                    null => "The sentence I struck out? That’s between me and whoever wrote it. Ask me about the hut instead."
                }, IrisKind.Direct, "draft", false);
            return new(chosen.Answer, chosen.Id == "hearing" ? IrisKind.Generic : IrisKind.Direct, chosen.Id, false);
        }

        string echo = EchoOf(q);
        string tail = strong.Count > 1 && !unknownWord
            ? "That’s two things at once down a bad line. Ask me one."
            : q.Length % 2 == 0 ? "I don’t know that one. Ask me about the hut or tonight and I’ll tell you."
            : "I can’t answer that from here. Ask me about the hut or the night of the flood.";
        return new($"‘{echo}?’ {tail}", IrisKind.Echo, "echo", false);
    }

    /// <summary>Null when the reading holds. Otherwise a reason drawn from what the player observed, for a retry.</summary>
    public static string? ReadingProblem(string copper, string drum, string count, string transfer, int replays,
        string lastQuestion, string lastAnswer) =>
        ReadingProblem(copper, drum, count, transfer, replays,
            lastQuestion.Length == 0 ? Array.Empty<(string, string)>() : new[] { (lastQuestion, lastAnswer) });

    /// <summary>
    /// Null when the reading holds. Takes every question asked this shutdown (oldest first). Only a reply that proves
    /// knowledge of its own question (an echo or a direct answer) counts as the live-voice test.
    /// </summary>
    public static string? ReadingProblem(string copper, string drum, string count, string transfer, int replays,
        IReadOnlyList<(string Question, string Answer)> asked)
    {
        if (replays <= 0) return "Replay the strips first. Your reading should rest on something you observed.";
        if (asked.Count == 0) return "Ask the copper line one question of your own first.";
        var proof = asked.LastOrDefault(a => ProvesLive(a.Question, a.Answer));
        if (proof.Question == null)
        {
            var (lq, la) = asked[^1];
            return $"You asked “{lq}” and heard “{Clip(la)}”. A strip printed before tonight could say that. Ask something nobody could have written down in advance.";
        }
        if (copper.Length == 0 || drum.Length == 0 || count.Trim().Length == 0 || transfer.Trim().Length == 0)
            return "Choose an answer for each voice, then enter a passenger count and a transfer number.";
        if (copper == "recorded")
            return IrisClassify(proof.Question.Trim(), null).Kind == IrisKind.Echo
                ? $"You asked “{proof.Question}” and the copper line said your own words back to you. Could a strip printed before you wrote that question do that? Look again and choose."
                : $"You asked “{proof.Question}” and the copper line answered “{Clip(proof.Answer)}”. Could a strip printed before you wrote that question answer it? Look again and choose.";
        if (drum == "live")
            return $"On STRIP A (1998) and STRIP B (tonight) the all-clear printed {DrumLine}" +
                (replays > 1 ? $" on all {replays} replays" : "") + ", and the call button gave the same after your question. Look again and choose.";
        bool number = int.TryParse(count.Trim(), out int n);
        if (!number || n != 1)
            return !number
                ? "Enter the count as a number. What does your confirmed_count return for the slips on the tray?"
                : n > 1
                    ? $"You entered {n}. On the tray, 62 is on a dock half and on a boat half; stub 99 has a boat half only. What does your confirmed_count return for that tray?"
                    : $"You entered {n}. Which number on the tray appears on both a dock half and a boat half? What does your confirmed_count return when one does?";
        string t = transfer.Trim().TrimStart('#');
        if (t != "62")
            return t == "99" ? "Stub 99 has no dock half on the tray. Which number appears on both halves?"
                : "Read the numbers on the tray. Which one appears on a dock half and a boat half?";
        return null;
    }

    private static string Clip(string answer, int keep = 9)
    {
        var words = answer.Split(' ');
        return words.Length <= keep ? answer.TrimEnd() : string.Join(' ', words.Take(keep)) + "…";
    }

    public const string ReadingRecord = "Your reading: the copper-line voice answered a question written tonight. The all-clear printed the same timings on a 1998 cassette and on tonight’s strip. The paired slips confirm one passenger on transfer 62.";

    /// <summary>The closing after a filed reading. Older overload: nothing heard on the copper line beyond the filing.</summary>
    public static string Closing(string route, bool first, bool privateDraft) =>
        Closing(route, first, privateDraft, Known.Nothing(route, first));

    /// <summary>
    /// The closing after a filed reading, stating only what this save established: the filed count (one passenger, no
    /// name), the voice the player marked recorded, and, for Iris's account, the one sentence she initialled. Nobody
    /// claims the crossing; if the player heard Iris say the pilot let her aboard, the closing reports that she said it.
    /// </summary>
    public static string Closing(string route, bool first, bool privateDraft, Known known)
    {
        string ada = "Ada opens the 2011 exhibit inventory. Item 7: sound drum, mains powered, wired to the call button. Item 8: night log reel, dated 14 November 1998. Her finger stops on item 7. “That’s the voice you marked recorded.”";
        string who = (route, first, privateDraft) switch
        {
            ("operator", true, _) => "The dispatcher lays incident 17 beside her D8 entry. “All clear 23:58” in her own hand, and on tonight’s tape a woman still talking under it. She rules a line under the all-clear and leaves it legible.",
            ("operator", false, true) => IrisCarbon(known),
            ("operator", false, false) => "Iris reads the carbon down the copper line. “62 / 00:12.” She doesn’t say whose crossing it was, and Ada doesn’t ask." + Heard(known),
            ("archive", true, _) => "Mae lays mileage page V4 beside the paired slips. One trip down. The bridge closed. A crossing at 00:12 that her van never made.",
            _ => "Ada fits the dock half from jacket A62 against the boat half on the tray. The tear lines up. One passenger."
        };
        string voice = privateDraft ? IrisVoice : "Ada stamps the count: one passenger, transfer 62. The strip of card stays over the name.";
        const string silence = "Iris asks Ada to play strip A once more. After the all-clear: eleven seconds with no voice. Ada reaches for the trim marks. “Leave the whole interval in,” Iris says.";
        return ada + "\n\n" + who + " " + voice + "\n\n" + silence;
    }

    // Iris's lines in the closing: the carbon read aloud with no claim on it, and her initialled sentence quoted as hers.
    private static string Heard(Known known) =>
        known.AboardHeard ? " Earlier, on the copper line, she told you the pilot let her aboard. Your filed count names nobody." : "";
    private static string IrisCarbon(Known known) => "Iris reads the carbon down the copper line. “62 / 00:12.” She doesn’t say whose crossing it was." + Heard(known);
    private const string IrisVoice = "Iris: “Put it the way I wrote it.” The only sentence in her name is the one she initialled on your draft: “I stayed to answer the phone.”";
    private const string LegacyIrisCarbon = "Iris reads the carbon down the copper line. “62 / 00:12. That was my crossing.”";
    private const string LegacyIrisVoice = "Iris: “Put it the way I wrote it. I stayed to answer the phone.”";

    // Field-desk holdout reference text (verification\field-holdout.json). Not shown before the player's own reading.
    public const string Playback = "Dock and boat agree on transfer 62, one rider at 00:12. Iris stayed on the phone until the ferry pilot read back the landing where two households waited. Three staff left by van. She left by water.\n\nAda plays the all-clear twice. Both times: cough, cough, “hut empty.” She shows you the sound drum and the dated log reel in the 2011 exhibit inventory. Iris answers a fresh request while the drum repeats. The reel gave you 1998. The copper line gave you Iris, here tonight.\n\nOn the dispatch strip there are eleven seconds after the all-clear. Nobody asks who is left. Ada reaches for the trim marks. “Leave that bit in,” Iris says.";
    public const string DispositionPrompt = "Keep the exhibit on air with the all-clear feed disconnected, or archive its last broadcast and pull its fuse. The copper emergency phone has its own line.";
    /// <summary>The disposition ending for this save. The card's object follows what <paramref name="known"/> earned.</summary>
    public static string Disposition(bool onAir, bool privateDraft, string route, bool first, Known known)
    {
        string desk = onAir
            ? "Ada disconnects the sound drum. Dispatch reads back your test. This time there is one voice. Visitors can lift the receiver and listen to the old log under its proper date."
            : "Ada files both strips, including the silence. Iris answers the copper phone once more. Only then does Ada pull the exhibit fuse. The desk goes dark. Visitors can hear the recording by asking at the annex.";
        string record = (route, first) switch
        {
            ("operator", true) => "The dispatcher countersigns the correction to incident 17. She leaves her first entry legible.",
            ("operator", false) => "Your private directions stay out of the public log.",
            ("archive", true) => "Mae checks the replacement copy. Her sister’s address is gone. Nobody knows how many people kept the first copy.",
            _ => "Ada reseals the jacket. A reader can check the two edges in her presence. The names stay inside."
        };
        return desk + "\n\n" + record + "\n\n" + Card(privateDraft, route, first, known) +
            (privateDraft && known.AboardHeard
                ? "\n\nMae rests a hand on the desk. “I kept wondering how my daughter got down after the bridge went. Now I know what the pilot did.”"
                : "\n\nMae rests a hand on the desk. “I kept wondering whether anybody came down after the bridge went. I can put that part to rest.”");
    }

    /// <summary>The disposition ending. Older overload: no mug (the mug appears only on saves that earned it).</summary>
    public static string Disposition(bool onAir, bool privateDraft, string route, bool first) =>
        Disposition(onAir, privateDraft, route, first, Known.Nothing(route, first) with { Mug = "" });

    // The card is set beside an object this save earned: the chipped mug only when the radio lead or a copper-line
    // question produced it, otherwise the object that opened this save's register.
    private static string Card(bool privateDraft, string route, bool first, Known known)
    {
        string set = known.Mug switch
        {
            "location" => "Mae sets down three white mugs and one chipped enamel mug.",
            "question" => "Mae sets the chipped enamel mug on the desk. The tea in it went cold hours ago.",
            _ => (route, first) switch
            {
                ("operator", true) => "Mae sets incident tape 17 on the desk.",
                ("operator", false) => "Mae puts the spare key back on the shelf, over the carbon.",
                ("archive", true) => "Mae sets mileage page V4 on the desk.",
                _ => "Mae sets the resealed jacket A62 on the desk."
            }
        };
        string sign = privateDraft
            ? (known.Mug == "location" ? " Iris signs the card beside it in her own hand." : " Iris signs a card beside it in her own hand.") + " “I stayed to answer the phone.”"
            : (known.Mug == "location" ? " Ada slips a card under the fourth." : known.Mug == "question" ? " Ada slips a card under it." : " Ada lays a card beside it.") + " “Fourth evacuee, transfer 62.” The line for a name stays empty.";
        return set + sign;
    }

    /// <summary>
    /// The art file (under art\) the desk shows for the finale and practice steps. The picture follows the sentence the
    /// player reads: the chipped mug is in it only when this save's stored ending sets the mug down. Before an ending is
    /// stored, it follows whether this save earned the mug. Fall back to finale.png if finale-nomug.png is missing.
    /// </summary>
    public static string FinaleFrame(string seasonEnding, Known known) =>
        (seasonEnding.Length != 0 ? seasonEnding.Contains("enamel mug", StringComparison.Ordinal) : known.MugEarned)
            ? "finale.png" : "finale-nomug.png";

    /// <summary>The finale art file for this save, read straight from it. See <see cref="FinaleFrame(string, Known)"/>.</summary>
    public static string FinaleFrame(RadioState radio) => FinaleFrame(radio.SeasonEnding, Known.Of(radio));

    private static string LegacyCard(bool privateDraft) => privateDraft
        ? "Mae sets down three white mugs and one chipped enamel mug. Iris signs the card beside it in her own hand. “I stayed to answer the phone.”"
        : "Mae sets down three white mugs and one chipped enamel mug. Ada slips a card under the fourth. “Fourth evacuee, transfer 62.” The line for a name stays empty.";

    public const string FinaleOpening = "Ada leaves a blank exhibit card beside your keyboard. “Give someone else a place to start.” Your mystery gets its own title, one tool that reacts to an input, a choice, and two endings. Test both endings and change the tool’s input. Take the finished Python file with you.";

    // ───────────────────────── Practice: the earned checker outside the station ─────────────────────────

    /// <summary>The verdict a correct checker gives: PUNCHED → BOARDED, ISSUED → UNUSED, anything else → UNKNOWN.</summary>
    public static string ExpectedVerdict(string record)
    {
        string first = record.Trim().Split(' ', 2)[0];
        return first.Equals("PUNCHED", StringComparison.OrdinalIgnoreCase) ? "BOARDED"
            : first.Equals("ISSUED", StringComparison.OrdinalIgnoreCase) ? "UNUSED" : "UNKNOWN";
    }

    /// <summary>
    /// Contrasting records for the Practice gate, drawn from this route's objects. One of each verdict, none of them a
    /// case-2 record. Run the player's script once per record (plus the record the player typed, if any).
    /// </summary>
    public static (string Record, string Expected)[] PracticeRecords(string route, bool first)
    {
        string[] records = (route, first) switch
        {
            ("operator", true) => ["PUNCHED relief pass 17 23:58", "ISSUED relief fare 17", "LOGGED dispatch call 17"],
            ("operator", false) => ["PUNCHED ferry slip 63 00:40", "ISSUED ferry fare 63", "CARBON copy 62 00:12"],
            ("archive", true) => ["PUNCHED mileage pass V5", "ISSUED return fare V4", "PENCILLED ferry note V4"],
            _ => ["PUNCHED ferry slip A63 00:31", "ISSUED jacket fare A63", "UNMATCHED dock half A63"]
        };
        return records.Select(r => (r, ExpectedVerdict(r))).ToArray();
    }

    /// <summary>
    /// The Practice handoff: Ada brings this route's unchecked records (the ones in <see cref="PracticeRecords"/>) and
    /// says what rides on them. Names the objects, never their verdicts.
    /// </summary>
    public static string PracticeInstruction(string route, bool first)
    {
        string papers = (route, first) switch
        {
            ("operator", true) => "From the incident 17 box Ada brings three slips nobody has checked: a relief pass, a relief fare and a dispatch call.",
            ("operator", false) => "From under the spare key Ada brings three papers nobody has checked: ferry slip 63, a fare for 63 and a second carbon of 62.",
            ("archive", true) => "From the back of Mae’s mileage book Ada brings three papers nobody has checked: a mileage pass, a return fare and a pencilled ferry note.",
            _ => "From the shelf beside jacket A62 Ada brings three papers nobody has checked: ferry slip A63, a fare for A63 and a loose dock half."
        };
        return papers + " “The next training class will copy whatever we write on these. The last one learned that everyone had left.” " +
            "Run your checker on each record and compare how it handles each kind. You can type another record too.";
    }

    /// <summary>
    /// Null when every run printed exactly its record's verdict. Otherwise feedback that names the record and what the
    /// script printed. Constant output across contrasting records is called out as not reading the record.
    /// </summary>
    public static string? PracticeProblem(IReadOnlyList<(string Record, string[] Lines)> runs)
    {
        if (runs.Count < 2) return "Run the checker on at least two different records.";
        foreach (var (record, lines) in runs)
            if (lines.Length != 1)
                return $"For “{record}” your checker printed {(lines.Length == 0 ? "nothing" : lines.Length + " lines")}. Print one verdict per record.";
        var printed = runs.Select(r => r.Lines[0].Trim()).ToArray();
        var expected = runs.Select(r => ExpectedVerdict(r.Record)).ToArray();
        if (printed.Distinct(StringComparer.OrdinalIgnoreCase).Count() == 1 && expected.Distinct().Count() > 1)
            return $"Your checker printed {printed[0]} for “{runs[0].Record}” and {printed[0]} for “{runs.First(r => ExpectedVerdict(r.Record) != expected[0]).Record}”. " +
                "Those records are marked differently. Does your script read the record it is given?";
        for (int i = 0; i < runs.Count; i++)
            if (!printed[i].Equals(expected[i], StringComparison.OrdinalIgnoreCase))
                return $"Your checker printed {printed[i]} for “{runs[i].Record}”. Read the first word of that record. What does it prove?";
        return null;
    }

    /// <summary>One receipt line per run, for the desk to show beside the verdicts.</summary>
    public static string PracticeReceipts(IReadOnlyList<(string Record, string[] Lines)> runs) =>
        string.Join("\n", runs.Select(r => $"{r.Record}  →  {(r.Lines.Length == 0 ? "(nothing)" : string.Join(" / ", r.Lines))}"));

    // ───────────────────────── Finale: someone else's desk ─────────────────────────

    /// <summary>Title and opening line seeded from the object this save carried out of the shutdown.</summary>
    public static (string Title, string Opening, string Card) FinaleSeed(string route, bool first, bool privateDraft, bool onAir)
    {
        var (title, opening) = (route, first) switch
        {
            ("operator", true) => ("The Second Entry",
                "The dispatcher’s correction to incident 17 is countersigned. In the same drawer, another tape box has an entry nobody ruled off."),
            ("operator", false) => ("The Folded Carbon",
                "Mae folds the carbon back under the spare key. Pressed into the shelf beneath it is a second number nobody has looked up."),
            ("archive", true) => ("The First Copy",
                "The replacement copy has no addresses. Somewhere in the valley, a first copy is still in somebody’s drawer."),
            _ => ("The Sealed Jacket",
                "Ada reseals jacket A62. On the shelf beside it, another jacket has a torn edge that matches nothing in the room.")
        };
        string card = (privateDraft
            ? "On the exhibit card, in Iris’s hand: “I stayed to answer the phone.”"
            : "On the exhibit card: “Fourth evacuee, transfer 62.” The line for a name is empty.")
            + (onAir ? " The desk behind you is still on air." : " The desk behind you is dark.");
        return (title, opening, card);
    }

    /// <summary>The finale's dialogue, seeded from this save. Replaces the generic FinaleOpening.</summary>
    public static string FinaleOpeningFor(string route, bool first, bool privateDraft, bool onAir)
    {
        var (title, _, _) = FinaleSeed(route, first, privateDraft, onAir);
        return $"Ada leaves a blank exhibit card beside your keyboard and writes one line at the top: “{title}.” “Give someone else a place to start.” " +
            "The title and opening are yours to keep or change. Invent the next place to look, one tool that reacts to an input, a decision, and two endings. Test both endings and change the tool’s input. Take the finished Python file with you.";
    }

    /// <summary>
    /// A runnable, unfinished, standard-Python starter seeded from this save. Its unfinished parts (inspect returns "",
    /// empty endings) fail the finale test until the player writes them. The default clue values are "marked" and "plain".
    /// </summary>
    public static string FinaleStarter(string route, bool first, bool privateDraft, bool onAir)
    {
        var (title, opening, card) = FinaleSeed(route, first, privateDraft, onAir);
        string prompt = (route, first) switch
        {
            ("operator", true) => "Tape box (marked or plain)? ",
            ("operator", false) => "Shelf (marked or plain)? ",
            ("archive", true) => "Drawer (marked or plain)? ",
            _ => "Torn edge (marked or plain)? "
        };
        return $$"""
            # Your mystery starts from what you carried out of Kestrel Station. Change anything.
            title = {{Py(title)}}
            opening = {{Py(opening)}}
            card = {{Py(card)}}

            def inspect(clue):
                # Return different findings for "marked" and "plain".
                return ""

            choice_prompt = "Decision (1 or 2)? "
            first_ending = ""
            second_ending = ""

            print(title)
            print(opening)
            print(card)
            clue = input({{Py(prompt)}})
            print(inspect(clue))
            choice = input(choice_prompt)
            if choice == "1":
                print(first_ending)
            else:
                print(second_ending)
            """.ReplaceLineEndings("\n");
    }

    private static string Py(string text) => "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n") + "\"";

    internal const string FinalePromptMarker = "\u001eKESTREL_INPUT:";

    // Leave the authored script intact for Play it and export. In test runs only, identify the
    // input prompts separately so changing their wording can't change which lines count as findings.
    internal static string FinaleTestSource(string source) => $$"""
        import builtins as _kestrel_builtins
        _kestrel_input = _kestrel_builtins.input
        def _kestrel_test_input(prompt=""):
            print("\x1eKESTREL_INPUT:" + str(prompt))
            return _kestrel_input()
        _kestrel_builtins.input = _kestrel_test_input
        exec(compile({{Py(source)}}, __file__, "exec"))
        """;

    /// <summary>
    /// Validates the four finale runs (clue × choice, each run's non-empty output lines). Null when it passes. The seeded
    /// title and opening are acceptable; the generic r0/r1 placeholder title is still refused.
    /// </summary>
    public static string? FinaleProblem(IReadOnlyList<(string Clue, string Choice, string[] Lines)> runs, IDictionary<string, bool>? tests = null)
    {
        var endings = new Dictionary<(string, string), string>();
        var findings = new Dictionary<(string, string), string>();
        if (tests != null) tests["opening"] = runs.All(run => run.Lines.Length >= 2 &&
            Wordy(run.Lines[0]) && Wordy(run.Lines[1]) &&
            run.Lines[0] != "Someone Else's Desk" && run.Lines[1] != "An unlabelled drawer clicks open.");
        string? incompleteFinding = null, incompleteEnding = null;
        // An unfinished script prints only its input() prompts where the finding and ending belong.
        foreach (var (clue, choice, lines) in runs)
        {
            string test = $"With clue “{clue}” and decision {choice}";
            var prompts = Enumerable.Range(0, lines.Length).Where(i => lines[i].StartsWith(FinalePromptMarker, StringComparison.Ordinal)).ToArray();
            if (prompts.Length != 0 && prompts.Length != 2)
                return $"{test}, the story asked for {prompts.Length} inputs. Ask for the clue, then the decision.";
            int openingEnd = prompts.Length == 2 ? prompts[0] : lines.Length;
            if (openingEnd < (prompts.Length == 2 ? 2 : 4) || !Wordy(lines[0]) || !Wordy(lines[1]))
                return $"{test}, Python needs to print a title, opening, clue finding, and ending.";
            if (lines[0] == "Someone Else's Desk" || lines[1] == "An unlabelled drawer clicks open.")
                return "Give the mystery a title and opening before testing both paths.";
            endings[(clue, choice)] = prompts.Length == 2
                ? string.Join("\n", lines[(prompts[1] + 1)..]) : AfterPrompt(lines[^1]);
            findings[(clue, choice)] = prompts.Length == 2
                ? string.Join("\n", lines[(prompts[0] + 1)..prompts[1]]) : AfterPrompt(lines[^2]);
            if (!Wordy(findings[(clue, choice)]))
                incompleteFinding ??= $"{test}, Python did not print a clue finding. Check what your tool returns for that clue.";
            if (!Wordy(endings[(clue, choice)]))
                incompleteEnding ??= $"{test}, Python did not print an ending. Write an ending for that decision.";
        }
        foreach (string clue in runs.Select(r => r.Clue).Distinct())
        {
            var byChoice = runs.Where(r => r.Clue == clue).Select(r => endings[(r.Clue, r.Choice)]).ToArray();
            if (byChoice.Length > 1 && byChoice.Distinct().Count() == 1)
                incompleteEnding ??= $"With clue “{clue}”, decisions 1 and 2 printed the same ending. Give each decision its own ending.";
        }
        foreach (var group in runs.GroupBy(r => r.Choice))
            if (group.Select(r => findings[(r.Clue, r.Choice)]).Distinct().Count() == 1)
                incompleteFinding ??= $"For decision {group.Key}, “{group.First().Clue}” and “{group.Last().Clue}” printed the same finding. Check that your tool handles both test clues.";
        if (tests != null)
        {
            tests["findings"] = incompleteFinding == null;
            tests["endings"] = incompleteEnding == null;
        }
        return incompleteFinding ?? incompleteEnding;
    }

    private static string AfterPrompt(string line) => line.LastIndexOf("? ", StringComparison.Ordinal) is int prompt && prompt >= 0
        ? line[(prompt + 2)..].Trim() : line.Trim().TrimEnd('?');
    private static bool Wordy(string line) => line.Length >= 4 && line.Any(char.IsLetter);

    /// <summary>The finale's completion line, from this save's route, attribution, disposition and the player's title.</summary>
    public static string FinaleCompletion(string route, bool first, bool privateDraft, bool onAir, string mysteryTitle)
    {
        string t = mysteryTitle.Trim().Trim('"', '“', '”');
        if (t.Length == 0) t = FinaleSeed(route, first, privateDraft, onAir).Title;
        string who = privateDraft
            ? "Iris reads it down the copper line, then asks you to leave her sentence on the back exactly as she wrote it."
            : "Ada stamps the back for the training shelf and leaves the line for a name empty, as she did for transfer 62.";
        string where = (route, first) switch
        {
            ("operator", true) => "The dispatcher files it beside incident 17.",
            ("operator", false) => "Mae slides it under the spare key, beside the carbon.",
            ("archive", true) => "Mae keeps it with the replacement copy, not the first.",
            _ => "Ada puts it in a fresh jacket and does not seal it."
        };
        string desk = onAir ? "Behind you the desk answers its next caller in one voice." : "The demonstration desk stays dark; the copper phone still works.";
        string shown = char.IsPunctuation(t[^1]) ? t : t + ".";
        return $"Ada turns the exhibit card over. On the back, in your words: “{shown}” {who} {where} {desk} Your mystery has a working clue and two paths a new player can follow.";
    }

    /// <summary>
    /// The Complete step before the author has played their own mystery to an ending. Names the test that passed and asks
    /// for a play-through; the completion line waits for it.
    /// </summary>
    public static string FinalePrePlay(string route, bool first, bool privateDraft, bool onAir, string mysteryTitle)
    {
        string t = mysteryTitle.Trim().Trim('"', '“', '”');
        if (t.Length == 0) t = FinaleSeed(route, first, privateDraft, onAir).Title;
        return $"The test took both decisions and both clues, and every path printed an ending. Ada keeps the exhibit card face down. “Play {t} once yourself, the way a new player would. Then I’ll turn it over.” Press Play it and answer your own prompts.";
    }

    /// <summary>The Complete step's account: the pre-play line until a Play it run reached an ending, then the completion line.</summary>
    public static string FinaleCompleteFor(string route, bool first, bool privateDraft, bool onAir, string mysteryTitle, bool playedToEnding) =>
        playedToEnding ? FinaleCompletion(route, first, privateDraft, onAir, mysteryTitle) : FinalePrePlay(route, first, privateDraft, onAir, mysteryTitle);

    /// <summary>
    /// "Play it" mode: the label for the desk's input row while the player's own script waits for input. Uses the
    /// script's own input() prompt (the unfinished last line of output), so the player answers their own question.
    /// </summary>
    public static string PlayPromptLabel(string outputSoFar)
    {
        string text = outputSoFar.Replace("\r", "");
        int nl = text.LastIndexOf('\n');
        string tail = (nl >= 0 ? text[(nl + 1)..] : text).Trim();
        return tail.Length == 0 ? "Your answer" : tail.Length > 60 ? tail[..60].TrimEnd() + "…" : tail;
    }

    /// <summary>Outcome of one "Play it" session.</summary>
    public sealed record PlayResult(bool ReachedEnding, string Ending, string Summary);

    /// <summary>
    /// Summarises a "Play it" session: the answers the player typed, the last line their mystery printed, and whether it
    /// finished cleanly. Not a gate; the four-run test still decides completion.
    /// </summary>
    public static PlayResult PlayOutcome(string output, IReadOnlyList<string> answers, bool success, string error)
    {
        var lines = output.Replace("\r", "").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        string ending = lines.Length == 0 ? "" : AfterPrompt(lines[^1]);
        string typed = answers.Count == 0 ? "You typed nothing." : "You typed " + string.Join(", then ", answers.Select(a => $"“{a}”")) + ".";
        if (!success)
        {
            string first = error.Replace("\r", "").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "an error";
            return new(false, "", $"{typed} Your mystery stopped with {first} Fix it and play again.");
        }
        bool reached = Wordy(ending);
        return new(reached, ending, reached
            ? $"{typed} Your mystery ended: “{ending}” Play again with different answers, or save the file."
            : $"{typed} Your mystery finished without printing an ending for that path.");
    }
}
