using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Kestrel;

internal static class SeasonExercise
{
    internal const string DefaultFirstClue = "marked", DefaultSecondClue = "plain";
    internal const string StarterFareRule = "record.startswith(\"ISSUED\") or record.startswith(\"PUNCHED\")";
    public const int Register = 0, Checker = 1, Attribution = 2, Loop = 3, Function = 4,
        Disposition = 5, Practice = 6, Finale = 7, Complete = 8;

    public static readonly string[] Records = [
        "ISSUED bus fare", "PUNCHED staff pass", "PUNCHED ferry slip 62 15 November 00:12", "UNMATCHED dock half"
    ];

    public static string Expected(string record) => SeasonStory.ExpectedVerdict(record);

    internal const string IncompleteLoopRow = "The row count is right. Each output line needs BOARDED and its full original input row, including the transfer number and stamp.";

    public static string Starter(int step, string checker = "") => (step switch
    {
        Register => "register = input()\n# Print the value the reader received.",
        Checker => CheckerScript(StarterFareRule),
        Loop => """
            records = [input(), input(), input()]

            for record in records:
                # Print BOARDED and the original row.
                pass
            """,
        Function => """
            def confirmed_count(rows):
                dock = []
                boat = []
                for number, stamp in rows:
                    if stamp == "dock":
                        dock.append(number)
                    else:
                        boat.append(number)

                counted = []
                for number in dock:
                    # Count a dock number only when it also appears in boat.
                    if number not in counted:
                        counted.append(number)
                return len(counted)

            print(confirmed_count([("62", "dock"), ("62", "boat")]))
            """,
        Practice => checker,
        Finale or Complete => """
            title = "Someone Else's Desk"
            opening = "An unlabelled drawer clicks open."

            def inspect(clue):
                # Return different findings for "marked" and "plain".
                return ""

            choice_prompt = "Decision (1 or 2)? "
            first_ending = ""
            second_ending = ""

            print(title)
            print(opening)
            clue = input("Object (marked or plain)? ")
            print(inspect(clue))
            choice = input(choice_prompt)
            if choice == "1":
                print(first_ending)
            else:
                print(second_ending)
            """,
        _ => ""
    }).ReplaceLineEndings("\n");

    public static string Worked(int step, string checker) => step switch
    {
        Register => "register = input()\nprint(register)",
        Checker => CheckerScript("record.startswith(\"PUNCHED\")"),
        Loop => Starter(Loop).Replace("    # Print BOARDED and the original row.\n    pass",
            "    if record.startswith(\"PUNCHED\"):\n        print(\"BOARDED\", record)", StringComparison.Ordinal),
        Function => Starter(Function).Replace("if number not in counted:", "if number in boat and number not in counted:", StringComparison.Ordinal),
        Practice => checker,
        _ => ""
    };

    private static string CheckerScript(string condition) => ($"""
        record = input()
        if {condition}:
            print("BOARDED")
        elif record.startswith("ISSUED"):
            print("UNUSED")
        else:
            print("UNKNOWN")
        """).ReplaceLineEndings("\n");

    internal sealed record Check(bool Passed, string Output, string Feedback, string MysteryTitle = "")
    {
        public IReadOnlyList<(string Record, string Verdict)> RecordVerdicts { get; init; } = [];
        public string Diagnostic { get; init; } = "";
        public IReadOnlyDictionary<string, bool> Tests { get; init; } = new Dictionary<string, bool>();
        public string EvidencePin { get; init; } = "";
    }

