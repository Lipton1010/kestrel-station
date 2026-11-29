using System;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Kestrel;

public sealed partial class RadioState
{
    private const int SaveVersion = 1;
    private const string ContactReply = "Kestrel Station receiving. Identify yourself.";
    private const string DateReply = "Night log. 14 November 1998.";
    private const RegexOptions PhraseOptions = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private static readonly Regex Identity = new(
        @"^(?:(?:hello|hi|hey)[,!.\s]+)?(?:this is|i am|i'm|my name is|name's|call\s?sign(?: is)?|reporting in as|you're speaking (?:to|with))[:\s]+(?<speaker>.+)$", PhraseOptions);
    private static readonly Regex RoleIdentity = new(
        @"^(?:the )?(?:(?:field station |ridge |kestrel )?(?:night watch|night shift operator|duty officer|radio operator)|(?:field (?:tech(?:nician)?|agent|operator|investigator)|operator|technician|investigator|researcher))(?: at (?:the )?(?:field station|kestrel(?: station)?|(?:ridge )?(?:relay )?hut))?[.!]*$", PhraseOptions);
    private static readonly Regex SignOn = new(@"\s+(?:here|calling|reporting(?: in)?|checking in|speaking)[.!]*$", PhraseOptions);
    private static readonly Regex SpokenWord = new(@"(?<!\w)\p{L}+(?!\w)");
    private static readonly Regex QuestionOrRequest = new(
        @"\?|\b(?:what|which|when|(?:could|can|would|will) you|(?:tell|give|let) (?:me|us)|send|state|read|confirm|report|request(?:ing)?|asking for)\b",
        PhraseOptions);
    private static readonly Regex DateTopic = new(@"\b(?:date|day|month|year|calendar)\b", PhraseOptions);
    private static readonly Regex DateContext = new(
        @"\b(?:today|current|right now|tonight|your (?:date|day|month|year|calendar|log)|(?:in|on|from|according to) (?:the |your )?(?:station |night )?(?:log|calendar)|(?:over|out) there|at (?:your|the) station|(?:this|your|the) station is (?:reporting|recording|using)|(?:are you|you are|you're) (?:transmitting|broadcasting|reporting|calling))\b",
        PhraseOptions);
    private static readonly Regex DirectDate = new(
        @"\b(?:what|which) (?:date|day|month|year) (?:is it|it is|are (?:we|you) in|(?:we|you) are in|(?:we|you)'re in|do you think it is)\b|\b(?:what is|what's) (?:the date|today)\b|\b(?:the date|what date|what year)\s*(?:[?.!]+)?$",
        PhraseOptions);
    private static readonly Regex LogDate = new(
        @"\bwhen\b.*\b(?:log|calendar)\b.*\b(?:say|show|read|record)\b.*\b(?:it is|it says|today|now)\b",
        PhraseOptions);
    private static readonly Regex UnrelatedDate = new(
        @"\b(?:closure|clos(?:e|ed|es|ing)|shut(?:down| down)|reopen\w*|built|founded|birth\w*|tomorrow|yesterday|(?:next|last) (?:day|month|year)|due date|release date|schedule\w*|pickup|dinner|appointment|meeting|function|variable|python|format)\b|\bwhat (?:day|month|year) (?:did|will|was|were)\b|\b(?:date|day|month|year) (?:of|for) (?!(?:today|tonight|(?:the |your )?(?:station|log|calendar))\b)",
        PhraseOptions);
    private static readonly Regex EventQuestion = new(
        @"\b(?:what|which) (?:date|day|month|year) (?:is|are) (?:the|a|an|our|your) (?!(?:(?:night |station )?log|calendar|station (?:reporting|recording|using))\b)",
        PhraseOptions);
    private static readonly Regex BareName = new(@"^[\p{Lu}][\p{Ll}'-]+(?: [\p{Lu}][\p{Ll}'-]+){0,2}[.!]?$");
    private static readonly Regex BareGreeting = new(@"^(?:hello|hi|hey|greetings|good|testing|test|thanks|goodbye|bye|yes|no|nobody|someone|somebody|the|a|an)\b", PhraseOptions);
    private static readonly Regex CallSignReport = new(
        @"^[\p{L}\p{N}]+(?:[ -][\p{L}\p{N}]+){0,3} reporting[.!]*$", PhraseOptions);
    private static readonly Regex OperatorLocation = new(@"\b(?:where|location|position|coordinates|shelter|relay hut|are you safe)\b", PhraseOptions);
    private static readonly Regex OperatorVoice = new(@"\b(?:who|name|voice|identity|calls?sign|who.s speaking)\b", PhraseOptions);
    private static readonly Regex ArchiveMaintenance = new(@"\b(?:maintenance|repair|fault|breakdown|relay test|power|breaker)\b", PhraseOptions);
    private static readonly Regex ArchiveSignoff = new(@"\b(?:sign[- ]?off|final (?:entry|page|record|broadcast|transmission|shift)|last (?:entry|page|record|broadcast|transmission|shift)|shutdown|clos(?:ed|ure|ing))\b", PhraseOptions);

