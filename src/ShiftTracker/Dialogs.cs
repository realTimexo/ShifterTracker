using System.Runtime.InteropServices;

namespace ShiftTracker;

internal class DarkForm : Form
{
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    public DarkForm()
    {
        BackColor = Theme.Bg;
        ForeColor = Theme.Ink;
        Font = Theme.Ui(9.5f);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try { int on = 1; DwmSetWindowAttribute(Handle, 20, ref on, 4); } catch { }
    }

    protected static Label Lbl(string text, int x, int y, int w, bool muted = false, float size = 9.5f, FontStyle style = FontStyle.Regular)
        => new Label { Text = text, Location = new Point(x, y), Size = new Size(w, 22), ForeColor = muted ? Theme.Muted : Theme.Ink, BackColor = Color.Transparent, Font = Theme.Ui(size, style) };

    public static void StyleCombo(ComboBox c)
    {
        c.DropDownStyle = ComboBoxStyle.DropDownList;
        c.FlatStyle = FlatStyle.Flat;
        c.BackColor = Theme.Raised;
        c.ForeColor = Theme.Ink;
        c.Font = Theme.Ui(9.5f);
    }
}

internal sealed class SettingsForm : DarkForm
{
    private readonly ComboBox resolution = new(), language = new();
    public string Language => language.SelectedIndex == 1 ? "en" : "de";
    private readonly NumericUpDown settle = new(), tolerance = new(), gap = new();
    private readonly CheckBox adapt = new(), doublePress = new();
    public bool ResetMarker { get; private set; }

    public SettingsForm(AppSettings s)
    {
        Text = Loc.T("Einstellungen");
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(440, 520);

        int y = 20;
        Controls.Add(Lbl("SPRACHE / LANGUAGE", 20, y, 250, true, 8.5f, FontStyle.Bold)); y += 28;
        StyleCombo(language);
        language.Items.AddRange(new object[] { "Deutsch", "English" });
        language.SelectedIndex = s.Language == "en" ? 1 : 0;
        language.Location = new Point(290, y); language.Width = 130; Controls.Add(language); y += 46;
        Controls.Add(Lbl(Loc.T("KAMERA"), 20, y, 200, true, 8.5f, FontStyle.Bold)); y += 28;
        Controls.Add(Lbl(Loc.T("Auflösung (gilt ab nächster Verbindung)"), 20, y + 4, 250));
        StyleCombo(resolution);
        resolution.Items.AddRange(new object[] { "640 × 480", "1280 × 720", "1920 × 1080" });
        resolution.SelectedIndex = s.Resolution;
        resolution.Location = new Point(290, y); resolution.Width = 130; Controls.Add(resolution); y += 46;

        Controls.Add(Lbl(Loc.T("ERKENNUNG"), 20, y, 200, true, 8.5f, FontStyle.Bold)); y += 28;
        Controls.Add(Lbl(Loc.T("Stabilität Gänge (ms)"), 20, y + 4, 250));
        Num(settle, 0, 500, s.SettleMs, 0, 5, 290, y); y += 36;
        Controls.Add(Lbl(Loc.T("Toleranz (kleiner = strenger)"), 20, y + 4, 250));
        Num(tolerance, 2.5m, 12, (decimal)s.Tolerance, 1, 0.5m, 290, y); y += 36;
        adapt.Text = Loc.T("Positionen automatisch langsam nachführen");
        adapt.Checked = s.AutoAdapt; adapt.Location = new Point(20, y); adapt.Size = new Size(400, 24); adapt.ForeColor = Theme.Ink; Controls.Add(adapt); y += 40;

        Controls.Add(Lbl(Loc.T("V1 – DOPPELDRUCK"), 20, y, 200, true, 8.5f, FontStyle.Bold)); y += 28;
        doublePress.Text = Loc.T("Zielgang bei Gang-zu-Gang-Schaltung 2× drücken");
        doublePress.Checked = s.DoublePress; doublePress.Location = new Point(20, y); doublePress.Size = new Size(400, 24); doublePress.ForeColor = Theme.Ink; Controls.Add(doublePress); y += 32;
        Controls.Add(Lbl(Loc.T("Abstand zwischen den Drücken (ms)"), 20, y + 4, 260));
        Num(gap, 20, 500, s.DoublePressGapMs, 0, 5, 290, y); y += 50;

        var reset = new FlatButton { Text = Loc.T("Markerfarbe neu erkennen"), Location = new Point(20, y), Size = new Size(220, 36) };
        reset.Click += (_, _) => { ResetMarker = true; reset.Text = Loc.T("Wird neu erkannt ✓"); reset.Toggled = true; reset.Invalidate(); };
        Controls.Add(reset);
        var ok = new FlatButton { Text = Loc.T("Übernehmen"), Kind = ButtonKind.Primary, Location = new Point(300, y), Size = new Size(120, 36), DialogResult = DialogResult.OK };
        Controls.Add(ok);
        AcceptButton = ok;
    }

