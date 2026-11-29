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
        Check Result(bool passed, string message) => new(passed, output.ToString(), message) { RecordVerdicts = verdicts };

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
            string firstLine = "";
            foreach (string value in new[] { input, changed })
            {
                var (lines, error) = await Run(source, $"Input: {value}", value).ConfigureAwait(false);
                if (error != null) return error;
                string line = stdout.ReplaceLineEndings("\n");
                if (line.EndsWith('\n')) line = line[..^1];
                if (lines.Length != 1 || line.Contains('\n'))
                    return Result(false, $"Print one line for input {value}. That line needs to contain the received value.");
                if (!line.Contains(value, StringComparison.OrdinalIgnoreCase))
                    return Result(false, $"The output line is missing {value}. Include the value returned by input().");
                if (value == input) firstLine = lines[0];
                else if (firstLine == lines[0])
                    return Result(false, $"The desk changed the input to {value}, but the output stayed the same. Use the value returned by input().");
            }
            if (!string.Equals(input, registerId, StringComparison.OrdinalIgnoreCase))
                return Result(false, $"The reader received {input}. Ada finds no register with that number here. " +
                    (registerId == "D8" ? "Check the number painted on the tape box and the stamp in Desk evidence." :
                        "Check the number on the card beside the ledger and the stamp in Desk evidence."));
            return Result(true, "The reader opened the register and also followed a changed input.");
        }

        if (step == Practice)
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
                problem ?? "The checker distinguished all the new records.") { RecordVerdicts = verdicts };
        }

        if (step == Checker)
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
                if (lines.Length != rows.Length)
                    return Result(false, $"Expected {rows.Length} rows. Python printed {lines.Length}. Check that print runs once inside the loop for each input row.");
                if (!rows.Select((row, i) =>
                        lines[i].Contains(row, StringComparison.OrdinalIgnoreCase) &&
                        System.Text.RegularExpressions.Regex.IsMatch(lines[i].Replace(row, "", StringComparison.OrdinalIgnoreCase),
                            @"^\W*BOARDED\W*$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)).All(item => item))
                    return Result(false, IncompleteLoopRow);
                printed.Add(string.Join("\n", lines));
            }
            return new(true, "Original tray\n" + printed[0] + "\n\nChanged tray\n" + printed[1],
                "Your loop kept the transfer numbers and their dock and boat stamps, even with changed inputs.");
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
            string printed = stdout.ReplaceLineEndings("\n");
            int probeStart = printed.LastIndexOf("\n" + marker + "\n", StringComparison.Ordinal);
            printed = probeStart < 0 ? "" : printed[..probeStart].TrimEnd('\n');
            string checks = SeasonStory.PairingReceipts(receipts);
            if (printed.Length != 0)
                checks = "Your program printed:\n" + printed + "\n\nDesk checks:\n" + checks;
            return new(problem == null, checks, problem ?? SeasonStory.PairingPassed(probes.Length))
                { EvidencePin = problem == null ? SeasonStory.PairingPin(spare, receipts) : "" };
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
            string? problem = SeasonStory.FinaleProblem(receipts);
            return problem == null ? new(true, output.ToString(), "Both endings ran, and changing the clue changed the tool’s finding.", receipts[0].Lines[0])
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
    private readonly DeskButton nudge = new();
    private readonly RadioState radio;
    private readonly Action? discovery;
    private readonly RadioRunner runner = new();
    private readonly SeasonBackdrop art = new();
    private readonly Panel header = new() { BackColor = Color.Transparent };
    private readonly Label title = new(), instruction = new(), inputLabel = new();
    private readonly DeskTextBox account = new(), editor = new(), output = new(), exhibit = new(),
        status = new(), helpNote = new();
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
    private readonly DeskButton run = new(), sample = new(), stop = new(), help = new(), restore = new(),
        first = new(), second = new(), proceed = new(), replay = new(), fresh = new(), fileReading = new(),
        export = new();
    private readonly DeskNavigationButton windowToggle = new();
    private readonly FlowLayoutPanel actions = new(), navigation = new(), exports = new(), choices = new(), finaleActions = new(), clueInputs = new();
    private readonly Panel desk = new() { BackColor = Color.Transparent };
    private readonly Label sceneLine = new(), codeLine = new(), resultLine = new(), evidenceLine = new();
    private readonly DeskButton editFinished = new();
    private readonly Dictionary<string, string> verdicts = new(StringComparer.OrdinalIgnoreCase);
    private Rectangle windowBounds;
    private bool showFinished, arranging;
    private string retainedPracticeRecord = "";
    private float lastScale;
    private readonly Dictionary<(string Family, int Pixels, FontStyle Style), Font> deskFonts = new();
    private int hints;
    private bool loading, running, closeAfterRun;
    private volatile bool cancelled;

    private static readonly string[] VoiceChoices = ["choose…", "speaking tonight", "a recording"];

    internal event Action? CaseChanged;

    public SeasonDesk(RadioState radio, Action<SeasonDesk> openNotebook, Action? discovery = null)
    {
        this.radio = radio;
        this.discovery = discovery;
        if (!radio.SeasonDraftInitialized)
        {
            if (radio.SeasonDraft.Length == 0)
                radio.SeasonDraft = Starter(radio.SeasonStep);
            radio.SeasonDraftInitialized = true;
        }
        Text = "Kestrel Station — Field investigation";
        FieldTheme.UseDarkTitleBar(this);
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1130, 795);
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
        desk.Controls.AddRange([account, instruction, exhibit, strip, editor, output, codeLine, resultLine, clueInputs, actions, shutdownActions, reading, choices, exports, status, helpNote, playRow, finaleActions, evidenceLine]);
        foreach (var flow in new[] { actions, navigation, exports, choices, playRow, finaleActions, clueInputs })
        {
            flow.Margin = Padding.Empty;
            flow.WrapContents = true;
            flow.BackColor = Color.Transparent;
        }
        title.AutoSize = sceneLine.AutoSize = true;
        title.BackColor = sceneLine.BackColor = Color.Transparent;
        title.ForeColor = Color.FromArgb(247, 237, 211);
        foreach (var label in new[] { sceneLine, codeLine, resultLine, evidenceLine }) label.ForeColor = Color.FromArgb(220, 190, 127);
        codeLine.Text = "PYTHON EDITOR   ·   Ctrl+Enter run · Tab leave editor · Ctrl+I indent";
        resultLine.Text = "OUTPUT AND CHECKS";
        ConfigureText(account, "Case evidence and dialogue", true, false);
        account.BorderStyle = BorderStyle.None;
        account.BackColor = BackColor;
        account.TabStop = false;
        account.ScrollBars = ScrollBars.None;
        ConfigureText(exhibit, "Evidence on the desk", true);
        exhibit.ScrollBars = ScrollBars.None;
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
            radio.SeasonDraft = editor.Text;
            if (radio.SeasonStep is SeasonExercise.Checker or SeasonExercise.Practice)
            {
                verdicts.Clear();
                RefreshStrip();
            }
            InvalidateFinaleTest();
        };
        ConfigureText(output, "Python output and checks", readOnly: true);
        ConfigureText(helpNote, "Python help", readOnly: true);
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
        input.TextChanged += (_, _) => { if (radio.SeasonStep == SeasonExercise.Practice) RefreshStrip(); };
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
        AddButton(actions, help, "Help", ShowHelp);
        AddButton(actions, nudge, "Get a nudge", () => BeginInvoke(() =>
        {
            radio.RecordNudge($"season step {radio.SeasonStep}"); Save();
            FieldNudge.Show(this, lastFailure + "\n\n" + failedOutput, failedSource, groundInFailure: true);
        }));
        nudge.Visible = false;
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
        var navigationHint = FieldTheme.CreateNavigationHint(art, navigation);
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
            else if (!Save()) e.Cancel = true;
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
        var monitor = Screen.FromControl(this);
        bool enter = FormBorderStyle != FormBorderStyle.None;
        if (enter)
        {
            windowBounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            MaximizedBounds = monitor.Bounds;
        }
        else if (windowBounds.IsEmpty || windowBounds.Size == monitor.Bounds.Size)
        {
            var area = monitor.WorkingArea;
            int ww = Math.Min(1120 * DeviceDpi / 96, area.Width), wh = Math.Min(760 * DeviceDpi / 96, area.Height);
            windowBounds = new Rectangle(area.Left + (area.Width - ww) / 2, area.Top + (area.Height - wh) / 2, ww, wh);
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
        sceneLine.Text = step < SeasonExercise.Loop ? "FIELD INVESTIGATION  /  CASE 02" : step < SeasonExercise.Practice ? "FIELD INVESTIGATION  /  CASE 03" : "FIELD INVESTIGATION  /  FINALE";
        title.Text = step switch
        {
            < SeasonExercise.Loop => "The records room",
            < SeasonExercise.Practice => "The shutdown",
            _ => "Someone else's desk"
        };
        art.Image = SeasonArt.Frame(step, radio.Route == "operator" && radio.RouteFirstChoice,
            step >= SeasonExercise.Practice ? SeasonStory.FinaleFrame(radio) : "");
        string registerId = SeasonStory.RegisterId(radio.Route, radio.RouteFirstChoice);
        art.RegisterCard = step == SeasonExercise.Register && registerId != "D8" ? registerId : "";
        bool fareBoarded = verdicts.TryGetValue(SeasonExercise.Records[0], out var fareVerdict) &&
            fareVerdict.Equals("BOARDED", StringComparison.OrdinalIgnoreCase);
        account.Text = (step switch
        {
            SeasonExercise.Register => SeasonStory.Opening(radio.Route, radio.RouteFirstChoice),
            SeasonExercise.Checker => SeasonStory.RulePrompt + (fareBoarded ? "\n\n" + SeasonStory.FareReaction : ""),
            SeasonExercise.Attribution => CaseClosed ? SeasonStory.CaseTwoClosing(PrivateDraft, radio.Route, radio.RouteFirstChoice)
                : SeasonStory.FareResolved + "\n\n" + SeasonStory.AttributionPromptFor(radio.Route, radio.RouteFirstChoice),
            SeasonExercise.Loop => SeasonStory.ShutdownPrompt,
            SeasonExercise.Function => SeasonStory.FunctionPrompt,
            SeasonExercise.Disposition => Filed
                ? FiledClosing() + "\n\n" + SeasonStory.DispositionPrompt
                : SeasonStory.ShutdownSetupFor(radio.SeasonKnown.PairingRun),
            SeasonExercise.Complete => SeasonStory.FinaleCompleteFor(radio.Route, radio.RouteFirstChoice, PrivateDraft, OnAir, radio.SeasonMysteryTitle, radio.SeasonPlayedToEnding),
            SeasonExercise.Practice => radio.SeasonEnding,
            _ => SeasonStory.FinaleOpeningFor(radio.Route, radio.RouteFirstChoice, PrivateDraft, OnAir)
        }).ReplaceLineEndings(Environment.NewLine);
        string register = SeasonStory.RegisterEntry(radio.SeasonRegister) ?? "";
        exhibit.Text = (step switch
        {
            SeasonExercise.Register => $"{SeasonStory.RegisterObject(radio.Route, radio.RouteFirstChoice).ToUpperInvariant()}   ·   REGISTER {SeasonStory.RegisterId(radio.Route, radio.RouteFirstChoice)}",
            SeasonExercise.Checker => register,
            SeasonExercise.Attribution => CaseClosed ? CaseSlip() : register,
            SeasonExercise.Function or SeasonExercise.Disposition => ShutdownExhibit(),
            _ => ""
        }).ReplaceLineEndings(Environment.NewLine);
        instruction.Text = step switch
        {
            SeasonExercise.Register => SeasonStory.RecordsPrompt,
            SeasonExercise.Checker when fareBoarded && editor.Text.Contains(SeasonExercise.StarterFareRule, StringComparison.Ordinal) => SeasonStory.FareRepair,
            SeasonExercise.Checker => SeasonStory.RuleInstruction,
            SeasonExercise.Attribution => CaseClosed
                ? "Case 02 is closed. Your checker is saved and can be exported as a Python script. Open case 03 when you are ready."
                : "Choose whose account your report will carry.",
            SeasonExercise.Loop when LoopReady => "Read what Python printed for both trays. Next, Ada will put the ferry halves together.",
            SeasonExercise.Loop => SeasonStory.LoopPrompt + " Use the loop to print BOARDED and each original row.",
            SeasonExercise.Function => SeasonStory.FunctionInstructionFor(radio.SeasonKnown.Spare),
            SeasonExercise.Disposition => Filed ? SeasonStory.DecideInstruction : SeasonStory.ShutdownInstructionFor(radio.SeasonKnown.PairingRun),
            SeasonExercise.Practice => SeasonStory.PracticeInstruction(radio.Route, radio.RouteFirstChoice),
            SeasonExercise.Finale => "Write your title, opening, clue findings, decision, and two endings. Set Test clue 1 and Test clue 2 to answers your first prompt accepts. The desk tries each with decisions 1 and 2.",
            _ => "Both endings and changed input are verified. Play your mystery here or save it as a standalone Python file."
        };
        bool choosing = step is SeasonExercise.Attribution or SeasonExercise.Disposition || LoopReady;
        if (loadDraft)
        {
            loading = true;
            editor.Text = (choosing ? "" : radio.SeasonDraft).ReplaceLineEndings(Environment.NewLine);
            loading = false;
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
        bool editing = !choosing && (step != SeasonExercise.Complete || showFinished) && !playing;
        clueInputs.Visible = editing && step >= SeasonExercise.Finale;
        clueInputs.Enabled = !running;
        run.Visible = editing;
        run.Text = step >= SeasonExercise.Finale ? "Test both endings" : step == SeasonExercise.Checker ? "Run all records" : "Run";
        run.Enabled = !running;
        sample.Visible = step == SeasonExercise.Checker;
        sample.Enabled = !running;
        stop.Enabled = running;
        help.Enabled = restore.Enabled = !running && !choosing;
        bool canExport = radio.SeasonChecker.Length != 0 || radio.SeasonTool.Length != 0 || radio.SeasonFinaleChecks == 7;
        export.Enabled = canExport;
        stop.Visible = running;
        help.Visible = restore.Visible = editing;
        exports.Visible = canExport;
        finaleActions.Visible = step == SeasonExercise.Complete && !playing;
        finaleActions.Enabled = !running;
        editFinished.Text = showFinished ? "Close editor" : "Edit mystery";
        exports.Enabled = !playing;
        playRow.Visible = playing;
        actions.Visible = editing;
        nudge.Visible = lastFailure.Length != 0 && !running && editing;
        if (step != SeasonExercise.Complete) showFinished = false;
        if (loadDraft && step >= SeasonExercise.Finale) exportItem.SelectedIndex = 2;
        if (input.Visible) input.ClearAutomaticSelection();
        if (step == SeasonExercise.Complete && output.SelectionLength != 0)
            output.Select(output.SelectionStart, 0);
        account.SelectionLength = 0;
        RefreshStrip();
        ArrangeDesk();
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
            SeasonExercise.Practice when input.Text.Trim().Length != 0 => [input.Text.Trim()],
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

    private void ArrangeDesk()
    {
        if (arranging || !IsHandleCreated || ClientSize.Width < 1) return;
        arranging = true;
        try
        {
            int w = ClientSize.Width, h = ClientSize.Height;
            float scale = Math.Clamp(Math.Min(w / 1500f, h / 850f), .59f, 2.20f);
            int U(int n) => (int)Math.Round(n * scale);
            if (Math.Abs(lastScale - scale) > .025f)
            {
                lastScale = scale;
                Font Face(string family, int px, FontStyle style = FontStyle.Regular)
                {
                    var key = (family, U(px), style);
                    if (!deskFonts.TryGetValue(key, out var font))
                        deskFonts[key] = font = new Font(family, key.Item2, style, GraphicsUnit.Pixel);
                    return font;
                }
                Font = Face("Segoe UI", 16);
                title.Font = Face("Georgia", 30);
                sceneLine.Font = codeLine.Font = resultLine.Font = Face("Consolas", 14, FontStyle.Bold);
                account.Font = Face("Georgia", 21);
                editor.Font = output.Font = Face("Consolas", 16);
                exhibit.Font = Face("Consolas", 15);
                helpNote.Font = Face("Consolas", 14);
                strip.ArtScale = scale;
                strip.Invalidate();
            }

            int step = radio.SeasonStep;
            bool disposition = step == SeasonExercise.Disposition;
            bool caseClosed = step == SeasonExercise.Attribution && CaseClosed;
            bool loopReady = LoopReady;
            bool showEditor = step is not (SeasonExercise.Attribution or SeasonExercise.Disposition) &&
                (step != SeasonExercise.Complete || showFinished) && !playing && !loopReady;
            bool showOutput = output.TextLength > 0 || playing;
            bool outputWithStory = showEditor && step >= SeasonExercise.Finale;
            bool exportsWithWork = step == SeasonExercise.Complete;
            bool showStatus = status.TextLength > 0;
            codeLine.Visible = editor.Visible = showEditor;
            resultLine.Visible = output.Visible = showOutput;
            status.Visible = showStatus;
            exhibit.Visible = evidenceLine.Visible = exhibit.TextLength > 0;
            helpNote.Visible = helpNote.TextLength > 0 && showEditor;
            int left = U(26), gap = U(23);
            int storyWidth = (int)((w - 2 * left - gap) * .41);
            int workX = left + storyWidth + gap, workWidth = w - workX - left;
            int pad = U(12);

            int ParagraphHeight(Control c, int width) => TextRenderer.MeasureText(c.Text + " ", c.Font,
                new Size(Math.Max(1, width - U(12)), int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix).Height + U(6);

            int FlowHeight(Panel flow, int width) => flow.Visible ? flow.GetPreferredSize(new Size(width, 0)).Height + U(5) : 0;
            int Buttons(Panel flow, int x, int y, int width)
            {
                int height = FlowHeight(flow, width);
                if (height != 0) flow.SetBounds(x, y, width, height - U(5));
                return y + height;
            }
            int LineHeight(TextBox box) => TextRenderer.MeasureText("M", box.Font, Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
            bool NeedsScroll(TextBox box) => box.TextLength != 0 &&
                box.GetLineFromCharIndex(box.TextLength - 1) + 1 > Math.Max(1, (box.ClientSize.Height - 2) / LineHeight(box));
            int TextPane(TextBox box, int x, int y, int width, int maxHeight)
            {
                const int inset = 5;
                int lineHeight = LineHeight(box);
                int room = Math.Max(1, (maxHeight - inset) / lineHeight) * lineHeight + inset;
                int wanted = ParagraphHeight(box, width);
                box.SetBounds(x, y, width, Math.Min(room, wanted));
                return box.Bottom + U(7);
            }

            int navW = navigation.GetPreferredSize(Size.Empty).Width + U(4);
            int navH = navigation.GetPreferredSize(Size.Empty).Height;
            int headerH = Math.Max(title.PreferredHeight + sceneLine.PreferredHeight, navH) + U(15);
            sceneLine.Location = new Point(left, U(7));
            title.Location = new Point(left, sceneLine.Bottom);
            navigation.SetBounds(w - left - navW, (headerH - navH) / 2, navW, navH);
            header.SetBounds(0, 0, w, headerH);
            bool compactHeader = w <= 1440 || h <= 820;
            header.BackColor = compactHeader ? BackColor : Color.Transparent;

            exportItem.Width = Math.Min(storyWidth - U(14), U(158));
            int inputWidth = U(step == SeasonExercise.Register ? 86 : 235);
            if (step == SeasonExercise.Practice && input.Items.Count != 0)
                inputWidth = Math.Max(inputWidth, input.Items.Cast<string>()
                    .Max(record => TextRenderer.MeasureText(record, input.Font).Width)
                    + SystemInformation.VerticalScrollBarWidth + U(18));
            input.Width = Math.Min(workWidth - U(14), inputWidth);
            firstClue.Width = secondClue.Width = U(104);
            freshQuestion.Width = Math.Min(workWidth / 2, U(300));
            playInput.Width = Math.Min(workWidth / 2, U(290));
            playPrompt.MaximumSize = new Size(workWidth - U(10), U(75));
            foreach (var box in new[] { copperVoice, drumVoice, countBox, transferBox })
                box.Width = U(box == copperVoice || box == drumVoice ? 168 : 76);
            foreach (var picker in new[] { copperPin, drumPin })
            {
                int textWidth = picker.Items.Cast<string>()
                    .Max(label => TextRenderer.MeasureText(label, picker.Font).Width);
                picker.DropDownWidth = Math.Max(workWidth - U(170), Math.Min(w - U(40), textWidth + U(30)));
            }
            if (reading.Visible)
            {
                // The native combo can be taller than its table layout preferred size at high DPI.
                foreach (var row in reading.Controls.OfType<ComboBox>().GroupBy(box => reading.GetRow(box)))
                    reading.RowStyles[row.Key].Height = row.Max(box => Math.Max(box.Height, box.PreferredHeight) + box.Margin.Vertical) + U(3);
            }

            int lines = step switch
            {
                SeasonExercise.Register => 3,
                SeasonExercise.Function => 18,
                SeasonExercise.Finale or SeasonExercise.Complete => 25,
                _ => 8
            };
            int cardsHeight = strip.Visible ? strip.HeightFor(workWidth) + U(4) : 0;
            int receiptReserve = showOutput && !outputWithStory
                ? Math.Min(U(step == SeasonExercise.Complete ? 350 : loopReady ? 290 : 178),
                    Math.Max(U(64), ParagraphHeight(output, workWidth) + U(loopReady ? 51 : 31))) : 0;
            if (diagnostic.Length != 0 && showEditor)
                lines = Math.Min(lines, Math.Max(3, editor.Lines.Length + 1));
            int statusHeight = showStatus ? Math.Min(U(70), ParagraphHeight(status, workWidth)) + U(5) : 0;
            int actionHeight = FlowHeight(clueInputs, workWidth) + FlowHeight(actions, workWidth) + FlowHeight(shutdownActions, workWidth) +
                FlowHeight(reading, workWidth) + FlowHeight(choices, workWidth) + FlowHeight(finaleActions, workWidth) +
                FlowHeight(playRow, workWidth) + (exportsWithWork ? FlowHeight(exports, workWidth) : 0);
            int editorHeight = showEditor ? editor.Font.Height * lines + U(11) : 0;
            int closingHeight = caseClosed ? U(34) + ParagraphHeight(exhibit, workWidth) : 0;
            int workHeight = editorHeight + (showEditor ? U(27) : 0) + actionHeight + cardsHeight + statusHeight + receiptReserve + closingHeight;
            int exportHeight = exportsWithWork ? 0 : FlowHeight(exports, storyWidth);
            int dialogueHeight = ParagraphHeight(account, storyWidth);
            int instructionHeight = ParagraphHeight(instruction, storyWidth);
            int storyHeight = dialogueHeight + instructionHeight + exportHeight + U(19) +
                (helpNote.Visible ? Math.Min(U(105), ParagraphHeight(helpNote, storyWidth)) : 0) +
                (exhibit.Visible && !caseClosed ? U(20) + Math.Min(U(120), ParagraphHeight(exhibit, storyWidth)) : 0) +
                (outputWithStory && showOutput ? U(100) : 0);
            float dockShare = disposition ? .45f : playing || showOutput ? .44f : step == SeasonExercise.Complete ? .24f : .33f;
            int baseDock = caseClosed || loopReady || step == SeasonExercise.Register && !showOutput ? 0 : (int)(h * dockShare);
            int dockHeight = Math.Clamp(Math.Max(baseDock, Math.Max(workHeight, storyHeight) + pad * 2),
                1, Math.Max(1, h - Math.Max(headerH + U(30), (int)(h * .34f))));
            int dockTop = h - dockHeight;
            art.SetLayout(dockTop, compactHeader ? headerH : 0,
                step is >= SeasonExercise.Loop and < SeasonExercise.Practice ? .52f : .40f);
            desk.SetBounds(0, dockTop + 1, w, dockHeight - 1);
            int bottom = desk.Height - pad;

            int storyY = pad;
            int storyBottom = bottom - exportHeight;
            int evidenceReserve = step == SeasonExercise.Register ? U(23) + ParagraphHeight(exhibit, storyWidth) : U(84);
            int reservedStory = (exhibit.Visible && !caseClosed ? evidenceReserve : 0) + (outputWithStory && showOutput ? U(80) : 0) +
                (helpNote.Visible ? U(36) : 0);
            storyY = TextPane(account, left, storyY, storyWidth,
                Math.Max(U(44), storyBottom - storyY - instructionHeight - reservedStory));
            instruction.SetBounds(left, storyY, storyWidth, Math.Min(instructionHeight, Math.Max(U(24), storyBottom - storyY - reservedStory)));
            storyY = instruction.Bottom + U(6);
            if (helpNote.Visible)
                storyY = TextPane(helpNote, left, storyY, storyWidth,
                    Math.Max(U(31), storyBottom - storyY - (exhibit.Visible ? evidenceReserve : 0) - (outputWithStory && showOutput ? U(78) : 0)));
            if (exhibit.Visible && !caseClosed)
            {
                evidenceLine.Font = resultLine.Font;
                evidenceLine.SetBounds(left, storyY, storyWidth, U(20));
                storyY = TextPane(exhibit, left, evidenceLine.Bottom, storyWidth, storyBottom - evidenceLine.Bottom);
                string heading = step >= SeasonExercise.Function ? "OBSERVATIONS" : "DESK EVIDENCE";
                evidenceLine.Text = NeedsScroll(exhibit) ? heading + "   ·   Scroll for more" : heading;
            }
            if (!exportsWithWork) Buttons(exports, left, bottom - exportHeight, storyWidth);

            int workY = pad;
            if (caseClosed)
            {
                evidenceLine.Font = resultLine.Font;
                evidenceLine.SetBounds(workX, workY, workWidth, U(20));
                workY = TextPane(exhibit, workX, evidenceLine.Bottom, workWidth,
                    bottom - evidenceLine.Bottom - FlowHeight(choices, workWidth) - cardsHeight);
                evidenceLine.Text = NeedsScroll(exhibit) ? "CASE SLIP   ·   Scroll for more" : "CASE SLIP";
            }
            if (showEditor)
            {
                codeLine.SetBounds(workX, workY, workWidth, U(22));
                workY = codeLine.Bottom;
                editor.SetBounds(workX, workY, workWidth, Math.Max(U(54),
                    Math.Min(editorHeight, bottom - workY - U(6) - actionHeight - cardsHeight - statusHeight - receiptReserve)));
                workY = editor.Bottom + U(6);
            }
            workY = Buttons(clueInputs, workX, workY, workWidth);
            workY = Buttons(actions, workX, workY, workWidth);
            workY = Buttons(shutdownActions, workX, workY, workWidth);
            if (disposition && showStatus)
                workY = TextPane(status, workX, workY, workWidth, statusHeight);
            workY = Buttons(reading, workX, workY, workWidth);
            if (!loopReady) workY = Buttons(choices, workX, workY, workWidth);
            workY = Buttons(finaleActions, workX, workY, workWidth);
            workY = Buttons(playRow, workX, workY, workWidth);
            if (exportsWithWork) workY = Buttons(exports, workX, workY, workWidth);
            if (showStatus && !disposition)
                workY = TextPane(status, workX, workY, workWidth, statusHeight);
            if (strip.Visible)
            {
                strip.SetBounds(workX, workY, strip.WidthFor(workWidth), cardsHeight);
                workY = strip.Bottom;
            }
            if (showOutput)
            {
                int x = outputWithStory ? left : workX;
                int y = outputWithStory ? storyY : workY;
                int width = outputWithStory ? storyWidth : workWidth;
                int limit = (outputWithStory ? storyBottom : bottom) - y - U(22) -
                    (loopReady ? FlowHeight(choices, workWidth) + U(7) : 0);
                resultLine.SetBounds(x, y, width, U(22));
                int afterOutput = TextPane(output, x, resultLine.Bottom, width, limit);
                if (loopReady) Buttons(choices, workX, afterOutput, workWidth);
                resultLine.Text = NeedsScroll(output)
                    ? "OUTPUT AND CHECKS   ·   Scroll for more" : "OUTPUT AND CHECKS";
            }
        }
        finally { arranging = false; }
    }

    private async Task RunAsync(bool sampleOnly)
    {
        if (running || !run.Visible) return;
        int step = Math.Min(radio.SeasonStep, SeasonExercise.Finale);
        string source = editor.Text;
        string value = input.Text.Trim();
        if (step == SeasonExercise.Register && value.Length == 0)
        {
            status.Text = "Enter the register number here, then run again.";
            input.Focus();
            return;
        }
        string registerId = SeasonStory.RegisterId(radio.Route, radio.RouteFirstChoice);
        running = true;
        cancelled = false;
        lastFailure = diagnostic = "";
        hints = 0;
        if (step >= SeasonExercise.Finale) retainedPracticeRecord = "";
        if (step is SeasonExercise.Checker or SeasonExercise.Practice)
        {
            if (sampleOnly) verdicts.Remove(value);
            else verdicts.Clear();
        }
        helpNote.Clear();
        output.Clear();
        status.Text = "Running Python…";
        ShowStep(loadDraft: false);
        try
        {
            var result = await SeasonExercise.VerifyAsync(runner, step, source, value, registerId, sampleOnly,
                StreamOutput, () => cancelled, (radio.Route, radio.RouteFirstChoice), radio.SeasonKnown.Spare,
                (firstClue.Text, secondClue.Text));
            if (IsDisposed) return;
            output.Text = result.Output.TrimEnd().ReplaceLineEndings(Environment.NewLine);
            output.Select(0, 0);
            foreach (var (record, verdict) in result.RecordVerdicts) verdicts[record] = verdict;
            diagnostic = result.Diagnostic;
            if (!result.Passed && !cancelled)
            {
                lastFailure = result.Feedback;
                failedSource = source;
                failedOutput = result.Output[..Math.Min(result.Output.Length, 320)];
            }
            status.Text = result.Feedback;
            if (result.Passed && !sampleOnly && !cancelled)
                AdvanceExercise(step, source, registerId, result);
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
        string? problem = SeasonStory.ReadingProblem(submitted, radio.SeasonReplays, Questions(), radio.SeasonKnown);
        if (problem != null)
        {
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
        lastFailure = diagnostic = ""; helpNote.Clear(); radio.SeasonStep = step;
        if (step == SeasonExercise.Function) radio.SeasonLoopReceipt = "";
        radio.SeasonDraft = Starter(step);
        hints = 0;
        output.Clear();
        ShowStep();
        Save();
        FocusStart();
    }

    private void FocusStart()
    {
        if (editor.Visible)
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

    private void ShowHelp()
    {
        int step = Math.Min(radio.SeasonStep, SeasonExercise.Finale);
        hints = Math.Min(3, hints + 1);
        radio.RecordSeasonHelp(step, hints);
        string worked = SeasonExercise.Worked(step, radio.SeasonChecker);
        if (step == SeasonExercise.Finale)
            worked = "def inspect(clue):\n    if clue == \"marked\":\n        return \"The key has a crest.\"\n    return \"The key is blank.\"\n\n# Use your own clue and endings.";
        string clue = step switch
        {
            SeasonExercise.Register => "input() returns what you typed. Give the result a variable name, then print that variable.",
            SeasonExercise.Checker => "startswith() tests the beginning of the record. With or, either test can be true to enter the first branch. An issued fare shows payment. A punch shows boarding.",
            SeasonExercise.Loop => "Inside the loop, record is the current row. Indent print under for so it runs for each row.",
            SeasonExercise.Function => "Use in to ask whether the dock number also appears in boat. Use and to keep the duplicate check.",
            SeasonExercise.Practice => "Choose a changed input. The same script reads it and prints what kind of record it is.",
            _ => "In inspect, compare clue with one of your test values and return a finding. Use a different return for the other clue."
        };
        string secondHint = step switch
        {
            SeasonExercise.Register => "Replace the comment with print(register).",
            SeasonExercise.Checker => "Try removing the ISSUED check from the first if. elif can handle it as UNUSED.",
            SeasonExercise.Loop => "Inside for, try: print(\"BOARDED\", record)",
            SeasonExercise.Function => "Try: if number in boat and number not in counted:",
            SeasonExercise.Finale => "Give inspect two return statements, then fill both ending variables with different sentences.",
            _ => clue
        };
        if (step == SeasonExercise.Checker && lastFailure.Contains(SeasonExercise.Records[^1], StringComparison.Ordinal))
        {
            clue = "Look at the loose dock half. What can a single stamp tell you about boarding without the boat half?";
            secondHint = "Compare the dock half with the fare. The fare was issued for a trip. The dock half alone leaves what happened unknown.";
        }
        if (step == SeasonExercise.Loop && lastFailure == SeasonExercise.IncompleteLoopRow)
        {
            clue = "You already printed three rows. Compare each line with its input, including the transfer number and dock or boat stamp.";
            secondHint = "Print the whole input string beside BOARDED. If you split it into words, check that the number and stamp are still present.";
        }
        helpNote.Text = (hints == 3 && worked.Length != 0 ? "Worked example\n" + worked :
            hints == 1 && diagnostic.Length != 0 ? RadioDesk.ExplainPythonError(diagnostic) :
            hints == 2 ? secondHint : clue).ReplaceLineEndings(Environment.NewLine);
        helpNote.Select(0, 0);
        ArrangeDesk();
        Save();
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
        box.ScrollBars = ScrollBars.None;
        box.BorderStyle = BorderStyle.FixedSingle;
        box.BackColor = Color.FromArgb(22, 34, 44);
        box.ForeColor = Color.FromArgb(226, 226, 212);
        box.AccessibleName = name;
        if (mono) box.Font = new Font("Consolas", 11);
    }

}
