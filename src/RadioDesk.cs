using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text.RegularExpressions;

namespace Kestrel;

public class RadioDesk : Form
{
    private readonly RadioState state;
    private readonly Panel rightScroll;
    private readonly RadioAudio audio;
    private readonly RadioRunner runner = new();
    private readonly FieldDeskPanel tutor;
    private readonly CancellationTokenSource closing = new();
    private readonly PixelScene scene = new();
    private readonly Image?[] scenes = new Image?[4];
    private readonly Button leftChoice = new(), rightChoice = new(), nextCase = new(), export = new(), editReplay = new();
    private readonly Button run = new(), stop = new(), restore = new(), continueButton = new(), details = new(), clarify = new();
    private readonly Button checkGap = new(), skipGap = new();
    private readonly DeskNavigationButton save = new(), lab = new();
    private readonly Button monitor = new();
    private readonly Label monitorHeading, monitorLine = new();
    private readonly TextBox editor = new(), output = new(), reply = new(), input = new(), transcript = new(),
        diagnostic = new(), prediction = new(), gapBox = new();
    private readonly Label objective = new(), instruction = new(), clue = new(), checks = new(), status = new(), checkpointStatus = new(), gapFeedback = new();
    private readonly Label checksHeading;
    private readonly FlowLayoutPanel inputRow = Flow(), gapRow = Flow();
    private readonly TableLayoutPanel work = Column(), editorPanel = Column();
    private readonly CheckBox music, effects;
    private RunResult? lastResult;
    private string observedScene = "", observedSource = "", observedPrediction = "";
    private bool freshReading, assisted, running, loading, showReplay;
    private int masteryStreak, runId;
    private Rectangle windowBounds;
    private float layoutScale = 1;
    private readonly Color ink = Color.FromArgb(223, 220, 202), muted = Color.FromArgb(166, 171, 157), panel = Color.FromArgb(31, 43, 43), field = Color.FromArgb(18, 28, 29), accent = Color.FromArgb(204, 176, 111);

