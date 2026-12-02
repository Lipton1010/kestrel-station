namespace Kestrel;

internal sealed class SkillMapDialog : Form
{
    private static readonly string[][] SkillBeats = [
        ["c2.tally", "c2.compare", "c2.report"], ["c2.gate", "c2.sort"], ["c2.poll"],
        ["c3.slips", "c3.filter"], ["c3.match", "c3.scope"], ["c3.tally", "c3.sets"], ["c3.parse"],
        ["c4.salvage", "c4.keys", "c4.catch"], ["c4.packet", "c4.request"], ["c4.record", "c4.dossier"]
    ];

    private static IEnumerable<string> CaseRows(RadioState state)
    {
        for (int i = 0; i < CaseIds.Skills.Length; i++)
        {
            var beats = SkillBeats[i];
            string caseId = RadioState.Cases.Single(id => CaseIds.CoreBeats(id).Contains(beats[0]));
            string status = !CaseProgress.LabReached(state, caseId) ? "Upcoming" :
                CaseProgress.Grandfathered(state, caseId) || beats.All(state.CompletedExercises.Contains) ? "Mastered" : "Available";
            yield return CaseIds.Skills[i] + " · " + status;
        }
        foreach (string id in RadioState.Cases)
        {
            string extra = CaseIds.ExtraFor(id);
            if (CaseProgress.ExtraUnlocked(state, extra))
                yield return "Case " + id[^2..] + " Extra credit · " + (CaseProgress.HasItem(state, CaseIds.ItemFor(extra)) ? "Earned" : "Available");
        }
    }

    internal static string[] Rows(RadioState s) =>
    [
        "Print & Strings · " + (s.Stage >= 1 ? "Mastered" : "Available"),
        "Two-Line Order · " + (s.Stage >= 3 ? "Mastered" : s.Stage >= 1 ? "Available" : "Upcoming"),
        "Variables & State · " + (s.RouteStep >= 2 ? "Mastered" : s.Stage >= 3 ? "Available" : "Upcoming"),
        "Booleans, Case Sensitivity & not · " + (s.Stage == 0 ? "Unlocks after first contact" : s.RelayMonitorUnlocked ? "Mastered" : "Available"),
        .. CaseRows(s)
    ];
    internal const string Legend = "Current = passes in a row · First-try = passed without a failed run or help";
    internal string SelectedLab { get; private set; } = "";
    internal SkillMapDialog(RadioState state, bool fromRelay = false, Form? source = null)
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
        FieldTheme.UseDarkTitleBar(this, refreshOnActivation: true);
        var list = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(16) };
        Controls.Add(list);
        list.Controls.Add(RelayDesk.Caption($"Current streak: {state.CurrentStreak}   ·   Best: {state.BestStreak}   ·   First-try streak: {state.FirstTryStreak}"));
        list.Controls.Add(RelayDesk.Caption(Legend));
        var skills = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2 };
        list.Controls.Add(skills);
        foreach (string row in Rows(state))
        {
            var parts = row.Split(" · ");
            var name = RelayDesk.Caption(parts[0]);
            name.Margin = new Padding(3);
            var chip = RelayDesk.Caption(parts[1]);
            chip.Dock = DockStyle.None;
            chip.Anchor = AnchorStyles.Left;
            chip.Margin = name.Margin;
            chip.BackColor = parts[1] is "Mastered" or "Earned" ? Color.DarkSlateGray : Color.FromArgb(54, 63, 62);
            skills.Controls.Add(name);
            skills.Controls.Add(chip);
        }
        var launch = RelayDesk.Button("Open Relay Diagnostics", () => DialogResult = DialogResult.Yes);
        for (Form? parent = source; parent != null; parent = parent.Owner) fromRelay |= parent is RelayDesk;
        launch.Enabled = state.Stage >= 1 && !fromRelay;
        if (fromRelay) launch.AccessibleDescription = "Already open";
        list.Controls.Add(launch);
        void AddLab(string id, string label)
        {
            var button = RelayDesk.Button(label, () =>
            {
                SelectedLab = id;
                DialogResult = DialogResult.Retry;
            });
            list.Controls.Add(button);
            Shown += (_, _) =>
            {
                for (Form? parent = Owner; parent != null; parent = parent.Owner)
                    if (parent is CaseLab active && active.LabId == id)
                    { button.Enabled = false; button.AccessibleDescription = "Already open"; }
            };
        }
        string current = CaseIds.CaseOf(state.SeasonStep);
        if (CaseProgress.LabReached(state, current)) AddLab(current, "Open Case " + current[^2..] + " Lab");
        foreach (string id in RadioState.Cases.Where(id => id != current && CaseProgress.LabReached(state, id)))
            AddLab(id, "Practise Case " + id[^2..] + " Lab");
        foreach (string id in RadioState.Cases)
            if (CaseProgress.ExtraUnlocked(state, CaseIds.ExtraFor(id)))
                AddLab(CaseIds.ExtraFor(id), "Case " + id[^2..] + " extra credit");
        // Focus lands on a launch button near the end of the list; always open showing the streak header and first rows.
        Shown += (_, _) => list.AutoScrollPosition = Point.Empty;
        var notebook = RelayDesk.Button("Notebook · Boolean reference", () => DialogResult = DialogResult.OK);
        notebook.Enabled = state.Stage >= 1;
        if (!notebook.Enabled) notebook.AccessibleDescription = "Unlocks after first contact";
        var close = RelayDesk.Button("Close", () => DialogResult = DialogResult.Cancel);
        CancelButton = close;
        list.Controls.AddRange([notebook, close]);
    }

    // Existing RelayDesk callers handle Yes/OK. Dispatch the case selection before returning to them.
    internal DialogResult ShowDialog(RelayDesk owner)
    {
        var result = base.ShowDialog(owner);
        if (result == DialogResult.Retry)
            for (Form? form = owner; form != null; form = form.Owner)
                if (form is RadioDesk desk) { desk.OpenCaseLab(owner, SelectedLab); break; }
        return result;
    }
}