    private void Num(NumericUpDown n, decimal min, decimal max, decimal value, int decimals, decimal step, int x, int y)
    {
        n.Minimum = min; n.Maximum = max; n.DecimalPlaces = decimals; n.Increment = step;
        n.Value = Math.Min(max, Math.Max(min, value));
        n.Location = new Point(x, y); n.Width = 130;
        n.BackColor = Theme.Raised; n.ForeColor = Theme.Ink; n.BorderStyle = BorderStyle.FixedSingle;
        Controls.Add(n);
    }

    public void ApplyTo(AppSettings s)
    {
        s.Language = Language;
        s.Resolution = Math.Max(0, resolution.SelectedIndex);
        s.SettleMs = (int)settle.Value;
        s.Tolerance = (double)tolerance.Value;
        s.AutoAdapt = adapt.Checked;
        s.DoublePress = doublePress.Checked;
        s.DoublePressGapMs = (int)gap.Value;
        s.EnsureValid();
    }
}

internal sealed class KeysForm : DarkForm
{
    private readonly Dictionary<string, TextBox> boxes = new();
    private string? capturing;
    private readonly Label hint;

    public KeysForm(AppSettings s)
    {
        Text = Loc.T("Tasten belegen");
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(440, 520);

        Controls.Add(Lbl(Loc.T("Feld anklicken, dann die gewünschte Taste drücken."), 20, 16, 400, true));
        int y = 52;
        foreach (var st in States.All)
        {
            Controls.Add(Lbl(States.LongName(st) + (st == "NL" || st == "NR" ? "  (V2)" : ""), 20, y + 4, 230));
            var tb = new TextBox
            {
                Text = s.Keys.TryGetValue(st, out var k) ? k : "",
                Location = new Point(270, y), Width = 150, ReadOnly = true, TextAlign = HorizontalAlignment.Center,
                BackColor = Theme.Raised, ForeColor = Theme.Accent, BorderStyle = BorderStyle.FixedSingle, Cursor = Cursors.Hand,
                Font = Theme.Ui(10, FontStyle.Bold)
            };
            string state = st;
            tb.Click += (_, _) => { capturing = state; hint!.Text = Loc.T("Taste für ") + States.LongName(state) + Loc.T(" drücken …"); hint.ForeColor = Theme.Warn; tb.BackColor = Theme.AccentDim; };
            boxes[st] = tb;
            Controls.Add(tb);
            y += 40;
        }
        hint = Lbl("", 20, y + 6, 400, true);
        Controls.Add(hint);
        var ok = new FlatButton { Text = Loc.T("Fertig"), Kind = ButtonKind.Primary, Location = new Point(300, 470), Size = new Size(120, 36), DialogResult = DialogResult.OK };
        Controls.Add(ok);
        AcceptButton = null;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (capturing != null)
        {
            string? name = KeyOutput.KeyName(keyData & Keys.KeyCode);
            if (name == null) { hint.Text = Loc.T("Diese Taste wird nicht unterstützt – andere Taste drücken"); hint.ForeColor = Theme.Warn; return true; }
            boxes[capturing].Text = name;
            boxes[capturing].BackColor = Theme.Raised;
            hint.Text = States.LongName(capturing) + " → " + name;
            hint.ForeColor = Theme.Accent;
            capturing = null;
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    public void ApplyTo(AppSettings s)
    {
        foreach (var kv in boxes) s.Keys[kv.Key] = kv.Value.Text.Trim().ToUpperInvariant();
    }
}
