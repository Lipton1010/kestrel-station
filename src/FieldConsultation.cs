namespace Kestrel;

internal sealed class FieldConsultation : Form
{
    private readonly DeskTextBox question = new() { Dock = DockStyle.Fill, Multiline = true, MaxLength = 900, AccessibleName = "Your question" };
    private readonly DeskTextBox answer = new() { Dock = DockStyle.Fill, ReadOnly = true, Multiline = true, AccessibleName = "Field desk answer" };
    private readonly DeskComboBox mode = new() { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Width = 225, AccessibleName = "Conversation topic" };
    private readonly Button ask = new() { Text = "Ask", AutoSize = true }, stop = new() { Text = "Cancel reply", AutoSize = true, Visible = false };
    private CancellationTokenSource? active;
    private readonly string[] lessons, evidence;
    private readonly string? nudgeRequest, runReceipt;

    internal FieldConsultation(string[] lessons, string[] evidence, string? mistake = null, string? receipt = null)
    {
        this.lessons = lessons;
        this.evidence = evidence;
        runReceipt = receipt;
        Text = "Kestrel · field desk"; Size = new Size(720, 540); MinimumSize = new Size(480, 360);
        StartPosition = FormStartPosition.CenterParent; Font = new Font("Segoe UI", 11);
        BackColor = Color.FromArgb(31, 43, 43); ForeColor = Color.FromArgb(223, 220, 202);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), ColumnCount = 1, RowCount = 5 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 74));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(layout);
        layout.Controls.Add(new Label { Text = "Consult the field desk", Font = new Font("Consolas", 16, FontStyle.Bold), AutoSize = true }, 0, 0);
        mode.Items.AddRange(new object[] { "Ask about Python", "Discuss the evidence" }); mode.SelectedIndex = 0;
        layout.Controls.Add(mode, 0, 1); layout.Controls.Add(question, 0, 2);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        buttons.Controls.AddRange(new Control[] { ask, stop }); layout.Controls.Add(buttons, 0, 3);
        answer.BackColor = Color.FromArgb(18, 28, 29); layout.Controls.Add(answer, 0, 4);
        answer.Text = "Ask a question in your own words. The field desk runs on this PC. Its suggestions are separate from the case record.";
        ask.Click += async (_, _) => await Consult();
        stop.Click += (_, _) => active?.Cancel();
        FormClosing += (_, _) => active?.Cancel();
        if (mistake != null)
        {
            Text = "Kestrel · a nudge"; mode.Visible = false;
            nudgeRequest = System.Text.RegularExpressions.Regex.Replace(mistake, @"(?im)(File\s+"")[^""\r\n]+(""\s*,\s*line\s+\d+)", "$1radio_script.py$2")
                .ReplaceLineEndings(Environment.NewLine);
            question.Text = nudgeRequest;
            question.ReadOnly = true;
            if (receipt == null) Shown += async (_, _) => await Consult();
            else
            {
                answer.Text = receipt;
                question.Text = nudgeRequest.Split(Environment.NewLine + Environment.NewLine, 2)[^1];
                question.Font = new Font("Consolas", 10);
                ask.Text = "Ask for more help";
                question.AccessibleName = "Failed run and Python code";
                layout.RowStyles[2].Height = 140;
                Shown += (_, _) => { question.Select(0, 0); ask.Focus(); };
            }
        }
        FieldTheme.Apply(this);
        if (mistake == null) Shown += (_, _) => question.Focus();
    }

    private async Task Consult()
    {
        string request = (nudgeRequest ?? question.Text).Trim();
        if (active != null || request.Length == 0) { question.Focus(); return; }
        using var job = new CancellationTokenSource();
        active = job;
        stop.Visible = true;
        stop.Focus();
        ask.Visible = mode.Enabled = false;
        Reply("Tuning the field desk…");
        var cards = mode.SelectedIndex == 0 ? lessons : evidence;
        try
        {
            Reply(await FieldReference.AnswerAsync(cards, request, job.Token));
        }
        catch (OperationCanceledException) { Reply("Reply cancelled."); }
        catch (Exception) { Reply("The local field desk could not answer. Your notebook pages are available."); }
        finally
        {
            active = null;
            if (!IsDisposed)
            {
                ask.Visible = mode.Enabled = true;
                if (stop.Focused) ask.Focus();
                stop.Visible = false;
            }
        }
    }

    private void Reply(string text)
    {
        if (!IsDisposed)
            answer.Text = (runReceipt == null ? text : runReceipt + "\n\n" + text).ReplaceLineEndings(Environment.NewLine);
    }
}

