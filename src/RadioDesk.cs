using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Kestrel;

public class RadioDesk : Form
{
    private readonly RadioState state;
    private readonly RadioAudio audio;
    private readonly Button leftChoice = new(), rightChoice = new();
    private readonly Label choiceHint = new(), editorKeys = new();
    private readonly Button export = new(), editReplay = new(), starter = new(), viewTranscript = new();
    private readonly Label slip = new(), nextLead = new(), checkpointStatus = new();
    private readonly Label chapter;
    private readonly CheckBox music, effects;
    private readonly Button nextCase = new(), nudge = new(), clueNotebook = new();

    private bool showReplay, showTranscript; private Action? arrangeDesk;
    private readonly RadioRunner runner = new();
    private readonly TextBox editor = new(), output = new(), reply = new(), input = new(), earlier = new(), transcript = new(), diagnostic = new();
    private readonly Label instruction = new(), status = new(), hint = new(), recap = new(), dialogue = new(), evidence = new();
    private readonly PixelScene scene = new();
    private readonly Image?[] scenes = new Image?[4];
    private readonly Button run = new(), stop = new(), help = new(), continueButton = new(), recover = new(), earlierButton = new(), warmup = new(), details = new(), clarify = new();
    private readonly DeskNavigationButton save = new();
    private readonly FlowLayoutPanel inputRow = Flow();
    private bool running, loading, warming;
    private readonly Label transmitterHeading, replyHeading, outputHeading, transcriptHeading;
    private Rectangle windowBounds;
    private int runId;
    private string savedDraft = "";
    private readonly Color ink = Color.FromArgb(223, 220, 202), muted = Color.FromArgb(166, 171, 157), panel = Color.FromArgb(31, 43, 43), field = Color.FromArgb(18, 28, 29), accent = Color.FromArgb(204, 176, 111);

