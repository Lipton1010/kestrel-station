using static Kestrel.RelayDesk;

namespace Kestrel;

internal sealed class CaseLab : Form
{
    private readonly RadioState state;
    private readonly CaseLabSpec spec;
    private readonly Action<Form> openMap;
    private readonly RadioRunner runner = new();
    private readonly TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, Padding = new Padding(12) };
    private readonly TableLayoutPanel brief = Column(), work = Column();
    private readonly Panel workPane;
    private readonly Label badge = Caption(""), saveStatus = Caption("");
    private readonly Button mode;
    private readonly FieldDeskPanel tutor;
    private readonly System.Windows.Forms.Timer saveTimer = new() { Interval = 450 };
    private readonly Dictionary<(string Family, float Size), Font> fonts = [];
    private TextBox? editor;
    private Label? progress;
    private GradeOutcome? last;
    private LabBeat beat;
    private int index;
    private bool overview, won, busy, fitting, firstFailure, itemPage;
    internal string LabId => spec.CaseId;

    internal CaseLab(RadioState state, CaseLabSpec spec, Action<Form> openMap)
    {
        this.state = state;
        this.spec = spec;
        this.openMap = openMap;
        index = Array.FindIndex(spec.Beats, b => b.Kind == BeatKind.Recap || !state.CompletedExercises.Contains(b.Id) && b.Kind != BeatKind.Concept);
        if (index < 0) index = 0;
        beat = spec.Beats[index];
        if (spec.ExtraCredit && spec.Corrective is {} drill && state.CompletedExercises.Contains(drill.Id) && spec.FreshCheck != null)
            beat = spec.FreshCheck;
        itemPage = spec.ExtraCredit && CaseProgress.HasItem(state, spec.ItemId);
        overview = !spec.ExtraCredit && !spec.Beats.Any(b => state.CompletedExercises.Contains(b.Id));
        if (overview) beat = spec.Beats[index = 0];
        Text = "Kestrel Station · " + spec.Title;
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(780, 520);
        AutoScaleMode = AutoScaleMode.None;
        ForeColor = Color.FromArgb(231, 228, 210);
        BackColor = Color.FromArgb(18, 29, 31);
        FieldTheme.UseDarkTitleBar(this);
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 47));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 53));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 180));
        Controls.Add(layout);
        var header = Caption(spec.Title);
        header.BackColor = Color.FromArgb(39, 53, 53);
        layout.Controls.Add(header, 0, 0);
        layout.SetColumnSpan(header, 2);
        var nav = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        layout.Controls.Add(nav, 0, 1);
        layout.SetColumnSpan(nav, 2);
        mode = Button("", ToggleMode);
        var leave = Button("Close lab", Close);
        CancelButton = leave;
        nav.Controls.AddRange([badge, mode, Button("Skill map", () => { if (!busy) openMap(this); }), leave, saveStatus]);
        var panel = Pane(brief);
        panel.BackColor = Color.FromArgb(26, 39, 40);
        layout.Controls.Add(panel, 0, 2);
        layout.SetRowSpan(panel, 2);
        workPane = Pane(work);
        layout.Controls.Add(workPane, 1, 2);
        tutor = new FieldDeskPanel((tier, ticket) => new(beat.Id, ticket, state.CaseCards(), editor?.Text ?? "",
            HelpTier: tier, QuietMode: state.QuietMode, OutcomeKind: last?.Kind ?? GradeOutcomeKind.None,
            FailureDetail: last?.PlainEnglishNudge ?? "", IsFirstFailure: firstFailure, DifficultyMode: state.DifficultyMode,
            UnlockedSkills: FieldNotebook.UnlockedSkillTitles(state)),
            _ => { state.MarkHelp(beat.Id); SaveDraft(); }, () => { state.QuietMode = !state.QuietMode; SaveDraft(); });
        layout.Controls.Add(tutor, 1, 3);
        tutor.ResponseChanged += Fit;
        layout.ClientSizeChanged += (_, _) => Fit();
        saveTimer.Tick += (_, _) => SaveDraft();
        FormClosing += (_, e) =>
        {
            runner.Stop();
            if (!SaveDraft() && MessageBox.Show(this, saveStatus.Text + "\nLeave without saving?", Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                e.Cancel = true;
        };
        Disposed += (_, _) => { saveTimer.Dispose(); runner.Dispose(); foreach (var face in fonts.Values) face.Dispose(); };
        Render();
    }

    private static TableLayoutPanel Column() => new() { ColumnCount = 1, Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8) };
    private static Panel Pane(TableLayoutPanel column)
    {
        var panel = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        column.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.Controls.Add(column);
        void Wrap()
        {
            int width = Math.Max(80, panel.ClientSize.Width - column.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth - 12);
            foreach (var c in column.Controls.Cast<Control>().Where(c => c is Label or System.Windows.Forms.Button))
                c.MaximumSize = new Size(width, 0);
        }
        panel.SizeChanged += (_, _) => Wrap();
        column.ControlAdded += (_, _) => Wrap();
        FieldTheme.UseDarkScrollBar(panel);
        return panel;
    }

    private Font Face(string family, float pixels)
    {
        if (!fonts.TryGetValue((family, pixels), out var face))
            fonts[(family, pixels)] = face = new Font(family, pixels, FontStyle.Regular, GraphicsUnit.Pixel);
        return face;
    }

    private void Fit()
    {
        if (fitting || IsDisposed || Disposing) return;
        fitting = true;
        try
        {
            float scale = Math.Clamp(Math.Min(ClientSize.Width / 1280f, ClientSize.Height / 720f), .88f, 2.6f);
            Font = Face("Segoe UI", (int)Math.Round(15 * scale));
            layout.RowStyles[3].Height = Math.Max(tutor.Fit(scale, Math.Max(1, tutor.Width), Font, Font, Font), ClientSize.Height * .26f);
            if (editor != null) { editor.Font = Face("Consolas", Font.Size); editor.Height = editor.Font.Height * 8 + 8; }
        }
        finally { fitting = false; }
    }

    private bool SaveDraft()
    {
        saveTimer.Stop();
        try { state.Save(); saveStatus.Text = ""; return true; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        { saveStatus.Text = "Could not save this draft. " + e.Message; return false; }
    }

    internal static string Starter(CaseLabSpec lab, LabBeat b, string mode) =>
        b.Independent || lab.ExtraCredit && b != lab.Corrective ? "" : mode == "Medium" ? b.MediumStarter : b.GuidedStarter;

    private void ToggleMode()
    {
        if (busy) return;
        string previous = state.DifficultyMode;
        state.DifficultyMode = previous == "Guided" ? "Medium" : "Guided";
        if (editor != null && last == null && editor.Text.ReplaceLineEndings("\n") == Starter(spec, beat, previous).ReplaceLineEndings("\n")
            && (!state.CaseLabDrafts.ContainsKey(beat.Id) || editor.TextLength > 0))
        {
            editor.Text = Starter(spec, beat, state.DifficultyMode).ReplaceLineEndings(Environment.NewLine);
            state.CaseLabDrafts.Remove(beat.Id);
        }
        UpdateBadge();
        SaveDraft();
    }

    private void UpdateBadge()
    {
        int step = index + 1, total = spec.Beats.Length;
        if (beat == spec.Corrective || beat == spec.FreshCheck) { step = beat == spec.Corrective ? 2 : 3; total = 3; }
        badge.Text = $"Step {step}/{total} · Streak: {state.CurrentStreak}";
        if (progress != null)
        {
            var checks = spec.Beats.Where(b => b.Kind is BeatKind.Code or BeatKind.Choice).ToArray();
            progress.Text = $"{checks.Count(b => state.CompletedExercises.Contains(b.Id))} of {checks.Length} lab checks passed";
        }
        mode.Text = mode.AccessibleDescription = "Difficulty: " + state.DifficultyMode;
    }

    internal static void Primary(Button button, bool active)
    {
        button.BackColor = active ? Color.FromArgb(218, 188, 125) : Color.FromArgb(41, 59, 61);
        button.ForeColor = active ? Color.FromArgb(27, 34, 34) : Color.WhiteSmoke;
    }

    private Button ActionButton(string text, Action action)
    {
        var b = Button(text, action);
        Primary(b, true);
        work.Controls.Add(b);
        return b;
    }

    private void Render()
    {
        tutor.InvalidateTurn();
        editor = null;
        won = firstFailure = false;
        last = null;
        foreach (var col in new[] { brief, work })
            while (col.Controls.Count > 0) col.Controls[0].Dispose();
        foreach (var pane in new[] { (Panel)brief.Parent!, workPane }) pane.AutoScrollPosition = Point.Empty;
        progress = spec.ExtraCredit ? null : Caption("");
        if (progress != null) brief.Controls.Add(progress);
        UpdateBadge();
        if (overview)
        {
            brief.Controls.Add(Caption(CaseStory.LabIntro(LabId)));
            brief.Controls.Add(Caption(string.Join(" · ", spec.Beats.Select(b => b.SkillTag).Where(s => s.Length > 0).Distinct())));
            ActionButton("Begin lab", () => { overview = false; Render(); });
        }
        else if (itemPage || beat.Kind == BeatKind.Recap)
        {
            if (!itemPage) brief.Controls.Add(Caption(CaseStory.BeatFrame(beat.Id)));
            brief.Controls.Add(Caption(itemPage ? "EQUIPMENT ONLINE" : "SKILLS PRACTISED"));
            string payoff = itemPage ? CaseStory.Item(spec.ItemId).Name + "\n" + CaseStory.Item(spec.ItemId).LogLine : CaseStory.Recap(LabId);
            if (!itemPage) brief.Controls.Add(Caption(string.Join(" · ", spec.Beats.Select(b => b.SkillTag).Where(s => s.Length > 0).Distinct())));
            brief.Controls.Add(Caption($"Current streak: {state.CurrentStreak} · Best: {state.BestStreak} · First-try: {state.FirstTryStreak}"));
            brief.Controls.Add(Caption(SkillMapDialog.Legend));
            AddPayoff(payoff);
            ActionButton("Return to station desk", Close);
            work.Controls.Add(Button("Practice again", () => { itemPage = false; beat = spec.Beats[index = 0]; Render(); }));
        }
        else
        {
            brief.Controls.Add(Caption(beat.Title));
            brief.Controls.Add(Caption(CaseStory.BeatFrame(beat.Id)));
            if (!string.IsNullOrWhiteSpace(beat.Concept)) brief.Controls.Add(Caption(beat.Concept));
            brief.Controls.Add(Caption(beat.Task));
            if (beat.Kind == BeatKind.Choice) ChoicePage();
            else if (beat.Kind == BeatKind.Code) CodePage();
            else ActionButton("Continue", Next);
        }
        if (LabId is CaseIds.Case04 or CaseIds.Extra04)
        {
            var plate = new SeasonBackdrop { Dock = DockStyle.Top, Height = Font.Height * 6, Image = SeasonArt.Frame(state, CaseIds.Case04),
                AccessibleName = "Ridge relay station" };
            plate.SizeChanged += (_, _) => plate.SetLayout(plate.Height, 1, .4f);
            brief.Controls.Add(plate);
        }
        tutor.Sync();
        Fit();
    }

    private void Next()
    {
        if (busy) return;
        if (spec.ExtraCredit && (beat == spec.FreshCheck || spec.Beats.Contains(beat)) && CaseProgress.HasItem(state, spec.ItemId)) itemPage = true;
        else if (beat == spec.Corrective && spec.FreshCheck != null) beat = spec.FreshCheck;
        else if (index + 1 < spec.Beats.Length) beat = spec.Beats[++index];
        else { Close(); return; }
        Render();
    }

    private void AddPayoff(string text)
    {
        var box = new TextBox { Multiline = true, ReadOnly = true, TabStop = true, Dock = DockStyle.Top, BorderStyle = BorderStyle.FixedSingle,
            BackColor = BackColor, ForeColor = Color.PaleGreen, AccessibleName = "Station record", Text = text.ReplaceLineEndings(Environment.NewLine) };
        void SizeBox() => box.Height = TextRenderer.MeasureText(box.Text, box.Font, new Size(Math.Max(30, box.ClientSize.Width - 8), int.MaxValue),
            TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix).Height + 10;
        box.ClientSizeChanged += (_, _) => SizeBox();
        box.FontChanged += (_, _) => SizeBox();
        work.Controls.Add(box);
    }

    internal static void RecordPass(RadioState state, CaseLabSpec spec, LabBeat beat)
    {
        state.RecordExercisePass(beat.Id, !state.AttemptedWithMistakeOrHelp.Contains(beat.Id));
        if (spec.ExtraCredit && (beat == spec.FreshCheck || spec.Beats.Contains(beat)))
            CaseProgress.AwardItem(state, spec.ItemId);
    }

    private void Pass()
    {
        won = true;
        RecordPass(state, spec, beat);
        UpdateBadge();
        tutor.ShowSuccessBanner($"✓ Correct · Streak: {state.CurrentStreak}");
        string payoff = CaseStory.BeatPayoff(beat.Id);
        if (spec.ExtraCredit && beat != spec.Corrective && CaseProgress.HasItem(state, spec.ItemId))
        {
            var item = CaseStory.Item(spec.ItemId);
            payoff += "\n\n✓ Online · " + item.Name + "\n" + item.LogLine;
        }
        AddPayoff(payoff);
        SaveDraft();
    }

    private bool RecordFailure(GradeOutcomeKind kind)
    {
        if (kind == GradeOutcomeKind.CheckerFailure) return false;
        firstFailure = !state.CaseLabFailedRuns.Contains(beat.Id) && !state.CompletedExercises.Contains(beat.Id);
        if (firstFailure) state.CaseLabFailedRuns.Add(beat.Id);
        state.RecordExerciseFailure(beat.Id, kind);
        UpdateBadge();
        SaveDraft();
        return firstFailure;
    }

    private void ChoicePage()
    {
        var why = Caption("");
        var choices = new List<Button>();
        var next = Button(beat == spec.Corrective ? "Fresh check" : "Continue", Next);
        next.Enabled = false;
        // Focus is shown with a border only. Gold fill is reserved for the single primary action (Continue after a pass),
        // so a focused or remaining option never looks recommended.
        void FocusRing(Button choice, bool on)
        {
            choice.FlatAppearance.BorderSize = on ? 2 : 1;
            if (choice.AccessibleDescription is not ("Correct choice" or "Incorrect choice"))
                choice.FlatAppearance.BorderColor = on ? Color.WhiteSmoke : Color.FromArgb(90, 110, 110);
        }
        foreach (var option in beat.Choices)
        {
            var choice = Button(option.Text);
            choices.Add(choice);
            work.Controls.Add(choice);
            FocusRing(choice, false);
            choice.Enter += (_, _) => FocusRing(choice, true);
            choice.Leave += (_, _) => FocusRing(choice, false);
            choice.Click += (_, _) =>
            {
                if (won) return;
                why.Text = option.Why;
                choice.Text = (option.Correct ? "✓ " : "✗ ") + option.Text;
                choice.AccessibleDescription = option.Correct ? "Correct choice" : "Incorrect choice";
                choice.ForeColor = choice.FlatAppearance.BorderColor = option.Correct ? Color.PaleGreen : Color.LightCoral;
                if (option.Correct)
                {
                    Pass();
                    foreach (var other in choices.Where(b => b != choice)) other.Enabled = false;
                    next.Enabled = true;
                    Primary(next, true);
                    next.Focus();
                }
                else
                {
                    if (RecordFailure(GradeOutcomeKind.RequirementNotMet))
                        _ = tutor.ShowFirstFailureAsync("Trace the example one line at a time and say what type each value has before you choose again.");
                    workPane.ScrollControlIntoView(why);
                }
            };
        }
        work.Controls.Add(why);
        work.Controls.Add(next);
    }

    private TextBox Instrument(GraderContract contract)
    {
        var box = new TextBox { Dock = DockStyle.Top, Multiline = true, ReadOnly = true, TabStop = true, WordWrap = false,
            BackColor = Color.FromArgb(12, 24, 25), ForeColor = Color.PaleGreen, AccessibleName = "Station test readout",
            Text = StationGrader.Readout(contract, null).ReplaceLineEndings(Environment.NewLine) };
        void Arrange()
        {
            if (box.ClientSize.Width < 10 || box.TextLength == 0) return;
            using var g = box.CreateGraphics();
            string line = box.Lines.MaxBy(s => s.Length)!;
            float size = Math.Max(9, Font.Size * .94f);
            var face = Face("Consolas", size);
            while (size > 5 && TextRenderer.MeasureText(g, line, face, Size.Empty, TextFormatFlags.NoPrefix).Width > box.ClientSize.Width - 6)
                face = Face("Consolas", size -= .5f);
            box.Font = face;
            box.Height = box.Lines.Length * (int)Math.Ceiling(face.GetHeight(g)) + 8;
        }
        box.TextChanged += (_, _) => Arrange();
        box.ClientSizeChanged += (_, _) => Arrange();
        void FontChange(object? sender, EventArgs e) => Arrange();
        FontChanged += FontChange;
        box.Disposed += (_, _) => FontChanged -= FontChange;
        return box;
    }

    private void CodePage()
    {
        var contract = beat.Contract!;
        brief.Controls.Add(Caption(contract.StatedGoal));
        brief.Controls.Add(Caption("Graded requirement\n" + contract.StatedRequirement));
        var readout = Instrument(contract);
        brief.Controls.Add(readout);
        var draft = new DeskTextBox { Dock = DockStyle.Top, Multiline = true, AcceptsReturn = true, AcceptsTab = false, WordWrap = false,
            ScrollBars = ScrollBars.Both, BackColor = BackColor, ForeColor = ForeColor, AccessibleName = "Python draft",
            Text = state.CaseLabDrafts.GetValueOrDefault(beat.Id, Starter(spec, beat, state.DifficultyMode)).ReplaceLineEndings(Environment.NewLine) };
        editor = draft;
        // Code pasted with bare LF line endings would render as one line in a WinForms TextBox; normalize it in place.
        draft.TextChanged += (_, _) =>
        {
            string text = draft.Text;
            if (!text.Contains('\n') || text.ReplaceLineEndings("\r\n") == text) return;
            int caret = Math.Min(draft.SelectionStart, text.Length);
            int bareFeeds = Enumerable.Range(0, caret).Count(i => text[i] == '\n' && (i == 0 || text[i - 1] != '\r'));
            draft.Text = text.ReplaceLineEndings("\r\n");
            draft.SelectionStart = Math.Min(draft.TextLength, caret + bareFeeds);
        };
        FieldTheme.UseDarkScrollBar(draft);
        work.Controls.Add(draft);
        var run = Button("Run & Check");
        Primary(run, true);
        work.Controls.Add(run);
        var feedback = Caption("");
        var trace = new TextBox { Dock = DockStyle.Top, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
            Visible = false, BackColor = BackColor, ForeColor = ForeColor, AccessibleName = "Python traceback", Height = Font.Height * 6 };
        var details = Button("Show Python traceback");
        details.Visible = false;
        details.Click += (_, _) =>
        {
            trace.Visible = !trace.Visible;
            details.Text = trace.Visible ? "Hide Python traceback" : "Show Python traceback";
            workPane.ScrollControlIntoView(trace.Visible ? trace : details);
        };
        var drill = Button("Corrective drill", () => { beat = spec.Corrective!; Render(); });
        bool OfferDrill() => spec.ExtraCredit && spec.Corrective != null && spec.Beats.Contains(beat) && state.CaseLabFailedRuns.Contains(beat.Id);
        drill.Visible = OfferDrill();
        var next = Button(beat == spec.Corrective ? "Fresh check" : "Continue", Next);
        next.Enabled = false;
        work.Controls.AddRange([feedback, details, trace, drill, next]);
        run.Click += (_, _) => _ = Check();
        draft.TextChanged += (_, _) =>
        {
            state.CaseLabDrafts[beat.Id] = draft.Text;
            saveTimer.Stop();
            saveTimer.Start();
            tutor.InvalidateTurn();
            last = null;
            won = next.Enabled = details.Visible = trace.Visible = false;
            details.Text = "Show Python traceback";
            feedback.Text = "";
            foreach (var box in work.Controls.OfType<TextBox>().Where(b => b.AccessibleName == "Station record").ToArray()) box.Dispose();
            Primary(run, true);
            run.Enabled = true;
            Primary(next, false);
            readout.Text = StationGrader.Readout(contract, null).ReplaceLineEndings(Environment.NewLine);
        };
        draft.KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; _ = Check(); }
        };
        async Task Check()
        {
            if (busy || won) return;
            busy = draft.ReadOnly = true;
            tutor.InvalidateTurn();
            mode.Enabled = drill.Enabled = run.Enabled = false;
            feedback.Text = "Testing…";
            try
            {
                var grade = await StationGrader.CheckAsync(runner, contract, draft.Text);
                if (IsDisposed || Disposing) return;
                last = grade;
                readout.Text = StationGrader.Readout(contract, grade).ReplaceLineEndings(Environment.NewLine);
                trace.Visible = false;
                details.Text = "Show Python traceback";
                trace.Text = grade.Traceback.ReplaceLineEndings(Environment.NewLine);
                details.Visible = trace.TextLength > 0;
                if (grade.Kind == GradeOutcomeKind.Passed)
                {
                    Pass();
                    feedback.Text = "All checks passed.";
                    Primary(run, false);
                    Primary(next, true);
                    drill.Visible = false;
                    next.Enabled = true;
                    next.Focus();
                }
                else
                {
                    bool coach = RecordFailure(grade.Kind);
                    var split = StationGrader.DisplayFailure(grade);
                    feedback.Text = coach ? split.Verdict : grade.Kind == GradeOutcomeKind.CheckerFailure
                        ? split.Verdict + " " + split.Coaching : grade.PlainEnglishNudge;
                    if (coach) _ = tutor.ShowFirstFailureAsync(split.Coaching);
                    drill.Visible = OfferDrill();
                    Highlight(draft, grade.LearnerLine);
                    workPane.ScrollControlIntoView(feedback);
                }
            }
            finally
            {
                busy = false;
                if (!IsDisposed) { draft.ReadOnly = false; mode.Enabled = drill.Enabled = true; run.Enabled = !won; }
            }
        }
    }
}