    public RadioDesk()
    {
        state = RadioState.Load();
        tutor = new FieldDeskPanel(Context, RecordHelp, () => { state.QuietMode = !state.QuietMode; SaveProgress(); });
        audio = new RadioAudio(state.SoundMuted, state.MusicMuted);
        Text = "Kestrel Station — The Receiver";
        BackColor = Color.FromArgb(13, 22, 24);
        ForeColor = ink;
        Font = new Font("Segoe UI", 10F);
        AutoScaleMode = AutoScaleMode.None;
        MinimumSize = new Size(650, 500);
        StartPosition = FormStartPosition.Manual;
        KeyPreview = true;
        var display = Screen.FromPoint(Cursor.Position);
        windowBounds = DeskViewport.WindowBounds(display, DeviceDpi);
        FormBorderStyle = FormBorderStyle.None;
        Bounds = display.Bounds;

        FieldTheme.UseDarkTitleBar(this);
        string[] artNames = ["quiet.png", "contact-lamp.png", "operator-native.png", "archive-drum.png"];
        for (int i = 0; i < scenes.Length; i++)
        {
            string path = Path.Combine(AppContext.BaseDirectory, "art", artNames[i]);
            if (File.Exists(path)) { using var image = Image.FromFile(path); scenes[i] = new Bitmap(image); }
        }
        scene.Dock = DockStyle.Fill;
        scene.BackColor = field;
        scene.AccessibleName = "Kestrel station scene";
        Controls.Add(scene);

        var mast = Column();
        mast.BackColor = Color.Transparent;
        mast.Dock = DockStyle.None;
        var chapter = Heading("CHAPTER 01 / THE RECEIVER");
        var title = new Label { Text = "Kestrel Station", Font = new Font("Georgia", 24F), AutoSize = true, ForeColor = ink, Margin = Padding.Empty };
        Add(mast, chapter);
        Add(mast, title);
        scene.Controls.Add(mast);

        var utility = Flow();
        utility.Dock = DockStyle.None;
        utility.AutoSize = false;
        scene.Controls.Add(utility);
        var notebookButton = new DeskNavigationButton();
        ConfigureButton(notebookButton, "Notebook");
        notebookButton.Click += (_, _) => BeginInvoke(() => OpenNotebook(null));
        var logToggle = new DeskNavigationButton();
        ConfigureButton(logToggle, "Station log");
        var windowToggle = new DeskNavigationButton();
        ConfigureButton(windowToggle, "Windowed");
        ConfigureButton(save, "Save & leave");
        save.Click += (_, _) => Close();

        var map = new DeskNavigationButton();

        ConfigureButton(lab, "Relay lab");
        ConfigureButton(map, "Skill map");
        ConfigureButton(monitor, "Relay Monitor");
        lab.Click += (_, _) => OpenRelay(this);
        monitor.Click += (_, _) => OpenRelay(this);
        map.Click += (_, _) => OpenSkills(this);
        utility.Controls.AddRange([lab, map, logToggle, notebookButton, windowToggle, save]);
        var navigationHint = FieldTheme.CreateNavigationHint(scene, utility);
        FieldTheme.DescribeControl(navigationHint, notebookButton, "Read your evidence and Python lessons.");
        FieldTheme.DescribeControl(navigationHint, logToggle, "Read the station record and past transmissions, or adjust audio.");
        FieldTheme.DescribeControl(navigationHint, windowToggle, "Switch display modes. F11 also switches.");
        FieldTheme.DescribeControl(navigationHint, save, "Save your draft and progress before closing.");

        bool hasWindowBounds = false;
        void ToggleWindow()
        {
            navigationHint.Hide();
            var monitor = Screen.FromControl(this);
            bool enter = FormBorderStyle != FormBorderStyle.None;
            if (enter)
            {
                hasWindowBounds = true;
                windowBounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                MaximizedBounds = monitor.Bounds;
            }
            else
            {
                MaximizedBounds = Rectangle.Empty;
                if (!hasWindowBounds) windowBounds = DeskViewport.WindowBounds(monitor, DeviceDpi);
            }
            FieldTheme.SetWindowMode(this, enter, monitor.Bounds, windowBounds);
            windowToggle.Text = enter ? "Windowed" : "Full screen";
        }
        windowToggle.Click += (_, _) => ToggleWindow();

        var split = new TableLayoutPanel { ColumnCount = 2, RowCount = 1, BackColor = panel, Padding = new Padding(12, 6, 12, 6) };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var brief = Column();
        brief.Padding = new Padding(8, 3, 12, 3);
        var left = Scroller(brief);
        var right = Column();
        right.Dock = DockStyle.Fill;
        right.AutoSize = false;
        right.Padding = new Padding(10, 0, 0, 0);
        right.RowCount = 2;
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 1));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 1));
        rightScroll = Scroller(work);
        right.Controls.Add(rightScroll, 0, 0);
        right.Controls.Add(tutor, 0, 1);
        split.Controls.Add(left, 0, 0);
        split.Controls.Add(right, 1, 0);
        scene.Controls.Add(split);

        Add(brief, Heading("MISSION BRIEF"));
        ConfigureLabel(objective, ink);
        objective.Font = new Font("Georgia", 17F, FontStyle.Bold);
        Add(brief, objective);
        ConfigureLabel(instruction, ink);
        Add(brief, instruction);
        ConfigureText(gapBox, false, 26);
        gapBox.Multiline = false;
        gapBox.Width = 126;
        gapBox.PlaceholderText = "Gap in years";
        gapBox.AccessibleName = "Gap in years";
        ConfigureButton(checkGap, "Check gap");
        ConfigureButton(skipGap, "Skip to incoming signals");
        checkGap.Click += (_, _) => CheckGap();
        gapBox.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; CheckGap(); } };
        skipGap.Click += (_, _) => { state.SkipDateGap(); FinishGap(); };
        gapRow.Controls.AddRange([gapBox, checkGap, skipGap]);
        Add(brief, gapRow);
        ConfigureLabel(gapFeedback, accent);
        gapFeedback.AccessibleName = "Date gap feedback";
        Add(brief, gapFeedback);

        monitorHeading = Heading("Auxiliary Relay Panel");
        Add(brief, monitorHeading);
        Add(brief, monitor);
        ConfigureLabel(monitorLine, accent);
        monitorLine.Text = "ONLINE · Ridge copper interlock: manual bypass open";
        Add(brief, monitorLine);
        Add(brief, Heading("INSPECT THE DESK"));
        var items = Flow();
        for (int i = 0; i < RadioState.DeskItems.Length; i++)
        {
            int item = i;
            var button = new Button();
            ConfigureButton(button, (state.WasInspected(i) ? "✓ " : "") + RadioState.DeskItems[i]);
            button.Click += (_, _) =>
            {
                clue.Text = state.Inspect(item);
                button.Text = "✓ " + RadioState.DeskItems[item];
                InvalidateTutor();
                SaveProgress();
            };
            items.Controls.Add(button);
        }
        Add(brief, items);
        ConfigureLabel(clue, accent);
        clue.Dock = DockStyle.Top;
        clue.Padding = new Padding(7, 5, 7, 5);
        clue.BackColor = field;
        clue.TextChanged += (_, _) => clue.Visible = clue.Text.Length != 0;
        clue.Visible = false;
        clue.AccessibleName = "Inspected desk evidence";
        clue.Text = "";
        Add(brief, clue);
        checksHeading = Heading("LIVE TEST CHECKS");
        Add(brief, checksHeading);
        ConfigureLabel(checks, ink);
        checks.AccessibleName = "Live test checks";
        Add(brief, checks);

        ConfigureButton(leftChoice, "Talk to the operator", true);
        ConfigureButton(rightChoice, "Retrieve the archive", true);
        foreach (var choice in new[] { leftChoice, rightChoice })
        {
            choice.Dock = DockStyle.Top;
            choice.TextAlign = ContentAlignment.MiddleLeft;
            Add(brief, choice);
        }
        leftChoice.Click += (_, _) => TakeChoice(true);
        rightChoice.Click += (_, _) => TakeChoice(false);
        ConfigureButton(clarify, "Send request for the current log date", true);
        clarify.Click += (_, _) => ConfirmDate();
        Add(brief, clarify);
        ConfigureButton(nextCase, "Enter the records room", true);
        nextCase.Click += (_, _) => BeginInvoke(OpenSeason);
        Add(brief, nextCase);
        var exports = Flow();
        ConfigureButton(export, "Save radio tool (.py)");
        export.Click += (_, _) => ExportTool();
        ConfigureButton(editReplay, "Edit and replay");
        editReplay.Click += (_, _) => { showReplay = !showReplay; RefreshScene(); if (showReplay) editor.Focus(); };
        exports.Controls.AddRange([export, editReplay]);
        Add(brief, exports);
        ConfigureLabel(checkpointStatus, accent);
        Add(brief, checkpointStatus);
        Wrap(brief, monitorLine, objective, instruction, clue, checks, checkpointStatus, gapFeedback);

        var editorHeader = Flow();
        Add(editorPanel, editorHeader);
        editorHeader.Controls.Add(Heading("PYTHON EDITOR"));
        var keys = new Label { Text = "Ctrl+Enter run · Tab leave editor · Ctrl+I indent", AutoSize = true };
        ConfigureLabel(keys, muted);
        editorHeader.Controls.Add(keys);
        ConfigureText(editor, false, 70);
        editor.ScrollBars = ScrollBars.Vertical;
        FieldTheme.UseDarkScrollBar(editor);
        editor.AcceptsTab = false;
        editor.AccessibleName = "Python editor";
        editor.Font = new Font("Consolas", 11F);
        editor.TextChanged += (_, _) =>
        {
            if (loading) return;
            bool wasConfirming = state.CanClarifyDate;
            state.Draft = editor.Text;
            InvalidateTutor();
            if (wasConfirming && !state.CanClarifyDate) RefreshScene();
        };
        Add(editorPanel, editor);
        ConfigureText(prediction, false, 25);
        prediction.Multiline = false;
        prediction.PlaceholderText = "Predict what Python will send (optional)";
        prediction.AccessibleName = prediction.PlaceholderText;
        prediction.TextChanged += (_, _) => InvalidateTutor();
        Add(editorPanel, prediction);
        Add(work, editorPanel);

        var actions = Flow();
        ConfigureButton(run, "Run", true);
        ConfigureButton(stop, "Stop");
        ConfigureButton(restore, "Restore");
        ConfigureButton(continueButton, "Continue", true);
        run.Click += async (_, _) => await RunCode();
        stop.Click += (_, _) => runner.Stop();
        restore.Click += (_, _) => { ResetRun(); SetEditor(state.ExerciseStarter); RefreshScene(); editor.Focus(); };
        continueButton.Click += (_, _) => Continue();
        actions.Controls.AddRange([run, stop, restore, continueButton]);
        Add(editorPanel, actions);

        var py = Column();
        Add(py, Heading("PYTHON OUTPUT"));
        ConfigureText(output, true, 55);
        output.ScrollBars = ScrollBars.Vertical;
        FieldTheme.UseDarkScrollBar(output);
        output.AccessibleName = "Python output";
        Add(py, output);
        Add(brief, Heading("RECEIVER REPLY"));
        ConfigureText(reply, true, 85);
        reply.ScrollBars = ScrollBars.Vertical;
        FieldTheme.UseDarkScrollBar(reply);
        reply.AccessibleName = "Receiver reply";
        Add(brief, reply);

        ConfigureText(input, false, 25);
        input.Multiline = false;
        input.Width = 230;
        input.AccessibleName = "Program input";
        input.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { SendInput(); e.SuppressKeyPress = true; } };
        var send = new Button();
        ConfigureButton(send, "Send input");
        send.Click += (_, _) => SendInput();
        inputRow.Controls.AddRange([input, send]);
        Add(work, inputRow);
        ConfigureLabel(status, accent);
        status.Dock = DockStyle.Top;
        status.AccessibleName = "Receiver status";
        status.TextChanged += (_, _) => status.Visible = status.Text.Length > 0;
        status.Visible = false;
        Add(work, py);
        Add(work, status);
        ConfigureButton(details, "Show Python traceback");
        details.Click += (_, _) =>
        {
            diagnostic.Visible = !diagnostic.Visible;
            details.Text = diagnostic.Visible ? "Hide Python traceback" : "Show Python traceback";
            if (diagnostic.Visible) rightScroll.ScrollControlIntoView(diagnostic);
        };
        Add(work, details);
        ConfigureText(diagnostic, true, 90);
        diagnostic.ScrollBars = ScrollBars.Vertical;
        FieldTheme.UseDarkScrollBar(diagnostic);
        diagnostic.AccessibleName = "Python traceback";
        Add(work, diagnostic);
        void MeasureStatus()
        {
            int width = Math.Max(60, work.ClientSize.Width - work.Padding.Horizontal - status.Margin.Horizontal);
            status.MaximumSize = new Size(width, 0);
            status.MinimumSize = new Size(0, TextRenderer.MeasureText(status.Text, status.Font, new Size(width, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + status.Padding.Vertical + 2);
        }
        work.SizeChanged += (_, _) => MeasureStatus();
        status.FontChanged += (_, _) => MeasureStatus();
        status.TextChanged += (_, _) => MeasureStatus();

        var log = Column();
        log.Padding = new Padding(12);
        var drawer = new Panel();
        drawer.Controls.Add(Scroller(log));
        drawer.Dock = DockStyle.None;
        drawer.BackColor = panel;
        drawer.BorderStyle = BorderStyle.FixedSingle;
        drawer.Visible = false;
        drawer.AccessibleName = "Station log drawer";
        scene.Controls.Add(drawer);
        drawer.BringToFront();
        var closeLog = new Button();
        ConfigureButton(closeLog, "Close station log");
        Add(log, Heading("STATION RECORD"));
        Add(log, closeLog);
        var sections = Enumerable.Range(0, 4).Select(i =>
        {
            var title = Heading("");
            var body = new Label { UseMnemonic = false };
            ConfigureLabel(body, ink);
            Add(log, title);
            Add(log, body);
            Wrap(log, title, body);
            var placeholder = new Label { UseMnemonic = false };
            if (i == 1)
            {
                ConfigureLabel(placeholder, muted);
                Add(log, placeholder);
                Wrap(log, placeholder);
            }
            else placeholder.Dispose();
            return (title, body, placeholder);
        }).ToArray();
        void ToggleLog()
        {
            drawer.Visible = !drawer.Visible;
            if (drawer.Visible)
            {
                var records = state.StationSections();
                for (int i = 0; i < records.Length; i++)
                {
                    var (title, body) = records[i];
                    sections[i].title.Text = title;
                    if (i == 1)
                    {
                        var lines = body.Split("\r\n");
                        sections[i].placeholder.Text = string.Join("\r\n", lines.Where(s => s == RadioState.OfflineSlot));
                        sections[i].placeholder.Visible = sections[i].placeholder.Text.Length != 0;
                        body = string.Join("\r\n", lines.Where(s => s != RadioState.OfflineSlot));
                    }
                    sections[i].body.Text = body.Length > 0 ? body : i == 0 ? "No inspections recorded yet." : "No clues recorded yet.";
                    sections[i].body.ForeColor = body.Length == 0 ? muted : ink;
                }
                drawer.BringToFront();
                closeLog.Focus();
            }
            else logToggle.Focus();
        }
        closeLog.Click += (_, _) => ToggleLog();
        logToggle.Click += (_, _) => ToggleLog();
        var sound = Flow();
        effects = new CheckBox { Text = "Sound effects", AutoSize = true, Checked = !state.SoundMuted };
        music = new CheckBox { Text = "Music", AutoSize = true, Checked = !state.MusicMuted };
        effects.CheckedChanged += (_, _) => { state.SoundMuted = !effects.Checked; audio.SetMuted(state.SoundMuted); };
        music.CheckedChanged += (_, _) => { state.MusicMuted = !music.Checked; audio.SetMusicMuted(state.MusicMuted); };
        sound.Controls.AddRange([Heading("AUDIO"), effects, music]);
        sound.Dock = DockStyle.Bottom;
        drawer.Controls.Add(sound);
        Add(log, Heading("TRANSMISSIONS"));
        ConfigureText(transcript, true, 156);
        transcript.ScrollBars = ScrollBars.Vertical;
        FieldTheme.UseDarkScrollBar(transcript);
        transcript.AccessibleName = "Past transmissions";
        Add(log, transcript);

        bool fitting = false;
        var fonts = new Dictionary<(string Family, int Size, FontStyle Style), Font>();
        Disposed += (_, _) => { foreach (var face in fonts.Values) face.Dispose(); };
        void FitRightPane()
        {
            if (fitting || right.ClientSize.Height < 1) return;
            fitting = true;
            try
            {
                int tutorHeight = tutor.Fit(layoutScale, right.ClientSize.Width - right.Padding.Horizontal,
                    Font, editor.Font, (Font)checksHeading.Font);
                right.RowStyles[1].Height = Math.Min(tutorHeight, right.ClientSize.Height / 2);
                right.RowStyles[0].Height = Math.Max(1, right.ClientSize.Height - (int)right.RowStyles[1].Height);
            }
            finally { fitting = false; }
        }
        tutor.ResponseChanged += FitRightPane;
        var headings = Labels(scene).Where(label => label.Font.FontFamily.Name == "Consolas").ToArray();
        static IEnumerable<Label> Labels(Control control)
        {
            if (control is Label label) yield return label;
            foreach (Control child in control.Controls)
                foreach (var nested in Labels(child)) yield return nested;
        }

        void Arrange()
        {
            int w = scene.ClientSize.Width, h = scene.ClientSize.Height;
            if (w <= 0 || h <= 0) return;
            float dpi = DeviceDpi / 96f;
            bool compact = DeskViewport.Compact(w, h, dpi);
            layoutScale = DeskViewport.Scale(w, h, dpi);
            int U(int v) => (int)Math.Round(v * layoutScale);
            Font Face(string family, int size, FontStyle style = FontStyle.Regular)
            {
                var key = (family, U(size), style);
                if (!fonts.TryGetValue(key, out var face))
                    fonts[key] = face = new Font(family, key.Item2, style, GraphicsUnit.Pixel);
                return face;
            }
            Font = Face("Segoe UI", 15);
            editor.Font = Face("Consolas", 16);
            output.Font = diagnostic.Font = Face("Consolas", 15);
            title.Font = Face("Georgia", 32);
            objective.Font = Face("Georgia", 23, FontStyle.Bold);
            foreach (var heading in headings) heading.Font = Face("Consolas", 14, FontStyle.Bold);
            int inset = U(14);
            mast.Location = new Point(inset, U(3));
            int toolbarWidth = utility.Controls.Cast<Control>().Sum(control => control.PreferredSize.Width + control.Margin.Horizontal);
            int toolbarTop = mast.Width + toolbarWidth + 3 * inset <= w ? U(9) : mast.Bottom;
            int toolbarX = Math.Max(inset, w - inset - toolbarWidth);
            int toolbarHeight = utility.GetPreferredSize(new Size(w - toolbarX, 0)).Height;
            utility.SetBounds(toolbarX, toolbarTop, w - toolbarX, toolbarHeight);
            int headerBottom = Math.Max(mast.Bottom, utility.Bottom) + U(2);
            int top = Math.Max(headerBottom + U(35), (int)(h * (compact ? .22 : .37)));
            split.Padding = new Padding(U(10), U(5), U(10), U(5));
            split.SetBounds(0, top, w, Math.Max(0, h - top));
            editor.Height = editor.Font.Height * (compact ? 6 : 8) + U(5);
            output.Height = U(compact ? 50 : 70);
            reply.Height = U(compact ? 92 : 148);
            FitRightPane();
            scene.Horizon = top;
            scene.ArtTop = headerBottom;
            int drawerTop = toolbarTop + toolbarHeight + U(3);
            drawer.SetBounds(Math.Max(inset, w - U(460) - inset), drawerTop,
                Math.Min(w - 2 * inset, U(460)), Math.Max(1, Math.Min(U(320), h - drawerTop - inset)));
            scene.Invalidate();
        }
        scene.SizeChanged += (_, _) => Arrange();
        DpiChanged += (_, _) => BeginInvoke(Arrange);
        windowToggle.TextChanged += (_, _) => Arrange();
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape && drawer.Visible) { ToggleLog(); e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.F11) { ToggleWindow(); e.SuppressKeyPress = true; }
        };
        FormClosing += OnClosing;
        SetEditor(state.Draft);
        ResetRun();
        reply.Text = state.LatestRadioReply;
        UpdateTranscript();
        RefreshScene();
        Shown += async (_, _) =>
        {
            Arrange();
            windowToggle.Text = FormBorderStyle == FormBorderStyle.None ? "Windowed" : "Full screen";
            if (AtCheckpoint) nextCase.Focus();
            else if (state.DateGapPending) gapBox.Focus();
            else if (ChoicePending) leftChoice.Focus();
            else editor.Focus();
            await LocalTutor.WarmUpAsync(closing.Token);
            if (!IsDisposed && !closing.IsCancellationRequested && state.Stage == 0)
                _ = Coach(1, unsolicited: true);
        };
    }

    private bool AtCheckpoint => state.Stage == 3 && state.RouteStep == 3;
    private bool ChoicePending => state.Stage == 3 && !state.DateGapPending && state.RouteStep is 0 or 2;
    private string ChecksScene => state.Stage == 1 ? "radio.contact" : state.SceneKey;

    private void SetEditor(string source)
    {
        loading = true;
        editor.Text = source.ReplaceLineEndings(Environment.NewLine);
        state.Draft = editor.Text;
        editor.Select(editor.TextLength, 0);
        loading = false;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.Enter) && run.Visible && run.Enabled)
        {
            _ = RunCode();
            return true;
        }
        if (editor.Focused && !editor.ReadOnly)
        {
            if (keyData == (Keys.Control | Keys.I))
            {
                editor.SelectedText = "    ";
                return true;
            }
            if (keyData == Keys.Escape && run.Visible)
            {
                run.Focus();
                return true;
            }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private static void DescribeChoice(Button button, string action, string cost)
    {
        button.Text = action + Environment.NewLine + cost;
        button.AccessibleName = action;
        button.AccessibleDescription = cost;
    }

    private void RefreshScene()
    {
        monitor.Text = state.RelayMonitorUnlocked ? "✓ Relay Monitor Online" : "Relay Monitor · Offline — Open Relay Diagnostics";
        monitorLine.Visible = state.Stage >= 1 && state.RelayMonitorUnlocked;
        monitorHeading.Visible = monitor.Visible = lab.Visible = state.Stage >= 1;
        scene.Image = scenes[state.Route == "operator" ? 2 : state.Route == "archive" ? 3 : state.Stage >= 1 ? 1 : 0];
        scene.RouteArt = state.Route.Length != 0;
        (objective.Text, instruction.Text) = state.SceneKey switch
        {
            "radio.contact" => ("Establish contact", "A needle trembles against its stop. Inspect the desk to learn what’s on the channel, then send a hail of your own."),
            "radio.continue" => ("Contact established", "Continue when you’re ready to date the transmission."),
            "radio.date" => ("Date the transmission", "Identify yourself and ask for the station’s current log date."),
            "radio.discrepancy" => ("Interpret the discrepancy",
                "Brass plate: CLOSED 2011     ·     Station reply: 14 November 1998\nHow many years separate the two records? Enter the gap, calculate it in Python, or listen to the incoming signals."),
            "radio.choice" => ("Choose an incoming signal", "The switch can follow one lead. Decide which signal to open."),
            "radio.route.operator" => ("Read the operator circuit", "Ask Iris one question about her location or the other voice."),
            "radio.route.archive" => ("Read one archive page", "Request either the maintenance record or the final sign-off."),
            _ when AtCheckpoint && (state.SeasonDraftInitialized || state.SeasonStep > 0) => state.SeasonResume,
            _ when AtCheckpoint => ("Follow the incident slip", state.RoutePrompt),
            _ => ("Decide what to do with the reading", "Use the latest reading to weigh the two consequences.")
        };
        if (ChoicePending)
        {
            if (state.RouteStep == 0)
            {
                DescribeChoice(leftChoice, "Talk to the operator", "The archive page rolls past.");
                DescribeChoice(rightChoice, "Retrieve the archive", "The operator’s call drops.");
            }
            else if (state.Route == "operator")
            {
                DescribeChoice(leftChoice, state.FirstDecisionLabel, "Dispatch hears both voices.");
                DescribeChoice(rightChoice, state.SecondDecisionLabel, "The valley log misses Iris’s voice.");
            }
            else
            {
                DescribeChoice(leftChoice, state.FirstDecisionLabel, "The copy includes three home addresses.");
                DescribeChoice(rightChoice, state.SecondDecisionLabel, "Only the custodian can open the packet.");
            }
        }
        leftChoice.Visible = rightChoice.Visible = ChoicePending;
        leftChoice.Enabled = rightChoice.Enabled = !running;
        nextCase.Visible = export.Visible = AtCheckpoint;
        nextCase.Text = state.SeasonStep >= 8 ? "Open completed casebook"
            : state.SeasonDraftInitialized || state.SeasonStep > 0 ? "Resume investigation" : "Enter the records room";
        editReplay.Visible = AtCheckpoint && state.SeasonStep == 0;
        editReplay.Text = showReplay ? "Hide editor" : "Edit and replay";
        bool showEditor = !ChoicePending && (!AtCheckpoint || showReplay);
        editorPanel.Visible = showEditor;
        continueButton.Visible = state.Stage == 1;
        continueButton.Enabled = !running;
        stop.Visible = stop.Enabled = running;
        run.Enabled = !running;
        restore.Enabled = !running;
        SetButtonEmphasis(run, state.Stage != 1);
        editor.ReadOnly = running;
        prediction.ReadOnly = running;
        inputRow.Visible = running;
        gapRow.Visible = state.DateGapPending;
        gapRow.Enabled = !running;
        gapFeedback.Visible = state.DateGapPending && gapFeedback.Text.Length > 0;
        clarify.Visible = !running && state.CanClarifyDate;
        string displayScene = ChoicePending && (observedScene.StartsWith("radio.route.", StringComparison.Ordinal)
            || observedScene == "radio.discrepancy") ? observedScene : ChecksScene;
        var currentChecks = RadioState.Checks(displayScene, observedScene == displayScene ? lastResult : null, freshReading);
        checks.Text = FormatChecks(currentChecks);
        checksHeading.Visible = checks.Visible = currentChecks.Length > 0 && (state.DifficultyMode != "Medium" || lastResult != null);
        tutor.Sync();
    }

    private static string FormatChecks((string Key, string Label, bool? Passed)[] rows) =>
        string.Join(Environment.NewLine, rows.Select(row =>
            (row.Passed switch { true => "[✓] ", false => "[✗] ", _ => "[ ] " }) + row.Label));

    private async Task RunCode()
    {
        if (running || !editor.Visible) return;
        InvalidateTutor();
        string source = editor.Text, sentPrediction = prediction.Text.Trim(), before = state.SceneKey;
        int previousStage = state.Stage, previousStep = state.RouteStep;
        string? banner = null, failureHint = null, verdict = null;
        ResetRun();
        status.Text = "Running…";
        running = true;
        int thisRun = ++runId;
        RefreshScene();
        try
        {
            if (sentPrediction.Length > 0) output.Text = PredictionPrefix(sentPrediction);
            RunResult result = await runner.RunAsync(source, chunk =>
            {
                if (!IsDisposed && IsHandleCreated) try
                {
                    BeginInvoke(() => { if (!IsDisposed && running && thisRun == runId) output.AppendText(chunk); });
                }
                catch (InvalidOperationException) { }
            });
            if (IsDisposed || closing.IsCancellationRequested) return;
            ++runId;
            string actual = result.Output.TrimEnd('\r', '\n').ReplaceLineEndings(Environment.NewLine);
            output.Text = sentPrediction.Length > 0 ? PredictionPrefix(sentPrediction) + (actual.Length > 0 ? actual : "(no output)")
                : actual.Length > 0 ? actual : "(no output)";
            output.Select(0, 0);
            output.ScrollToCaret();

            if (result.Success && !string.IsNullOrWhiteSpace(result.Output)) audio.Transmit();
            string feedback = state.Apply(source, result);
            bool advanced = previousStage != state.Stage || previousStep != state.RouteStep || before != state.SceneKey;
            if (before is "radio.contact" or "radio.date" or "radio.discrepancy" or "radio.route.operator" or "radio.route.archive" && !result.Stopped)
            {
                if (advanced)
                    banner = $"✓ Correct · Streak: {state.RecordExercisePass(before, !assisted).NewStreak}";
                else if (!state.CanClarifyDate)
                {
                    var kind = result.Success ? GradeOutcomeKind.RequirementNotMet :
                        result.Error.Contains("radio_script.py") ? GradeOutcomeKind.PythonError : GradeOutcomeKind.CheckerFailure;
                    state.RecordExerciseFailure(before, kind);
                    if (kind == GradeOutcomeKind.PythonError)
                    {
                        var exception = Regex.Match(result.Error, @"(?m)^(\w+(?:Error|Exception)):\s*([^\r\n]*)", RegexOptions.RightToLeft);
                        var frame = Regex.Match(result.Error, @"File ""radio_script.py"", line (\d+)", RegexOptions.RightToLeft);
                        var grade = new GradeOutcome(kind, ExplainPythonError(result.Error), [],
                            exception.Groups[1].Value, Regex.Replace(exception.Groups[2].Value.Trim(), @"\s+", " "),
                            int.TryParse(frame.Groups[1].Value, out int n) ? n : null);
                        (verdict, failureHint) = exception.Success ? StationGrader.DisplayFailure(grade) : ("Python stopped.", grade.PlainEnglishNudge);
                    }
                    else
                    {
                        verdict = kind == GradeOutcomeKind.CheckerFailure ? StationGrader.Incomplete : "✗ Check the transmission";
                        failureHint = kind == GradeOutcomeKind.CheckerFailure ? StationGrader.CheckerCoaching : feedback;
                    }
                }
            }
            lastResult = result;
            observedScene = previousStage == 1 ? "radio.contact" : before;
            observedSource = source;
            observedPrediction = sentPrediction;
            freshReading = advanced;
            if (advanced)
            {
                if (assisted) masteryStreak = 0;
                else masteryStreak++;
                assisted = false;
                if (state.Stage == 1) audio.Reply();
                else audio.Discovery();
            }
            else if (!result.Stopped && RadioState.Checks(observedScene, result).Any(row => row.Passed == false))
            {
                masteryStreak = 0;
            }
            if (!result.Success && !result.Stopped)
            {
                status.Text = verdict ?? ExplainPythonError(result.Error);
                var frame = Regex.Match(result.Error, @"File ""radio_script.py"", line (\d+)", RegexOptions.RightToLeft);
                if (int.TryParse(frame.Groups[1].Value, out int line)) RelayDesk.Highlight(editor, line);
                diagnostic.Text = result.Error.TrimEnd().ReplaceLineEndings(Environment.NewLine);
                details.Visible = diagnostic.TextLength > 0;
                reply.Text = state.LatestRadioReply;
            }
            else if (result.Stopped) status.Text = feedback;
            else
            {
                status.Text = advanced || state.Stage == 1 ? "" : verdict ?? feedback;
                reply.Text = state.Stage == 0 && result.Output.Trim().Equals(RadioState.BufferedHail, StringComparison.OrdinalIgnoreCase)
                    ? RadioState.EchoReply : state.LatestRadioReply;
                if (before == "radio.discrepancy" && !advanced)
                {
                    gapFeedback.Text = verdict ?? feedback;
                    gapFeedback.Visible = true;
                    status.Text = "";
                }
            }
            UpdateTranscript();
            SaveProgress();
        }
        catch (Exception ex) { status.Text = "Could not run the transmission. " + ex.Message; }
        finally
        {
            running = false;
            if (!IsDisposed && !closing.IsCancellationRequested)
            {
                RefreshScene();
                if (ChoicePending) leftChoice.Focus();
                else if (state.DateGapPending && before != state.SceneKey) gapBox.Focus();
                else if (state.Stage == 1) continueButton.Focus();
                else editor.Focus();
                if (lastResult is { Success: false, Stopped: false } && status.Text.Length > 0)
                {
                    rightScroll.ScrollControlIntoView(details.Visible ? details : status);
                    rightScroll.ScrollControlIntoView(status);
                }
            }
        }
        if (banner != null) tutor.ShowSuccessBanner(banner);
        else if (failureHint != null) await tutor.ShowFirstFailureAsync(failureHint);
        else if (lastResult is { Stopped: false } && !closing.IsCancellationRequested)
            _ = Coach(1, unsolicited: true);
    }

    private static string PredictionPrefix(string value) =>
        "Your prediction: " + value + Environment.NewLine + "Actual output: ";

    private void ResetRun()
    {
        lastResult = null;
        observedScene = observedSource = observedPrediction = "";
        freshReading = false;
        output.Clear();
        diagnostic.Clear();
        diagnostic.Visible = details.Visible = false;
        details.Text = "Show Python traceback";
        status.Text = "";
    }

    private DirectorContext Context(int tier, int ticket)
    {
        bool matches = observedScene == state.SceneKey && editor.Text == observedSource;
        var rows = RadioState.Checks(state.SceneKey, matches ? lastResult : null, matches && freshReading);
        return new DirectorContext(state.SceneKey, ticket, state.OpeningEvidence, editor.Text,
            matches ? lastResult?.Output ?? "" : "", matches && lastResult is { Success: false, Stopped: false } ? lastResult.Error : "",
            FormatChecks(rows), rows.Where(row => row.Passed == false).Select(row => row.Key).ToArray(),
            matches ? observedPrediction : prediction.Text.Trim(), tier, masteryStreak, state.QuietMode, Math.Min(2, state.Stage), DifficultyMode: state.DifficultyMode,
            UnlockedSkills: FieldNotebook.UnlockedSkillTitles(state));
    }

    private Task Coach(int tier, bool unsolicited = false) => tutor.CoachAsync(tier, unsolicited);

    private void RecordHelp(int tier)
    {
        state.MarkHelp(state.SceneKey);
        assisted = true;
        masteryStreak = 0;
        state.HelpLevel = tier;
        state.RecordNudge("radio");
        SaveProgress();
    }

    private void InvalidateTutor() => tutor.InvalidateTurn();

    private void CheckGap()
    {
        if (running || !state.DateGapPending) return;
        if (state.CheckDateGap(gapBox.Text))
        {
            observedScene = "radio.discrepancy";
            lastResult = new(gapBox.Text, "", true, false);
            freshReading = true;
            state.RecordExercisePass("radio.discrepancy", !assisted);
            FinishGap();
            tutor.ShowSuccessBanner($"✓ Correct · Streak: {state.CurrentStreak}");
        }
        else
        {
            state.RecordExerciseFailure("radio.discrepancy", GradeOutcomeKind.RequirementNotMet);
            SaveProgress();
            checks.Text = "[✗] Finds the difference between the two years";
            gapFeedback.Text = "Compare the later year with the earlier one.";
            gapFeedback.Visible = true;
            _ = tutor.ShowFirstFailureAsync(gapFeedback.Text);
        }
    }

    private void FinishGap()
    {
        InvalidateTutor();
        status.Text = "";
        audio.Discovery();
        reply.Text = state.LatestRadioReply;
        UpdateTranscript();
        SaveProgress();
        RefreshScene();
        leftChoice.Focus();
        _ = Coach(1, unsolicited: true);
    }

    private void TakeChoice(bool first)
    {
        if (running || !ChoicePending) return;
        InvalidateTutor();
        ResetRun();
        if (state.RouteStep == 0)
        {
            clue.Text = "";
            state.ChooseRoute(first ? "operator" : "archive");
            prediction.Clear();
            SetEditor(state.Draft);
            reply.Text = state.Route == "operator" ? "Iris: Can somebody stay with me? I’ve got time for one answer." : "The archive drum catches. One page is turning toward the slot.";
        }
        else
        {
            reply.Text = state.FinishRoute(first);
            showReplay = false;
            audio.Discovery();
        }
        UpdateTranscript();
        SaveProgress();
        RefreshScene();
        if (AtCheckpoint) nextCase.Focus();
        else editor.Focus();
        _ = Coach(1, unsolicited: true);
    }

    private void UpdateTranscript()
    {
        transcript.Text = state.Transcript.Length == 0 ? "No transmissions logged." : state.Transcript.ReplaceLineEndings(Environment.NewLine);
        transcript.Select(transcript.TextLength, 0);
        transcript.ScrollToCaret();
    }

    private void ConfirmDate()
    {
        if (running || !state.CanClarifyDate) return;
        InvalidateTutor();
        reply.Text = state.ConfirmDateQuestion();
        state.RecordExercisePass("radio.date", !assisted);
        audio.Discovery();
        UpdateTranscript();
        status.Text = "";
        SaveProgress();
        RefreshScene();
        gapBox.Focus();
        tutor.ShowSuccessBanner($"✓ Correct · Streak: {state.CurrentStreak}");
    }

    private void SendInput()
    {
        if (!running) return;
        runner.SendInput(input.Text);
        input.Clear();
    }

    private void Continue()
    {
        InvalidateTutor();
        state.Continue();
        ResetRun();
        prediction.Clear();
        SetEditor(state.Draft);
        SaveProgress();
        RefreshScene();
        editor.Focus();
        _ = Coach(1, unsolicited: true);
    }

    private void OnClosing(object? sender, FormClosingEventArgs e)
    {
        try { state.Draft = editor.Text; state.Save(); }
        catch (Exception ex)
        {
            var choice = MessageBox.Show(this,
                $"Your progress could not be saved to {state.SavePath}:\n{ex.Message}\n\nLeave without saving?",
                "Save failed", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (choice != DialogResult.Yes)
            {
                e.Cancel = true;
                return;
            }
        }
        closing.Cancel();
        InvalidateTutor();
        closing.Dispose();
        runner.Dispose();
        audio.Dispose();
        scene.Image = null;
        foreach (var image in scenes) image?.Dispose();
    }

    private Panel Scroller(Control contents)
    {
        var scroller = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Margin = Padding.Empty, BackColor = panel };
        FieldTheme.UseDarkScrollBar(scroller);
        scroller.Controls.Add(contents);
        return scroller;
    }

    private static TableLayoutPanel Column()
    {
        var column = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top, Margin = Padding.Empty };
        column.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        return column;
    }

    private static void Wrap(Control panel, params Label[] labels)
    {
        void SizeLabels()
        {
            foreach (var label in labels)
                label.MaximumSize = new Size(Math.Max(60, panel.ClientSize.Width - panel.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth - 6), 0);
        }
        panel.SizeChanged += (_, _) => SizeLabels();
        SizeLabels();
    }

    internal static string ExplainPythonError(string error)
    {
        if (string.IsNullOrWhiteSpace(error))
            return "Python stopped without finishing. Check whether your code exits early.";
        var frame = Regex.Match(error, @"(?m)^\s*File ""radio_script\.py"", line (\d+)", RegexOptions.RightToLeft);
        var exception = Regex.Match(error, @"(?m)^(\w+(?:Error|Exception)):\s*([^\r\n]*)", RegexOptions.RightToLeft);
        string message = Regex.Replace(exception.Groups[2].Value.Trim().TrimEnd('.'), @"\s+", " ");
        string fix = exception.Groups[1].Value switch
        {
            "SyntaxError" when message.Contains("unterminated string", StringComparison.OrdinalIgnoreCase) =>
                "Close the message with the same quote mark you used to open it.",
            "SyntaxError" when message.Contains("was never closed", StringComparison.OrdinalIgnoreCase) =>
                "Add the matching closing bracket or parenthesis.",
            "SyntaxError" => "Check that the message is inside quotes and that the parentheses match.",
            "IndentationError" or "TabError" => "Check the spaces at the start of this line and the lines around it.",
            "NameError" when message.Contains("'false' is not defined") => StationGrader.CaseHint("false"),
            "NameError" when message.Contains("'true' is not defined") => StationGrader.CaseHint("true"),
            "NameError" => "Check the name's spelling and make sure it has a value before you use it.",
            "TypeError" => "Check what kind of value the operation expects.",
            "ValueError" => "Check the value passed to the operation.",
            "ZeroDivisionError" => "Change the divisor so it isn't zero.",
            _ => "Open the Python traceback for the details."
        };
        return (frame.Success ? $"Line {frame.Groups[1].Value} · " : "") + exception.Groups[1].Value + ": " + message + (message.EndsWith('?') ? " " : ". ") + fix;
    }

    private void OpenSkills(Form owner)
    {
        if (running) return;
        using var map = new SkillMapDialog(state, source: owner);
        switch (map.ShowDialog(owner))
        {
            case DialogResult.Yes: OpenRelay(owner); break;
            case DialogResult.OK: OpenNotebook(null, true, owner); break;
            case DialogResult.Retry: OpenCaseLab(owner, map.SelectedLab); break;
        }
    }

    private string? OwnerCase(Form owner) => owner switch
    {
        CaseLab lab => lab.LabId,
        SeasonDesk => CaseIds.CaseOf(state.SeasonStep),
        _ => null
    };

    internal void OpenCaseLab(Form owner, string id)
    {
        if (running || !(CaseProgress.LabReached(state, id) || CaseProgress.ExtraUnlocked(state, id))) return;
        using var lab = new CaseLab(state, CaseCurriculum.Lab(id), OpenSkills);
        ShowLab(owner, lab, id);
    }

    private void OpenRelay(Form owner)
    {
        if (running || state.Stage < 1) return;
        using var lab = new RelayDesk(state, () => OpenNotebook(null, true, ActiveForm ?? owner));
        ShowLab(owner, lab, null);
    }

    private void ShowLab(Form owner, Form lab, string? id)
    {
        lab.StartPosition = FormStartPosition.Manual;
        lab.FormBorderStyle = owner.FormBorderStyle;
        lab.Bounds = owner.Bounds;
        audio.SetCase(id);
        try { lab.ShowDialog(owner); }
        finally { audio.SetCase(OwnerCase(owner)); }
        monitor.Text = state.RelayMonitorUnlocked ? "✓ Relay Monitor Online" : "Relay Monitor · Offline — Open Relay Diagnostics";
        monitorLine.Visible = state.RelayMonitorUnlocked;
    }

    private void OpenNotebook(SeasonDesk? owner, bool booleanLesson = false, Form? modalOwner = null)
    {
        if (owner is { IsDisposed: true }) return;
        if (owner?.OwnedForms.OfType<FieldNotebook>().FirstOrDefault() is { } open)
        {
            open.Activate();
            return;
        }

        bool studying = state.SeasonStep > 0 || owner != null;
        int Level() => studying ? state.SeasonStep switch { 0 => 3, 1 or 2 => 4, 3 => 5, 4 or 5 or 6 => 6, _ => 7 }
            : state.RouteStep > 0 ? 2 : state.Stage >= 1 ? 1 : 0;
        string clues = string.Join("\n\n", state.InspectedEvidence.Append(state.NotebookClues));
        string[] Cards() => studying ? [.. state.InspectedEvidence, .. state.CaseCards()] : state.OpeningEvidence;
        var notebook = new FieldNotebook(clues, Level(), state.NotebookNotes, notes => { state.NotebookNotes = notes; state.Save(); }, music.Checked, effects.Checked,
            (musicOn, effectsOn) => { music.Checked = musicOn; effects.Checked = effectsOn; SaveProgress(); }, Cards(),
            !studying && state.Stage >= 3 ? state.LatestRadioReply : "", state);
        if (booleanLesson) notebook.ShowBooleanLesson();
        if (owner == null)
        {
            using (notebook) notebook.ShowDialog(modalOwner ?? this);
            return;
        }

        void RefreshCase() => notebook.UpdateCase(string.Join("\n\n", state.InspectedEvidence.Append(state.NotebookClues)), Level(), Cards());
        owner.CaseChanged += RefreshCase;
        notebook.FormClosed += (_, _) => owner.CaseChanged -= RefreshCase;
        notebook.ShowInTaskbar = false;
        notebook.Show(owner);
    }

    private void OpenSeason()
    {
        if (state.RouteStep != 3) return;

        InvalidateTutor();
        using var season = new SeasonDesk(state, desk => BeginInvoke(() => OpenNotebook(desk)), audio.Discovery, OpenCaseLab, OpenSkills);
        void Music() => audio.SetCase(CaseIds.CaseOf(state.SeasonStep));
        season.CaseChanged += Music;
        season.StartPosition = FormStartPosition.Manual;
        season.FormBorderStyle = FormBorderStyle;
        season.Bounds = Bounds;
        Music();
        try { season.ShowDialog(this); }
        finally { audio.SetCase(null); }
        RefreshScene();
    }

    private void ExportTool()
    {
        using var dialog = new SaveFileDialog { FileName = "two_line_transmission.py", Filter = "Python script (*.py)|*.py", DefaultExt = "py" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            File.WriteAllText(dialog.FileName, state.RadioTool);
            checkpointStatus.Text = "Your working transmission is saved as a Python script.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            checkpointStatus.Text = "Could not save the script. " + ex.Message;
        }
        checkpointStatus.Visible = true;

    }

    private void SaveProgress()
    {
        try { state.Save(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            var feedback = AtCheckpoint ? checkpointStatus : status;
            feedback.Text = "Progress is still open. Saving failed: " + ex.Message;
            feedback.Visible = true;
        }
    }
    private sealed class PixelScene : PictureBox
    {
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal int Horizon { get; set; }
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal int ArtTop { get; set; }
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal bool RouteArt { get; set; }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            if (Image == null || ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
            e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
            int stageHeight = Horizon - ArtTop;
            if (stageHeight <= 0) return;
            e.Graphics.SetClip(new Rectangle(0, ArtTop, ClientSize.Width, stageHeight));
            float scale = Math.Max((float)ClientSize.Width / Image.Width, (float)stageHeight / Image.Height);
            float width = Image.Width * scale, height = Image.Height * scale;
            float cropAnchor = RouteArt ? .48f : stageHeight >= 900 ? .24f : .60f;
            e.Graphics.DrawImage(Image, (ClientSize.Width - width) / 2, ArtTop + (stageHeight - height) * cropAnchor, width, height);
            var shadeBounds = new Rectangle(0, ArtTop, ClientSize.Width, Math.Max(1, stageHeight / 3));
            using var shade = new LinearGradientBrush(shadeBounds,
                Color.FromArgb(168, 12, 22, 26), Color.Transparent, LinearGradientMode.Vertical);
            e.Graphics.FillRectangle(shade, shadeBounds);
        }
    }
    private void ConfigureText(TextBox box, bool readOnly, int height) { box.Multiline = true; box.ReadOnly = readOnly; box.TabStop = true; box.BackColor = field; box.ForeColor = readOnly ? Color.FromArgb(186, 207, 184) : ink; box.BorderStyle = BorderStyle.FixedSingle; box.Height = height; box.Dock = DockStyle.Top; box.Margin = new Padding(0, 2, 0, 4); }
    private void ConfigureLabel(Label label, Color color) { label.AutoSize = true; label.MaximumSize = new Size(900, 0); label.ForeColor = color; label.Margin = new Padding(0, 4, 0, 6); }
    private Label Heading(string text) => new() { Text = text, UseMnemonic = false, AutoSize = true, ForeColor = accent, Font = new Font("Consolas", 9.5F, FontStyle.Bold), Margin = new Padding(0, 4, 6, 3) };
    private void ConfigureButton(Button button, string text, bool primary = false) { button.UseMnemonic = false; button.Text = text; button.AutoSize = true; button.AutoSizeMode = AutoSizeMode.GrowAndShrink; button.MinimumSize = new Size(0, 27); button.FlatStyle = FlatStyle.Flat; SetButtonEmphasis(button, primary); button.Margin = new Padding(0, 0, 6, 4); button.Padding = new Padding(7, 1, 7, 1); }
    private void SetButtonEmphasis(Button button, bool primary)
    {
        button.FlatAppearance.BorderColor = primary ? accent : Color.FromArgb(81, 99, 94);
        button.BackColor = primary ? accent : panel;
        button.ForeColor = primary ? field : ink;
    }
    private static FlowLayoutPanel Flow() => new() { AutoSize = true, Dock = DockStyle.Top, WrapContents = true, Margin = new Padding(0, 0, 0, 1) };
    private static void Add(TableLayoutPanel parent, Control control) { parent.RowStyles.Add(new RowStyle(SizeType.AutoSize)); parent.Controls.Add(control, 0, parent.RowCount++); }
}
