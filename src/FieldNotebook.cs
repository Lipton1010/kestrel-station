using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Kestrel;

public sealed class FieldNotebook : Form
{
    private const string CluesPage = "Clues and transcript";
    private string shownTitle = "", shownText = "";
    private const string RadioCluePage = "Latest radio clue";
    private readonly record struct Page(int Level, string Title, string Text);
    private static readonly Page[] Lessons =
    {
        new(0, "First signal: print and strings", "Python can show words with print. Text inside matching quotes is a string. The quotes tell Python where the words begin and end; they are not part of the displayed message.\n\n```\nprint(\"Anyone there?\")\n```\n\nChange only the words between the quotes, then run the script. Python prints the message; the radio sends that output. A station reply is a separate response.\n\nIf Python reports a syntax error, check for both quotes and both parentheses. Either single or double quotes work if the pair matches. To include an apostrophe in a message, double quotes are useful: print(\"I'm here\")."),
        new(1, "Two lines and order", "Each print call normally ends with a new line. Put one call on each line to send two separate messages.\n\n```\nprint(\"This is the field operator\")\nprint(\"What is today's date?\")\n```\n\nPython runs statements from top to bottom. Swap these lines and the output order changes. The words can vary: what matters is the meaning of each message. An empty script prints nothing.\n\nTry predicting the order before running your code. Then compare your prediction with Your Python output."),
        new(2, "Variables: keep a reading", "A variable gives a value a name so you can use it again. The equals sign assigns the value on its right to the name on its left.\n\n```\nstation = \"Kestrel\"\nprint(station)\nstation = \"Ridge hut\"\nprint(station)\n```\n\nThe second assignment changes what station refers to. A name without quotes asks Python for its stored value; \"station\" in quotes is just the word station. Names are case-sensitive: station and Station are different. Use clear names with letters, numbers and underscores, and start with a letter or underscore.\n\nTry changing a stored reading and predict which value each print call will show."),
        new(3, "Input: ask a question", "input displays a prompt and waits for the player to enter a line. Save the answer in a variable and use it later.\n\n```\nname = input(\"Who is calling? \")\nprint(\"Hello,\", name)\n```\n\nIn the desk, type your answer into Program input and choose Send input while the program is waiting. input returns text, even when the player types digits. Use int(answer) only when you need a whole number; an invalid number raises a ValueError.\n\nTry two different answers. Does the output change as you expected?"),
        new(4, "Decisions: if and else", "A condition asks a question whose answer is True or False. Python runs the indented block under if when the condition is true, or the block under else when it is false.\n\n```\nrecord = input(\"Record: \")\nif record == \"match\":\n    print(\"Records agree\")\nelse:\n    print(\"Check the conflict\")\n```\n\nUse == to compare values; = assigns a value. The colon and indentation are part of the structure. Four spaces are a common indent. Comparisons of strings are case-sensitive, and extra spaces count.\n\nTest both a matching and a conflicting record. A rule that accepts both is not distinguishing them yet. Read the actual result against the result you expected."),
        new(5, "Lists and loops", "A list keeps several values in order. A for loop visits each value in turn.\n\n```\nreadings = [\"clear\", \"conflict\", \"clear\"]\nfor reading in readings:\n    print(reading)\n```\n\nThe square brackets make the list; commas separate its entries. The loop variable reading holds one item on each pass. The indented print runs once for each item. An empty list runs the block zero times.\n\nYou can put a familiar if/else inside the loop to check every reading. Try moving a conflicting item or adding another one. Does each item get checked?"),
        new(6, "Functions: make a reusable tool", "A function gives a name to a small piece of behavior. Define it once with def, then call it with different values.\n\n```\ndef check_record(record):\n    if record == \"match\":\n        return \"Records agree\"\n    return \"Check the conflict\"\n\nprint(check_record(\"match\"))\nprint(check_record(\"conflict\"))\n```\n\nrecord is a parameter: it receives the value supplied in each call. return sends a result back to the caller and ends that call. A function definition alone does not run its body.\n\nTest the function with both outcomes and a new input. A reusable rule should behave sensibly beyond the first example."),
        new(0, BooleanTitle, "A Boolean (bool) holds one of two values: True or False. Python is case-sensitive. Lowercase false is a name and raises NameError unless you assigned it first.\n\nFalse and \"False\" print alike. In an if condition, False skips the branch, but the nonempty string \"False\" takes it.\n\nnot computes the opposite truth value without changing the original. If storm_watch = True, not storm_watch evaluates to False; storm_watch still holds True."),
        new(7, "Author your mystery", "Build a small ordinary Python script with a title, an opening, a tool the player can use, a choice and two endings. Keep the first version simple enough to run from beginning to end.\n\n```\nprint(\"The Last Signal\")\nchoice = input(\"Follow the wire or open the log? \")\nif choice == \"wire\":\n    print(\"The wire leads to a locked door.\")\nelse:\n    print(\"The log points toward the ridge.\")\n```\n\nGive your tool a clear input and a result that changes the investigation. Save the script as a .py file and run it outside the game. Exercise the tool with a changed input and reach both endings. If an unexpected answer should have its own response, add an explicit branch instead of silently treating it as a valid choice.")
    };
    internal const string BooleanTitle = "Booleans, case sensitivity & not";
    internal void ShowBooleanLesson() => navigation.SelectedItem = BooleanTitle;
    private readonly Action<string> saveNotes;
    private readonly ListBox navigation = new();
    private readonly TextBox search = new();
    private readonly DeskTextBox notes = new();
    private readonly RichTextBox content = new();
    private readonly Label heading = new(), saveStatus = new();
    private readonly System.Windows.Forms.Timer saveTimer = new() { Interval = 600 };
    private string evidence;
    private readonly string radioClue;
    private string[] caseCards;
    private int level;
    private bool dirty;