    private readonly SaveData _data;
    private readonly string _path;
    private (string Source, string Output)? _pendingDate;

    private RadioState(string path, SaveData data)
    {
        _path = path;
        _data = data;
    }

    public string Draft
    {
        get => _data.Draft;
        set
        {
            if (value != _data.Draft)
                _pendingDate = null;
            _data.Draft = value;
        }
    }
    public string LastWorking => _data.LastWorking;
    public string FirstScript => _data.FirstScript;
    public string Transcript => _data.Transcript;
    public int Stage => _data.Stage;
    public string Route => _data.Route;
    public int RouteStep => _data.RouteStep;
    public string RadioTool => _data.RadioTool;
    public string RouteEvidence => _data.RouteEvidence;
    internal string LatestRadioReply => RouteEvidence.Length > 0 ? RouteEvidence : Stage switch
    {
        >= 3 => DateReply,
        >= 1 => ContactReply,
        _ => ""
    };
    public string RouteEnding => _data.RouteEnding;
    public string FirstDecisionLabel => Route switch
    {
        "operator" => "Keep the channel open",
        "archive" => "Publish a copy",
        _ => ""
    };
    public string SecondDecisionLabel => Route switch
    {
        "operator" => "Ground the line",
        "archive" => "Seal the record",
        _ => ""
    };
    public string RoutePrompt => (Route, RouteStep) switch
    {
        ("operator", 1) => "The operator on the line gives her name: Iris. She has time for one answer. Predict which line Python will send. Then send next_request, or rewrite next_request to ask whose voice gave the call sign.",
        ("archive", 1) => "The drum has time for one page. Predict which line Python will send. Then print next_request, or rewrite next_request to ask for the final sign-off.",
        ("operator", 2) => "Iris: You can send this to dispatch, even with the recorded man’s voice on the line. Or ground the valley speaker. I’ll still have you on the headphones for a second.",
        ("archive", 2) => "The cover sheet bears three home addresses. Publish the packet so former crew can challenge it, or seal it so only the custodian can open it.",
        (_, 3) => _data.RouteLead,
        _ => "A woman asks, “Can somebody stay with me?” A paper drum starts turning. Your switch can catch one signal. Listen to her and the page rolls past. Catch the page and her call drops."
    };
    public string RouteStarter => RouteScript(Route, repaired: false);
    public string RouteHint => RouteScript(Route, repaired: true);

    private static string RouteScript(string route, bool repaired)
    {
        string request = route switch
        {
            "operator" => "Where are you transmitting from?",
            "archive" => "Please send the maintenance record.",
            _ => ""
        };
        string printed = repaired ? "next_request" : "previous_request";
        return request.Length == 0 ? "" :
            $"previous_request = \"What is today's date?\"\nnext_request = \"{request}\"\nprint({printed})";
    }
    public bool SoundMuted { get => _data.SoundMuted; set => _data.SoundMuted = value; }
    public bool MusicMuted { get => _data.MusicMuted; set => _data.MusicMuted = value; }
    public bool HasSave { get; private set; }
    public bool CanClarifyDate => _pendingDate.HasValue;
    public int HelpLevel
    {
        get => _data.HelpLevel;
        set
        {
            if (value > _data.HelpLevel)
                _data.HelpHistory.Add(new HelpUse(Stage, value));
            _data.HelpLevel = value;
        }
    }

