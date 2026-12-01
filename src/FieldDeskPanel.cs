using System.Drawing;

namespace Kestrel;

internal sealed class FieldDeskPanel : TableLayoutPanel
{
    private const string Ready = "Ready for your next run or question.";
    private readonly FieldDirector director = new();
    private readonly Func<int, int, DirectorContext> context;
    private readonly Action<int> recordHelp;
    private readonly Button mode, cancel;
    private readonly Label heading;
    private readonly RichTextBox response = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, DetectUrls = false, ScrollBars = RichTextBoxScrollBars.Vertical,
        BackColor = Color.FromArgb(18, 28, 29), ForeColor = Color.FromArgb(223, 220, 202),
        BorderStyle = BorderStyle.FixedSingle, AccessibleName = "Field Desk response", Text = Ready,
        Margin = new Padding(0, 2, 0, 3)
    };
    private readonly TextBox ask = new()
    {
        Dock = DockStyle.Fill, MaxLength = 600, PlaceholderText = "Ask Field Desk",
        AccessibleName = "Ask Field Desk", BackColor = Color.FromArgb(18, 28, 29),
        ForeColor = Color.FromArgb(223, 220, 202), BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 2, 5, 0)
    };
    private CancellationTokenSource? active;
    private int turnVersion;
    private string sceneKey = "";

    internal FieldDeskPanel(Func<int, int, DirectorContext> context, Action<int> recordHelp, Action toggleQuiet)
    {
        this.context = context;
        this.recordHelp = recordHelp;
        AccessibleName = "Field Desk local tutor";
        BackColor = Color.FromArgb(24, 36, 37);
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
        ColumnCount = 1;
        RowCount = 4;
        RowStyles.Add(new RowStyle(SizeType.AutoSize));
        RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        RowStyles.Add(new RowStyle(SizeType.AutoSize));
        RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var header = Flow();
        heading = new Label { Text = "FIELD DESK · LOCAL TUTOR", AutoSize = true,
            ForeColor = Color.FromArgb(204, 176, 111), Margin = new Padding(0, 5, 8, 0) };
        header.Controls.Add(heading);
        mode = Button("Auto", () => { toggleQuiet(); InvalidateTurn(); Sync(); });
        mode.AccessibleDescription = "Switch between auto and quiet tutor modes.";
        cancel = Button("Cancel", InvalidateTurn);
        cancel.AccessibleName = "Cancel tutor request";
        cancel.Visible = false;
        header.Controls.AddRange([mode, cancel]);
        Controls.Add(header, 0, 0);
        Controls.Add(response, 0, 1);
        FieldTheme.UseDarkScrollBar(response);

        var tiers = Flow();
        tiers.Controls.AddRange([
            Button("Question", () => _ = CoachAsync(1)),
            Button("Nudge", () => _ = CoachAsync(2)),
            Button("Worked example", () => _ = CoachAsync(3))
        ]);
        Controls.Add(tiers, 0, 2);
        var row = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Margin = Padding.Empty };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        row.Controls.Add(ask, 0, 0);
        row.Controls.Add(Button("Ask", Submit), 1, 0);
        Controls.Add(row, 0, 3);
        ask.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Submit(); } };
    }

    internal int Fit(float scale, int width, Font body, Font code, Font label)
    {
        Font = body;
        response.Font = code;
        heading.Font = label;
        Padding = new Padding((int)(7 * scale), (int)(3 * scale), (int)(7 * scale), (int)(3 * scale));
        int chrome = Padding.Vertical + new[] { 0, 2, 3 }.Sum(row =>
            GetControlFromPosition(0, row)!.GetPreferredSize(new Size(Math.Max(1, width - Padding.Horizontal), 0)).Height);
        int lines = Math.Clamp(response.Lines.Length, 2, 5);
        return Math.Max((int)(143 * scale), chrome + (lines + 1) * code.Height + response.Margin.Vertical);
    }

    internal void Sync()
    {
        var current = context(1, turnVersion);
        if (sceneKey != current.SceneKey)
        {
            sceneKey = current.SceneKey;
            InvalidateTurn();
        }
        mode.Text = current.QuietMode ? "Quiet" : "Auto";
    }

    internal void InvalidateTurn()
    {
        turnVersion++;
        active?.Cancel();
        active = null;
        if (IsDisposed || Disposing) return;
        cancel.Visible = false;
        SetResponse(Ready);
    }

    internal event Action? ResponseChanged;

    internal Task CoachAsync(int tier, bool unsolicited = false)
    {
        var current = context(tier, turnVersion);
        if (unsolicited && !current.IsFirstFailure && (current.DifficultyMode == "Medium" || current.QuietMode || current.MasteryStreak >= 2)) return Task.CompletedTask;
        if (!unsolicited) recordHelp(tier);
        return RequestAsync(tier, (c, token) => director.CoachAsync(c, token, unsolicited));
    }

    internal Task ShowFirstFailureAsync(string? immediateHint = null)
    {
        InvalidateTurn();
        var snapshot = context(1, turnVersion);
        string hint = immediateHint ?? FieldDirector.ImmediateFirstFailHint(snapshot);
        SetResponse(hint);
        if (!CanConfirmFailure(snapshot) || !LocalTutor.IsWarm) return Task.CompletedTask;
        return ConfirmAsync(snapshot, hint);
    }

    internal static bool CanConfirmFailure(DirectorContext snapshot) =>
        snapshot.IsFirstFailure && !snapshot.QuietMode && snapshot.OutcomeKind != GradeOutcomeKind.CheckerFailure;

    private async Task ConfirmAsync(DirectorContext snapshot, string hint)
    {
        using var pending = new CancellationTokenSource();
        active = pending;
        try
        {
            var result = await director.CoachAsync(snapshot with { FailureDetail = hint }, pending.Token);
            if (!IsDisposed && !pending.IsCancellationRequested && result.IsCurrent(context(1, turnVersion).SceneKey, turnVersion)
                && result.Text != null) SetResponse(result.Text);
        }
        finally { if (ReferenceEquals(active, pending)) active = null; }
    }

    internal void ShowSuccessBanner(string message)
    {
        InvalidateTurn();
        SetResponse(message);
    }

    private void Submit()
    {
        string question = ask.Text.Trim();
        if (question.Length == 0) return;
        ask.Clear();
        recordHelp(1);
        _ = RequestAsync(1, (c, token) => director.AskAsync(c, question, token));
    }

    private async Task RequestAsync(int tier, Func<DirectorContext, CancellationToken, Task<DirectorReply>> request)
    {
        InvalidateTurn();
        using var pending = new CancellationTokenSource();
        active = pending;
        cancel.Visible = true;
        SetResponse(LocalTutor.IsWarm ? "Reading the desk notes…" :
            LocalTutor.HasModelFiles ? "Opening the local tutor…" : "Finding a relevant desk note…");
        var snapshot = context(tier, turnVersion);
        try
        {
            var result = await Task.Run(() => request(snapshot, pending.Token));
            if (!IsDisposed && !pending.IsCancellationRequested &&
                result.IsCurrent(context(tier, turnVersion).SceneKey, turnVersion) && result.Text != null)
                SetResponse(result.Text);
        }
        finally
        {
            if (ReferenceEquals(active, pending))
            {
                active = null;
                if (!IsDisposed) cancel.Visible = false;
            }
        }
    }

    private void SetResponse(string text)
    {
        if (response.Text == text) return;
        response.Text = text;
        response.Select(0, 0);
        response.ScrollToCaret();
        ResponseChanged?.Invoke();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) active?.Cancel();
        base.Dispose(disposing);
    }

    private static FlowLayoutPanel Flow() => new() { Dock = DockStyle.Top, AutoSize = true, Margin = Padding.Empty };

    private static Button Button(string text, Action action)
    {
        var button = new DeskButton { Text = text, UseMnemonic = false, AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(6, 1, 6, 1),
            Margin = new Padding(0, 0, 5, 2), FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(41, 55, 63), ForeColor = Color.FromArgb(239, 229, 196) };
        button.FlatAppearance.BorderColor = Color.FromArgb(99, 111, 99);
        button.Click += (_, _) => action();
        return button;
    }
}

internal static class DeskViewport
{
    internal static bool Compact(int width, int height, float dpi) => width < 1470 * dpi || height < 810 * dpi;

    internal static float Scale(int width, int height, float dpi) => Compact(width, height, dpi)
        ? Math.Max(1f, Math.Min(dpi, Math.Min(width / 1080f, height / 650f)))
        : Math.Max(dpi, Math.Min(width / 1470f, height / 810f));

    internal static Rectangle WindowBounds(Screen screen, int dpi)
    {
        Rectangle area = screen.WorkingArea;
        int width = Math.Min(1280 * dpi / 96, area.Width), height = Math.Min(720 * dpi / 96, area.Height);
        return new Rectangle(area.Left + (area.Width - width) / 2, area.Top + (area.Height - height) / 2, width, height);
    }
}
