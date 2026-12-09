using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace ShiftTracker;

internal static class Theme
{
    public static readonly Color Bg = Color.FromArgb(13, 16, 19);
    public static readonly Color Surface = Color.FromArgb(21, 26, 31);
    public static readonly Color Raised = Color.FromArgb(31, 38, 46);
    public static readonly Color RaisedHover = Color.FromArgb(40, 49, 59);
    public static readonly Color Line = Color.FromArgb(42, 51, 61);
    public static readonly Color Ink = Color.FromArgb(235, 240, 245);
    public static readonly Color Muted = Color.FromArgb(138, 152, 166);
    public static readonly Color Accent = Color.FromArgb(61, 220, 151);
    public static readonly Color AccentDim = Color.FromArgb(24, 70, 54);
    public static readonly Color Warn = Color.FromArgb(255, 180, 84);
    public static readonly Color Danger = Color.FromArgb(255, 92, 108);

    public static Font Ui(float size, FontStyle style = FontStyle.Regular) => new Font("Segoe UI", size, style, GraphicsUnit.Point);

    public static GraphicsPath Round(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = radius * 2;
        if (d <= 0) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static void Text(Graphics g, string text, Font font, Color color, RectangleF rect, StringAlignment h = StringAlignment.Center, StringAlignment v = StringAlignment.Center)
    {
        using var brush = new SolidBrush(color);
        using var fmt = new StringFormat { Alignment = h, LineAlignment = v, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.DrawString(text, font, brush, rect, fmt);
    }
}

internal enum ButtonKind { Secondary, Primary, Danger }

internal sealed class FlatButton : Control, IButtonControl
{
    private bool hover, down;
    public ButtonKind Kind { get; set; } = ButtonKind.Secondary;
    public bool Toggled { get; set; }
    public DialogResult DialogResult { get; set; } = DialogResult.None;

    public FlatButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Cursor = Cursors.Hand;
        Font = Theme.Ui(9.5f, FontStyle.Bold);
        Size = new Size(120, 36);
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    public void NotifyDefault(bool value) { }
    public void PerformClick() => OnClick(EventArgs.Empty);

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        if (DialogResult != DialogResult.None && FindForm() is Form form)
            form.DialogResult = DialogResult;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color fill, border, ink;
        if (!Enabled) { fill = Theme.Surface; border = Theme.Line; ink = Color.FromArgb(90, 102, 114); }
        else if (Toggled) { fill = Theme.AccentDim; border = Theme.Accent; ink = Theme.Accent; }
        else if (Kind == ButtonKind.Primary) { fill = down ? Color.FromArgb(44, 180, 124) : hover ? Color.FromArgb(90, 235, 172) : Theme.Accent; border = fill; ink = Color.FromArgb(8, 30, 20); }
        else if (Kind == ButtonKind.Danger) { fill = down ? Color.FromArgb(120, 40, 50) : hover ? Color.FromArgb(90, 34, 42) : Color.FromArgb(66, 30, 36); border = Theme.Danger; ink = Theme.Danger; }
        else { fill = down ? Theme.Line : hover ? Theme.RaisedHover : Theme.Raised; border = Theme.Line; ink = Theme.Ink; }
        var rect = new RectangleF(.5f, .5f, Width - 1.5f, Height - 1.5f);
        using (var path = Theme.Round(rect, 9))
        using (var b = new SolidBrush(fill))
        using (var pen = new Pen(border, 1f))
        {
            g.FillPath(b, path);
            g.DrawPath(pen, path);
        }
        Theme.Text(g, Text, Font, ink, new RectangleF(6, 0, Width - 12, Height));
    }
}

internal sealed class Segmented : Control
{
    private int hoverIndex = -1;
    public string[] Items { get; set; } = Array.Empty<string>();
    private int selected;
    public int Selected { get => selected; set { selected = value; Invalidate(); } }
    public event EventHandler? SelectionChanged;

    public Segmented()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
        Font = Theme.Ui(9.5f, FontStyle.Bold);
        Size = new Size(300, 36);
    }