    public static RadioState Load()
    {
        string? directory = Environment.GetEnvironmentVariable("KESTREL_SAVE_DIR");
        if (string.IsNullOrWhiteSpace(directory))
            directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kestrel Station");
        string path = Path.Combine(directory, "radio-save.json");
        for (int recovery = 1; File.Exists(path); recovery++)
        {
            try
            {
                SaveData? data = JsonSerializer.Deserialize<SaveData>(File.ReadAllText(path));
                if (data is { Version: SaveVersion, Stage: >= 0 and <= 3, Draft: not null,
                    LastWorking: not null, FirstScript: not null, Transcript: not null, HelpHistory: not null,
                    Route: "" or "operator" or "archive", RouteStep: >= 0 and <= 3, RadioTool: not null,
                    RouteEvidence: not null, RouteEnding: not null, RouteLead: not null })
                {
                    if (data.Stage == 3 && data.RadioTool.Length == 0)
                        data.RadioTool = data.LastWorking;
                    var state = new RadioState(path, data) { HasSave = true };
                    var known = state.SeasonKnown;
                    state.SeasonEvidence = SeasonStory.UpgradeEvidence(state.SeasonEvidence, known);
                    state.SeasonEnding = SeasonStory.UpgradeEnding(state.SeasonEnding, known);
                    return state;
                }
            }
            catch (JsonException)
            {
                // Leave this save in place for recovery.
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            path = Path.Combine(directory, $"radio-save-recovery-{recovery}.json");
        }
        return new RadioState(path, new SaveData { Version = SaveVersion });
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
        string temporary = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, _data);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, _path, overwrite: true);
            HasSave = true;
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    public string Apply(string source, RunResult result)
    {
        _pendingDate = null;
        Draft = source;
        if (result.Stopped)
            return "Run stopped. Your code is still in the editor.";
        if (!result.Success)
        {
            if (result.Error.Contains("SyntaxError", StringComparison.Ordinal) ||
                result.Error.Contains("IndentationError", StringComparison.Ordinal) ||
                result.Error.Contains("TabError", StringComparison.Ordinal))
                return "Python found a syntax error before it could transmit. Check the diagnostic below.";
            return "Python couldn't finish this run. Check the diagnostic below.";
        }

        string[] lines = result.Output.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0)
            return Stage == 2 && source.Split('\n').Any(line => line.TrimStart().StartsWith('#'))
                ? "A line starting with # is a comment and sends nothing. Write two print() lines below the example, without #, and run again."
                : "The radio received no words. Print a message and run it again.";

        if (Stage < 2)
        {
            if (!SpokenWord.IsMatch(result.Output))
                return "The radio needs words to transmit. Try printing a short greeting.";
            _data.LastWorking = source;
            if (Stage == 0)
            {
                _data.Stage = 1;
                _data.FirstScript = source;
                AddTransmission(result.Output, ContactReply);
            }
            return ContactReply;
        }

        if (Stage == 3 && Route.Length != 0)
            return Investigate(source, lines, result.Output);

        if (lines.Length != 2)
            return "Send two lines. Identify yourself on one line and ask the station for today's date on the other.";
        bool firstIdentity = IsIdentity(lines[0]);
        bool secondIdentity = IsIdentity(lines[1]);
        bool firstDate = IsDateRequest(lines[0]);
        bool secondDate = IsDateRequest(lines[1]);
        if (!(firstIdentity && secondDate || secondIdentity && firstDate))
        {
            if (firstDate || secondDate)
                return "Kestrel heard the date question. Identify yourself on the other line, for example “This is Paul.”";
            if (Stage == 2 && (firstIdentity && IsPlausibleDateQuestion(lines[1]) ||
                secondIdentity && IsPlausibleDateQuestion(lines[0])))
            {
                _pendingDate = (source, result.Output);
                return "Python sent both lines. To ask for the station’s current date, confirm the request below.";
            }
            if (firstIdentity || secondIdentity)
                return "Kestrel heard your identification. Make the other line a question about the station's current date, for example “What's today's date?”";
            return "Both lines went out. Try “This is Paul” on one line and “What's today's date?” on the other. You can use your own wording.";
        }

