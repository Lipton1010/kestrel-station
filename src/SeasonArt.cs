namespace Kestrel;

internal sealed class SeasonBackdrop : Control
{
    private Image? image;
    private string registerCard = "";
    private int dockTop, artTop;
    private float focalY;

    private const int Shade = 209;
    internal void SetLayout(int dockTop, int artTop, float focalY)
    {
        if (this.dockTop == dockTop && this.artTop == artTop && this.focalY == focalY) return;
        this.dockTop = dockTop;
        this.artTop = artTop;
        this.focalY = focalY;
        Invalidate(true);
    }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal Image? Image { get => image; set { if (image != value) { image = value; Invalidate(true); } } }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal string RegisterCard
    {
        get => registerCard;
        set { if (registerCard != value) { registerCard = value; Invalidate(); } }
    }

    public SeasonBackdrop() => SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
        ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Image == null || Width == 0 || Height == 0) return;
        var g = e.Graphics;
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
        float scale = (float)Width / Image.Width;
        float wholeScale = MathF.Ceiling(scale);
        if (wholeScale <= scale * 1.06f) scale = wholeScale;
        var frame = new Size((int)MathF.Ceiling(Image.Width * scale), (int)MathF.Ceiling(Image.Height * scale));
        int y = artTop == 0
            ? Math.Min(0, dockTop - (int)(frame.Height * .84f))
            : Math.Min(artTop, (artTop + dockTop) / 2 - (int)(frame.Height * focalY));
        var picture = new Rectangle((Width - frame.Width) / 2, y, frame.Width, frame.Height);
        g.DrawImage(Image, picture);
        if (RegisterCard.Length != 0)
            DrawRegisterCard(g, picture);

        if (artTop == 0)
        {
            var header = new Rectangle(0, 0, Width, Math.Max(1, Height / 7));
            using var fade = new System.Drawing.Drawing2D.LinearGradientBrush(header,
                Color.FromArgb(206, BackColor), Color.FromArgb(0, BackColor), System.Drawing.Drawing2D.LinearGradientMode.Vertical);
            g.FillRectangle(fade, header);
        }
        using var shade = new SolidBrush(Color.FromArgb(Shade, BackColor));
        g.FillRectangle(shade, 0, dockTop, Width, Math.Max(0, Height - dockTop));
        using var trim = new Pen(Color.FromArgb(183, 153, 97), Math.Max(1, Width / 1900));
        g.DrawLine(trim, 0, dockTop, Width, dockTop);
    }

    private void DrawRegisterCard(Graphics g, Rectangle picture)
    {
        int unit = Math.Max(1, (int)Math.Round(Width / 640f));
        var card = new Rectangle(picture.X + (int)(picture.Width * .47f),
            Math.Min(picture.Y + (int)(picture.Height * .77f), dockTop - 28 * unit),
            61 * unit, 24 * unit);
        using var shadow = new SolidBrush(Color.FromArgb(145, 31, 23, 17));
        using var paper = new SolidBrush(Color.FromArgb(218, 199, 157));
        using var labelFont = new Font("Consolas", 6 * unit, FontStyle.Bold, GraphicsUnit.Pixel);
        using var numberFont = new Font("Consolas", 13 * unit, FontStyle.Bold, GraphicsUnit.Pixel);
        g.FillRectangle(shadow, card.X + unit, card.Y + 2 * unit, card.Width, card.Height);
        g.FillRectangle(paper, card);
        var ink = Color.FromArgb(55, 40, 31);
        var centered = TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        string label = RegisterCard switch { "62" => "CARBON REGISTER", "V4" => "MILEAGE PAGE", _ => "JACKET REGISTER" };
        TextRenderer.DrawText(g, label, labelFont, new Rectangle(card.X, card.Y + 2 * unit,
            card.Width, 8 * unit), ink, centered);
        TextRenderer.DrawText(g, RegisterCard, numberFont, new Rectangle(card.X, card.Y + 9 * unit,
            card.Width, 15 * unit), ink, centered);
    }
}

/// <summary>The records on the blotter, drawn as paper objects with what the checker printed under each.</summary>
internal sealed class RecordStrip : Control
{
    private List<(string Record, string? Verdict)> items = new();
    internal float ArtScale = 1f;