    private int IndexAt(int x) => Items.Length == 0 ? -1 : Math.Clamp(x * Items.Length / Math.Max(1, Width), 0, Items.Length - 1);
    protected override void OnMouseMove(MouseEventArgs e) { hoverIndex = IndexAt(e.X); Invalidate(); base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { hoverIndex = -1; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        int i = IndexAt(e.X);
        if (i >= 0 && i != selected) { selected = i; Invalidate(); SelectionChanged?.Invoke(this, EventArgs.Empty); }
        base.OnMouseDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var outer = new RectangleF(.5f, .5f, Width - 1.5f, Height - 1.5f);
        using (var path = Theme.Round(outer, 9))
        using (var b = new SolidBrush(Theme.Raised))
        using (var pen = new Pen(Theme.Line))
        {
            g.FillPath(b, path);
            g.DrawPath(pen, path);
        }
        if (Items.Length == 0) return;
        float w = (Width - 1f) / Items.Length;
        for (int i = 0; i < Items.Length; i++)
        {
            var r = new RectangleF(3 + i * w, 3, w - 3, Height - 7);
            if (i == selected)
            {
                using var path = Theme.Round(r, 7);
                using var b = new SolidBrush(Theme.AccentDim);
                using var pen = new Pen(Theme.Accent);
                g.FillPath(b, path);
                g.DrawPath(pen, path);
            }
            Theme.Text(g, Items[i], Font, i == selected ? Theme.Accent : (i == hoverIndex ? Theme.Ink : Theme.Muted), r);
        }
    }
}

internal sealed class Card : Panel
{
    public string Title { get; set; } = "";

    public Card()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Surface;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(.5f, .5f, Width - 1.5f, Height - 1.5f);
        using (var path = Theme.Round(rect, 14))
        using (var b = new SolidBrush(Theme.Surface))
        using (var pen = new Pen(Theme.Line))
        {
            g.FillPath(b, path);
            g.DrawPath(pen, path);
        }
        Theme.Text(g, Title.ToUpperInvariant(), Theme.Ui(8.5f, FontStyle.Bold), Theme.Muted, new RectangleF(18, 14, Width - 36, 22), StringAlignment.Near);
    }
}

internal sealed class GearTile : Control
{
    public string State { get; }
    public bool Learned { get; set; }
    public int Samples { get; set; }
    public bool IsActive { get; set; }
    public bool IsLearning { get; set; }
    public bool Disabled { get; set; }
    private bool hover;

    public GearTile(string state)
    {
        State = state;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
        Size = new Size(108, 70);
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color fill = Theme.Raised, border = Theme.Line, ink = Theme.Ink;
        if (Disabled) { fill = Theme.Surface; ink = Color.FromArgb(70, 82, 94); }
        else if (IsLearning) { fill = Color.FromArgb(60, 46, 16); border = Theme.Warn; ink = Theme.Warn; }
        else if (IsActive) { fill = Theme.AccentDim; border = Theme.Accent; ink = Theme.Accent; }
        else if (hover) fill = Theme.RaisedHover;
        var rect = new RectangleF(.5f, .5f, Width - 1.5f, Height - 1.5f);
        using (var path = Theme.Round(rect, 11))
        using (var b = new SolidBrush(fill))
        using (var pen = new Pen(border, IsActive || IsLearning ? 1.6f : 1f))
        {
            g.FillPath(b, path);
            g.DrawPath(pen, path);
        }
        Theme.Text(g, States.Display(State), Theme.Ui(19, FontStyle.Bold), ink, new RectangleF(0, 6, Width, 40));
        string caption = Disabled ? Loc.T("nur V2") : IsLearning ? Loc.T("lernt …") : Learned ? Loc.T("gelernt") : Loc.T("offen");
        Color capColor = Disabled ? Color.FromArgb(70, 82, 94) : IsLearning ? Theme.Warn : Learned ? Theme.Accent : Theme.Muted;
        Theme.Text(g, caption, Theme.Ui(8.5f), capColor, new RectangleF(0, 44, Width, 20));
    }
}

/// <summary>Live-Vorschau mit Ausschnitt-Editor (Rechteck aufziehen / verschieben / Ecken ziehen) und Markeranzeige.</summary>
internal sealed class PreviewView : Control
{
    private Bitmap? image;
    private FrameInfo? info;
    private RectangleF crop = new(0, 0, 1, 1);
    private int dragMode; // 0 = nichts, 1 = neu, 2 = verschieben, 3.. = Griffe (3 TL, 4 TR, 5 BL, 6 BR)
    private PointF dragStart;
    private RectangleF cropAtStart;
    private string hint = Loc.T("Keine Kamera verbunden");
    private float smx, smy, smh;
    private bool smValid;

    public bool EditCrop { get; set; }
    private bool pickMode;
    public bool PickMode { get => pickMode; set { pickMode = value; Cursor = value ? Cursors.Cross : Cursors.Default; Invalidate(); } }
    public event Action<float, float>? ColorPicked;
    public RectangleF Crop { get => crop; set { crop = value; Invalidate(); } }
    public string Hint { get => hint; set { hint = value; Invalidate(); } }
    public event Action<RectangleF>? CropChanged;

