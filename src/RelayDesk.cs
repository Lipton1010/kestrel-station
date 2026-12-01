namespace Kestrel;

internal sealed class RelayDesk : Form
{
    internal static readonly GraderContract Relay = GraderContract.Relay("relay.not-test", "Relay not test", "Report whether the relay is offline from relay_on.", "relay_on");
    internal static readonly GraderContract Copper = GraderContract.Relay("relay.transfer", "Copper-line carrier interlock", "Bring the Auxiliary Relay Monitor online by checking whether the ridge copper line is clear to listen from line_locked.", "line_locked");
    internal static readonly GraderContract Latch = GraderContract.Relay("relay.latch", "Fresh check · Signal latch", "Report whether the signal latch is open to inspection.", "latch_sealed");
    internal const string Choice = "relay.bool-choice";
    internal const string Refresher = "In relay_on = True, relay_on is the name and True is the built-in Boolean value. not relay_on evaluates to the opposite Boolean (False) without changing relay_on.";
    private readonly RadioState state;
    private readonly RadioRunner runner = new();
    private readonly FieldDeskPanel tutor;
    private readonly Action notebook, draftChanged;
    private readonly TableLayoutPanel left = Stack(), right = Stack();
    private readonly Label badge = Caption("");
    private readonly Button mode;
    private int beat;
    private bool corrective, breaker, busy, passed, loading, firstFailure;
    private TextBox editor = null!;
    private GradeOutcome? last;
    private GraderContract Contract => beat == 2 ? Relay : corrective ? Latch : Copper;
    private string Exercise => beat == 1 ? Choice : Contract.ExerciseId;