// Keep WinForms' edit control and its accessibility provider. The wheel scrolls
// the edit directly so the text can use the whole dark pane.
internal sealed class DeskTextBox : TextBox
{
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern nint SendMessage(nint hwnd, int message, nint wParam, nint lParam);

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (Multiline && ScrollBars == ScrollBars.None)
        {
            int lines = SystemInformation.MouseWheelScrollLines;
            if (lines < 0) lines = Math.Max(1, Height / Font.Height - 1);
            SendMessage(Handle, 0x00B6 /* EM_LINESCROLL */, 0, -e.Delta * lines / 120);
            if (e is HandledMouseEventArgs handled) handled.Handled = true;
            return;
        }
        base.OnMouseWheel(e);
    }
}

internal sealed class DeskButton : Button
{
    protected override void OnPaint(PaintEventArgs e)
    {
        if (Enabled || SystemInformation.HighContrast)
        {
            base.OnPaint(e);
            return;
        }
        e.Graphics.Clear(Color.FromArgb(42, 53, 55));
        using var border = new Pen(Color.FromArgb(86, 99, 95));
        e.Graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Color.FromArgb(176, 182, 170),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}

internal sealed class DeskNavigationButton : Button
{
    protected override AccessibleObject CreateAccessibilityInstance() => new NavigationAccessibleObject(this);

    private sealed class NavigationAccessibleObject(DeskNavigationButton owner) : ButtonBaseAccessibleObject(owner)
    {
        public override string? Help => Description;
        public override AccessibleStates State => base.State | (owner.Focused ? AccessibleStates.Focused : AccessibleStates.None);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        AccessibilityNotifyClients(AccessibleEvents.Focus, -1);
    }
}

internal sealed class DeskComboBox : ComboBox
{
    private readonly Chevron chevron = new();

    public DeskComboBox()
    {
        if (!SystemInformation.HighContrast)
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            Controls.Add(chevron);
        }
        FieldTheme.UseDarkScrollBar(this);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern nint FindWindowEx(nint parent, nint childAfter, string className, string? caption);
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern nint SendMessage(nint hwnd, int message, nint wParam, nint lParam);

    internal void ClearAutomaticSelection()
    {
        if (SystemInformation.HighContrast || DropDownStyle == ComboBoxStyle.DropDownList || !IsHandleCreated) return;
        nint edit = FindWindowEx(Handle, 0, "Edit", null);
        if (edit == 0) return;
        var selection = SendMessage(edit, 0x00B0 /* EM_GETSEL */, 0, 0);
        int end = (int)(selection >> 16);
        if ((selection & 0xFFFF) == 0 && end == Text.Length && end != 0)
            SendMessage(edit, 0x00B1 /* EM_SETSEL */, end, end);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ArrangeChevron();
        BeginInvoke(() => { ClearAutomaticSelection(); ArrangeChevron(); });
    }

    protected override void OnDropDownClosed(EventArgs e)
    {
        base.OnDropDownClosed(e);
        ClearAutomaticSelection();
    }

    protected override void OnSelectedIndexChanged(EventArgs e)
    {
        base.OnSelectedIndexChanged(e);
        if (!SystemInformation.HighContrast && DropDownStyle != ComboBoxStyle.DropDownList && IsHandleCreated)
            BeginInvoke(ClearAutomaticSelection);
    }

