namespace Kestrel;

internal sealed class SkillMapDialog : Form
{
    internal static string[] Rows(RadioState s) =>
    [
        "Print & Strings · " + (s.Stage >= 1 ? "Mastered" : "Available"),
        "Two-Line Order · " + (s.Stage >= 3 ? "Mastered" : s.Stage >= 1 ? "Available" : "Upcoming"),
        "Variables & State · " + (s.RouteStep >= 2 ? "Mastered" : s.Stage >= 3 ? "Available" : "Upcoming"),
        "Booleans, Case Sensitivity & not · " + (s.Stage == 0 ? "Unlocks after first contact" : s.RelayMonitorUnlocked ? "Mastered" : "Available"),
        "Input & Conditionals · " + (s.SeasonStep >= 3 ? "Mastered" : s.RouteStep >= 3 ? "Available" : "Upcoming"),
        "Lists, Loops & Functions · " + (s.SeasonStep >= 5 ? "Mastered" : s.SeasonStep >= 3 ? "Available" : "Upcoming")
    ];
    internal const string Legend = "Current = passes in a row · First-try = passed without a failed run or help";
    internal SkillMapDialog(RadioState state, bool fromRelay = false)
    {
        Text = "Skill map";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(610, 470);
        MinimumSize = Size;
        Load += (_, _) =>
        {
            if (Owner == null) return;
            Size = new Size(Math.Max(MinimumSize.Width, (int)(Owner.Width * .45)), Math.Max(MinimumSize.Height, (int)(Owner.Height * .60)));
            Font = new Font("Segoe UI", Math.Clamp(Width / 60, 10, 23));
            CenterToParent();
        };
        ForeColor = Color.WhiteSmoke;
        BackColor = Color.FromArgb(24, 36, 37);
        FieldTheme.UseDarkTitleBar(this);
        var list = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(16) };
        Controls.Add(list);
        list.Controls.Add(RelayDesk.Caption($"Current streak: {state.CurrentStreak}   ·   Best: {state.BestStreak}   ·   First-try streak: {state.FirstTryStreak}"));
        list.Controls.Add(RelayDesk.Caption(Legend));
        foreach (string row in Rows(state))
        {
            var parts = row.Split(" · ");
            var line = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            var chip = RelayDesk.Caption(parts[1]);
            chip.BackColor = parts[1] == "Mastered" ? Color.DarkSlateGray : Color.FromArgb(54, 63, 62);
            line.Controls.AddRange([RelayDesk.Caption(parts[0]), chip]);
            list.Controls.Add(line);
        }
        var launch = RelayDesk.Button("Open Relay Diagnostics", () => DialogResult = DialogResult.Yes);
        launch.Enabled = state.Stage >= 1 && !fromRelay;
        if (fromRelay) launch.AccessibleDescription = "Already open";
        list.Controls.Add(launch);
        var notebook = RelayDesk.Button("Notebook · Boolean reference", () => DialogResult = DialogResult.OK);
        notebook.Enabled = state.Stage >= 1;
        if (!notebook.Enabled) notebook.AccessibleDescription = "Unlocks after first contact";
        var close = RelayDesk.Button("Close", () => DialogResult = DialogResult.Cancel);
        CancelButton = close;
        list.Controls.AddRange([notebook, close]);
    }
}