    public PreviewView()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Black;
    }

    public void SetFrame(FrameInfo? fi)
    {
        var oldInfo = info;
        info = fi;
        image = fi?.Image;
        Invalidate();
        oldInfo?.Dispose();
    }

    private RectangleF ImageRect()
    {
        if (image == null || image.Width == 0) return new RectangleF(0, 0, Width, Height);
        float s = Math.Min(Width / (float)image.Width, Height / (float)image.Height);
        float w = image.Width * s, h = image.Height * s;
        return new RectangleF((Width - w) / 2, (Height - h) / 2, w, h);
    }

    private RectangleF CropOnScreen(RectangleF ir) => new(ir.X + crop.X * ir.Width, ir.Y + crop.Y * ir.Height, crop.Width * ir.Width, crop.Height * ir.Height);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Color.FromArgb(8, 10, 12));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (image == null)
        {
            Theme.Text(g, hint, Theme.Ui(12), Theme.Muted, new RectangleF(0, 0, Width, Height));
            return;
        }
        var ir = ImageRect();
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        g.DrawImage(image, ir);

        var cs = CropOnScreen(ir);
        bool full = crop.Width > .995f && crop.Height > .995f;
        if (!full)
        {
            using var dim = new SolidBrush(Color.FromArgb(150, 0, 0, 0));
            g.FillRectangle(dim, ir.X, ir.Y, ir.Width, cs.Y - ir.Y);
            g.FillRectangle(dim, ir.X, cs.Bottom, ir.Width, ir.Bottom - cs.Bottom);
            g.FillRectangle(dim, ir.X, cs.Y, cs.X - ir.X, cs.Height);
            g.FillRectangle(dim, cs.Right, cs.Y, ir.Right - cs.Right, cs.Height);
        }
        if (!full || EditCrop)
        {
            using var pen = new Pen(EditCrop ? Theme.Warn : Color.FromArgb(120, Theme.Accent), EditCrop ? 2f : 1.2f);
            if (EditCrop) pen.DashStyle = DashStyle.Dash;
            g.DrawRectangle(pen, cs.X, cs.Y, cs.Width, cs.Height);
        }
        if (PickMode)
            Theme.Text(g, Loc.T("Klicke im Livebild auf die farbige Fläche rund um das dunkle Loch des Knaufs."), Theme.Ui(10, FontStyle.Bold), Theme.Warn, new RectangleF(ir.X, ir.Y + 8, ir.Width, 26));
        if (EditCrop)
        {
            using var hb = new SolidBrush(Theme.Warn);
            foreach (var p in new[] { new PointF(cs.Left, cs.Top), new PointF(cs.Right, cs.Top), new PointF(cs.Left, cs.Bottom), new PointF(cs.Right, cs.Bottom) })
                g.FillEllipse(hb, p.X - 6, p.Y - 6, 12, 12);
            Theme.Text(g, Loc.T("Rechteck um den Schalthebel ziehen · nur dieser Bereich wird ausgewertet"), Theme.Ui(10, FontStyle.Bold), Theme.Warn, new RectangleF(ir.X, ir.Y + 8, ir.Width, 26));
        }

        // Marker
        if (info?.Obs != null)
        {
            var o = info.Obs;
            float tmx = ir.X + (float)(o.Cx / info.FrameW) * ir.Width;
            float tmy = ir.Y + (float)(o.Cy / info.FrameH) * ir.Height;
            float thalf = (float)(o.Size / info.FrameW) * ir.Width * .62f;
            if (!smValid) { smx = tmx; smy = tmy; smh = thalf; smValid = true; }
            else { smx += (tmx - smx) * .35f; smy += (tmy - smy) * .35f; smh += (thalf - smh) * .35f; }
            float mx = smx, my = smy, half = smh;
            bool ok = info.Cls.Accepted;
            Color c = ok ? Theme.Accent : Theme.Warn;
            using var pen = new Pen(c, 2.4f);
            g.DrawRectangle(pen, mx - half, my - half, half * 2, half * 2);
            g.DrawLine(pen, mx - 7, my, mx + 7, my);
            g.DrawLine(pen, mx, my - 7, mx, my + 7);
            string label = ok ? States.Display(info.Cls.State!) : "?";
            var chip = new RectangleF(mx - half, my - half - 30, 64, 26);
            using (var path = Theme.Round(chip, 8))
            using (var b = new SolidBrush(Color.FromArgb(220, 10, 14, 17)))
                g.FillPath(b, path);
            Theme.Text(g, label, Theme.Ui(11, FontStyle.Bold), c, chip);
        }
        else smValid = false;
        if (info != null)
            Theme.Text(g, info.Fps.ToString("F0") + " fps", Theme.Ui(8.5f), Color.FromArgb(170, 255, 255, 255), new RectangleF(ir.Right - 90, ir.Bottom - 26, 82, 20), StringAlignment.Far);
    }

    private int HitHandle(RectangleF cs, PointF p)
    {
        const float r = 12;
        if (Math.Abs(p.X - cs.Left) < r && Math.Abs(p.Y - cs.Top) < r) return 3;
        if (Math.Abs(p.X - cs.Right) < r && Math.Abs(p.Y - cs.Top) < r) return 4;
        if (Math.Abs(p.X - cs.Left) < r && Math.Abs(p.Y - cs.Bottom) < r) return 5;
        if (Math.Abs(p.X - cs.Right) < r && Math.Abs(p.Y - cs.Bottom) < r) return 6;
        return cs.Contains(p) ? 2 : 1;
    }

    private PointF ToNorm(PointF p, RectangleF ir) => new(Math.Clamp((p.X - ir.X) / ir.Width, 0, 1), Math.Clamp((p.Y - ir.Y) / ir.Height, 0, 1));

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (PickMode && image != null && e.Button == MouseButtons.Left)
        {
            var ir0 = ImageRect();
            if (ir0.Contains(e.Location))
            {
                int px = (int)((e.X - ir0.X) / ir0.Width * image.Width), py = (int)((e.Y - ir0.Y) / ir0.Height * image.Height);
                long r = 0, gg = 0, bb = 0; int n = 0;
                for (int yy = py - 2; yy <= py + 2; yy++)
                    for (int xx = px - 2; xx <= px + 2; xx++)
                        if (xx >= 0 && yy >= 0 && xx < image.Width && yy < image.Height) { var c = image.GetPixel(xx, yy); r += c.R; gg += c.G; bb += c.B; n++; }
                if (n > 0)
                {
                    var avg = Color.FromArgb((int)(r / n), (int)(gg / n), (int)(bb / n));
                    PickMode = false;
                    ColorPicked?.Invoke(avg.GetHue() / 2f, avg.GetSaturation());
                }
            }
            return;
        }
        if (!EditCrop || image == null || e.Button != MouseButtons.Left) return;
        var ir = ImageRect();
        dragMode = HitHandle(CropOnScreen(ir), e.Location);
        dragStart = ToNorm(e.Location, ir);
        cropAtStart = crop;
        Capture = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!EditCrop || image == null) return;
        var ir = ImageRect();
        if (dragMode == 0)
        {
            int h = HitHandle(CropOnScreen(ir), e.Location);
            Cursor = h == 2 ? Cursors.SizeAll : h >= 3 ? Cursors.Cross : Cursors.Cross;
            return;
        }
        var p = ToNorm(e.Location, ir);
        const float minSize = .08f;
        RectangleF r = crop;
        switch (dragMode)
        {
            case 1:
                r = RectangleF.FromLTRB(Math.Min(dragStart.X, p.X), Math.Min(dragStart.Y, p.Y), Math.Max(dragStart.X, p.X), Math.Max(dragStart.Y, p.Y));
                break;
            case 2:
                {
                    float dx = p.X - dragStart.X, dy = p.Y - dragStart.Y;
                    float x = Math.Clamp(cropAtStart.X + dx, 0, 1 - cropAtStart.Width);
                    float y = Math.Clamp(cropAtStart.Y + dy, 0, 1 - cropAtStart.Height);
                    r = new RectangleF(x, y, cropAtStart.Width, cropAtStart.Height);
                    break;
                }
            default:
                {
                    float l = cropAtStart.Left, t = cropAtStart.Top, rr = cropAtStart.Right, b = cropAtStart.Bottom;
                    if (dragMode == 3 || dragMode == 5) l = Math.Min(p.X, rr - minSize);
                    if (dragMode == 4 || dragMode == 6) rr = Math.Max(p.X, l + minSize);
                    if (dragMode == 3 || dragMode == 4) t = Math.Min(p.Y, b - minSize);
                    if (dragMode == 5 || dragMode == 6) b = Math.Max(p.Y, t + minSize);
                    r = RectangleF.FromLTRB(l, t, rr, b);
                    break;
                }
        }
        if (r.Width < minSize || r.Height < minSize) return;
        crop = r;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (dragMode != 0)
        {
            dragMode = 0;
            Capture = false;
            CropChanged?.Invoke(crop);
        }
    }
}