    public RecordStrip()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        AccessibleRole = AccessibleRole.StaticText;
        TabStop = false;
    }

    public bool HasItems => items.Count != 0;

    public void SetItems(IEnumerable<(string Record, string? Verdict)> records)
    {
        items = records.ToList();
        AccessibleName = "Records on the blotter: " + string.Join("; ", items.Select(i =>
        {
            var (title, detail, mark) = SeasonStory.RecordObject(i.Record);
            return $"{title} ({detail}, {SeasonStory.MarkName(mark)}) checker printed {i.Verdict ?? "nothing yet"}";
        }));
        Invalidate();
    }

    private int CardW => (int)(158 * ArtScale);
    private int CardH => (int)(76 * ArtScale);
    private int Gap => (int)(12 * ArtScale);
    private int VerdictH => (int)(24 * ArtScale);

    private int Columns(int width) => Math.Max(1, Math.Min(items.Count, (width + Gap) / (CardW + Gap)));

    public int WidthFor(int width)
    {
        int columns = Columns(width);
        return Math.Min(width, columns * (int)(CardW * 1.18f) + (columns - 1) * Gap);
    }

    public int HeightFor(int width)
    {
        if (items.Count == 0) return 0;
        int columns = Columns(width);
        int rows = (items.Count + columns - 1) / columns;
        return rows * (CardH + VerdictH + Gap);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if (items.Count == 0) return;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var titleFont = new Font("Consolas", Math.Max(8, 13 * ArtScale), FontStyle.Bold, GraphicsUnit.Pixel);
        using var detailFont = new Font("Consolas", Math.Max(8, 12 * ArtScale), GraphicsUnit.Pixel);
        using var verdictFont = new Font("Consolas", Math.Max(8, 13 * ArtScale), FontStyle.Bold, GraphicsUnit.Pixel);
        using var paper = new SolidBrush(Color.FromArgb(226, 214, 182));
        using var ink = new SolidBrush(Color.FromArgb(46, 38, 30));
        using var faint = new SolidBrush(Color.FromArgb(120, 104, 84));
        using var hole = new SolidBrush(BackColor);
        using var dash = new Pen(Color.FromArgb(120, 104, 84), Math.Max(1, ArtScale)) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
        using var verdictInk = new SolidBrush(Color.FromArgb(220, 190, 127));
        using var waiting = new SolidBrush(Color.FromArgb(150, 160, 150));
        int columns = Columns(Width);
        int cardWidth = Math.Min((int)(CardW * 1.18f), (Width - (columns - 1) * Gap) / columns);
        for (int i = 0; i < items.Count; i++)
        {
            int x = i % columns * (cardWidth + Gap), y = i / columns * (CardH + VerdictH + Gap);
            var (title, detail, mark) = SeasonStory.RecordObject(items[i].Record);
            var card = new Rectangle(x, y, cardWidth, CardH);
            g.FillRectangle(paper, card);
            int pad = (int)(9 * ArtScale);
            int stub = (int)(42 * ArtScale);
            g.DrawString(title, titleFont, ink, new RectangleF(x + pad, y + pad, cardWidth - stub - pad, CardH / 2f));
            g.DrawString(detail, detailFont, faint, x + pad, y + CardH - pad - detailFont.Height * 2);
            g.DrawString(SeasonStory.MarkName(mark), detailFont, ink, x + pad, y + CardH - pad - detailFont.Height);
            int sx = x + cardWidth - stub;
            if (mark == 2)
            {
                // Torn edge: the other half is missing.
                var teeth = new List<PointF> { new(sx + stub, y) };
                for (int k = 0, n = 6; k <= n; k++) teeth.Add(new PointF(sx + (k % 2 == 0 ? 0 : 7 * ArtScale) + stub * .35f, y + CardH * k / (float)n));
                teeth.Add(new PointF(sx + stub, y + CardH));
                g.FillPolygon(hole, teeth.ToArray());
            }
            else
            {
                g.DrawLine(dash, sx, y + 3, sx, y + CardH - 3);
                if (mark == 1)
                {
                    float r = 9 * ArtScale;
                    g.FillEllipse(hole, sx + stub / 2f - r, y + CardH / 2f - r, 2 * r, 2 * r);
                }
            }
            string verdict = items[i].Verdict is { Length: > 0 } v ? "checker: " + v : "checker: not run";
            var caption = new Rectangle(x, y + CardH + (int)(3 * ArtScale), cardWidth, VerdictH);
            TextRenderer.DrawText(g, verdict, verdictFont, caption,
                items[i].Verdict is { Length: > 0 } ? verdictInk.Color : waiting.Color,
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }
}

internal static class SeasonArt
{
    private static readonly Dictionary<string, Image> frames = new();

    /// <summary>ridgeStage: Case 04 lab gate and Practice step (the hut). Finale/Complete keep the earned-mug desk art.</summary>
    internal static string SelectFrame(string caseId, bool tape, string finale, bool hasItem, bool complete, bool ridgeStage, Func<string, bool> exists)
    {
        if (caseId == CaseIds.Case02)
        {
            // The D8 tape box belongs to the operator/hold route only; other routes get their own audit plate.
            string audit = tape ? "records-audit.png" : "records-audit-archive.png";
            return hasItem && exists(audit) ? audit : tape ? "records-tape.png" : "archive.png";
        }
        if (caseId == CaseIds.Case03)
            return hasItem && exists("shutdown-correlator.png") ? "shutdown-correlator.png" : "shutdown.png";
        if (complete && exists("finale-complete.png")) return "finale-complete.png";
        if (ridgeStage && hasItem && exists("ridge-dossier.png")) return "ridge-dossier.png";
        if (ridgeStage && exists("ridge-relay.png")) return "ridge-relay.png";
        return exists(finale) ? finale : "finale.png";
    }
    internal static Image Frame(RadioState state, string caseId)
    {
        string name = SelectFrame(caseId, state.Route == "operator" && state.RouteFirstChoice,
            caseId == CaseIds.Case04 ? SeasonStory.FinaleFrame(state) : "",
            CaseProgress.HasItem(state, CaseIds.ItemFor(CaseIds.ExtraFor(caseId))),
            state.DossierFiling == RadioState.CompleteFiling, state.SeasonStep <= SeasonExercise.Practice, file => File.Exists(Path.Combine(AppContext.BaseDirectory, "art", file)));
        if (!frames.TryGetValue(name, out var image))
        {
            using var source = Image.FromFile(Path.Combine(AppContext.BaseDirectory, "art", name));
            frames[name] = image = new Bitmap(source);
        }
        return image;
    }
}
