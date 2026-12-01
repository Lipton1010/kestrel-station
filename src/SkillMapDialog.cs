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
    internal SkillMapDialog(RadioState state)
    {
        Text = "Skill map";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(610, 470);
        Font = new Font("Segoe UI", 11);
        ForeColor = Color.WhiteSmoke;
        BackColor = Color.FromArgb(24, 36, 37);
        FieldTheme.UseDarkTitleBar(this);
        var list = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(16) };
        Controls.Add(list);
        list.Controls.Add(RelayDesk.Caption($"Current streak: {state.CurrentStreak}   ·   Best: {state.BestStreak}   ·   First-try streak: {state.FirstTryStreak}"));
        foreach (string row in Rows(state)) list.Controls.Add(RelayDesk.Caption(row));
        var launch = RelayDesk.Button("Open Relay Diagnostics", () => DialogResult = DialogResult.Yes);
        launch.Enabled = state.Stage >= 1;
        list.Controls.Add(launch);
        list.Controls.Add(RelayDesk.Button("Notebook · Boolean reference", () => DialogResult = DialogResult.OK));
    }
}