    protected override void OnEnter(EventArgs e)
    {
        base.OnEnter(e);
        if (IsHandleCreated) BeginInvoke(() => { if (Focused) ClearAutomaticSelection(); });
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (SystemInformation.HighContrast)
        {
            base.OnDrawItem(e);
            return;
        }
        bool selected = (e.State & (DrawItemState.Selected | DrawItemState.Focus)) != 0;
        using var paper = new SolidBrush(selected ? Color.FromArgb(81, 70, 48) : BackColor);
        e.Graphics.FillRectangle(paper, e.Bounds);
        string label = e.Index >= 0 ? GetItemText(Items[e.Index]) ?? "" : Text;
        TextRenderer.DrawText(e.Graphics, label, Font, e.Bounds, ForeColor,
            FieldTheme.ListTextFlags | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        e.DrawFocusRectangle();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        ItemHeight = Font.Height + 4;
        ArrangeChevron();
        if (IsHandleCreated) BeginInvoke(ArrangeChevron);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        ArrangeChevron();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible && IsHandleCreated) BeginInvoke(ArrangeChevron);
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct ComboInfo
    {
        public int Size;
        public NativeRect Item, Button;
        public int ButtonState;
        public nint ComboWindow, EditWindow, ListWindow;
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left, Top, Right, Bottom;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool GetComboBoxInfo(nint window, ref ComboInfo info);

    private void ArrangeChevron()
    {
        if (!IsHandleCreated || SystemInformation.HighContrast || chevron?.Parent != this) return;
        var info = new ComboInfo { Size = System.Runtime.InteropServices.Marshal.SizeOf<ComboInfo>() };
        if (!GetComboBoxInfo(Handle, ref info)) return;
        int nativeW = Math.Max(0, info.Button.Right - info.Button.Left);
        int h = Math.Max(1, info.Button.Bottom - info.Button.Top);
        int targetW = Math.Max(nativeW, Math.Min(Math.Max(18, Width / 3), (int)Math.Round(h * 0.65)));
        int left = Math.Max(1, info.Button.Right - targetW);
        chevron.Bounds = new Rectangle(left, info.Button.Top, Math.Max(1, info.Button.Right - left), h);
        chevron.BringToFront();
        chevron.Invalidate();
    }

    private sealed class Chevron : Control
    {
        public Chevron()
        {
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            AccessibleRole = AccessibleRole.None;
            BackColor = Color.FromArgb(48, 63, 62);
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x0084 /* WM_NCHITTEST */) message.Result = -1; // HTTRANSPARENT
            else base.WndProc(ref message);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using var arrow = new SolidBrush(Enabled ? Color.FromArgb(231, 226, 210) : SystemColors.GrayText);
            int x = Width / 2, y = Height / 2;
            int radius = Math.Max(4, Math.Min(Width / 3, Height / 5));
            int depth = Math.Max(3, radius * 2 / 3);
            e.Graphics.FillPolygon(arrow, [new Point(x - radius, y - depth / 2), new Point(x + radius, y - depth / 2), new Point(x, y + depth)]);
        }
    }
}

internal static class FieldTheme
{
    internal const TextFormatFlags ListTextFlags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
    private static readonly Color Field = Color.FromArgb(18, 28, 29), Ink = Color.FromArgb(223, 220, 202), Accent = Color.FromArgb(204, 176, 111);
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, ExactSpelling = true)]
    private static extern int SetWindowTheme(nint hwnd, string? appName, string? partList);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool ShowScrollBar(nint window, int bar, bool show);

    internal static void UseDarkScrollBar(Control control)
    {
        void ApplyTheme() => SetWindowTheme(control.Handle, SystemInformation.HighContrast ? null : "DarkMode_Explorer", null);
        control.HandleCreated += (_, _) => ApplyTheme();
        if (control.IsHandleCreated) ApplyTheme();

        if (control is not TextBox box) return;
        void Fit()
        {
            if (!box.IsHandleCreated || box.ScrollBars != ScrollBars.Vertical) return;
            int lines = box.GetLineFromCharIndex(box.TextLength) + 1;
            ShowScrollBar(box.Handle, 1, lines * box.Font.Height > box.ClientSize.Height - 4);
        }
        box.HandleCreated += (_, _) => Fit();
        box.TextChanged += (_, _) => Fit();
        box.SizeChanged += (_, _) => Fit();
        box.FontChanged += (_, _) => Fit();
        Fit();
    }

    internal static void UseDarkTitleBar(Form form, bool refreshOnActivation = false)
    {
        void ApplyTitleBar() { int dark = 1; DwmSetWindowAttribute(form.Handle, 20, ref dark, sizeof(int)); }
        form.HandleCreated += (_, _) => ApplyTitleBar();
        form.StyleChanged += (_, _) => { if (form.IsHandleCreated) ApplyTitleBar(); };
        if (refreshOnActivation)
        {
            form.Shown += (_, _) => ApplyTitleBar();
            form.Activated += (_, _) => ApplyTitleBar();
        }
    }