    public RadioDesk()
    {
        state = RadioState.Load();
        audio = new RadioAudio(state.SoundMuted, state.MusicMuted);
        Text = "Kestrel Station — The Receiver";
        BackColor = Color.FromArgb(13, 22, 24); ForeColor = ink;
        AutoScaleMode = AutoScaleMode.None;
        MinimumSize = new Size(650, 500); Size = new Size(1120, 760);
        StartPosition = FormStartPosition.Manual; KeyPreview = true;
        var display = Screen.FromPoint(Cursor.Position);
        windowBounds = new Rectangle(display.WorkingArea.Left + (display.WorkingArea.Width - Math.Min(1120, display.WorkingArea.Width)) / 2,
            display.WorkingArea.Top + (display.WorkingArea.Height - Math.Min(760, display.WorkingArea.Height)) / 2,
            Math.Min(1120, display.WorkingArea.Width), Math.Min(760, display.WorkingArea.Height));
        FormBorderStyle = FormBorderStyle.None; Bounds = display.Bounds;

        FieldTheme.UseDarkTitleBar(this);
        string[] artNames = { "quiet.png", "contact-lamp.png", "operator-native.png", "archive-drum.png" };
        for (int i = 0; i < scenes.Length; i++)
        {
            string path = Path.Combine(AppContext.BaseDirectory, "art", artNames[i]);
            if (File.Exists(path)) { using var image = Image.FromFile(path); scenes[i] = new Bitmap(image); }
        }
        scene.Dock = DockStyle.Fill; scene.BackColor = field;
        scene.AccessibleName = "Kestrel station scene"; Controls.Add(scene);

        var mast = new Panel { BackColor = Color.Transparent };
        scene.Controls.Add(mast);
        var plaque = new Label { Text = "FIELD STATION  ·  CLOSED 2011", AutoSize = true,
            Font = new Font("Consolas", 11F, FontStyle.Bold), Padding = new Padding(10, 4, 10, 4),
            BackColor = Color.FromArgb(61, 53, 38), ForeColor = Color.FromArgb(242, 220, 168) };
        scene.Controls.Add(plaque);
        chapter = Heading("CHAPTER  01     /     THE RECEIVER"); chapter.Location = Point.Empty;
        var title = new Label { Text = "Kestrel Station", Font = new Font("Georgia", 30), ForeColor = ink, AutoSize = true, BackColor = Color.Transparent, Location = new Point(-3, 18) };
        mast.Controls.AddRange(new Control[] { chapter, title });
        var utility = Flow(); utility.AutoSize = false; utility.Dock = DockStyle.None; utility.BackColor = BackColor;
        utility.TabIndex = 1;
        scene.Controls.Add(utility);
        var logToggle = new DeskNavigationButton(); ConfigureButton(logToggle, "Desk log");
        var notebookButton = new DeskNavigationButton(); ConfigureButton(notebookButton, "Notebook");
        notebookButton.Click += (_, _) => BeginInvoke(OpenNotebook);
        var windowToggle = new DeskNavigationButton(); ConfigureButton(windowToggle, "Windowed");
        ConfigureButton(save, "Save & leave"); save.Click += (_, _) => Close();
        utility.Controls.AddRange(new Control[] { notebookButton, logToggle, windowToggle, save });
        var navigationHint = FieldTheme.CreateNavigationHint(scene, utility);
        FieldTheme.DescribeControl(navigationHint, notebookButton, "Safe to open any time. Review your notes and return to the receiver.");
        FieldTheme.DescribeControl(navigationHint, logToggle, "Safe to open any time. Read the transmissions you've already heard.");
        FieldTheme.DescribeControl(navigationHint, windowToggle, "Safe to switch any time. Resize the view and keep your draft. F11 also switches.");
        FieldTheme.DescribeControl(navigationHint, save, "Saves your draft and progress before closing. You can resume when you return.");
        void ToggleWindow()
        {
            var monitor = Screen.FromControl(this);
            bool enter = FormBorderStyle != FormBorderStyle.None;
            if (enter)
            {
                windowBounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                MaximizedBounds = monitor.Bounds;
            }
            else MaximizedBounds = Rectangle.Empty;
            FieldTheme.SetWindowMode(this, enter, monitor.Bounds, windowBounds);
            windowToggle.Text = enter ? "Windowed" : "Full screen";
        }
        windowToggle.Click += (_, _) => ToggleWindow();

        var console = new Panel { BackColor = Color.FromArgb(19, 30, 32), AutoScroll = true, AccessibleName = "Receiver desk" };
        console.TabIndex = 0;
        var edge = new Panel { BackColor = accent };
        scene.Controls.Add(console); scene.Controls.Add(edge);
        var layout = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, BackColor = console.BackColor, Margin = Padding.Empty };
        console.Controls.Add(layout);
        TableLayoutPanel Column()
        {
            var column = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Margin = Padding.Empty, Padding = new Padding(10, 0, 16, 0) };
            column.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); return column;
        }
        var story = Column(); var body = Column(); var receiver = Column();
        body.TabIndex = 0; receiver.TabIndex = 1; story.TabIndex = 2;
        var drawer = new Panel { BackColor = panel, AutoScroll = true, Visible = false, BorderStyle = BorderStyle.FixedSingle };
        var journal = Column(); journal.Dock = DockStyle.Top; journal.Padding = new Padding(16);
        drawer.Controls.Add(journal); scene.Controls.Add(drawer); drawer.BringToFront();
        var closeLog = new Button(); ConfigureButton(closeLog, "Close desk log"); Add(journal, closeLog);
        void ToggleLog() { drawer.Visible = !drawer.Visible; if (drawer.Visible) { arrangeDesk?.Invoke(); drawer.BringToFront(); closeLog.Focus(); } else logToggle.Focus(); }
        closeLog.Click += (_, _) => ToggleLog(); logToggle.Click += (_, _) => ToggleLog();

        var storyHeading = Heading("NIGHT WATCH     /     FIELD NOTES"); Add(story, storyHeading);
        ConfigureLabel(dialogue, ink); dialogue.Font = new Font("Georgia", 15F); Add(story, dialogue);
        ConfigureLabel(evidence, accent); Add(story, evidence);
        ConfigureButton(leftChoice, "Talk to the operator", true);
        ConfigureButton(rightChoice, "Retrieve the archive", true);
        foreach (var choice in new[] { leftChoice, rightChoice })
        {
            choice.Dock = DockStyle.Top;
            choice.TextAlign = ContentAlignment.MiddleLeft;
        }
        leftChoice.Click += (_, _) => TakeChoice(true);
        rightChoice.Click += (_, _) => TakeChoice(false);
        ConfigureButton(export, "Save radio tool (.py)");
        export.Click += (_, _) => ExportTool();

        slip.AutoSize = true; slip.Dock = DockStyle.Top; slip.BackColor = Color.FromArgb(210, 196, 160);
        slip.ForeColor = Color.FromArgb(47, 43, 34); slip.Font = new Font("Georgia", 10F);
        slip.Padding = new Padding(15, 12, 15, 12); slip.Margin = new Padding(0, 5, 0, 10);
        slip.AccessibleName = "Incident slip"; Add(story, slip);
        ConfigureButton(clarify, "Send request for the current log date", true);
        clarify.Click += (_, _) => ConfirmDate();
        ConfigureLabel(nextLead, ink); nextLead.Font = new Font("Georgia", 13F, FontStyle.Bold); nextLead.AccessibleName = "Next lead"; Add(body, nextLead);
        ConfigureButton(nextCase, "Enter the records room", true);
        nextCase.Click += (_, _) => BeginInvoke(OpenSeason); Add(body, nextCase);
        Add(body, export);
        ConfigureLabel(checkpointStatus, accent); checkpointStatus.Visible = false; Add(body, checkpointStatus);
        ConfigureButton(viewTranscript, "View transcript"); viewTranscript.Click += (_, _) => { showTranscript = !showTranscript; RefreshScene(); };
        ConfigureButton(editReplay, "Edit and replay"); editReplay.Click += (_, _) =>
        {
            showReplay = !showReplay;
            RefreshScene();
            if (showReplay)
            {
                editor.Focus();
                editor.SelectionStart = editor.TextLength;
            }
        }; Add(body, editReplay);
        transmitterHeading = Heading("TRANSMITTER     /     PYTHON"); Add(body, transmitterHeading);
        ConfigureLabel(recap, muted); recap.Visible = false; Add(body, recap);
        ConfigureButton(warmup, "Try a familiar warm-up"); warmup.Visible = false; warmup.Click += (_, _) => ToggleWarmup(); Add(body, warmup);
        ConfigureLabel(instruction, ink); instruction.Font = new Font("Segoe UI", 11F); Add(body, instruction);
        ConfigureLabel(choiceHint, accent); choiceHint.Text = "Choose a response · No code needed";
        Add(body, choiceHint); Add(body, leftChoice); Add(body, rightChoice);
        ConfigureText(editor, false, 64);
        editor.TextChanged += (_, _) =>
        {
            if (loading) return;
            bool wasConfirming = state.CanClarifyDate;
            if (!warming) state.Draft = editor.Text;
            if (wasConfirming && !state.CanClarifyDate) status.Text = "";
            RefreshScene();
        };
        Add(body, editor);
        editor.AcceptsTab = false;
        ConfigureLabel(editorKeys, muted);
        editorKeys.Text = "Ctrl+Enter run · Tab leave editor · Ctrl+I indent";
        Add(body, editorKeys);
        ConfigureButton(starter, "Restore exercise starter"); starter.Click += (_, _) => { SetEditor(state.RouteStarter); editor.Focus(); };
        var actions = Flow(); ConfigureButton(run, "Run", true); ConfigureButton(stop, "Stop"); ConfigureButton(help, "Help"); ConfigureButton(recover, "Restore last working");
        run.Click += async (_, _) => await RunCode(); stop.Click += (_, _) => runner.Stop(); help.Click += (_, _) => ShowHelp(); recover.Click += (_, _) => { SetEditor(state.LastWorking); editor.Focus(); };
        ConfigureButton(continueButton, "Continue", true); continueButton.Click += (_, _) => Continue();
        actions.Controls.AddRange(new Control[] { run, stop, help, continueButton, recover }); Add(body, actions);
        Add(body, starter);
        ConfigureButton(nudge, "Get a nudge"); nudge.Visible = false;
        nudge.Click += (_, _) => BeginInvoke(() =>
        {
            state.RecordNudge("radio");
            SaveProgress();
            FieldNudge.Show(this, $"{status.Text} {diagnostic.Text}".Trim(), editor.Text);
        });
        Add(body, nudge);
        ConfigureLabel(hint, accent); hint.Visible = false; Add(body, hint);
        Add(body, viewTranscript);
        replyHeading = Heading("RECEIVER     /     STATION REPLY"); Add(receiver, replyHeading);
        ConfigureText(reply, true, 44); reply.ScrollBars = ScrollBars.None; reply.TabStop = true; Add(receiver, reply);
        ConfigureButton(clueNotebook, "Read in Notebook");
        clueNotebook.Click += (_, _) => BeginInvoke(OpenNotebook); Add(receiver, clueNotebook);
        outputHeading = Heading("YOUR PYTHON OUTPUT"); Add(receiver, outputHeading); ConfigureText(output, true, 44); output.TabStop = true; Add(receiver, output);
        ConfigureText(input, false, 30); input.Multiline = false; input.Width = 360; input.AccessibleName = "Program input"; input.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { SendInput(); e.SuppressKeyPress = true; } };
        var send = new Button(); ConfigureButton(send, "Send input"); send.Click += (_, _) => SendInput(); inputRow.Controls.Add(input); inputRow.Controls.Add(send); Add(receiver, inputRow);

        ConfigureLabel(status, accent); Add(receiver, status);
        status.TextChanged += (_, _) => { status.Visible = status.Text.Length > 0; arrangeDesk?.Invoke(); };
        Add(receiver, clarify);
        ConfigureButton(details, "Show Python traceback"); details.Visible = false; details.Click += (_, _) =>
        {
            diagnostic.Visible = !diagnostic.Visible;
            details.Text = diagnostic.Visible ? "Hide Python traceback" : "Show Python traceback";
            arrangeDesk?.Invoke();
            if (diagnostic.Visible) console.ScrollControlIntoView(diagnostic);
        }; Add(receiver, details);
        ConfigureText(diagnostic, true, 100); diagnostic.TabStop = true; diagnostic.AccessibleName = "Python diagnostic"; diagnostic.Visible = false; Add(receiver, diagnostic);
        transcriptHeading = Heading("TRANSCRIPT / EVIDENCE"); Add(receiver, transcriptHeading); ConfigureText(transcript, true, 120); transcript.TabStop = true; transcript.AccessibleName = "Transcript and evidence"; transcript.VisibleChanged += (_, _) => { if (transcript.Visible) { transcript.SelectionStart = transcript.TextLength; transcript.ScrollToCaret(); } }; Add(receiver, transcript);
        ConfigureButton(earlierButton, "Show earlier transmission"); earlierButton.Click += (_, _) => { earlier.Visible = !earlier.Visible; earlierButton.Text = earlier.Visible ? "Hide earlier transmission" : "Show earlier transmission"; arrangeDesk?.Invoke(); }; Add(journal, earlierButton);
        ConfigureText(earlier, true, 90); earlier.Visible = false; Add(journal, earlier);
        var soundBar = Flow();
        effects = new CheckBox { Text = "Sound effects", AutoSize = true, Checked = !state.SoundMuted, Padding = new Padding(2, 6, 12, 6) };
        music = new CheckBox { Text = "Music", AutoSize = true, Checked = !state.MusicMuted, Padding = new Padding(2, 6, 0, 6) };
        effects.CheckedChanged += (_, _) => { state.SoundMuted = !effects.Checked; audio.SetMuted(state.SoundMuted); };
        music.CheckedChanged += (_, _) => { state.MusicMuted = !music.Checked; audio.SetMusicMuted(state.MusicMuted); };
        soundBar.Controls.AddRange(new Control[] { effects, music });
        Add(journal, soundBar);
        int columns = 0;
        bool slipLayout = false, arranging = false, wasCompact = false;
        float lastScale = 0;
        Size lastSceneSize = Size.Empty;
        var deskFonts = new System.Collections.Generic.Dictionary<(string Family, int Pixels, FontStyle Style), Font>();
        var headings = new[] { chapter, storyHeading, transmitterHeading, replyHeading, outputHeading, transcriptHeading, plaque };
        var textBoxes = new[] { editor, output, reply, input, earlier, transcript, diagnostic };
        var buttons = new[] { notebookButton, logToggle, windowToggle, save, closeLog, leftChoice, rightChoice, export,
            clarify, nextCase, viewTranscript, editReplay, warmup, starter, run, stop, help, recover,
            continueButton, nudge, send, details, earlierButton, clueNotebook };
        Disposed += (_, _) => { foreach (var font in deskFonts.Values) font.Dispose(); };
        void ArrangeDesk()
        {
            int w = scene.ClientSize.Width, h = scene.ClientSize.Height;
            if (arranging || w < 1 || h < 1) return;
            arranging = true;
            try
            {
                float dpiScale = DeviceDpi / 96f;
                bool compact = w < 1080 * dpiScale || h < 620 * dpiScale;
                float scale = compact
                    ? Math.Max(1f, Math.Min(dpiScale, Math.Min(w / 990f, h / 620f)))
                    : Math.Max(dpiScale, Math.Min(w / 1470f, h / 810f));
                int U(int value) => (int)Math.Round(value * scale);
                if (Math.Abs(lastScale - scale) > .025f || compact != wasCompact)
                {
                    wasCompact = compact;
                    lastScale = scale;
                    Font Face(string family, int size, FontStyle style = FontStyle.Regular)
                    {
                        var key = (family, U(size), style);
                        // WinForms can retain the previous Font when the rounded size is unchanged.
                        if (!deskFonts.TryGetValue(key, out var font))
                            deskFonts[key] = font = new Font(family, key.Item2, style, GraphicsUnit.Pixel);
                        return font;
                    }
                    Font = instruction.Font = Face("Segoe UI", 16);
                    title.Font = Face("Georgia", 36);
                    dialogue.Font = Face("Georgia", compact ? 17 : 21);
                    slip.Font = Face("Georgia", 21);
                    nextLead.Font = Face("Georgia", 21, FontStyle.Bold);
                    editorKeys.Font = Face("Segoe UI", 13);
                    var headingFont = Face("Consolas", 14, FontStyle.Bold);
                    foreach (var label in headings) label.Font = headingFont;
                    var codeFont = Face("Consolas", 16);
                    foreach (var box in textBoxes) box.Font = codeFont;
                    reply.Font = Font;
                }

                bool resting = AtCheckpoint && !showReplay && !showTranscript;
                int next = w < U(660) ? 1 : resting || compact ? 2 : 3;
                if (columns != next || slipLayout != resting)
                {
                    columns = next; slipLayout = resting;
                    layout.SuspendLayout();
                    layout.Controls.Clear();
                    layout.ColumnStyles.Clear();
                    layout.RowStyles.Clear();
                    layout.ColumnCount = next;
                    layout.RowCount = next == 1 ? 3 : next == 2 && !resting ? 2 : 1;
                    foreach (int percent in next switch
                    {
                        3 => new[] { 31, 36, 33 },
                        2 when resting => new[] { 54, 46 },
                        2 => new[] { 52, 48 },
                        _ => new[] { 100 }
                    }) layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, percent));
                    layout.Controls.Add(story, 0, 0);
                    layout.SetColumnSpan(story, next == 2 && !resting ? 2 : 1);
                    layout.Controls.Add(body, next == 1 || next == 2 && !resting ? 0 : 1, next == 1 || next == 2 && !resting ? 1 : 0);
                    if (!resting)
                        layout.Controls.Add(receiver, next - 1, next == 3 ? 0 : next == 2 ? 1 : 2);
                    layout.ResumeLayout(false);
                }
                storyHeading.Visible = next == 3 && !AtCheckpoint;
                story.TabIndex = resting ? 0 : 2;
                body.TabIndex = resting ? 1 : 0;
                int inset = Math.Max(U(12), (w - U(resting ? 1180 : 1510)) / 2);
                int gap = U(next == 3 || resting ? 12 : 7);
                foreach (var column in new[] { story, body, receiver })
                    column.Padding = new Padding(gap, 0, gap, 0);
                layout.Padding = new Padding(inset - gap, U(8), inset - gap, U(10));
                foreach (var button in buttons)
                {
                    button.MinimumSize = new Size(0, U(30));
                    button.Margin = new Padding(0, 0, U(6), U(5));
                }
                foreach (var box in textBoxes)
                    box.Margin = new Padding(0, U(2), 0, U(4));
                foreach (var label in headings)
                    label.Margin = new Padding(0, U(3), 0, U(2));
                foreach (var label in new[] { dialogue, instruction, evidence, status, hint, recap, nextLead, choiceHint, editorKeys, checkpointStatus })
                    label.Margin = new Padding(0, U(3), 0, U(5));
                slip.Padding = new Padding(U(13), U(9), U(13), U(9));
                editor.Height = editor.Font.Height * (next == 3 ? 5 : 4) + U(7);
                transcript.Height = transcript.Font.Height * 6 + U(8);
                earlier.Height = earlier.Font.Height * 4 + U(8);
                int toolsWidth = 0;
                foreach (Control tool in utility.Controls) toolsWidth += tool.PreferredSize.Width + tool.Margin.Horizontal;
                int artInset = U(20);
                int mastTop = U(6);
                title.Location = new Point(-U(2), chapter.PreferredHeight);
                mast.SetBounds(artInset, mastTop, Math.Max(title.PreferredWidth, chapter.PreferredWidth), title.Bottom + U(2));
                int toolsTop = w >= toolsWidth + mast.Width + artInset * 3 ? U(10) : mast.Bottom + U(3);
                int toolsX = Math.Max(artInset, w - artInset - toolsWidth);
                int toolsBarWidth = w - toolsX - artInset + 2;
                int toolsHeight = utility.GetPreferredSize(new Size(toolsBarWidth, 0)).Height;
                utility.SetBounds(toolsX, toolsTop, toolsBarWidth, toolsHeight);
                int headerBottom = Math.Max(mast.Bottom, utility.Bottom) + U(6);
                console.Width = w;
                layout.PerformLayout();
                int TextHeight(TextBox box)
                {
                    return TextRenderer.MeasureText(box.Text + " ",
                        box.Font, new Size(Math.Max(50, box.Width - U(8)), int.MaxValue),
                        TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak).Height;
                }
                void Fit(TextBox box, int minimumLines, int maximumLines) =>
                    box.Height = Math.Clamp(TextHeight(box), box.Font.Height * minimumLines, box.Font.Height * maximumLines) + U(8);
                Fit(reply, 1, 12); Fit(output, running ? 2 : 1, next == 3 ? 5 : 3); Fit(diagnostic, 3, 6);
                foreach (var box in textBoxes)
                {
                    if (!box.Visible || !box.Multiline) continue;
                    box.ScrollBars = TextHeight(box) > box.Height - U(6) ? ScrollBars.Vertical : ScrollBars.None;
                }
                foreach (var box in new[] { reply, output })
                {
                    if (!box.Visible || box.Focused || running) continue;
                    box.Select(0, 0);
                    box.ScrollToCaret();
                    box.Invalidate();
                }
                layout.PerformLayout();
                int minimumArt = Math.Min(h * 2 / 3, headerBottom + plaque.PreferredHeight + U(16));
                double artFloor = compact ? .22 : .47;
                int top = Math.Clamp(h - layout.Height, Math.Max(minimumArt, (int)(h * artFloor)),
                    Math.Max(minimumArt, (int)(h * (resting ? .84 : .76))));
                plaque.Location = new Point(artInset, top - plaque.PreferredHeight - U(6));
                int drawerWidth = Math.Min(w - 2 * artInset, U(380));
                drawer.SetBounds(artInset, headerBottom, drawerWidth,
                    Math.Max(0, Math.Min(journal.GetPreferredSize(new Size(drawerWidth - 2, 0)).Height + 2, top - headerBottom)));
                console.SetBounds(0, top, w, h - top);
                edge.SetBounds(0, top, w, U(2));
                if (scene.Horizon != top || scene.ArtTop != headerBottom || lastSceneSize != scene.ClientSize)
                {
                    lastSceneSize = scene.ClientSize;
                    scene.Horizon = top;
                    scene.ArtTop = headerBottom;
                    scene.Invalidate(true);
                }
            }
            finally { arranging = false; }
        }
        void WrapColumn(TableLayoutPanel column, params Label[] labels)
        {
            void ResizeLabels() { int width = Math.Max(100, column.ClientSize.Width - column.Padding.Horizontal - 4); foreach (var label in labels) label.MaximumSize = new Size(width, 0); }
            column.SizeChanged += (_, _) => ResizeLabels(); ResizeLabels();
        }
        WrapColumn(story, dialogue, evidence, slip);
        WrapColumn(body, instruction, hint, recap, nextLead, choiceHint, editorKeys, checkpointStatus);
        WrapColumn(receiver, status);
        receiver.SizeChanged += (_, _) => input.Width = Math.Max(100, receiver.ClientSize.Width - receiver.Padding.Horizontal - 12);
        arrangeDesk = ArrangeDesk;
        scene.SizeChanged += (_, _) => ArrangeDesk();
        windowToggle.TextChanged += (_, _) => ArrangeDesk();
        Shown += (_, _) =>
        {
            ArrangeDesk();
            if (AtCheckpoint) nextCase.Focus();
            else if (ChoicePending) leftChoice.Focus();
            else editor.Focus();
        };
        KeyDown += (_, e) => {
            if (e.KeyCode == Keys.F11 || e.KeyCode == Keys.Escape && (drawer.Visible || FormBorderStyle == FormBorderStyle.None))
            {
                if (e.KeyCode == Keys.Escape && drawer.Visible) ToggleLog(); else ToggleWindow();
                e.SuppressKeyPress = true;
            }
        };
        FormClosing += OnClosing;
        loading = true; SetEditor(state.Draft); loading = false;
        editor.AccessibleName = "Python editor"; output.AccessibleName = "Your Python output"; reply.AccessibleName = "Station reply";
        reply.Text = state.LatestRadioReply;
        UpdateTranscript();
        if (state.HasSave)
        {
            recap.Text = state.Stage >= 3 ? "The station returned a 1998 log. Your program sent two lines. Next: swap their order and run it again." : state.Stage >= 1 ? "You established contact with Kestrel. Python printed your message. The radio sent it. Next: investigate the station's date." : "Your unfinished transmission is here. Next: run it or try a familiar warm-up.";
            if (state.Stage == 3) recap.Text = state.RouteStep == 0 ? "Your two-line transmission and both clues are saved." : "Your chosen circuit and field notes are saved.";
            recap.Visible = true; warmup.Visible = true;
        }
        RefreshScene();
    }

    private bool AtCheckpoint => state.Stage == 3 && state.RouteStep == 3 && !warming;
    private bool ChoicePending => state.Stage == 3 && state.RouteStep is 0 or 2 && !warming;

    private void SetEditor(string source)
    {
        editor.Text = source.ReplaceLineEndings(Environment.NewLine);
        editor.Select(editor.TextLength, 0);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.Enter) && editor.Visible && run.Enabled)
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
            if (keyData == Keys.Escape)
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
        instruction.Text = warming ? "Warm-up: change the words and press Run. Return to your draft when ready." : state.Stage switch { 0 => "Change the words between the quotes. Press Run. Your draft saves automatically. Notebook holds your clues, Desk log shows past calls, and Windowed lets you resize.", 1 => "Contact established. Next lead: Why is a closed station answering?", 2 => "Write two print() lines: one that identifies you, and one that asks the station for today’s date.", _ => "Radio scene complete. Swap the two lines and run your transmission again, or keep your script." };
        var image = scenes[state.Route == "operator" ? 2 : state.Route == "archive" ? 3 : state.Stage >= 1 ? 1 : 0];
        scene.RouteArt = state.Route.Length != 0;
        if (scene.Image != image) scene.Image = image;
        dialogue.Text = state.Stage switch
        {
            0 => "At the treeline, the last light has gone. Inside the receiver, a needle trembles against its stop.",
            1 => "The green lamp catches. A voice gives the call sign from the brass plate above the desk.",
            2 => "The carrier stays open. On the desk lies a night log with a blank space for the date.",
            _ => "You pencil the answer into the night log. Thirteen years separate the entry from the day this station closed."
        };
        evidence.Text = state.Stage switch
        {
            0 => "0 / 2     ·     Establish radio contact",
            1 or 2 => "1 / 2     ·     Date the transmission",
            _ => "2 / 2     ·     Two-line transmission earned"
        };
        if (state.Stage == 3 && !warming)
        {
            instruction.Text = AtCheckpoint ? "Edit this transmission and run it again." : state.RoutePrompt;
            if (state.RouteStep == 1) dialogue.Text = state.Route == "operator" ? "The recorder clicks off. Only the operator can hear you now." : "The operator falls silent. The reader catches one page from the turning drum.";
            if (state.RouteStep == 2) dialogue.Text = state.Route == "operator" ? "For a moment, you can hear her breathing. The channel is yours." : "The drum coasts to a stop. The page rests in the reader tray.";
            if (state.RouteStep == 3) dialogue.Text = "The receiver falls quiet. Your decision is recorded.";
            if (state.RouteStep > 0) evidence.Text = (state.Route == "operator" ? "Operator circuit" : "Relay archive") +
                (state.RouteStep == 1 ? "   ·   Channel open" : state.RouteStep == 2 ? "   ·   Evidence logged" : "   ·   Decision recorded");

        }
        dialogue.AccessibleName = "Story dialogue. " + dialogue.Text;
        evidence.AccessibleName = "Discoveries. " + evidence.Text;
        bool choosing = ChoicePending;
        choiceHint.Visible = leftChoice.Visible = rightChoice.Visible = choosing;
        leftChoice.Enabled = rightChoice.Enabled = !running;
        if (choosing)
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
        bool checkpoint = AtCheckpoint;
        dialogue.Visible = evidence.Visible = !checkpoint;
        slip.Visible = nextLead.Visible = checkpoint;
        slip.Text = (state.Route == "operator" ? "INCIDENT SLIP  /  OPERATOR\n\n" : "INCIDENT SLIP  /  ARCHIVE\n\n") + state.RouteEnding;
        bool investigation = checkpoint && (state.SeasonDraftInitialized || state.SeasonStep > 0);
        chapter.Text = investigation ? "FIELD INVESTIGATION" : "CHAPTER  01     /     THE RECEIVER";
        var (seasonStep, seasonQuestion) = state.SeasonResume;
        if (investigation)
        {
            slip.Text = seasonStep;
            showReplay = false;
        }
        nextLead.Text = investigation ? seasonQuestion : state.RoutePrompt;
        slip.AccessibleName = (investigation ? "Current investigation. " : "Incident slip. ") + slip.Text;
        nextLead.AccessibleName = "Next lead. " + nextLead.Text;
        export.Visible = checkpoint;
        nextCase.Visible = checkpoint;
        nextCase.Text = state.SeasonStep >= 8 ? "Open completed casebook" : investigation ? "Resume investigation" : "Enter the records room";
        editReplay.Visible = checkpoint && !investigation;
        viewTranscript.Visible = state.Stage > 0 && !warming; viewTranscript.Text = showTranscript ? "Hide transcript" : "View transcript";
        starter.Visible = state.Stage == 3 && state.RouteStep == 1 && !warming && !running;
        editReplay.Text = showReplay ? "Hide editor" : "Edit and replay";
        bool showEditor = !choosing && (!checkpoint || showReplay);
        transmitterHeading.Visible = editor.Visible = editorKeys.Visible = run.Visible = help.Visible = showEditor;
        instruction.Visible = showEditor || choosing;
        if (!showEditor) { hint.Visible = false; recap.Visible = false; warmup.Visible = false; }
        clarify.Visible = !warming && !running && state.CanClarifyDate;
        replyHeading.Visible = reply.Visible = (!checkpoint || showReplay) && reply.TextLength > 0 && !warming;
        clueNotebook.Visible = reply.Visible && state.Stage >= 3;
        outputHeading.Visible = output.Visible = (!checkpoint || showReplay) && (running || output.TextLength > 0);
        transcriptHeading.Visible = transcript.Visible = showTranscript && !warming;
        continueButton.Visible = state.Stage == 1 && !warming; continueButton.Enabled = !running;
        SetButtonEmphasis(run, state.Stage != 1 || warming);
        earlierButton.Visible = state.Stage >= 2 && !string.IsNullOrEmpty(state.FirstScript);
        earlier.Text = state.FirstScript.ReplaceLineEndings(Environment.NewLine);
        recover.Visible = showEditor && !warming && !running && state.LastWorking.Length > 0 &&
            editor.Text != state.LastWorking.ReplaceLineEndings(Environment.NewLine);
        run.Enabled = !running; stop.Visible = running; inputRow.Visible = running; editor.ReadOnly = running; help.Enabled = !running; warmup.Enabled = !running;
        arrangeDesk?.Invoke();
    }

    private async Task RunCode()
    {
        if (running || !editor.Visible) return;
        nudge.Visible = false; string source = editor.Text; if (!warming) state.Draft = source; output.Clear(); ResetDiagnostic(); status.Text = "Running…"; running = true; int thisRun = ++runId; if (!warming) { recap.Visible = false; warmup.Visible = false; } RefreshScene();
        try
        {
            RunResult result = await runner.RunAsync(source, chunk =>
            {
                if (!IsDisposed && IsHandleCreated) try { BeginInvoke(new Action(() => { if (!IsDisposed && running && thisRun == runId) output.AppendText(chunk); })); } catch (InvalidOperationException) { }
            });
            if (IsDisposed) return;
            // Invalidate queued chunks before replacing the display with the complete result.
            ++runId;
            output.Text = result.Output.TrimEnd('\r', '\n').ReplaceLineEndings(Environment.NewLine);
            output.Select(0, 0);
            output.ScrollToCaret();
            int previousStage = state.Stage, previousStep = state.RouteStep;
            if (result.Success && !string.IsNullOrWhiteSpace(result.Output)) audio.Transmit();
            string feedback = warming
                ? result.Stopped ? "Run stopped. You can run it again." : "Warm-up complete. Return to your draft when ready."
                : state.Apply(source, result);
            UpdateTranscript();
            if (!warming && (feedback == "Kestrel Station receiving. Identify yourself." || feedback == "Night log. 14 November 1998.")) { reply.Text = feedback; feedback = "Python displayed your words, and the game sent them over the radio."; }
            if (!warming && state.RouteStep == 2 && previousStep == 1) { reply.Text = state.RouteEvidence; feedback = ""; }
            if (!warming && (state.Stage > previousStage || state.RouteStep > previousStep))
            {
                if (state.Stage == 1) audio.Reply();
                else audio.Discovery();
            }
            if (!result.Success && !result.Stopped)
            {
                status.Text = ExplainPythonError(result.Error);
                diagnostic.Text = result.Error.TrimEnd().ReplaceLineEndings(Environment.NewLine);
                details.Visible = diagnostic.TextLength > 0;
            }
            else status.Text = feedback;
            nudge.Visible = !warming && !result.Stopped && !state.CanClarifyDate &&
                (!result.Success || state.Stage == previousStage && state.RouteStep == previousStep && (state.Stage == 0 || state.Stage == 2 || state.RouteStep == 1));
            if (!warming) SaveProgress();
        }
        catch (Exception ex) { status.Text = "Could not run the transmission: " + ex.Message; }
        finally
        {
            running = false;
            if (!IsDisposed)
            {
                RefreshScene();
                if (ChoicePending) leftChoice.Focus();
                else if (details.Visible) details.Focus();
                else if (continueButton.Visible) continueButton.Focus();
                else editor.Focus();
            }
        }
    }

    private void ResetDiagnostic()
    {
        diagnostic.Clear();
        diagnostic.Visible = details.Visible = false;
        details.Text = "Show Python traceback";
    }

    internal static string ExplainPythonError(string error)
    {
        if (string.IsNullOrWhiteSpace(error))
            return "Python stopped without finishing. Check whether your code exits early.";
        var frame = Regex.Match(error, @"(?m)^\s*File ""radio_script\.py"", line (\d+)", RegexOptions.RightToLeft);
        var exception = Regex.Match(error, @"(?m)^(\w+(?:Error|Exception)):\s*([^\r\n]*)", RegexOptions.RightToLeft);
        string message = exception.Groups[2].Value;
        string fix = exception.Groups[1].Value switch
        {
            "SyntaxError" when message.Contains("unterminated string", StringComparison.OrdinalIgnoreCase) =>
                "Close the message with the same quote mark you used to open it.",
            "SyntaxError" when message.Contains("was never closed", StringComparison.OrdinalIgnoreCase) =>
                "Add the matching closing bracket or parenthesis.",
            "SyntaxError" => "Check that the message is inside quotes and that the parentheses match.",
            "IndentationError" or "TabError" => "Check the spaces at the start of this line and the lines around it.",
            "NameError" => "Check the name's spelling and make sure it has a value before you use it.",
            "TypeError" => "Check what kind of value the operation expects.",
            "ValueError" => "Check the value passed to the operation.",
            "ZeroDivisionError" => "Change the divisor so it isn't zero.",
            _ => "Open the Python traceback for the details."
        };
        return (frame.Success ? $"Line {frame.Groups[1].Value}. " : "Python couldn't finish the run. ") + fix;
    }

    private void TakeChoice(bool first)
    {
        if (running || warming) return;
        if (state.RouteStep == 0)
        {
            state.ChooseRoute(first ? "operator" : "archive");
            loading = true;
            SetEditor(state.Draft);
            loading = false;
            output.Clear();
        }
        else if (state.RouteStep == 2)
        {
            state.FinishRoute(first);
            showReplay = showTranscript = false; audio.Discovery();
        }
        recap.Visible = warmup.Visible = hint.Visible = nudge.Visible = false;
        ResetDiagnostic();
        status.Text = "";
        UpdateTranscript();
        SaveProgress();
        RefreshScene();
        if (AtCheckpoint) nextCase.Focus();
        else editor.Focus();
    }

    private void UpdateTranscript()
    {
        transcript.Text = state.Transcript.ReplaceLineEndings(Environment.NewLine);
        transcript.SelectionStart = transcript.TextLength;
        transcript.SelectionLength = 0;
        transcript.ScrollToCaret();
    }
    private void OpenNotebook() => OpenNotebook(null);

    private void OpenNotebook(SeasonDesk? owner)
    {
        if (owner is { IsDisposed: true }) return;
        if (owner?.OwnedForms.OfType<FieldNotebook>().FirstOrDefault() is { } open)
        {
            open.Activate();
            return;
        }

        bool studying = state.SeasonStep > 0 || owner != null;
        int Level() => studying ? state.SeasonStep switch { 0 => 3, 1 or 2 => 4, 3 => 5, 4 or 5 or 6 => 6, _ => 7 }
            : state.RouteStep > 0 ? 2 : state.Stage >= 2 ? 1 : 0;
        var notebook = new FieldNotebook(state.NotebookClues, Level(), state.NotebookNotes, notes => { state.NotebookNotes = notes; state.Save(); }, music.Checked, effects.Checked,
            (musicOn, effectsOn) => { music.Checked = musicOn; effects.Checked = effectsOn; SaveProgress(); }, state.CaseCards(),
            !studying && state.Stage >= 3 ? state.LatestRadioReply : "");
        if (owner == null)
        {
            using (notebook) notebook.ShowDialog(this);
            return;
        }

        void RefreshCase() => notebook.UpdateCase(state.NotebookClues, Level(), state.CaseCards());
        owner.CaseChanged += RefreshCase;
        notebook.FormClosed += (_, _) => owner.CaseChanged -= RefreshCase;
        notebook.ShowInTaskbar = false;
        notebook.Show(owner);
    }

    private void OpenSeason()
    {
        if (state.RouteStep != 3) return;

        using var season = new SeasonDesk(state, desk => BeginInvoke(() => OpenNotebook(desk)), audio.Discovery);
        season.StartPosition = FormStartPosition.Manual;
        season.FormBorderStyle = FormBorderStyle;
        season.Bounds = Bounds;
        season.ShowDialog(this);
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
        arrangeDesk?.Invoke();
    }

    private void ConfirmDate()
    {
        if (running || warming || !state.CanClarifyDate) return;
        reply.Text = state.ConfirmDateQuestion();
        audio.Discovery();
        UpdateTranscript();
        status.Text = "";
        SaveProgress(); RefreshScene(); leftChoice.Focus();
    }
    private void SendInput() { if (!running) return; runner.SendInput(input.Text); input.Clear(); }
    private void ShowHelp()
    {
        if (warming) { hint.Text = "Change the words inside the quotes, keeping both quotes and parentheses."; hint.Visible = true; arrangeDesk?.Invoke(); return; }
        state.HelpLevel = Math.Min(3, state.HelpLevel + 1);
        hint.Text = state.RouteStep > 0 ? (state.HelpLevel < 3 ? state.RoutePrompt : state.RouteHint) : state.Stage < 2 ? state.HelpLevel switch {
            1 => "The words inside the quotation marks are the message. Keep both quotation marks.",
            2 => "Python displays text with print(\"your message\"). Change the message and press Run.",
            _ => "Example: print(\"Hello, Kestrel\")" } : state.HelpLevel switch {
            1 => "Each print call sends one line. Identify yourself and ask for the date.",
            2 => "Put a separate print(\"...\") on each line. You can change the words or swap the lines.",
            _ => "Example:\nprint(\"This is Paul\")\nprint(\"What is the date?\")" };
        hint.Visible = true; arrangeDesk?.Invoke(); SaveProgress();
    }
    private void ToggleWarmup()
    {
        if (running) return;
        if (!warming) { savedDraft = editor.Text; warming = true; editor.Text = "print(\"Anyone there?\")"; warmup.Text = "Return to your draft"; }
        else { warming = false; loading = true; SetEditor(savedDraft); loading = false; warmup.Text = "Try a familiar warm-up"; }
        hint.Visible = nudge.Visible = false; output.Clear(); ResetDiagnostic(); status.Text = ""; RefreshScene(); editor.Focus();
    }
    private void Continue()
    {
        state.Continue(); recap.Visible = false; warmup.Visible = false; loading = true; SetEditor(state.Draft); loading = false;
        hint.Visible = nudge.Visible = false;
        output.Clear(); ResetDiagnostic(); status.Text = ""; SaveProgress(); RefreshScene(); editor.Focus();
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
    private void OnClosing(object? sender, FormClosingEventArgs e)
    {
        try { state.Draft = warming ? savedDraft : editor.Text; state.Save(); }
        catch (Exception ex) { MessageBox.Show(this, "Your progress could not be saved: " + ex.Message, "Save failed", MessageBoxButtons.OK, MessageBoxIcon.Error); e.Cancel = true; return; }
        if (running) runner.Stop(); runner.Dispose();
        audio.Dispose();
        scene.Image = null; foreach (var image in scenes) image?.Dispose();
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
    private void ConfigureText(TextBox box, bool readOnly, int height) { box.Multiline = true; box.ReadOnly = readOnly; box.TabStop = !readOnly; box.BackColor = field; box.ForeColor = readOnly ? Color.FromArgb(186, 207, 184) : ink; box.BorderStyle = BorderStyle.FixedSingle; box.Height = height; box.Dock = DockStyle.Top; box.Margin = new Padding(0, 3, 0, 7); }
    private void ConfigureLabel(Label label, Color color) { label.AutoSize = true; label.MaximumSize = new Size(900, 0); label.ForeColor = color; label.Margin = new Padding(0, 6, 0, 10); }
    private Label Heading(string text) => new() { Text = text, AutoSize = true, ForeColor = accent, Font = new Font("Consolas", 9.5F, FontStyle.Bold), Margin = new Padding(0, 10, 0, 3) };
    private void ConfigureButton(Button button, string text, bool primary = false) { button.UseMnemonic = false; button.Text = text; button.AutoSize = true; button.AutoSizeMode = AutoSizeMode.GrowAndShrink; button.MinimumSize = new Size(0, 32); button.FlatStyle = FlatStyle.Flat; SetButtonEmphasis(button, primary); button.Margin = new Padding(0, 0, 10, 8); button.Padding = new Padding(9, 2, 9, 2); }
    private void SetButtonEmphasis(Button button, bool primary)
    {
        button.FlatAppearance.BorderColor = primary ? accent : Color.FromArgb(81, 99, 94);
        button.BackColor = primary ? accent : panel;
        button.ForeColor = primary ? field : ink;
    }
    private static FlowLayoutPanel Flow() => new() { AutoSize = true, Dock = DockStyle.Top, WrapContents = true, Margin = new Padding(0, 0, 0, 5) };
    private static void Add(TableLayoutPanel parent, Control control) { parent.RowStyles.Add(new RowStyle(SizeType.AutoSize)); parent.Controls.Add(control, 0, parent.RowCount++); }
}
