    public static async Task<Check> VerifyAsync(RadioRunner runner, int step, string source, string input,
        string registerId, bool sampleOnly = false, Action<string>? stream = null, Func<bool>? cancelled = null,
        (string Route, bool First)? practiceRoute = null, string spare = "99",
        (string First, string Second)? finaleClues = null)
    {
        if (string.IsNullOrWhiteSpace(source))
            return new(false, "", "Write a Python instruction before running.");
        var output = new StringBuilder();
        var verdicts = new List<(string Record, string Verdict)>();
        string stdout = "";
        var tests = new Dictionary<string, bool>();
        Check Result(bool passed, string message) => new(passed, output.ToString(), message) { RecordVerdicts = verdicts, Tests = tests };

        async Task<(string[] Lines, Check? Error)> Run(string code, string label, params string[] values)
        {
            if (cancelled?.Invoke() == true)
                return ([], Result(false, "Run stopped. Your draft is still here."));
            Task<RunResult> running = runner.RunAsync(code, step == Finale ? _ => { } : stream ?? (_ => { }));
            foreach (string value in values) runner.SendInput(value);
            RunResult result;
            bool timedOut = false;
            try { result = await running.WaitAsync(TimeSpan.FromSeconds(8)).ConfigureAwait(false); }
            catch (TimeoutException)
            {
                timedOut = true;
                runner.Stop();
                result = await running.ConfigureAwait(false);
            }
            stdout = result.Output;
            if (output.Length != 0) output.AppendLine().AppendLine();
            output.AppendLine(label).Append(step == Finale
                ? result.Output.Replace(SeasonStory.FinalePromptMarker, "", StringComparison.Ordinal) : result.Output);
            if (timedOut && cancelled?.Invoke() != true)
                return ([], Result(false, step == Finale
                    ? $"{label}. Python did not finish after those two inputs. Check whether it asks for more input or keeps running."
                    : "Python did not finish. Check whether it is waiting for more input or keeps running."));
            if (result.Stopped) return ([], Result(false, "Run stopped. Your draft is still here."));
            bool recordCheck = step is Checker or Practice;
            if (!result.Success)
            {
                if (recordCheck) verdicts.Add((values[0], "error"));
                output.AppendLine().AppendLine(result.Error);
                bool syntax = result.Error.Contains("SyntaxError", StringComparison.Ordinal) ||
                    result.Error.Contains("IndentationError", StringComparison.Ordinal) ||
                    result.Error.Contains("TabError", StringComparison.Ordinal);
                string message = syntax ? "Python syntax error. Read the diagnostic." : "Python runtime error. Read the diagnostic.";
                return ([], Result(false, step == Finale ? $"{label}. {message}" : message)
                    with { Diagnostic = result.Error });
            }
            string[] lines = result.Output.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (recordCheck) verdicts.Add((values[0], lines.Length switch
            {
                0 => "no output",
                1 when lines[0].Length <= 48 => lines[0],
                1 => lines[0][..47] + "…",
                _ => $"{lines.Length} lines"
            }));
            return (lines, null);
        }

        if (step == Register)
        {
            if (string.IsNullOrWhiteSpace(input)) return Result(false, "Enter the register number shown in Desk evidence.");
            string changed = input.Equals("TEST-7", StringComparison.OrdinalIgnoreCase) ? "TEST-8" : "TEST-7";
            var (original, firstError) = await Run(source, $"Input: {input}", input).ConfigureAwait(false);
            if (firstError != null) return firstError;
            tests["clean"] = CleanLine(original, stdout, input);
            var (varied, changedError) = await Run(source, $"Input: {changed}", changed).ConfigureAwait(false);
            if (changedError != null) return changedError;
            tests["read"] = original.Any(line => line.Contains(input, StringComparison.OrdinalIgnoreCase)) &&
                varied.Any(line => line.Contains(changed, StringComparison.OrdinalIgnoreCase)) && !original.SequenceEqual(varied);
            tests["changed"] = tests["read"] && CleanLine(varied, stdout, changed);
            tests["register"] = tests["clean"] && tests["changed"] && string.Equals(input, registerId, StringComparison.OrdinalIgnoreCase);
            if (!tests["clean"])
                return Result(false, $"Print one line containing the received value, {input}.");
            if (!tests["changed"])
                return Result(false, $"The desk changed the input to {changed}. Print the value returned by input().");

            static bool CleanLine(string[] lines, string raw, string value)
            {
                string line = raw.ReplaceLineEndings("\n");
                if (line.EndsWith('\n')) line = line[..^1];
                return !line.Contains('\n') && lines.Length == 1 &&
                    lines[0].Contains(value, StringComparison.OrdinalIgnoreCase);
            }
            if (!string.Equals(input, registerId, StringComparison.OrdinalIgnoreCase))
                return Result(false, $"The reader received {input}. Ada finds no register with that number here. " +
                    (registerId == "D8" ? "Check the number painted on the tape box and the stamp in Desk evidence." :
                        "Check the number on the card beside the ledger and the stamp in Desk evidence."));
            return Result(true, "The reader opened the register and also followed a changed input.");
        }

        if (step == Practice && !sampleOnly)
        {
            var (route, first) = practiceRoute ?? ("operator", true);
            string[] records = SeasonStory.PracticeRecords(route, first).Select(r => r.Record)
                .Prepend(input.Trim()).Where(r => r.Length != 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var receipts = new List<(string Record, string[] Lines)>();
            foreach (string record in records)
            {
                var (lines, error) = await Run(source, $"Input: {record}", record).ConfigureAwait(false);
                if (error != null) return error;
                receipts.Add((record, lines));
            }
            string? problem = SeasonStory.PracticeProblem(receipts);
            return new(problem == null, SeasonStory.PracticeReceipts(receipts),
                problem ?? "The checker distinguished all the new records.") { RecordVerdicts = verdicts, Tests = tests };
        }

        if (step == Checker || step == Practice && sampleOnly)
        {
            var receipts = new List<(string Record, string[] Lines)>();
            foreach (string record in sampleOnly ? [input] : Records)
            {
                if (string.IsNullOrWhiteSpace(record)) return Result(false, "Choose or type a record to check.");
                var (lines, error) = await Run(source, $"Input: {record}", record).ConfigureAwait(false);
                if (error != null) return error;
                receipts.Add((record, lines));
            }
            if (!sampleOnly)
            {
                string? problem = SeasonStory.PracticeProblem(receipts);
                if (problem != null) return Result(false, problem);
                return Result(true, "The checker distinguished an unused fare, a boarding, and incomplete evidence.");
            }

            var (sample, printed) = receipts[0];
            if (printed.Length != 1)
                return Result(false, $"Python printed {(printed.Length == 0 ? "nothing" : printed.Length + " lines")}. Print one verdict per record.");
            return printed[0].Equals(Expected(sample), StringComparison.OrdinalIgnoreCase)
                ? Result(true, "This record checks out. Run all records to pin the checker.")
                : Result(false, $"Your checker printed {printed[0]} for “{sample}”. Trace that record through the conditions to see which one accepts it.");
        }

        if (step == Loop)
        {
            var printed = new List<string>();
            foreach (string transfer in new[] { "62", "65" })
            {
                string[] rows = ["PUNCHED staff pass", $"PUNCHED ferry {transfer} dock", $"PUNCHED ferry {transfer} boat"];
                var (lines, error) = await Run(source, "Input rows: " + string.Join(" / ", rows), rows).ConfigureAwait(false);
                if (error != null) return error;
                bool count = lines.Length == rows.Length;
                bool fullRows = count && rows.Select((row, i) =>
                    lines[i].Contains(row, StringComparison.OrdinalIgnoreCase) &&
                    System.Text.RegularExpressions.Regex.IsMatch(lines[i].Replace(row, "", StringComparison.OrdinalIgnoreCase),
                        @"^\W*BOARDED\W*$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)).All(item => item);
                if (transfer == "62") { tests["rows"] = count; tests["original"] = fullRows; }
                else tests["changed"] = fullRows;
                if (!count)
                    return Result(false, $"Expected {rows.Length} rows. Python printed {lines.Length}. Check that print runs once inside the loop for each input row.");
                if (!fullRows) return Result(false, IncompleteLoopRow);
                printed.Add(string.Join("\n", lines));
            }
            return new(true, "Original tray\n" + printed[0] + "\n\nChanged tray\n" + printed[1],
                "Your loop kept the transfer numbers and their dock and boat stamps, even with changed inputs.") { Tests = tests };
        }

        if (step == Function)
        {
            const string marker = "Checking confirmed_count with fresh sets of slips:";
            var probes = SeasonStory.PairingProbes(spare);
            var (lines, error) = await Run(source + "\nprint()\n" + SeasonStory.PairingProbeCode(probes, marker),
                "Pairing test").ConfigureAwait(false);
            if (error != null) return error;
            var receipts = SeasonStory.PairingResults(lines, probes, marker);
            string? problem = SeasonStory.PairingProblem(receipts);
            if (receipts == null) return Result(false, problem!);
            foreach (var (probe, returned) in receipts)
                tests[probe.Label] = int.TryParse(returned, out int count) && count == probe.Paper;
            string printed = stdout.ReplaceLineEndings("\n");
            int probeStart = printed.LastIndexOf("\n" + marker + "\n", StringComparison.Ordinal);
            printed = probeStart < 0 ? "" : printed[..probeStart].TrimEnd('\n');
            string checks = SeasonStory.PairingReceipts(receipts);
            if (printed.Length != 0)
                checks = "Your program printed:\n" + printed + "\n\nDesk checks:\n" + checks;
            return new(problem == null, checks, problem ?? SeasonStory.PairingPassed(probes.Length))
                { EvidencePin = problem == null ? SeasonStory.PairingPin(spare, receipts) : "", Tests = tests };
        }

        if (step == Finale)
        {
            var (first, second) = finaleClues ?? (DefaultFirstClue, DefaultSecondClue);
            if (string.IsNullOrWhiteSpace(first) || string.IsNullOrWhiteSpace(second) ||
                first.Contains('\n') || first.Contains('\r') || second.Contains('\n') || second.Contains('\r'))
                return Result(false, "Enter two clue values, each on a single line, that a player could type at the first prompt.");
            if (first == second)
                return Result(false, "Enter two different clue values so the desk can compare the findings.");
            var receipts = new List<(string Clue, string Choice, string[] Lines)>();
            string testSource = SeasonStory.FinaleTestSource(source);
            foreach (var (clue, choice) in new[] { (first, "1"), (second, "1"), (first, "2"), (second, "2") })
            {
                var (lines, error) = await Run(testSource, $"Clue “{clue}” · decision {choice}", clue, choice).ConfigureAwait(false);
                if (error != null) return error;
                receipts.Add((clue, choice, lines));
            }
            string? problem = SeasonStory.FinaleProblem(receipts, tests);
            return problem == null ? new(true, output.ToString(), "Both endings ran, and changing the clue changed the tool’s finding.", receipts[0].Lines[0]) { Tests = tests }
                : Result(false, problem);
        }

        return Result(false, "Choose how to handle the evidence.");
    }

    /// <summary>Reads the checker's verdict for each record from a run's labelled output.</summary>
    public static IEnumerable<(string Record, string Verdict)> Verdicts(string output)
    {
        string? current = null;
        foreach (string raw in output.Split('\n'))
        {
            string line = raw.Trim();
            if (line.StartsWith("Input: ", StringComparison.Ordinal)) { current = line[7..]; continue; }
            if (line.StartsWith("Traceback", StringComparison.Ordinal) || line.Contains("Error", StringComparison.Ordinal)) { current = null; continue; }
            if (current != null && line.Length != 0) { yield return (current, line); current = null; }
        }
    }

}

internal sealed class SeasonDesk : Form
{
    private readonly FieldDeskPanel tutor;
    private readonly Panel storyPane = new() { AutoScroll = true }, workPane = new() { AutoScroll = true };
    private readonly Label briefLine = new(), testsLine = new();
    private readonly DeskTextBox liveChecks = new();
    private readonly DeskButton advance = new();
    private readonly TextBox prediction = new();
    private Label? navigationHint;
    private Action? advanceExercise;
    private IReadOnlyDictionary<string, bool> tests = new Dictionary<string, bool>();
    private string runPrediction = "";
    private bool readingSubmitted;
    private int masteryStreak;
    private bool assisted;
    private readonly RadioState radio;
    private readonly Action? discovery;
    private readonly RadioRunner runner = new();
    private readonly SeasonBackdrop art = new();
    private readonly Panel header = new() { BackColor = Color.Transparent };
    private readonly Label title = new(), instruction = new(), inputLabel = new();
    private readonly DeskTextBox account = new(), editor = new(), output = new(), exhibit = new(),
        status = new();
    private readonly TextBox playInput = new();
    private readonly TextBox freshQuestion = new();
    private readonly TextBox firstClue = new(), secondClue = new();
    private readonly Label playPrompt = new();
    private readonly DeskButton play = new(), send = new();
    private readonly FlowLayoutPanel playRow = new();
    private readonly TableLayoutPanel shutdownActions = new() { ColumnCount = 3, RowCount = 2 };
    private readonly TableLayoutPanel reading = new() { ColumnCount = 4, RowCount = 5, Margin = Padding.Empty };
    private string pendingPrompt = "", lastFailure = "", failedSource = "", failedOutput = "", diagnostic = "";
    private bool playing;
    private readonly List<string> playAnswers = new();
    private readonly RecordStrip strip = new();
    private readonly DeskComboBox input = new(), exportItem = new(),
        copperVoice = new(), drumVoice = new(), copperPin = new(), drumPin = new(), countBox = new(), transferBox = new();
    private SeasonStory.Observation[] observations = [];
    private readonly DeskButton run = new(), sample = new(), stop = new(), restore = new(),
        first = new(), second = new(), proceed = new(), replay = new(), fresh = new(), fileReading = new(),
        export = new();
    private readonly DeskNavigationButton windowToggle = new();
    private readonly FlowLayoutPanel actions = new(), navigation = new(), exports = new(), choices = new(), finaleActions = new(), clueInputs = new();
    private readonly Panel desk = new() { BackColor = Color.FromArgb(20, 31, 33) };
    private readonly Label sceneLine = new(), codeLine = new(), resultLine = new(), evidenceLine = new();
    private readonly DeskButton openLab = new(), extraCredit = new();
    private readonly DeskTextBox traceback = new();
    private readonly FlowLayoutPanel traceActions = new();
    private readonly DeskButton traceToggle = new();
    private readonly FlowLayoutPanel labActions = new(), filings = new();
    private string CurrentCase => CaseIds.CaseOf(radio.SeasonStep);
    internal static bool GateClosed(RadioState state) =>
        state.SeasonStep == CaseIds.StartStep(CaseIds.CaseOf(state.SeasonStep)) && !CaseProgress.LabComplete(state, CaseIds.CaseOf(state.SeasonStep));

    private readonly DeskButton editFinished = new();
    private readonly Dictionary<string, string> verdicts = new(StringComparer.OrdinalIgnoreCase);
    private Rectangle windowBounds;
    private bool showFinished, arranging;
    private string retainedPracticeRecord = "";
    private float lastScale;
    private readonly Dictionary<(string Family, int Pixels, FontStyle Style), Font> deskFonts = new();
    private bool loading, running, closeAfterRun;
    private volatile bool cancelled;

    private static readonly string[] VoiceChoices = ["choose…", "speaking tonight", "a recording"];

    internal event Action? CaseChanged;

    public SeasonDesk(RadioState radio, Action<SeasonDesk> openNotebook, Action? discovery = null, Action<Form, string>? launchLab = null, Action<Form>? openMap = null)
    {
        this.radio = radio;
        this.discovery = discovery;
        tutor = new FieldDeskPanel(Context, tier =>
        {
            assisted = true;
            masteryStreak = 0;
            radio.RecordSeasonHelp(radio.SeasonStep, tier);
            Save();
        }, () => { radio.QuietMode = !radio.QuietMode; Save(); });
        if (!radio.SeasonDraftInitialized)
        {
            if (radio.SeasonDraft.Length == 0)
                radio.SeasonDraft = Starter(radio.SeasonStep);
            radio.SeasonDraftInitialized = true;
        }
        Text = "Kestrel Station — Field investigation";
        FieldTheme.UseDarkTitleBar(this);
        StartPosition = FormStartPosition.CenterParent;
        Bounds = DeskViewport.WindowBounds(Screen.FromPoint(Cursor.Position), DeviceDpi);
        Font = new Font("Segoe UI", 10);
        ForeColor = Color.FromArgb(231, 226, 210);
        KeyPreview = true;
        AutoScaleMode = AutoScaleMode.None;
        MinimumSize = new Size(800, 540);
        BackColor = Color.FromArgb(20, 31, 33);
        art.BackColor = BackColor;
        art.Dock = DockStyle.Fill;
        Controls.Add(art);
        art.Controls.AddRange([desk, header]);
        desk.TabIndex = 0; header.TabIndex = 1; art.TabStop = false;
        strip.BackColor = BackColor;
        header.Controls.AddRange([sceneLine, title, navigation]);
        desk.Controls.AddRange([storyPane, workPane, tutor]);
        tutor.Dock = DockStyle.None;
        storyPane.Controls.AddRange([briefLine, account, instruction, exhibit, strip, liveChecks, testsLine, exports, evidenceLine]);
        workPane.Controls.AddRange([labActions, filings, editor, prediction, output, codeLine, resultLine, clueInputs, actions, shutdownActions, reading, choices, status, traceActions, traceback, playRow, finaleActions]);
        FieldTheme.UseDarkScrollBar(storyPane);
        FieldTheme.UseDarkScrollBar(workPane);
        tutor.ResponseChanged += ArrangeDesk;
        briefLine.Text = "MISSION BRIEF";
        testsLine.Text = "LIVE TEST CHECKS";
        ConfigureText(liveChecks, "Live test checks", true, false);
        liveChecks.BorderStyle = BorderStyle.None;
        liveChecks.BackColor = BackColor;
        prediction.PlaceholderText = "Predict what Python will output (optional)";
        prediction.AccessibleName = prediction.PlaceholderText;
        prediction.ForeColor = ForeColor;
        prediction.BackColor = Color.FromArgb(22, 34, 44);
        prediction.TextChanged += (_, _) => tutor.InvalidateTurn();
        foreach (var flow in new[] { actions, navigation, exports, choices, playRow, finaleActions, clueInputs })
        {
            flow.Margin = Padding.Empty;
            flow.WrapContents = true;
            flow.BackColor = Color.Transparent;
        }
        foreach (var label in new[] { title, sceneLine, instruction, inputLabel, playPrompt, codeLine, resultLine, evidenceLine, briefLine, testsLine })
            label.UseMnemonic = false;
        title.AutoSize = sceneLine.AutoSize = true;
        title.BackColor = sceneLine.BackColor = Color.Transparent;
        title.ForeColor = Color.FromArgb(247, 237, 211);
        foreach (var label in new[] { sceneLine, codeLine, resultLine, evidenceLine, briefLine, testsLine }) label.ForeColor = Color.FromArgb(220, 190, 127);
        codeLine.Text = "PYTHON EDITOR   ·   Ctrl+Enter run · Tab leave editor · Ctrl+I indent";
        resultLine.Text = "OUTPUT AND CHECKS";
        ConfigureText(account, "Case evidence and dialogue", true, false);
        account.BorderStyle = BorderStyle.None;
        account.BackColor = BackColor;
        account.TabStop = false;

        ConfigureText(exhibit, "Evidence on the desk", true);

        exhibit.TabIndex = 6;
        exhibit.BackColor = Color.FromArgb(33, 43, 40);
        exhibit.ForeColor = Color.FromArgb(236, 224, 196);
        ConfigureText(editor, "Season Python editor", false);
        editor.AcceptsTab = false;
        void AddClue(TextBox box, string label, string value)
        {
            clueInputs.Controls.Add(new Label { Text = label, AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
            box.AccessibleName = label;
            box.Text = value;
            box.BackColor = Color.FromArgb(38, 53, 54);
            box.ForeColor = ForeColor;
            clueInputs.Controls.Add(box);
        }
        AddClue(firstClue, "Test clue 1", radio.SeasonFirstClue);
        AddClue(secondClue, "Test clue 2", radio.SeasonSecondClue);
        firstClue.TextChanged += (_, _) => { radio.SeasonFirstClue = firstClue.Text; InvalidateFinaleTest(); };
        secondClue.TextChanged += (_, _) => { radio.SeasonSecondClue = secondClue.Text; InvalidateFinaleTest(); };
        editor.TextChanged += (_, _) =>
        {
            if (loading) return;
            ClearTests();
            radio.SeasonDraft = editor.Text;
            if (radio.SeasonStep is SeasonExercise.Checker or SeasonExercise.Practice)
            {
                verdicts.Clear();
                RefreshStrip();
            }
            InvalidateFinaleTest();
        };
        ConfigureText(output, "Python output and checks", readOnly: true);
        ConfigureText(traceback, "Python traceback", readOnly: true);
        traceback.Visible = traceActions.Visible = false;
        AddButton(traceActions, traceToggle, "Show Python traceback", () =>
        {
            traceback.Visible = !traceback.Visible;
            traceToggle.Text = traceback.Visible ? "Hide Python traceback" : "Show Python traceback";
            ArrangeDesk();
            workPane.ScrollControlIntoView(traceback.Visible ? traceback : traceActions);
        });
        ConfigureText(status, "Season run status", readOnly: true, mono: false);
        status.BorderStyle = BorderStyle.None;
        status.BackColor = BackColor;
        status.TabStop = false;
        playInput.AccessibleName = "Mystery answer";
        playInput.BackColor = Color.FromArgb(22, 34, 44);
        playInput.ForeColor = ForeColor;
        playInput.BorderStyle = BorderStyle.FixedSingle;
        playPrompt.AutoSize = true;
        playRow.Controls.AddRange([playPrompt, playInput]);
        playRow.SetFlowBreak(playPrompt, true);
        AddButton(playRow, send, "Send answer", SendPlayInput);
        AddButton(playRow, new DeskButton(), "Stop playing", () => runner.Stop());
        playInput.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.Handled = e.SuppressKeyPress = true;
            SendPlayInput();
        };
        inputLabel.AutoSize = true;
        inputLabel.Padding = new Padding(0, 7, 0, 0);
        input.AccessibleName = "Season input";
        input.Width = 204;
        input.TextChanged += (_, _) =>
        {
            if (!loading && !running && radio.SeasonStep is SeasonExercise.Register or SeasonExercise.Practice) ClearTests();
            if (radio.SeasonStep == SeasonExercise.Practice) RefreshStrip();
        };
        actions.Controls.Add(inputLabel);
        actions.Controls.Add(input);
        shutdownActions.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        shutdownActions.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        shutdownActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        shutdownActions.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        shutdownActions.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        AddButton(shutdownActions, replay, "Replay both strips", Replay);
        shutdownActions.SetCellPosition(replay, new TableLayoutPanelCellPosition(0, 0));
        shutdownActions.SetColumnSpan(replay, 3);
        shutdownActions.Controls.Add(new Label { Text = "Fresh question", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        freshQuestion.AccessibleName = "Season input";
        freshQuestion.BackColor = Color.FromArgb(22, 34, 44);
        freshQuestion.ForeColor = ForeColor;
        freshQuestion.BorderStyle = BorderStyle.FixedSingle;
        freshQuestion.Anchor = AnchorStyles.Left;
        freshQuestion.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = e.Handled = true;
            AskIris();
        };
        shutdownActions.Controls.Add(freshQuestion, 1, 1);
        AddButton(shutdownActions, fresh, "Ask the copper line", AskIris);
        shutdownActions.SetCellPosition(fresh, new TableLayoutPanelCellPosition(2, 1));
        fresh.Anchor = AnchorStyles.Left;
        AddButton(actions, run, "Run", async () => await RunAsync(false));
        AddButton(actions, sample, "Try one record", async () => await RunAsync(true));
        AddButton(actions, stop, "Stop", () => { cancelled = true; runner.Stop(); });
        AddButton(actions, advance, "Continue", () => advanceExercise?.Invoke());
        AddButton(actions, restore, "Restore starter", Restore);

        reading.BackColor = Color.Transparent;
        for (int i = 0; i < 3; i++) reading.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        reading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < reading.RowCount - 1; i++) reading.RowStyles.Add(new RowStyle(SizeType.Absolute));
        reading.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        ReadingField("Copper-line voice", copperVoice, VoiceChoices, 0, 0);
        ReadingField("All-clear voice", drumVoice, VoiceChoices, 0, 2);
        ReadingField("Pin copper observation", copperPin, ["Choose an observed line…"], 1, 0, span: 3);
        ReadingField("Pin all-clear observation", drumPin, ["Choose an observed line…"], 2, 0, span: 3);
        ReadingField("Passengers confirmed", countBox, ["0", "1", "2", "3"], 3, 0, editable: true);
        ReadingField("Transfer no.", transferBox, [], 3, 2, editable: true);
        AddButton(reading, fileReading, "File my reading", FileReading);
        reading.SetCellPosition(fileReading, new TableLayoutPanelCellPosition(0, 4));
        reading.SetColumnSpan(fileReading, 4);
        fileReading.Anchor = AnchorStyles.Left;

        AddButton(choices, first, "", () => Choose(true));
        AddButton(choices, second, "", () => Choose(false));
        AddButton(choices, proceed, "Open case 03", () => Next(LoopReady ? SeasonExercise.Function : SeasonExercise.Loop));
        var notebookButton = new DeskNavigationButton();
        AddButton(navigation, notebookButton, "Field notebook", () => openNotebook(this));
        void SideTrip(Action visit)
        {
            if (running) return;
            bool gated = GateClosed(radio);
            visit();
            if (gated != GateClosed(radio)) ShowStep(loadDraft: false);
            else
            {
                RefreshCaseItems();
                ArrangeDesk();
            }
            CaseChanged?.Invoke();
        }
        AddButton(labActions, openLab, "", () => SideTrip(() => launchLab?.Invoke(this, CurrentCase)));
        AddButton(navigation, extraCredit, "Extra credit", () => SideTrip(() => launchLab?.Invoke(this, CaseIds.ExtraFor(CurrentCase))));
        AddButton(navigation, new DeskNavigationButton(), "Skill map", () => SideTrip(() => openMap?.Invoke(this)));
        navigationHint = FieldTheme.CreateNavigationHint(art, navigation);
        FieldTheme.DescribeControl(navigationHint, notebookButton, "Safe to open any time. Review your notes and return to this desk.");
        AddButton(navigation, windowToggle, "Windowed", ToggleWindow);
        FieldTheme.DescribeControl(navigationHint, windowToggle, "Safe to switch any time. Resize the view and keep your draft. F11 also switches.");
        exportItem.DropDownStyle = ComboBoxStyle.DropDownList;
        exportItem.Items.AddRange(["Record checker", "Investigation tool", "My mystery"]);
        exportItem.SelectedIndex = 0;
        exportItem.AccessibleName = "Script to export";
        exportItem.Width = 160;
        exports.Controls.Add(exportItem);
        AddButton(exports, export, "Save .py", () => BeginInvoke(ExportScript));
        AddButton(exports, new DeskButton(), "Open saved .py in Python", () => BeginInvoke(OpenPython));
        var returnButton = new DeskNavigationButton();
        AddButton(navigation, returnButton, "Save & return", Close);
        FieldTheme.DescribeControl(navigationHint, returnButton, "Saves your draft and progress, then returns to the receiver. You can resume this desk.");
        AddButton(finaleActions, play, "Play it", async () => await PlayAsync());
        AddButton(finaleActions, editFinished, "Edit mystery", () =>
        {
            showFinished = !showFinished;
            ShowStep(loadDraft: false);
            if (showFinished) { editor.Focus(); editor.Select(0, 0); }
            else play.Focus();
        });
        editor.TabIndex = 0; clueInputs.TabIndex = 1; actions.TabIndex = shutdownActions.TabIndex = 2;
        reading.TabIndex = 3; choices.TabIndex = finaleActions.TabIndex = playRow.TabIndex = 4; output.TabIndex = 5; exports.TabIndex = 6;
        status.ForeColor = Color.FromArgb(184, 205, 187);
        foreach (var button in new[] { run, first, second, proceed, fileReading, export, play })
        {
            button.BackColor = Color.FromArgb(218, 187, 126);
            button.ForeColor = BackColor;
        }
        foreach (var combo in new[] { input, exportItem, copperVoice, drumVoice, copperPin, drumPin, countBox, transferBox })
        { combo.BackColor = Color.FromArgb(38, 53, 54); combo.ForeColor = ForeColor; combo.FlatStyle = FlatStyle.Flat; }
        SizeChanged += (_, _) =>
        {
            foreach (var box in new[] { input, countBox, transferBox }) box.ClearAutomaticSelection();
            ArrangeDesk();
        };
        status.TextChanged += (_, _) => ArrangeDesk();
        output.TextChanged += (_, _) => ArrangeDesk();
        Shown += (_, _) =>
        {
            windowToggle.Text = FormBorderStyle == FormBorderStyle.None ? "Windowed" : "Full screen";
            ShowStep(loadDraft: false);
            FocusStart();
        };
        FormClosing += (_, e) =>
        {
            if (running)
            {
                e.Cancel = true;
                closeAfterRun = cancelled = true;
                runner.Stop();
            }
            else if (!Save())
            {
                var choice = MessageBox.Show(this,
                    $"Your progress could not be saved to {radio.SavePath}:\n{status.Text}\n\nReturn without saving?",
                    "Save failed", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (choice != DialogResult.Yes) e.Cancel = true;
            }
        };
        FormClosed += (_, _) => { art.Image = null; runner.Dispose(); };
        ShowStep();
    }

    private void ReadingField(string label, ComboBox box, string[] items, int row, int column, int span = 1, bool editable = false)
    {
        var caption = new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = ForeColor };
        box.DropDownStyle = editable ? ComboBoxStyle.DropDown : ComboBoxStyle.DropDownList;
        box.Items.AddRange(items);
        if (!editable) box.SelectedIndex = 0;
        box.AccessibleName = label;
        box.SelectedIndexChanged += (_, _) =>
        {
            if (loading) return;
            readingSubmitted = false;
            tutor.InvalidateTurn();
            RefreshChecks();
        };
        box.Anchor = span > 1 ? AnchorStyles.Left | AnchorStyles.Right : AnchorStyles.Left;
        reading.Controls.Add(caption, column, row);
        reading.Controls.Add(box, column + 1, row);
        reading.SetColumnSpan(box, span);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.Enter) && run.Visible && run.Enabled)
        {
            _ = RunAsync(false);
            return true;
        }
        if (keyData == Keys.F11)
        {
            ToggleWindow();
            return true;
        }
        if (editor.Focused && !editor.ReadOnly)
        {
            if (keyData == (Keys.Control | Keys.I))
            {
                editor.SelectedText = "    ";
                return true;
            }
            if (keyData == Keys.Escape)
            {
                if (run.Visible) run.Focus(); else SelectNextControl(editor, true, true, true, true);
                return true;
            }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            foreach (var font in deskFonts.Values) font.Dispose();
            deskFonts.Clear();
        }
    }

    private void ToggleWindow()
    {
        navigationHint?.Hide();
        var monitor = Screen.FromControl(this);
        bool enter = FormBorderStyle != FormBorderStyle.None;
        if (enter)
        {
            windowBounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            MaximizedBounds = monitor.Bounds;
        }
        else if (windowBounds.IsEmpty || windowBounds.Size == monitor.Bounds.Size)
        {
            windowBounds = DeskViewport.WindowBounds(monitor, DeviceDpi);
        }
        if (!enter) MaximizedBounds = Rectangle.Empty;
        FieldTheme.SetWindowMode(this, enter, monitor.Bounds, windowBounds);
        windowToggle.Text = enter ? "Windowed" : "Full screen";
        ArrangeDesk();
    }

    private bool CaseClosed => radio.SeasonCaseClosed;
    private bool Filed => radio.SeasonReading.Length != 0;
    private bool PrivateDraft => radio.SeasonAttribution == "iris";
    private bool OnAir => radio.SeasonDisposition == "on air";

    private string Starter(int step) => step == SeasonExercise.Finale
        ? SeasonStory.FinaleStarter(radio.Route, radio.RouteFirstChoice, PrivateDraft, OnAir)
        : SeasonExercise.Starter(step, radio.SeasonChecker);

    private bool LoopReady => radio.SeasonStep == SeasonExercise.Loop && radio.SeasonLoopReceipt.Length != 0;

    private void InvalidateFinaleTest()
    {
        if (radio.SeasonStep != SeasonExercise.Complete) return;
        radio.SeasonStep = SeasonExercise.Finale;
        radio.SeasonFinaleChecks = 0;
        radio.SeasonPlayedToEnding = false;
        output.Clear();
        status.Text = "";
        ShowStep(loadDraft: false);
    }

    private void ShowStep(bool loadDraft = true)
    {
        int step = radio.SeasonStep;
        sceneLine.Text = "FIELD INVESTIGATION  /  CASE " + CurrentCase[^2..];
        title.Text = step switch
        {
            < SeasonExercise.Loop => "The records room",
            < SeasonExercise.Practice => "The shutdown",
            _ => "Someone else's desk"
        };

        string registerId = SeasonStory.RegisterId(radio.Route, radio.RouteFirstChoice);
        art.RegisterCard = step == SeasonExercise.Register && registerId != "D8" ? registerId : "";
        account.Text = (step switch
        {
            SeasonExercise.Register => SeasonStory.Opening(radio.Route, radio.RouteFirstChoice),
            SeasonExercise.Checker => SeasonStory.RulePrompt + (FareBoarded ? "\n\n" + SeasonStory.FareReaction : ""),
            SeasonExercise.Attribution => CaseClosed ? SeasonStory.CaseTwoClosing(PrivateDraft, radio.Route, radio.RouteFirstChoice)
                : SeasonStory.FareResolved + "\n\n" + SeasonStory.AttributionPromptFor(radio.Route, radio.RouteFirstChoice),
            SeasonExercise.Loop => SeasonStory.ShutdownPrompt,
            SeasonExercise.Function => SeasonStory.FunctionPrompt,
            SeasonExercise.Disposition => Filed
                ? FiledClosing() + "\n\n" + SeasonStory.DispositionPrompt
                : SeasonStory.ShutdownSetupFor(radio.SeasonKnown.PairingRun),
            SeasonExercise.Complete => SeasonStory.FinaleCompleteFor(radio.Route, radio.RouteFirstChoice, PrivateDraft, OnAir, radio.SeasonMysteryTitle, radio.SeasonPlayedToEnding),
            SeasonExercise.Practice => radio.SeasonEnding.Split("\n\n", StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "",
            _ => SeasonStory.FinaleOpeningFor(radio.Route, radio.RouteFirstChoice, PrivateDraft, OnAir)
        }).ReplaceLineEndings(Environment.NewLine);
        string register = SeasonStory.RegisterEntry(radio.SeasonRegister) ?? "";
        exhibit.Text = (step switch
        {
            SeasonExercise.Register => $"{SeasonStory.RegisterObject(radio.Route, radio.RouteFirstChoice).ToUpperInvariant()}   ·   REGISTER {SeasonStory.RegisterId(radio.Route, radio.RouteFirstChoice)}",
            SeasonExercise.Checker => register,
            SeasonExercise.Attribution => CaseClosed ? CaseSlip() : register,
            SeasonExercise.Function or SeasonExercise.Disposition => ShutdownExhibit(),
            SeasonExercise.Practice => SeasonStory.PracticeInstruction(radio.Route, radio.RouteFirstChoice),
            _ => ""
        }).ReplaceLineEndings(Environment.NewLine);
        bool gated = GateClosed(radio);
        if (gated)
        {
            account.Text = CaseStory.LabIntro(CurrentCase).ReplaceLineEndings(Environment.NewLine);
            exhibit.Clear();
        }
        labActions.Visible = gated;
        openLab.Text = "Open Case " + CurrentCase[^2..] + " Lab";
        bool choosing = step is SeasonExercise.Attribution or SeasonExercise.Disposition || LoopReady;
        if (loadDraft)
        {
            loading = true;
            editor.Text = (choosing ? "" : radio.SeasonDraft).ReplaceLineEndings(Environment.NewLine);
            input.Items.Clear();
            input.Text = "";
            if (step == SeasonExercise.Checker)
            {
                input.Items.AddRange(SeasonExercise.Records);
                input.SelectedIndex = 0;
            }
            if (step == SeasonExercise.Practice)
            {
                input.Items.AddRange(SeasonStory.PracticeRecords(radio.Route, radio.RouteFirstChoice).Select(r => r.Record).ToArray());
                input.SelectedIndex = 0;
            }
            loading = false;
        }

        bool disposition = step == SeasonExercise.Disposition;
        editor.ReadOnly = choosing || running;
        inputLabel.Visible = input.Visible = step is SeasonExercise.Register or SeasonExercise.Checker or SeasonExercise.Practice;
        inputLabel.Text = step == SeasonExercise.Register ? "Register number (read by input())" : "Record";
        input.AccessibleDescription = step == SeasonExercise.Register ? inputLabel.Text : "";
        shutdownActions.Visible = disposition || step == SeasonExercise.Function;
        shutdownActions.Enabled = !running;
        if (loadDraft && disposition)
            output.Text = radio.SeasonPairingReceipt.ReplaceLineEndings(Environment.NewLine);
        if (loadDraft && LoopReady)
            output.Text = radio.SeasonLoopReceipt.ReplaceLineEndings(Environment.NewLine);
        reading.Visible = disposition && !Filed;
        if (disposition && !Filed) RefreshPinPickers();
        bool deciding = step == SeasonExercise.Attribution && !CaseClosed || disposition && Filed;
        first.Visible = second.Visible = deciding;
        bool caseClosed = step == SeasonExercise.Attribution && CaseClosed;
        choices.Visible = deciding || caseClosed || LoopReady;
        proceed.Visible = caseClosed || LoopReady;
        proceed.Text = LoopReady ? "Continue to pairing" : "Open case 03";
        if (disposition)
        {
            Describe(first, "Keep it on air", "Cut the all-clear feed; dispatch reads back a fresh test.");
            Describe(second, "Decommission it", "Export both strips, test the copper phone, pull the fuse.");
        }
        else
        {
            Describe(first, "Ask Iris privately", "She edits her own sentence. No public certification.");
            Describe(second, "Ask Ada to certify", "A certified count for the public file. No name.");
        }
        first.Enabled = second.Enabled = !disposition || ReadyToDecide;
        bool editing = !gated && !choosing && (step != SeasonExercise.Complete || showFinished) && !playing;
        clueInputs.Visible = editing && step >= SeasonExercise.Finale;
        clueInputs.Enabled = !running;
        run.Visible = editing;
        run.Text = step >= SeasonExercise.Finale ? "Test both endings" : step == SeasonExercise.Checker ? "Run all records" : "Run";
        run.Enabled = !running && !gated;
        sample.Visible = step is SeasonExercise.Checker or SeasonExercise.Practice;
        sample.Enabled = !running;
        stop.Enabled = running;
        restore.Enabled = !running && !choosing;
        bool canExport = radio.SeasonChecker.Length != 0 || radio.SeasonTool.Length != 0 || radio.SeasonFinaleChecks == 7;
        export.Enabled = canExport;
        stop.Visible = running;
        restore.Visible = editing;
        advance.Visible = advanceExercise != null && !running;
        prediction.Visible = editing;
        prediction.ReadOnly = running;
        exports.Visible = canExport;
        finaleActions.Visible = step == SeasonExercise.Complete && !playing;
        finaleActions.Enabled = !running;
        editFinished.Text = showFinished ? "Close editor" : "Edit mystery";
        exports.Enabled = !playing;
        playRow.Visible = playing;
        actions.Visible = editing;
        if (step != SeasonExercise.Complete) showFinished = false;
        if (loadDraft && step >= SeasonExercise.Finale) exportItem.SelectedIndex = 2;
        if (input.Visible)
        {
            input.ClearAutomaticSelection();
            if (IsHandleCreated) BeginInvoke(input.ClearAutomaticSelection);
        }
        if (step == SeasonExercise.Complete && output.SelectionLength != 0)
            output.Select(output.SelectionStart, 0);
        account.SelectionLength = 0;
        RefreshChecks();
        tutor.Sync();
        RefreshStrip();
        if (gated) { strip.Visible = false; liveChecks.Clear(); }
        RefreshCaseItems();
        ArrangeDesk();
    }

    private bool FareBoarded => verdicts.TryGetValue(SeasonExercise.Records[0], out var verdict) &&
        verdict.Equals("BOARDED", StringComparison.OrdinalIgnoreCase);

    private string StepInstruction() => radio.SeasonStep switch
    {
        _ when GateClosed(radio) => "Complete the case lab to open this investigation.",
        SeasonExercise.Register => SeasonStory.RecordsPrompt,
        SeasonExercise.Checker when FareBoarded && editor.Text.Contains(SeasonExercise.StarterFareRule, StringComparison.Ordinal) => SeasonStory.FareRepair,
        SeasonExercise.Checker => "Run all four records. Find which condition treats an issued fare as proof of boarding.",
        SeasonExercise.Attribution => CaseClosed
            ? "Case 02 is closed. Your checker is saved and can be exported as a Python script. Open case 03 when you are ready."
            : "Choose whose account your report will carry.",
        SeasonExercise.Loop when LoopReady => "Read what Python printed for both trays. Next, Ada will put the ferry halves together.",
        SeasonExercise.Loop => SeasonStory.LoopPrompt + " Use the loop to print BOARDED and each original row.",
        SeasonExercise.Function => SeasonStory.FunctionInstructionFor(radio.SeasonKnown.Spare),
        SeasonExercise.Disposition => Filed ? SeasonStory.DecideInstruction : SeasonStory.ShutdownInstructionFor(radio.SeasonKnown.PairingRun),
        SeasonExercise.Practice => "Run your earned checker against the unchecked slips. Try one of your own, too.",
        SeasonExercise.Finale => "Write your title, opening, clue findings, decision, and two endings. Set Test clue 1 and Test clue 2 to answers your first prompt accepts. The desk tries each with decisions 1 and 2.",
        _ => "Both endings and changed input are verified. Play your mystery here or save it as a standalone Python file."
    };

    private void RefreshCaseItems()
    {
        string? filed = radio.DossierFiling switch
        {
            "" => null,
            RadioState.CompleteFiling => "Complete Record",
            var id => CaseStory.StandardFilings(radio.SeasonKnown).FirstOrDefault(f => f.Id == id).Label
        };
        instruction.Text = filed == null ? StepInstruction() : $"Final Dossier filed · {filed}{Environment.NewLine}{StepInstruction()}";
        art.Image = SeasonArt.Frame(radio, CurrentCase);
        string extra = CaseIds.ExtraFor(CurrentCase);
        extraCredit.Visible = CaseProgress.ExtraUnlocked(radio, extra);
        extraCredit.Text = CaseProgress.HasItem(radio, CaseIds.ItemFor(extra)) ? "Extra credit · Earned" : "Extra credit";
        extraCredit.Enabled = !running;
        if (CurrentCase == CaseIds.Case04 && !GateClosed(radio))
        {
            var evidence = radio.ItemEvidence.ToList();
            if (radio.RelayMonitorUnlocked) evidence.Insert(0, RadioState.RelayClue);
            if (radio.SeasonStep == SeasonExercise.Practice)
                evidence.Insert(0, SeasonStory.PracticeInstruction(radio.Route, radio.RouteFirstChoice));
            exhibit.Text = string.Join("\n\n", evidence).ReplaceLineEndings(Environment.NewLine);
        }
        while (filings.Controls.Count > 0) filings.Controls[0].Dispose();
        filings.Visible = radio.DossierOpen && !playing && !showFinished;
        Button? primaryFiling = null;
        if (radio.DossierOpen && !playing && !showFinished)
        {
            var standard = CaseStory.StandardFilings(radio.SeasonKnown);
            var complete = CaseStory.CompleteRecord(radio.SeasonKnown);
            bool earned = CaseProgress.CompleteRecordEarned(radio);
            Button Filing(string id, string text, bool enabled)
            {
                var button = new DeskButton { Enabled = enabled };
                AddButton(filings, button, text, () =>
                {
                    if (!radio.TryFileDossier(id)) return;
                    Save();
                    RefreshCaseItems();
                    ArrangeDesk();
                    storyPane.AutoScrollPosition = Point.Empty;
                });
                return button;
            }
            if (radio.DossierFiling.Length == 0)
            {
                foreach (var f in standard)
                {
                    var option = Filing(f.Id, f.Label, true);
                    primaryFiling ??= option;
                }
            }
            else
            {
                string? ending = radio.DossierFiling == RadioState.CompleteFiling ? complete.Ending :
                    standard.FirstOrDefault(f => f.Id == radio.DossierFiling).Ending;
                if (ending != null) account.Text = ending.ReplaceLineEndings(Environment.NewLine);
            }
            if (radio.DossierFiling != RadioState.CompleteFiling)
            {
                var option = Filing(RadioState.CompleteFiling, earned ? complete.Label :
                    CaseStory.CompleteRecordLocked(CaseProgress.CompleteRecordCount(radio), CaseIds.CompleteRecordItems.Length), earned);
                if (earned) primaryFiling = option;
            }
        }
        Button? primary = GateClosed(radio) ? openLab : primaryFiling ?? (advance.Visible ? advance : proceed.Visible ? proceed :
            first.Visible ? first : fileReading.Visible ? fileReading : run.Visible ? run : play.Visible ? play : null);
        foreach (Button b in new Button[] { openLab, advance, proceed, first, second, fileReading, run, play, export })
            CaseLab.Primary(b, b == primary);
        if (primaryFiling != null) CaseLab.Primary(primaryFiling, true);
    }

    private static void Describe(Button button, string action, string cost)
    {
        button.Text = action + Environment.NewLine + cost;
        button.AccessibleName = action;
        button.AccessibleDescription = cost;
    }

    private void RefreshStrip()
    {
        int step = radio.SeasonStep;
        IEnumerable<string> shown = step switch
        {
            SeasonExercise.Checker => SeasonExercise.Records,
            SeasonExercise.Attribution when radio.SeasonChecker.Length != 0 => SeasonExercise.Records,
            SeasonExercise.Practice => SeasonStory.PracticeRecords(radio.Route, radio.RouteFirstChoice).Select(r => r.Record)
                .Append(input.Text.Trim()).Where(r => r.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase),
            SeasonExercise.Finale when retainedPracticeRecord.Length != 0 => [retainedPracticeRecord],
            _ => []
        };
        strip.SetItems(shown.Select(r => (r, verdicts.TryGetValue(r, out var v) ? v :
            step == SeasonExercise.Attribution ? SeasonExercise.Expected(r) : null)));
        strip.Visible = strip.HasItems;
        if (!arranging) ArrangeDesk();
    }

    private string ShutdownExhibit()
    {
        var text = new StringBuilder(SeasonStory.TrayFor(radio.SeasonKnown.Spare));
        string strips = SeasonStory.Strips(radio.SeasonReplays);
        if (strips.Length != 0) text.Append("\n\n").Append(strips);
        string log = SeasonStory.QuestionLog(Questions());
        if (log.Length != 0) text.Append("\n\n").Append(log);
        if (Filed) text.Append("\n\n").Append(ReadingRecord());
        return text.ToString();
    }

    private (string Question, string Answer)[] Questions() => SeasonStory.ParseQuestions(radio.SeasonQuestions);

    private string ReadingRecord() => SeasonStory.ReadingRecordFor(radio.SeasonReading, radio.SeasonReplays, Questions());

    private string FiledClosing() => SeasonStory.Closing(radio.Route, radio.RouteFirstChoice, PrivateDraft, radio.SeasonKnown);

    private string CaseSlip() => SeasonStory.CaseSlip(radio.Route, radio.RouteFirstChoice, PrivateDraft, radio.SeasonKnown);

    private string SelectedPin(ComboBox picker) => picker.SelectedIndex > 0 ? observations[picker.SelectedIndex - 1].Id : "";

    private void RefreshPinPickers()
    {
        string copper = SelectedPin(copperPin), drum = SelectedPin(drumPin);
        var questions = Questions();
        observations = SeasonStory.ObservedLines(radio.SeasonReplays, questions);
        // The reference number leads to the original question in the log. Keep the reply and timings intact.
        var answers = questions.Select((question, index) => (Id: $"Q{index + 1}", question.Answer))
            .ToDictionary(q => q.Id, q => q.Answer);
        string[] labels = observations.Select(line =>
            answers.TryGetValue(line.Id, out string? answer) ? $"{line.Id} · copper line, 1.2 s: {answer}" :
            line.Id.StartsWith('Q') ? $"{line.Id.Split('-')[0]} · call button: {SeasonStory.DrumLine}" :
            line.Text).ToArray();
        void Refresh(ComboBox picker, string selected)
        {
            picker.BeginUpdate();
            picker.Items.Clear();
            picker.Items.Add("Choose an observed line…");
            picker.Items.AddRange(labels);
            picker.SelectedIndex = Array.FindIndex(observations, line => line.Id == selected) + 1;
            picker.EndUpdate();
        }
        Refresh(copperPin, copper);
        Refresh(drumPin, drum);
    }

    private (string Key, string Label, bool? Passed)[] TestRows()
    {
        (string, string)[] definitions = radio.SeasonStep switch
        {
            SeasonExercise.Register => [("read", "Script reads register from input()"), ("clean", "Prints received value cleanly"),
                ("changed", "Follows a changed input (TEST-7)"), ("register", "Opens this route’s register")],
            SeasonExercise.Checker => SeasonExercise.Records.Select(record =>
                (record, record + " → " + SeasonExercise.Expected(record))).ToArray(),
            SeasonExercise.Practice => SeasonStory.PracticeRecords(radio.Route, radio.RouteFirstChoice)
                .Select(record => (record.Record, record.Record)).Append(("custom", "Checks a custom record")).ToArray(),
            SeasonExercise.Loop => [("rows", "Prints all 3 rows"), ("original", "Marks BOARDED with the full original row"),
                ("changed", "Works on changed transfer numbers")],
            SeasonExercise.Function => SeasonStory.PairingProbes(radio.SeasonKnown.Spare).Select(probe => (probe.Label, probe.Label)).ToArray(),
            SeasonExercise.Disposition => [("replays", "Replayed both strips"), ("fresh", "Asked copper line a fresh question"),
                ("pins", "Pinned observations for both voices"), ("filed", "Filed confirmed count from your tool")],
            SeasonExercise.Finale or SeasonExercise.Complete => [("opening", "Custom title & opening"),
                ("findings", "inspect() distinguishes Test clue 1 vs Test clue 2"), ("endings", "Decisions 1 & 2 reach distinct endings"),
                ("played", "Played your own mystery to an ending")],
            _ => []
        };

        bool? Record(string record) => verdicts.TryGetValue(record, out var verdict)
            ? verdict.Equals(SeasonExercise.Expected(record), StringComparison.OrdinalIgnoreCase) : null;
        bool? Status(string key) => radio.SeasonStep switch
        {
            SeasonExercise.Checker => Record(key),
            SeasonExercise.Practice when key == "custom" =>
                input.Text.Trim() is { Length: > 0 } custom &&
                !input.Items.Cast<string>().Contains(custom, StringComparer.OrdinalIgnoreCase) ? Record(custom) : null,
            SeasonExercise.Practice => Record(key),
            SeasonExercise.Disposition => key switch
            {
                "replays" => ReadingCheck(radio.SeasonReplays != 0),
                "fresh" => ReadingCheck(Questions().Any(q => SeasonStory.ProvesLive(q.Question, q.Answer))),
                "pins" => ReadingCheck(Filed ||
                    SeasonStory.PinProblem("copper", Voice(copperVoice), observations.FirstOrDefault(p => p.Id == SelectedPin(copperPin)), Questions()) == null &&
                    SeasonStory.PinProblem("drum", Voice(drumVoice), observations.FirstOrDefault(p => p.Id == SelectedPin(drumPin)), Questions()) == null),
                _ => ReadingCheck(Filed)
            },
            SeasonExercise.Complete => key == "played" ? radio.SeasonPlayedToEnding ? true : null : radio.SeasonFinaleChecks == 7,
            SeasonExercise.Loop when LoopReady => true,
            _ => tests.TryGetValue(key, out bool passed) ? passed : null
        };
        bool? ReadingCheck(bool passed) => passed ? true : readingSubmitted ? false : null;
        return definitions.Select(row => (row.Item1, row.Item2, Status(row.Item1))).ToArray();
    }

    private void RefreshChecks() => liveChecks.Text = string.Join(Environment.NewLine, TestRows().Select(row =>
        (row.Passed switch { true => "[✓] ", false => "[X] ", _ => "[ ] " }) + row.Label));

    private void ClearTests()
    {
        advanceExercise = null;
        advance.Visible = false;
        tests = new Dictionary<string, bool>();
        lastFailure = diagnostic = failedSource = failedOutput = "";
        traceback.Visible = traceActions.Visible = false;
        traceToggle.Text = "Show Python traceback";
        traceback.Clear();
        tutor.InvalidateTurn();
        RefreshChecks();
        ArrangeDesk();
    }

    private DirectorContext Context(int tier, int turn)
    {
        var failed = TestRows().Where(row => row.Passed == false).Select(row => row.Key).ToArray();
        return new(radio.SeasonSceneKey, turn, radio.SeasonDirectorEvidence(), editor.Text,
            failedSource == editor.Text ? failedOutput : "", failedSource == editor.Text ? diagnostic : "",
            liveChecks.Text, failed, runPrediction, tier, masteryStreak, radio.QuietMode,
            Math.Min(7, radio.SeasonStep + 3), DifficultyMode: radio.DifficultyMode, UnlockedSkills: FieldNotebook.UnlockedSkillTitles(radio));
    }

    private void ArrangeDesk()
    {
        if (arranging || !IsHandleCreated || ClientSize.Width < 1) return;
        arranging = true;
        try
        {
            int w = ClientSize.Width, h = ClientSize.Height;
            float dpi = DeviceDpi / 96f;
            bool compact = DeskViewport.Compact(w, h, dpi);
            float scale = DeskViewport.Scale(w, h, dpi);
            int U(int value) => (int)Math.Round(value * scale);
            Font Face(string family, int pixels, FontStyle style = FontStyle.Regular)
            {
                var key = (family, U(pixels), style);
                if (!deskFonts.TryGetValue(key, out var font))
                    deskFonts[key] = font = new Font(family, key.Item2, style, GraphicsUnit.Pixel);
                return font;
            }
            if (Math.Abs(lastScale - scale) > .025f)
            {
                lastScale = scale;
                Font = Face("Segoe UI", 15);
                title.Font = Face("Georgia", 32);
                foreach (var line in new[] { sceneLine, codeLine, resultLine, evidenceLine, briefLine, testsLine })
                    line.Font = Face("Consolas", 14, FontStyle.Bold);
                account.Font = Face("Georgia", 17);
                editor.Font = Face("Consolas", 16);
                output.Font = exhibit.Font = Face("Consolas", 15);
                strip.ArtScale = scale;
                strip.Invalidate();
            }

            int step = radio.SeasonStep;
            bool showEditor = !GateClosed(radio) && step is not (SeasonExercise.Attribution or SeasonExercise.Disposition) &&
                (step != SeasonExercise.Complete || showFinished) && !playing && !LoopReady;
            codeLine.Visible = editor.Visible = showEditor;
            bool showOutput = output.TextLength > 0 || playing;
            resultLine.Visible = output.Visible = showOutput;
            status.Visible = status.TextLength > 0;
            exhibit.Visible = evidenceLine.Visible = exhibit.TextLength > 0;
            liveChecks.Visible = testsLine.Visible = liveChecks.TextLength > 0;

            int inset = U(14), gap = U(16);
            int storyWidth = (int)((w - 2 * inset - gap) * .41);
            int workX = inset + storyWidth + gap, workWidth = Math.Max(1, w - workX - inset);
            int navWidth = navigation.GetPreferredSize(Size.Empty).Width + U(4);
            int navHeight = navigation.GetPreferredSize(new Size(Math.Max(1, w - 2 * inset), 0)).Height;
            sceneLine.Location = new Point(inset, U(5));
            title.Location = new Point(inset, sceneLine.Bottom);
            int navX = Math.Max(inset, w - inset - navWidth);
            int navY = title.Right + gap > navX ? title.Bottom : U(7);
            navigation.SetBounds(navX, navY, Math.Min(navWidth, w - navX), navHeight);
            int headerHeight = Math.Max(title.Bottom, navigation.Bottom) + U(4);
            header.SetBounds(0, 0, w, headerHeight);
            header.BackColor = compact ? BackColor : Color.Transparent;

            int top = Math.Min(h - 1, Math.Max(headerHeight + U(25), (int)(h * (compact ? .26 : .37))));
            // Compact banners center on the evidence spread across the blotter.
            art.SetLayout(top, compact ? headerHeight : 0, step >= SeasonExercise.Finale ? .73f : .78f);
            int dockHeight = Math.Max(1, h - top);
            desk.SetBounds(0, top, w, dockHeight);
            int tutorHeight = Math.Min(dockHeight / 2, tutor.Fit(scale, workWidth, Font, editor.Font, testsLine.Font));
            tutor.SetBounds(workX, dockHeight - tutorHeight - U(4), workWidth, tutorHeight);
            storyPane.SetBounds(inset, U(4), storyWidth, Math.Max(1, dockHeight - U(8)));
            workPane.SetBounds(workX, U(4), workWidth, Math.Max(1, tutor.Top - U(9)));

            int ParagraphHeight(Control control, int width) => TextRenderer.MeasureText(control.Text + " ", control.Font,
                new Size(Math.Max(1, width - U(9)), int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix).Height + U(6);
            int Place(Panel pane, Control control, int y, int width, int height)
            {
                if (!control.Visible) return y;
                control.SetBounds(pane.AutoScrollPosition.X, y + pane.AutoScrollPosition.Y, Math.Max(1, width), height);
                return y + height + U(4);
            }
            int Buttons(Panel pane, Panel flow, int y, int width) =>
                flow.Visible ? Place(pane, flow, y, width, flow.GetPreferredSize(new Size(width, 0)).Height) : y;
            int TextPane(Panel pane, TextBox box, int y, int width, int maxHeight)
            {
                int height = Math.Clamp(ParagraphHeight(box, width), box.Font.Height + U(6), Math.Max(maxHeight, box.Font.Height + U(6)));
                return Place(pane, box, y, width, height);
            }

            storyWidth = Math.Max(1, storyWidth - SystemInformation.VerticalScrollBarWidth);
            workWidth = Math.Max(1, workWidth - SystemInformation.VerticalScrollBarWidth);
            exportItem.Width = Math.Min(storyWidth, U(146));
            input.Width = Math.Min(workWidth / 2, U(step == SeasonExercise.Register ? 80 : compact ? 178 : 230));
            firstClue.Width = secondClue.Width = U(104);
            freshQuestion.Width = Math.Min(workWidth / 2, U(280));
            playInput.Width = Math.Min(workWidth / 2, U(250));
            playPrompt.MaximumSize = new Size(workWidth, U(70));
            foreach (var box in new[] { copperVoice, drumVoice, countBox, transferBox })
                box.Width = U(box == copperVoice || box == drumVoice ? 140 : 70);
            foreach (var picker in new[] { copperPin, drumPin })
                picker.DropDownWidth = Math.Min(w - U(40), Math.Max(workWidth, picker.Items.Cast<string>()
                    .Max(label => TextRenderer.MeasureText(label, picker.Font).Width) + U(26)));
            if (reading.Visible)
                foreach (var row in reading.Controls.OfType<ComboBox>().GroupBy(box => reading.GetRow(box)))
                    reading.RowStyles[row.Key].Height = row.Max(box => Math.Max(box.Height, box.PreferredHeight) + box.Margin.Vertical) + U(3);

            int y = U(4);
            y = Place(storyPane, briefLine, y, storyWidth, U(18));
            y = Place(storyPane, instruction, y, storyWidth, ParagraphHeight(instruction, storyWidth));
            y = TextPane(storyPane, account, y, storyWidth, Math.Max(U(65), storyPane.Height / 3));
            evidenceLine.Text = step is SeasonExercise.Function or SeasonExercise.Disposition ? "OBSERVATIONS" : "DESK EVIDENCE";
            y = Place(storyPane, evidenceLine, y, storyWidth, U(18));
            y = TextPane(storyPane, exhibit, y, storyWidth, Math.Max(U(58), storyPane.Height / 3));
            y = Place(storyPane, testsLine, y, storyWidth, U(18));
            y = TextPane(storyPane, liveChecks, y, storyWidth, U(200));
            if (strip.Visible) y = Place(storyPane, strip, y, strip.WidthFor(storyWidth), strip.HeightFor(storyWidth));
            y = Buttons(storyPane, exports, y, storyWidth);
            storyPane.AutoScrollMinSize = new Size(0, y);

            y = U(4);
            y = Buttons(workPane, labActions, y, workWidth);
            y = Buttons(workPane, filings, y, workWidth);
            y = Place(workPane, codeLine, y, workWidth, U(20));
            int editorHeight = editor.Font.Height * 8 + U(5);
            if (!compact) editorHeight = Math.Max(editorHeight, workPane.Height - U(step >= SeasonExercise.Finale ? 181 : 147));
            y = Place(workPane, editor, y, workWidth, editorHeight);
            y = Place(workPane, prediction, y, workWidth, prediction.PreferredHeight);
            y = Buttons(workPane, clueInputs, y, workWidth);
            y = Buttons(workPane, actions, y, workWidth);
            y = Buttons(workPane, shutdownActions, y, workWidth);
            y = Buttons(workPane, reading, y, workWidth);
            y = Buttons(workPane, choices, y, workWidth);
            y = Buttons(workPane, finaleActions, y, workWidth);
            y = Buttons(workPane, playRow, y, workWidth);
            y = Place(workPane, resultLine, y, workWidth, U(18));
            y = Place(workPane, output, y, workWidth, Math.Max(U(63), Math.Min(U(210), workPane.Height - y - U(32))));
            y = TextPane(workPane, status, y, workWidth, U(60));
            y = Buttons(workPane, traceActions, y, workWidth);
            y = Place(workPane, traceback, y, workWidth, Math.Max(U(96), traceback.Font.Height * 5));
            workPane.AutoScrollMinSize = new Size(0, y);
        }
        finally { arranging = false; }
    }

    private async Task RunAsync(bool sampleOnly)
    {
        if (running || GateClosed(radio) || !run.Visible) return;
        int step = Math.Min(radio.SeasonStep, SeasonExercise.Finale);
        string source = editor.Text;
        string value = input.Text.Trim();
        if (step == SeasonExercise.Register && value.Length == 0)
        {
            status.Text = "Enter the register number here, then run again.";
            input.Focus();
            workPane.ScrollControlIntoView(status);
            return;
        }
        string registerId = SeasonStory.RegisterId(radio.Route, radio.RouteFirstChoice);
        running = true;
        cancelled = false;
        ClearTests();
        runPrediction = prediction.Text.Trim();
        if (step >= SeasonExercise.Finale) retainedPracticeRecord = "";
        if (step is SeasonExercise.Checker or SeasonExercise.Practice)
        {
            if (sampleOnly) verdicts.Remove(value);
            else verdicts.Clear();
        }
        output.Clear();
        status.Text = "Running Python…";
        ShowStep(loadDraft: false);
        try
        {
            var result = await SeasonExercise.VerifyAsync(runner, step, source, value, registerId, sampleOnly,
                StreamOutput, () => cancelled, (radio.Route, radio.RouteFirstChoice), radio.SeasonKnown.Spare,
                (firstClue.Text, secondClue.Text));
            if (IsDisposed) return;
            tests = result.Tests;
            string prefix = runPrediction.Length == 0 ? "" : $"Your prediction: {runPrediction}\nActual output:\n";
            string displayOutput = result.Output.TrimEnd();
            string error = result.Diagnostic.TrimEnd();
            if (error.Length > 0 && displayOutput.EndsWith(error, StringComparison.Ordinal))
                displayOutput = displayOutput[..^error.Length].TrimEnd();
            output.Text = (prefix + (displayOutput.Length == 0 ? "(no output)" : displayOutput))
                .ReplaceLineEndings(Environment.NewLine);
            output.Select(0, 0);
            foreach (var (record, verdict) in result.RecordVerdicts) verdicts[record] = verdict;
            diagnostic = result.Diagnostic;
            traceback.Text = diagnostic.ReplaceLineEndings(Environment.NewLine);
            traceActions.Visible = diagnostic.Length != 0;
            if (!result.Passed && !cancelled)
            {
                lastFailure = result.Feedback;
                failedSource = source;
                failedOutput = result.Output[..Math.Min(result.Output.Length, 320)];
            }
            status.Text = result.Feedback;
            if (result.Passed && !sampleOnly && !cancelled)
            {
                masteryStreak = assisted ? 0 : masteryStreak + 1;
                assisted = false;
                if (step is SeasonExercise.Loop or SeasonExercise.Finale) AdvanceExercise(step, source, registerId, result);
                else advanceExercise = () => AdvanceExercise(step, source, registerId, result);
            }
            else if (!cancelled && !result.Passed) masteryStreak = 0;
            Save();
        }
        catch (Exception ex) { status.Text = "Could not run Python. " + ex.Message; }
        finally
        {
            running = false;
            if (!IsDisposed)
            {
                ShowStep(loadDraft: false);
                if (closeAfterRun) Close();
                else if (radio.SeasonStep == SeasonExercise.Complete && !showFinished) play.Focus();
                else if (LoopReady) proceed.Focus();
                else if (advance.Visible) advance.Focus();
                if (status.Visible && !cancelled && advanceExercise == null) workPane.ScrollControlIntoView(status);
                else if (output.Visible && workPane.VerticalScroll.Visible) workPane.ScrollControlIntoView(output);
                if (!cancelled && !closeAfterRun) _ = tutor.CoachAsync(1, unsolicited: true);
            }
        }
    }

    private void StreamOutput(string chunk)
    {
        if (IsDisposed || !IsHandleCreated) return;
        try { BeginInvoke(new Action(() => { if (running && !IsDisposed) output.AppendText(chunk); })); }
        catch (InvalidOperationException) { }
    }

    private async Task PlayAsync()
    {
        if (running || radio.SeasonFinaleChecks != 7 || radio.SeasonFinale.Length == 0) return;
        tutor.InvalidateTurn();
        playing = running = true;
        showFinished = false;
        pendingPrompt = "";
        output.Clear();
        playInput.Clear();
        playAnswers.Clear();
        playPrompt.Text = "Waiting for your mystery…";
        status.Text = "Playing your saved mystery.";
        ShowStep(loadDraft: false);
        playInput.Focus();
        try
        {
            var result = await runner.RunAsync(radio.SeasonFinale, chunk =>
            {
                if (!IsDisposed && IsHandleCreated) BeginInvoke(() => ShowPlayOutput(chunk));
            });
            ShowPlayOutput("\n");
            if (result.Error.Length != 0) output.AppendText(result.Error.ReplaceLineEndings(Environment.NewLine));
            var outcome = SeasonStory.PlayOutcome(output.Text, playAnswers, result.Success, result.Error);
            status.Text = result.Stopped ? "Play stopped. Your tested script is ready to export." : outcome.Summary;
            if (!result.Stopped && outcome.ReachedEnding && !radio.SeasonPlayedToEnding)
            {
                radio.SeasonPlayedToEnding = true;
                Save();
            }
        }
        catch (Exception ex) { status.Text = "Could not play your mystery. " + ex.Message; }
        finally
        {
            playing = running = false;
            if (!IsDisposed)
            {
                ShowStep(loadDraft: false);
                if (closeAfterRun) Close(); else if (export.Enabled) export.Focus();
            }
        }
    }

    private void ShowPlayOutput(string chunk)
    {
        if (!playing || IsDisposed) return;
        pendingPrompt += chunk;
        int newline = pendingPrompt.LastIndexOf('\n');
        if (newline >= 0)
        {
            output.AppendText(pendingPrompt[..(newline + 1)].ReplaceLineEndings(Environment.NewLine));
            pendingPrompt = pendingPrompt[(newline + 1)..];
        }
        playPrompt.Text = SeasonStory.PlayPromptLabel(pendingPrompt);
        playInput.AccessibleDescription = playPrompt.Text;
        ArrangeDesk();
    }

    private void SendPlayInput()
    {
        if (!playing) return;
        string answer = playInput.Text;
        playAnswers.Add(answer);
        output.AppendText(pendingPrompt + answer + Environment.NewLine);
        pendingPrompt = "";
        playPrompt.Text = "Your answer";
        playInput.Clear();
        runner.SendInput(answer);
        playInput.Focus();
    }

    private void AdvanceExercise(int step, string source, string registerId, SeasonExercise.Check result)
    {
        switch (step)
        {
            case SeasonExercise.Register:
                radio.SeasonRegister = registerId;
                Pin($"Ada opened register {registerId}. " + SeasonStory.Corroboration(radio.Route, radio.RouteEvidence, radio.SeasonKnown));
                Pin(SeasonStory.RegisterEntry(registerId) ?? "");
                break;
            case SeasonExercise.Checker:
                radio.SeasonChecker = source;
                PinEarnedConclusions();
                break;
            case SeasonExercise.Loop:
                radio.SeasonLoopReceipt = result.Output;
                Pin("The list printed both sides of transfer 62 as separate rows.\n\n" + result.Output);
                return;
            case SeasonExercise.Function:
                radio.SeasonTool = source;
                radio.SeasonPairingReceipt = result.Output;
                Pin(result.EvidencePin);
                break;
            case SeasonExercise.Practice:
                retainedPracticeRecord = input.Text.Trim();
                Pin("The record checker ran as a plain Python program with a changed input.");
                break;
            case SeasonExercise.Finale:
                radio.SeasonFinale = source;
                radio.SeasonMysteryTitle = result.MysteryTitle;
                radio.SeasonFinaleChecks = 7;
                radio.SeasonStep = SeasonExercise.Complete;
                showFinished = false;
                discovery?.Invoke();
                return;
        }
        string feedback = status.Text;
        string receipt = step is SeasonExercise.Function or SeasonExercise.Practice ? output.Text : "";
        Next(step + 1);
        if (receipt.Length != 0) output.Text = receipt;
        status.Text = feedback;
    }

    private bool ReadyToDecide => Filed;

    private void Replay()
    {
        tutor.InvalidateTurn();
        radio.SeasonReplays++;
        if (radio.SeasonReplays == 1) Pin(SeasonStory.Strips(1));
        status.Text = $"Replay {radio.SeasonReplays} printed on the desk beside the tray.";
        Save();
        ShowStep(loadDraft: false);
    }

    private void AskIris()
    {
        string question = freshQuestion.Text.Trim().Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');
        if (question.Length < 8 || !question.EndsWith('?') || !question.Any(char.IsLetter))
        {
            status.Text = "Type a short new question ending in a question mark.";
            return;
        }
        tutor.InvalidateTurn();
        var earlier = Questions().Select(q => q.Question).ToList();
        var reply = SeasonStory.IrisRespond(question, earlier, PrivateDraft);
        string answer = reply.Text;
        radio.SeasonQuestions += (radio.SeasonQuestions.Length == 0 ? "" : "\n") + question + "\t" + answer;
        Pin(SeasonStory.AskPin(question, reply));
        radio.SeasonEvidence = SeasonStory.UpgradeEvidence(radio.SeasonEvidence, radio.SeasonKnown);
        PinEarnedConclusions();
        status.Text = SeasonStory.AskStatus(reply);
        freshQuestion.Clear();
        Save();
        ShowStep(loadDraft: false);
        exhibit.Select(exhibit.TextLength, 0);
        exhibit.ScrollToCaret();
    }

    private static string Voice(ComboBox box) => box.SelectedIndex switch { 1 => "live", 2 => "recorded", _ => "" };

    private void FileReading()
    {
        var submitted = new SeasonStory.Reading(Voice(copperVoice), Voice(drumVoice), SelectedPin(copperPin),
            SelectedPin(drumPin), countBox.Text, transferBox.Text);
        tutor.InvalidateTurn();
        string? problem = SeasonStory.ReadingProblem(submitted, radio.SeasonReplays, Questions(), radio.SeasonKnown);
        if (problem != null)
        {
            readingSubmitted = true;
            RefreshChecks();
            status.Text = problem;
            Save();
            return;
        }
        radio.SeasonReading = SeasonStory.FiledReading(submitted);
        Pin(ReadingRecord());
        PinEarnedConclusions();
        Pin(FiledClosing());
        status.Text = "Reading filed. Ada and Iris have answered it.";
        Save();
        ShowStep(loadDraft: false);
        first.Focus();
    }

    private void Choose(bool option)
    {
        if (radio.SeasonStep == SeasonExercise.Attribution && !CaseClosed)
        {
            radio.SeasonAttribution = option ? "iris" : "ada";
            Pin(SeasonStory.CaseTwoClosing(option, radio.Route, radio.RouteFirstChoice));
            Pin(CaseSlip());
            output.Clear();
            status.Text = "";
            Save();
            ShowStep(loadDraft: false);
            proceed.Focus();
            return;
        }
        if (radio.SeasonStep == SeasonExercise.Disposition && ReadyToDecide)
        {
            radio.SeasonDisposition = option ? "on air" : "decommissioned";
            radio.SeasonEnding = SeasonStory.Disposition(option, PrivateDraft, radio.Route, radio.RouteFirstChoice, radio.SeasonKnown);
            Pin(radio.SeasonEnding);
            status.Text = "";
            Next(SeasonExercise.Practice);
        }
        Save();
    }

    private void Next(int step)
    {
        radio.SeasonStep = step;
        ClearTests();
        prediction.Clear();
        storyPane.AutoScrollPosition = workPane.AutoScrollPosition = Point.Empty;
        if (step == SeasonExercise.Function) radio.SeasonLoopReceipt = "";
        radio.SeasonDraft = Starter(step);
        output.Clear();
        ShowStep();
        Save();
        FocusStart();
    }

    private void FocusStart()
    {
        if (labActions.Visible) openLab.Focus();
        else if (editor.Visible)
        {
            editor.Focus();
            editor.Select(0, 0);
            if (input.Visible) BeginInvoke(input.ClearAutomaticSelection);
        }
        else if (play.Visible) play.Focus();
        else if (proceed.Visible) proceed.Focus();
        else if (replay.Visible) replay.Focus();
        else if (first.Visible) first.Focus();
    }

    private void Pin(string text)
    {
        if (text.Length == 0 || radio.SeasonEvidence.Contains(text, StringComparison.Ordinal)) return;
        if (radio.SeasonEvidence.Length != 0) radio.SeasonEvidence += "\n\n";
        radio.SeasonEvidence += text;
        discovery?.Invoke();
    }

    private void PinEarnedConclusions()
    {
        foreach (string conclusion in SeasonStory.EarnedConclusions(radio.SeasonKnown, radio.RouteEvidence)) Pin(conclusion);
    }

    private void Restore()
    {
        if (MessageBox.Show(this, "Replace the current editor text with the exercise starter?", "Restore starter",
                MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        editor.Text = Starter(Math.Min(radio.SeasonStep, SeasonExercise.Finale)).ReplaceLineEndings(Environment.NewLine);
        status.Text = "Restored the exercise starter.";
    }

    private void OpenPython()
    {
        using var file = new OpenFileDialog { Filter = "Python script (*.py)|*.py", Title = "Run your saved script in Python" };
        if (file.ShowDialog(this) != DialogResult.OK) return;
        var launch = new System.Diagnostics.ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "python", "python.exe"))
        {
            UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(file.FileName)!
        };
        launch.ArgumentList.Add("-i");
        launch.ArgumentList.Add(file.FileName);
        try
        {
            System.Diagnostics.Process.Start(launch)?.Dispose();
            status.Text = "Your program opened in Python. Type exit() at the >>> prompt when you finish.";
        }
        catch (System.ComponentModel.Win32Exception ex) { status.Text = "Could not open Python. " + ex.Message; }
    }

    private void ExportScript()
    {
        var (name, code) = exportItem.SelectedIndex switch
        {
            0 => ("kestrel-record-checker.py", radio.SeasonChecker),
            1 => ("kestrel-investigation-tool.py", radio.SeasonTool),
            _ => ("my-kestrel-mystery.py", radio.SeasonFinaleChecks == 7 ? radio.SeasonFinale : "")
        };
        if (code.Length == 0)
        {
            status.Text = "Complete the selected script’s tests before exporting it.";
            return;
        }
        using var chooser = new SaveFileDialog { Filter = "Python script (*.py)|*.py", FileName = name, AddExtension = true, DefaultExt = "py" };
        if (chooser.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            File.WriteAllText(chooser.FileName, code);
            status.Text = "Saved " + Path.GetFileName(chooser.FileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            status.Text = "Could not export the script. " + ex.Message;
        }
    }

    private bool Save()
    {
        try { radio.Save(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            status.Text = "Could not save your progress. " + ex.Message;
            return false;
        }
        CaseChanged?.Invoke();
        return true;
    }

    private static void AddButton(Panel parent, Button button, string text, Action action)
    {
        button.Text = text;
        button.UseMnemonic = false;
        button.AutoSize = true;
        button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        button.Padding = new Padding(5, 2, 5, 2);
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderColor = Color.FromArgb(99, 111, 99);
        button.UseVisualStyleBackColor = false;
        button.BackColor = Color.FromArgb(41, 55, 63);
        button.ForeColor = Color.FromArgb(239, 229, 196);
        button.Click += (_, _) => action();
        parent.Controls.Add(button);
    }

    private static void ConfigureText(TextBox box, string name, bool readOnly, bool mono = true)
    {
        box.Dock = DockStyle.None;
        box.Multiline = true;
        box.ReadOnly = readOnly;
        box.ScrollBars = ScrollBars.Vertical;
        FieldTheme.UseDarkScrollBar(box);
        box.BorderStyle = BorderStyle.FixedSingle;
        box.BackColor = Color.FromArgb(22, 34, 44);
        box.ForeColor = Color.FromArgb(226, 226, 212);
        box.AccessibleName = name;
        if (mono) box.Font = new Font("Consolas", 11);
    }

}