    internal static Label CreateNavigationHint(Control scene, Panel navigation)
    {
        var hint = new Label
        {
            AutoSize = true,
            Visible = false,
            UseMnemonic = false,
            Padding = new Padding(9, 4, 9, 4),
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = SystemInformation.HighContrast ? SystemColors.Info : Field,
            ForeColor = SystemInformation.HighContrast ? SystemColors.InfoText : Ink
        };
        scene.Controls.Add(hint);
        hint.BringToFront();
        void Position()
        {
            if (!hint.Visible) return;
            var bounds = scene.RectangleToClient(navigation.RectangleToScreen(navigation.ClientRectangle));
            hint.MaximumSize = new Size(Math.Max(1, scene.ClientSize.Width - 16), 0);
            hint.Location = new Point(Math.Max(8, bounds.Right - hint.Width), bounds.Bottom + 4);
        }
        hint.VisibleChanged += (_, _) => Position();
        hint.TextChanged += (_, _) => Position();
        navigation.LocationChanged += (_, _) => Position();
        navigation.SizeChanged += (_, _) => Position();
        return hint;
    }

    internal static void DescribeControl(Label hint, DeskNavigationButton control, string description)
    {
        control.AccessibleDescription = description;
        void ShowHint(DeskNavigationButton button)
        {
            hint.Tag = button;
            hint.Text = button.AccessibleDescription;
            hint.Show();
        }
        void HideHint()
        {
            if (hint.Tag != control) return;
            hint.Hide();
            hint.Tag = null;
        }
        control.Click += (_, _) => { HideHint(); hint.Hide(); hint.Tag = null; };
        bool hovered = false;
        control.MouseEnter += (_, _) => { hovered = true; ShowHint(control); };
        control.MouseMove += (_, _) =>
        {
            if (!hovered || hint.Tag != control) { hovered = true; ShowHint(control); }
        };
        control.MouseLeave += (_, _) =>
        {
            hovered = false;
            control.BeginInvoke(() =>
            {
                if (hint.IsDisposed || hint.Tag != control || hovered) return;
                var next = control.Parent?.Controls.OfType<DeskNavigationButton>().FirstOrDefault(button =>
                    button.Visible && button.ClientRectangle.Contains(button.PointToClient(Control.MousePosition)));
                if (next != null) ShowHint(next);
                else HideHint();
            });
        };
        control.GotFocus += (_, _) =>
        {
            if (Control.MouseButtons == MouseButtons.None) ShowHint(control);
        };
        control.LostFocus += (_, _) => { if (!hovered) HideHint(); };
    }

    internal static void SetWindowMode(Form form, bool fullScreen, Rectangle screen, Rectangle window)
    {
        form.WindowState = FormWindowState.Normal;
        form.FormBorderStyle = fullScreen ? FormBorderStyle.None : FormBorderStyle.Sizable;
        form.Bounds = fullScreen ? screen : window;
        if (fullScreen) form.WindowState = FormWindowState.Maximized;
    }

    internal static void Apply(Form form)
    {
        form.KeyPreview = true;
        form.KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) { e.Handled = true; form.Close(); } };
        UseDarkTitleBar(form);
        Style(form);
    }
    private static void Style(Control root)
    {
        foreach (Control c in root.Controls)
        {
            if (c is TextBoxBase or ListBox or ComboBox) { c.BackColor = Field; c.ForeColor = Ink; }
            if (c is TextBox { Multiline: true } box && box is not DeskTextBox)
            {
                void FitScrollBar()
                {
                    var area = new Size(Math.Max(1, box.Width - 8), int.MaxValue);
                    var flags = TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak;
                    box.ScrollBars = TextRenderer.MeasureText(box.Text + " ", box.Font, area, flags).Height > box.Height - 4
                        ? ScrollBars.Vertical : ScrollBars.None;
                }
                box.SizeChanged += (_, _) => FitScrollBar();
                box.TextChanged += (_, _) => FitScrollBar();
                FitScrollBar();
            }
            if (c is Button b) { b.FlatStyle = FlatStyle.Flat; b.BackColor = Color.FromArgb(43, 54, 50); b.ForeColor = Accent; b.FlatAppearance.BorderColor = Accent; }
            if (c is ListBox list)
            {
                list.DrawMode = DrawMode.OwnerDrawFixed;
                void SizeRow() => list.ItemHeight = list.Font.Height + 6;
                list.HandleCreated += (_, _) => SizeRow();
                list.FontChanged += (_, _) => SizeRow();
                SizeRow();
                list.DrawItem += (_, e) => { if (e.Index < 0) return; bool selected = (e.State & DrawItemState.Selected) != 0; using var bg = new SolidBrush(selected ? Color.FromArgb(87, 74, 48) : Field); e.Graphics.FillRectangle(bg, e.Bounds); TextRenderer.DrawText(e.Graphics, list.Items[e.Index]?.ToString(), e.Font, e.Bounds, Ink, ListTextFlags); e.DrawFocusRectangle(); };
            }
            Style(c);
        }
    }
}