        return RecordDate(source, result.Output);
    }

    public string ConfirmDateQuestion()
    {
        if (_pendingDate is not { } pending)
            return "Run an identification and a date question first.";
        _pendingDate = null;
        _data.HelpHistory.Add(new HelpUse(Stage, 1, "date clarification"));
        return RecordDate(pending.Source, pending.Output);
    }

    private string RecordDate(string source, string output)
    {
        _data.LastWorking = source;
        if (Stage == 2)
        {
            _data.Stage = 3;
            _data.RadioTool = source;
            AddTransmission(output, DateReply);
        }
        return DateReply;
    }

    public void Continue()
    {
        _pendingDate = null;
        if (Stage != 1)
            return;
        _data.Stage = 2;
        _data.HelpLevel = 0;
        _data.Draft = "# Example: print(\"Your words\")";
        _data.LastWorking = "";
    }

    public void ChooseRoute(string route)
    {
        if (Stage != 3 || RouteStep != 0 || route is not ("operator" or "archive"))
            return;

        _data.Route = route;
        _data.RouteStep = 1;
        _data.HelpLevel = 0;
        Draft = RouteStarter;
    }

    public string FinishRoute(bool firstChoice)
    {
        if (RouteStep == 3)
            return RouteEnding;
        if (RouteStep != 2)
            return "Read the evidence before deciding what to do with it.";

        (_data.RouteEnding, _data.RouteLead) = (Route, firstChoice) switch
        {
            ("operator", true) => (
                "You hold the switch. A valley dispatcher reads back Iris’s words and gives her incident number 17. On the dispatch tape Iris is still speaking when the other voice says ‘hut empty.’ You hear the dispatcher put down her pen.",
                "Next lead: incident 17 has two voices. Which one made the dispatcher mark the hut empty?"),
            ("operator", false) => (
                "You ground the switch. The valley speaker falls silent. Iris uses the last second on your headphones. “Under Mum’s spare key. She kept the carbon.” Her receiver settles into its cradle. Then nothing. The valley log will have a blank where her voice should be.",
                "Next lead: what did Iris’s mother keep under the spare key?"),
            ("archive", true) => (
                "You release the packet, addresses and all. By morning a former driver has called the desk. “I used to live in the first house. I can show you who got into my van.” She offers her mileage book. Her voice drops. “My sister still lives there. Can you take the address off?”",
                "Next lead: did the van make a second trip to the hut?"),
            _ => (
                "You seal the packet. The custodian signs for it. The addresses stay between you. In exchange she slides a receipt through the hatch. Its punched edge fits a second envelope in the drawer. In the dust you can see where someone once tried to lift the flap.",
                "Next lead: what did the custodian file in the matching envelope?")
        };
        _data.FirstDecision = firstChoice;
        _data.RouteStep = 3;
        AddTransmission(firstChoice ? FirstDecisionLabel : SecondDecisionLabel, RouteEnding);
        return RouteEnding;
    }

    private string Investigate(string source, string[] lines, string output)
    {
        if (RouteStep >= 2)
            return RouteStep == 3 ? RouteEnding : RouteEvidence;

        if (Array.Exists(lines, IsDateRequest))
            return "Python sent the old date question. Check which variable print() reads, then send just the new request.";

        string request = NormalizeWords(string.Join(" ", lines));
        bool operatorRoute = Route == "operator";
        bool firstTopic = (operatorRoute ? OperatorLocation : ArchiveMaintenance).IsMatch(request);
        bool secondTopic = (operatorRoute ? OperatorVoice : ArchiveSignoff).IsMatch(request);
        if (firstTopic == secondTopic)
            return firstTopic ? "The station can return one reading at a time. Pick one lead and try again." : RoutePrompt;

        _data.RouteEvidence = (operatorRoute, firstTopic) switch
        {
            (true, true) => "Iris: I’m in the ridge relay hut. There are three mugs on the draining board. Listen. Three taps, then a hollow knock. “That last one’s mine. Enamel. They never issued me a mug.”",
            (true, false) => "Iris: The other voice says my call sign, then “hut empty.” Same little cough every time. I used to fetch that man tea. He died the summer before they closed us.",
            (false, true) => "Maintenance ticket 441. Hut microphone disconnected for flood repairs. Test drum wired to the valley speaker. In the margin someone pencilled “Good enough till morning.” The repair box is blank.",
            _ => "Final sign-off, 23:56. Three staff passes returned. Under FARE ISSUED someone wrote “plus one.” The BOARDED box is empty. The page was folded wet. You can read the words twice."
        };
        _data.RouteStep = 2;
        _data.LastWorking = source;
        AddTransmission(output, RouteEvidence);
        return RouteEvidence;
    }

    private static bool IsIdentity(string line)
    {
        line = NormalizeWords(line).Trim();
        if (QuestionOrRequest.IsMatch(line)) return false;
        var identity = Identity.Match(line);
        if (identity.Success)
        {
            string speaker = identity.Groups["speaker"].Value;
            return SpokenWord.IsMatch(speaker) && (!BareGreeting.IsMatch(speaker) || RoleIdentity.IsMatch(speaker));
        }
        string signOn = SignOn.Replace(line, "");
        return RoleIdentity.IsMatch(signOn) || !BareGreeting.IsMatch(signOn) &&
            (BareName.IsMatch(signOn) || CallSignReport.IsMatch(line));
    }

    private static bool IsDateRequest(string line)
    {
        line = NormalizeWords(line);
        return QuestionOrRequest.IsMatch(line) && !UnrelatedDate.IsMatch(line) && !EventQuestion.IsMatch(line) &&
            (DirectDate.IsMatch(line) || LogDate.IsMatch(line) || DateTopic.IsMatch(line) && DateContext.IsMatch(line));
    }

    private static bool IsPlausibleDateQuestion(string line)
    {
        line = NormalizeWords(line);
        return QuestionOrRequest.IsMatch(line) && !UnrelatedDate.IsMatch(line) && !EventQuestion.IsMatch(line) &&
            (DateTopic.IsMatch(line) || DateContext.IsMatch(line) &&
                line.Contains("when", StringComparison.OrdinalIgnoreCase));
    }

    private static string NormalizeWords(string line) =>
        Regex.Replace(line.Replace('’', '\'').Replace('‘', '\'').Replace('ʼ', '\''), @"\s+", " ");

    private void AddTransmission(string output, string reply)
    {
        if (Transcript.Length != 0)
            _data.Transcript += "\n\n";
        _data.Transcript += $"You:\n{output.TrimEnd('\r', '\n')}\n\nStation:\n{reply}";
    }

    private sealed partial class SaveData
    {
        public bool SoundMuted { get; set; }
        public bool MusicMuted { get; set; }
        public int Version { get; set; }
        public int Stage { get; set; }
        public string Draft { get; set; } = "print(\"Anyone there?\")";
        public string LastWorking { get; set; } = "";
        public string FirstScript { get; set; } = "";
        public string Transcript { get; set; } = "";
        public string RadioTool { get; set; } = "";
        public string Route { get; set; } = "";
        public int RouteStep { get; set; }
        public string RouteEvidence { get; set; } = "";
        public string RouteEnding { get; set; } = "";
        public string RouteLead { get; set; } = "";
        public int HelpLevel { get; set; }
        public System.Collections.Generic.List<HelpUse> HelpHistory { get; set; } = [];
    }

    private sealed record HelpUse(int Stage, int Level, string? Kind = null);
}