    public FieldNotebook(string evidence, int lessonLevel, string personalNotes, Action<string> saveNotes,
        bool musicOn, bool effectsOn, Action<bool, bool> setAudio, string[] caseCards, string radioClue = "")
    {
        this.evidence = evidence ?? ""; this.saveNotes = saveNotes ?? throw new ArgumentNullException(nameof(saveNotes));
        this.radioClue = radioClue;
        this.caseCards = caseCards;
        level = Math.Clamp(lessonLevel, 0, 7);
        Text = "Kestrel Field Notebook"; BackColor = Color.FromArgb(31, 43, 43); ForeColor = Color.FromArgb(223, 220, 202);
        Font = new Font("Segoe UI", 10F); AutoScaleMode = AutoScaleMode.Dpi; MinimumSize = new Size(680, 500); Size = new Size(1060, 720); StartPosition = FormStartPosition.CenterParent;
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(16) };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36)); root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64)); Controls.Add(root);
        var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(0, 0, 14, 0) };
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize)); left.RowStyles.Add(new RowStyle(SizeType.AutoSize)); left.RowStyles.Add(new RowStyle(SizeType.AutoSize)); left.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.Controls.Add(left, 0, 0);
        var title = new Label { Text = "Field Notebook", AutoSize = true, Font = new Font("Consolas", 15F, FontStyle.Bold), Margin = new Padding(0, 0, 0, 10) }; left.Controls.Add(title, 0, 0);
        var consult = new Button { Text = "Ask the field desk…", Dock = DockStyle.Fill, AutoSize = true };
        left.RowCount = 6;
        left.RowStyles[3].SizeType = SizeType.AutoSize;
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var sound = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        var music = new CheckBox { Text = "Music", Checked = musicOn, AutoSize = true };
        var effects = new CheckBox { Text = "Effects", Checked = effectsOn, AutoSize = true };
        sound.Controls.AddRange(new Control[] { music, effects }); left.Controls.Add(sound, 0, 5);
        music.CheckedChanged += (_, _) => setAudio(music.Checked, effects.Checked);
        effects.CheckedChanged += (_, _) => setAudio(music.Checked, effects.Checked);
        left.Controls.Add(consult, 0, 3);
        consult.Click += (_, _) =>
        {
            using var desk = new FieldConsultation(LearningPassages(level), this.caseCards);
            desk.ShowDialog(this);
        };
        var searchLabel = new Label { Text = "Find a lesson", AutoSize = true }; left.Controls.Add(searchLabel, 0, 1);
        search.Dock = DockStyle.Fill; search.AccessibleName = "Search notebook"; search.TextChanged += (_, _) => RefreshNavigation(); left.Controls.Add(search, 0, 2);
        navigation.Dock = DockStyle.Fill; navigation.IntegralHeight = false; navigation.HorizontalScrollbar = true; navigation.BackColor = Color.FromArgb(18, 28, 29); navigation.ForeColor = ForeColor; navigation.BorderStyle = BorderStyle.FixedSingle; navigation.AccessibleName = "Notebook sections"; navigation.SelectedIndexChanged += (_, _) => ShowSelection(); left.Controls.Add(navigation, 0, 4);
        var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(18, 12, 18, 14), BackColor = Color.FromArgb(18, 28, 29) };
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize)); right.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); right.RowStyles.Add(new RowStyle(SizeType.AutoSize)); root.Controls.Add(right, 1, 0);
        heading.AutoSize = true; heading.Font = new Font("Consolas", 15F, FontStyle.Bold); heading.MaximumSize = new Size(620, 0); heading.Margin = new Padding(0, 0, 0, 10); right.Controls.Add(heading, 0, 0);
        var pages = new Panel { Dock = DockStyle.Fill }; right.Controls.Add(pages, 0, 1);
        content.Dock = DockStyle.Fill; content.BackColor = right.BackColor; content.ForeColor = ForeColor; content.ReadOnly = true; content.BorderStyle = BorderStyle.None; content.Font = Font; content.AccessibleName = "Notebook page"; content.DetectUrls = false; pages.Controls.Add(content);
        FieldTheme.UseDarkScrollBar(content);
        notes.Dock = DockStyle.Fill; notes.Multiline = true; notes.AcceptsReturn = true; notes.BackColor = right.BackColor; notes.ForeColor = ForeColor; notes.Font = Font; notes.BorderStyle = BorderStyle.FixedSingle; notes.AccessibleName = "Personal notes"; notes.Text = personalNotes ?? ""; notes.Visible = false; pages.Controls.Add(notes);
        notes.TextChanged += (_, _) => { dirty = true; saveStatus.Text = "Saving…"; saveTimer.Stop(); saveTimer.Start(); };
        saveStatus.AutoSize = true; saveStatus.ForeColor = Color.FromArgb(204, 176, 111); saveStatus.Margin = new Padding(0, 8, 0, 0); right.Controls.Add(saveStatus, 0, 2);
        saveTimer.Tick += (_, _) => { saveTimer.Stop(); SaveNotes(); };
        FormClosing += (_, e) => { saveTimer.Stop(); if (dirty && !SaveNotes()) e.Cancel = true; };
        FormClosed += (_, _) => saveTimer.Dispose();
        RefreshNavigation();
        FieldTheme.Apply(this);
        Shown += (_, _) => search.Focus();
    }

    internal void UpdateCase(string clues, int lessonLevel, string[] cards)
    {
        caseCards = cards;
        if (evidence == clues && level == lessonLevel) return;
        bool revealNewClues = evidence != clues && navigation.SelectedItem as string == CluesPage;
        evidence = clues;
        level = lessonLevel;
        RefreshNavigation();
        if (revealNewClues && navigation.SelectedItem as string == CluesPage)
        {
            content.Select(content.TextLength, 0);
            content.ScrollToCaret();
        }
    }

    internal static string[] LearningPassages(int level)
    {
        var learning = Lessons.Where(x => x.Level <= level).SelectMany(x => x.Text.Split("```")
            .SelectMany((section, i) => i % 2 == 1 ? new[] { section.Trim('\n') } :
                section.Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Where(p => p.Length > 0).Select(p => x.Title + "\n" + p)).ToList();
        if (level >= 2) learning.Add("NameError and quoted names\nPython looks up unquoted names. print(ridge) raises NameError if ridge has no assigned value. print(\"ridge\") displays the string ridge.");
        if (level >= 6) learning.Add("print versus return\nprint writes text to the output. return ends a function call and gives a value to its caller. Printing inside a function does not supply that value to the caller. A function reaching its end returns None.");
        return learning.ToArray();
    }

    private void RefreshNavigation()
    {
        string selected = navigation.SelectedItem as string ?? "";
        string term = search.Text.Trim();
        navigation.BeginUpdate(); navigation.Items.Clear();
        if (radioClue.Length > 0 && Matches(RadioCluePage, radioClue, term)) navigation.Items.Add(RadioCluePage);
        if (Matches(CluesPage, evidence, term)) navigation.Items.Add(CluesPage);
        if (Matches("Personal notes", notes.Text, term)) navigation.Items.Add("Personal notes");
        foreach (var page in Lessons.Where(x => x.Level <= level && Matches(x.Title, x.Text, term))) navigation.Items.Add(page.Title);
        int index = navigation.Items.IndexOf(selected); navigation.SelectedIndex = index >= 0 ? index : navigation.Items.Count > 0 ? 0 : -1;
        navigation.EndUpdate();
        if (navigation.SelectedIndex < 0)
        {
            shownTitle = shownText = "";
            heading.Text = "No matching pages"; content.Text = "Try another search."; content.Visible = true; notes.Visible = false;
        }
    }
    private static bool Matches(string title, string text, string term) => term.Length == 0 || title.Contains(term, StringComparison.OrdinalIgnoreCase) || text.Contains(term, StringComparison.OrdinalIgnoreCase);

    private void ShowSelection()
    {
        if (navigation.SelectedItem is not string title) return;
        heading.Text = title; bool isNotes = title == "Personal notes"; notes.Visible = isNotes; content.Visible = !isNotes;
        if (isNotes) return;
        string text = title switch
        {
            RadioCluePage => radioClue,
            CluesPage => string.IsNullOrWhiteSpace(evidence) ? "Your discoveries and transmissions will appear here as you find them." : evidence,
            _ => Lessons.First(x => x.Title == title).Text
        };
        if (shownTitle == title && shownText == text) return;
        shownTitle = title;
        shownText = text;
        content.Clear(); bool code = false;
        using var normal = new Font("Segoe UI", 10.5F);
        using var mono = new Font("Consolas", 10.5F);
        foreach (string part in text.Split("```", StringSplitOptions.None))
        {
            content.SelectionFont = code ? mono : normal;
            content.SelectionColor = code ? Color.FromArgb(204, 176, 111) : ForeColor;
            content.AppendText(part); code = !code;
        }
        content.SelectionStart = 0; content.SelectionLength = 0; content.ScrollToCaret();
    }
    private bool SaveNotes()
    {
        if (!dirty) return true;
        try { saveNotes(notes.Text); dirty = false; saveStatus.Text = "Notes saved"; return true; }
        catch (Exception ex) { saveStatus.Text = "Could not save notes: " + ex.Message; return false; }
    }
}