    internal RelayDesk(RadioState state, Action notebook)
    {
        this.state = state;
        this.notebook = notebook;
        Text = "Kestrel Station · Relay Diagnostics";
        Font = new Font("Segoe UI", 11);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(780, 520);
        BackColor = Color.FromArgb(18, 29, 31);
        ForeColor = Color.FromArgb(231, 228, 210);
        FieldTheme.UseDarkTitleBar(this);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, Padding = new Padding(16) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 47));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 53));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 180));
        Controls.Add(layout);
        var nav = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        layout.Controls.Add(nav, 0, 1);
        layout.SetColumnSpan(nav, 2);
        mode = Button("Difficulty: " + state.DifficultyMode, ToggleMode);
        nav.Controls.AddRange([badge, mode, Button("Skill map", Map), Button("Return to desk", Close)]);
        var header = Caption("KESTREL STATION · CHAPTER 01 · RELAY DIAGNOSTICS");
        header.BackColor = Color.FromArgb(39, 53, 53);
        layout.Controls.Add(header, 0, 0);
        layout.SetColumnSpan(header, 2);
        var brief = ScrollPane(left);
        brief.BackColor = Color.FromArgb(26, 39, 40);
        brief.BorderStyle = BorderStyle.FixedSingle;
        layout.Controls.Add(brief, 0, 2);
        layout.SetRowSpan(brief, 2);
        layout.Controls.Add(ScrollPane(right), 1, 2);
        tutor = new FieldDeskPanel((tier, ticket) => new(Exercise, ticket, [], editor?.Text ?? "", HelpTier: tier, QuietMode: state.QuietMode,
            OutcomeKind: last?.Kind ?? GradeOutcomeKind.None, FailureDetail: last?.PlainEnglishNudge ?? "", IsFirstFailure: firstFailure, DifficultyMode: state.DifficultyMode),
            _ => Help(), () => { state.QuietMode = !state.QuietMode; state.Save(); });
        layout.Controls.Add(tutor, 1, 3);
        beat = state.RelayMonitorUnlocked ? 4 : state.RelayNotPassed ? 3 : state.RelayChoiceAnswered ? 2 : 1;
        var draftTimer = new System.Windows.Forms.Timer { Interval = 450 };
        draftChanged = () => { draftTimer.Stop(); draftTimer.Start(); };
        draftTimer.Tick += (_, _) => { draftTimer.Stop(); state.Save(); };
        Disposed += (_, _) => draftTimer.Dispose();
        FormClosing += (_, _) => { runner.Stop(); state.Save(); };
        FormClosed += (_, _) => runner.Dispose();
        var faces = new Dictionary<int, Font>();
        void Fit()
        {
            int points = Math.Clamp((int)Math.Round(Math.Min(layout.ClientSize.Width / 1280.0, layout.ClientSize.Height / 720.0) * 11), 10, 25);
            if (!faces.TryGetValue(points, out var face)) faces[points] = face = new Font("Segoe UI", points);
            Font = face;
            layout.RowStyles[3].Height = Math.Max(tutor.Fit(points / 11f, tutor.Width, face, face, face),
                layout.ClientSize.Height * .26f);
            if (editor is { IsDisposed: false })
            {
                if (editor.Font.Size != points) editor.Font = EditorFont(points);
                editor.Height = Font.Height * 6;
            }
        }
        layout.ClientSizeChanged += (_, _) => Fit();
        Disposed += (_, _) => { foreach (var face in faces.Values.Concat(editorFonts.Values)) face.Dispose(); };
        Render();
    }

    private readonly Dictionary<float, Font> editorFonts = [];
    private Font EditorFont(float size)
    {
        if (!editorFonts.TryGetValue(size, out var font)) editorFonts[size] = font = new Font("Consolas", size);
        return font;
    }

    private static TableLayoutPanel Stack() => new() { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, GrowStyle = TableLayoutPanelGrowStyle.AddRows, Padding = new Padding(8) };
    private static Panel ScrollPane(Control content)
    {
        var panel = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        panel.Controls.Add(content);
        void Wrap()
        {
            int width = Math.Max(80, panel.ClientSize.Width - content.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth - 12);
            foreach (var label in content.Controls.OfType<Label>()) label.MaximumSize = new Size(width, 0);
        }
        panel.SizeChanged += (_, _) => Wrap();
        content.ControlAdded += (_, _) => Wrap();
        FieldTheme.UseDarkScrollBar(panel);
        return panel;
    }
    internal static Button Button(string text, Action? action = null)
    {
        var b = new DeskButton { Text = text, AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(41, 59, 61),
            ForeColor = Color.WhiteSmoke, Padding = new Padding(8, 4, 8, 4), Margin = new Padding(4), UseMnemonic = false };
        if (action != null) b.Click += (_, _) => action();
        return b;
    }
    internal static Label Caption(string text) => new() { Text = text, UseMnemonic = false, AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(4, 6, 4, 6) };
    private void Help() { state.MarkHelp(Exercise); state.Save(); }
    private void Map()
    {
        if (busy) return;
        using var map = new SkillMapDialog(state, fromRelay: true);
        if (map.ShowDialog(this) == DialogResult.OK) notebook();
    }
    internal static string Starter(GraderContract c, string mode) => c.RequireVariableName + " = True\n" +
        (c == Relay && mode == "Guided" ? "# Print whether the relay is offline using not\n" : "");
    private void ToggleMode()
    {
        if (busy) return;
        string previous = state.DifficultyMode;
        state.DifficultyMode = previous == "Guided" ? "Medium" : "Guided";
        if (beat == 2 && editor.Text.ReplaceLineEndings("\n") == Starter(Relay, previous))
            state.RelayDrafts.Remove(Exercise);
        state.Save();
        mode.Text = "Difficulty: " + state.DifficultyMode;
        if (beat != 1) Render();
    }
    private void Go(int step)
    {
        mode.Enabled = true;
        beat = step;
        corrective = breaker = false;
        passed = false;
        last = null;
        Render();
    }
    private void Badge() => badge.Text = $"Step {beat}/4   ·   Streak: {state.CurrentStreak}";
    private void Render()
    {
        loading = true;
        foreach (var column in new[] { left, right })
            while (column.Controls.Count != 0) column.Controls[0].Dispose();
        Badge();
        left.Controls.Add(Caption("1. Booleans & Case   ·   2. Relay not Test   ·   3. Copper Interlock   ·   4. Recap"));
        if (beat == 1) ChoicePage();
        else if (beat == 4)
        {
            left.Controls.Add(Caption("SKILL MASTERED\nBooleans, Case Sensitivity & not"));
            left.Controls.Add(Caption("Use True and False for yes/no decisions. not flips a truth value without changing the stored value."));
            left.Controls.Add(Caption($"Current streak: {state.CurrentStreak}   ·   First-try streak: {state.FirstTryStreak}"));
            left.Controls.Add(Caption(SkillMapDialog.Legend));
            right.Controls.Add(Caption(RadioState.RelayClue));
            var back = Button("Return to station desk", Close);
            Primary(back, true);
            right.Controls.Add(back);
            right.Controls.Add(Button("Open Skill Map", Map));
            right.Controls.Add(Button("Practice again (keeps progress)", () => Go(1)));
        }
        else if (breaker) RenderBreaker();
        else CodePage();
        loading = false;
        tutor.Sync();
    }
    private void ChoicePage()
    {
        left.Controls.Add(Caption("Boolean (bool)\nTrue and False represent yes and no. Python is case-sensitive: false raises NameError unless someone assigned that name."));
        left.Controls.Add(Caption("relay_ready = \"False\"     or     relay_ready = False\n\nBoth print as False. Which value runs the branch below?\n\nif relay_ready:\n    print(\"Send signal\")"));
        var why = Caption("");
        var next = Button("Continue", () => Go(2));
        next.Enabled = passed;
        foreach (string answer in new[] { "Only the Boolean False", "Only the string \"False\"", "Both values" })
        {
            var choice = Button(answer);
            right.Controls.Add(choice);
            choice.Click += (_, _) =>
            {
                if (passed) return;
                bool correct = answer.StartsWith("Only the string");
                why.Text = correct ? "Correct. A nonempty string runs the branch. Boolean False skips it." :
                    answer == "Both values" ? "Matching printed text does not give two values the same type. Consider the quotation marks." :
                    "Boolean False skips an if branch. Think about how Python tests a string.";
                choice.Text = (correct ? "✓ " : "✗ ") + answer;
                choice.AccessibleDescription = correct ? "Correct choice" : "Incorrect choice";
                choice.FlatAppearance.BorderColor = correct ? Color.PaleGreen : Color.LightCoral;
                choice.ForeColor = choice.FlatAppearance.BorderColor;
                if (correct)
                {
                    state.RelayChoiceAnswered = true;
                    Pass();
                    foreach (var other in right.Controls.OfType<Button>().Where(b => b != choice && b != next)) other.Enabled = false;
                    next.Enabled = true;
                    Primary(next, true);
                    next.Focus();
                }
                else
                {
                    state.RecordExerciseFailure(Choice, GradeOutcomeKind.RequirementNotMet);
                    tutor.ShowFirstFailureAsync("Compare the quoted string with the Boolean value.");
                    passed = false;
                }
                next.Enabled = passed;
                Badge();
                state.Save();
            };
        }
        right.Controls.Add(why);
        right.Controls.Add(next);
    }

    private void Pass()
    {
        passed = true;
        state.RecordExercisePass(Exercise, true);
        Badge();
        tutor.ShowSuccessBanner($"✓ Correct · Streak: {state.CurrentStreak}");
    }

    private TextBox Instrument()
    {
        var box = new TextBox { Multiline = true, ReadOnly = true, WordWrap = false, TabStop = true,
            ScrollBars = ScrollBars.None, BorderStyle = BorderStyle.FixedSingle, Dock = DockStyle.Top,
            AccessibleName = "Relay test readout", BackColor = Color.FromArgb(12, 24, 25), ForeColor = Color.PaleGreen };
        void Arrange()
        {
            if (box.ClientSize.Width < 1 || box.TextLength == 0) return;
            using var graphics = box.CreateGraphics();
            var lines = box.Lines;
            var widest = lines.MaxBy(line => line.Length)!;
            float size = Math.Max(8, Font.Size * .84f);
            var face = EditorFont(size);
            while (size > 6 && TextRenderer.MeasureText(graphics, widest, face).Width > box.ClientSize.Width - 6)
            {
                size = Math.Max(6, size - .5f);
                face = EditorFont(size);
            }
            box.Font = face;
            box.Height = lines.Length * (int)Math.Ceiling(face.GetHeight(graphics)) + 6;
        }
        box.TextChanged += (_, _) => Arrange();
        box.ClientSizeChanged += (_, _) => Arrange();
        FontChanged += OnFormFontChanged;
        void OnFormFontChanged(object? sender, EventArgs e) => Arrange();
        box.Disposed += (_, _) => FontChanged -= OnFormFontChanged;
        return box;
    }
    private static void Primary(Button button, bool active)
    {
        button.BackColor = active ? Color.FromArgb(218, 188, 125) : Color.FromArgb(41, 59, 61);
        button.ForeColor = active ? Color.FromArgb(27, 34, 34) : Color.WhiteSmoke;
    }

    private void CodePage()
    {
        var c = Contract;
        left.Controls.Add(Caption(c.Title.ToUpperInvariant()));
        if (beat == 2) left.Controls.Add(Caption(Refresher));
        left.Controls.Add(Caption("Goal\n" + c.StatedGoal));
        left.Controls.Add(Caption("Graded requirement\n" + c.StatedRequirement));
        if (beat == 3) left.Controls.Add(Caption(corrective
            ? "Fresh check · a different reading. Passing it brings the Auxiliary Relay Monitor online — the same unlock."
            : "New wire, same skill — only the reading is given; write the check yourself."));
        var readout = Instrument();
        var clue = Caption(RadioState.RelayClue);
        void Readout()
        {
            var lines = new List<string> { "STATE INPUT EXPECTED RECEIVED       LAMP   RESULT" };
            for (int i = 0; i < c.Cases.Length; i++)
            {
                var test = c.Cases[i];
                var row = last?.Readings.ElementAtOrDefault(i);
                string actual = row == null ? "--" : row.Actual.Length == 0 ? "-- (no output)" :
                    System.Text.RegularExpressions.Regex.Replace(row.Actual, @"[^ -~]", "?");
                if (actual.Length > 14) actual = actual[..11] + "...";
                bool lit = passed && i == 1;
                string result = row == null ? "Awaiting test" : row.Passed ? "PASS" : "CHECK";
                lines.Add($"{(char)('A' + i),-5} {test.Input,-5} {test.Expected,-8} {actual,-14} {(lit ? "[LIT]" : "[DARK]"),-6} {result}");
            }
            if (passed && c == Relay) lines.Add("[OFFLINE LAMP LIT]");
            clue.Visible = passed && beat == 3;
            readout.Text = string.Join(Environment.NewLine, lines);
        }
        Readout();
        left.Controls.Add(readout);
        left.Controls.Add(clue);
        var hint = Caption("Look at the name holding the reading. Which operator computes its opposite?");
        hint.Visible = false;
        left.Controls.Add(Button("Extra help", () => { hint.Visible = !hint.Visible; if (hint.Visible) Help(); }));
        left.Controls.Add(hint);
        editor = new DeskTextBox { Font = EditorFont(Font.Size), Multiline = true, AcceptsReturn = true, AcceptsTab = true, WordWrap = false, ScrollBars = ScrollBars.Both,
            Dock = DockStyle.Top, Height = Font.Height * 6, BackColor = BackColor, ForeColor = ForeColor, AccessibleName = "Python draft",
            Text = state.RelayDrafts.GetValueOrDefault(Exercise, Starter(c, state.DifficultyMode)).ReplaceLineEndings(Environment.NewLine) };
        FieldTheme.UseDarkScrollBar(editor);
        right.Controls.Add(editor);
        var feedback = Caption(last == null ? "" : passed ? "Both states passed." : StationGrader.DisplayFailure(last).Verdict);
        var trace = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Top,
            Height = Font.Height * 6, Visible = false, BackColor = BackColor, ForeColor = ForeColor };
        var details = Button("Show Python traceback", () => trace.Visible = !trace.Visible);
        details.Visible = false;
        var next = Button("Continue", () => Go(beat + 1));
        next.Enabled = passed;
        var drill = Button("Try a short corrective drill", () =>
        {
            if (busy) return;
            Help();
            corrective = true;
            passed = false;
            last = null;
            breaker = true;
            Render();
        });
        drill.Visible = c == Copper && !passed && state.AttemptedWithMistakeOrHelp.Contains(c.ExerciseId);
        var run = Button("Run & Check");
        run.Click += (_, _) => _ = Check();
        Primary(run, !passed);
        Primary(next, passed);
        async Task Check()
        {
            if (busy) return;
            busy = true;
            editor.ReadOnly = true;
            next.Enabled = mode.Enabled = false;
            feedback.Text = "Testing both states…";
            try
            {
                var grade = await StationGrader.CheckAsync(runner, c, editor.Text);
                if (IsDisposed || Disposing) return;
                last = grade;
                passed = grade.Kind == GradeOutcomeKind.Passed;
                if (passed)
                {
                    if (beat == 2) state.RelayNotPassed = true;
                    else
                    {
                        if (corrective) state.RelayCorrectiveDone = true;
                        else state.RelayTransferPassed = true;
                        state.UnlockRelayMonitor(corrective ? "corrective" : "independent");
                    }
                    Pass();
                }
                else
                {
                    firstFailure = !state.AttemptedWithMistakeOrHelp.Contains(Exercise);
                    state.RecordExerciseFailure(Exercise, grade.Kind);
                    var split = StationGrader.DisplayFailure(grade);
                    feedback.Text = split.Verdict;
                    _ = tutor.ShowFirstFailureAsync(split.Coaching);
                }
                if (passed) feedback.Text = "Both states passed.";
                Primary(next, passed);
                Primary(run, !passed);
                trace.Visible = false;
                trace.Text = grade.Traceback.ReplaceLineEndings(Environment.NewLine);
                details.Visible = trace.TextLength > 0;
                Highlight(editor, grade.LearnerLine);
                next.Enabled = passed;
                drill.Visible = c == Copper && !passed && state.AttemptedWithMistakeOrHelp.Contains(Exercise);
                Readout();
                Badge();
                state.Save();
            }
            finally { busy = false; if (!IsDisposed) { editor.ReadOnly = false; mode.Enabled = true; } }
        }
        editor.TextChanged += (_, _) =>
        {
            if (loading) return;
            state.RelayDrafts[Exercise] = editor.Text;
            draftChanged();
            passed = next.Enabled = false;
            Primary(run, true);
            Primary(next, false);
            last = null;
            feedback.Text = "";
            trace.Visible = details.Visible = false;
            Readout();
        };
        editor.KeyDown += (_, e) => { if (e.Control && e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; _ = Check(); } };
        right.Controls.Add(run);
        right.Controls.Add(feedback);
        right.Controls.Add(details);
        right.Controls.Add(trace);
        right.Controls.Add(drill);
        right.Controls.Add(next);
    }

    private void RenderBreaker()
    {
        left.Controls.Add(Caption("Breaker practice · Predict the opposite Boolean before testing a new circuit."));
        mode.Enabled = false;
        right.Controls.Add(Caption("breaker_closed = True\nPredict not breaker_closed. The stored breaker reading stays True."));
        var feedback = Caption("");
        right.Controls.Add(Button("True", () => feedback.Text = "Try again. The opposite of True is False."));
        var next = Button("Continue to fresh check", () => { breaker = false; mode.Enabled = true; Render(); });
        next.Enabled = false;
        right.Controls.Add(Button("False", () => { feedback.Text = "Correct. not reads True and produces its opposite, False. It does not assign a new value to breaker_closed."; next.Enabled = true; Primary(next, true); }));
        right.Controls.Add(next);
        right.Controls.Add(feedback);
    }
    internal static void Highlight(TextBox box, int? line)
    {
        if (line is not > 0 || line > box.Lines.Length) return;
        box.Focus();
        box.Select(box.GetFirstCharIndexFromLine(line.Value - 1), box.Lines[line.Value - 1].Length);
        box.ScrollToCaret();
    }
}
