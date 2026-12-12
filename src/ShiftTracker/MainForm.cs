namespace ShiftTracker;

internal sealed class MainForm : DarkForm
{
    private static readonly string[] LearnOrderV2 = { "1", "2", "NL", "3", "4", "N", "5", "R", "NR" };
    private static readonly string[] LearnOrderV1 = { "1", "2", "3", "4", "5", "R", "N" };
    private static readonly string[] TileLayout = { "1", "3", "5", "NL", "N", "NR", "2", "4", "R" };

    private readonly AppSettings settings;
    private readonly TrackerEngine engine;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 33 };

    private readonly PreviewView preview = new() { Dock = DockStyle.Fill };
    private readonly Label statusLabel = new();
    private readonly ComboBox cameraCombo = new();
    private List<CameraInfo> cameras = new();
    private readonly FlatButton scanBtn = new() { Text = Loc.T("Suchen") };
    private readonly FlatButton connectBtn = new() { Text = Loc.T("Verbinden"), Kind = ButtonKind.Primary };
    private readonly FlatButton rotateBtn = new();
    private readonly FlatButton mirrorHBtn = new() { Text = Loc.T("Spiegeln ↔") };
    private readonly FlatButton mirrorVBtn = new() { Text = Loc.T("Spiegeln ↕") };
    private readonly FlatButton cropBtn = new() { Text = Loc.T("Ausschnitt wählen") };
    private readonly FlatButton cropResetBtn = new() { Text = Loc.T("Alles") };
    private readonly Dictionary<string, GearTile> tiles = new();
    private readonly FlatButton learnAllBtn = new() { Text = Loc.T("Alle einlernen"), Kind = ButtonKind.Primary };
    private readonly FlatButton clearBtn = new() { Text = Loc.T("Löschen") };
    private readonly Label learnHint = new();
    private readonly Segmented versionSeg = new();
    private readonly Segmented outputSeg = new();
    private readonly Label gearLabel = new();
    private readonly Label infoLabel = new();
    private readonly FlatButton realignBtn = new() { Text = Loc.T("Neu ausrichten") };
    private readonly FlatButton armBtn = new();
    private readonly FlatButton logBtn = new() { Text = "Log" };
    private readonly TextBox logBox = new();
    private readonly TableLayoutPanel mainGrid = new();
    private bool logVisible;

    public MainForm()
    {
        Text = "Shift Tracker v3";
        MinimumSize = new Size(1120, 760);
        ClientSize = new Size(1320, 820);
        StartPosition = FormStartPosition.CenterScreen;

        settings = SettingsStore.Load();
        engine = new TrackerEngine(settings);
        engine.Log += OnEngineLog;
        engine.CameraLost += () => SafeInvoke(() => { SetConnected(false); MessageBox.Show(this, Loc.T("Die Kamera liefert keine Bilder mehr."), "Shift Tracker"); });

        BuildUi();
        preview.Crop = new RectangleF((float)settings.Crop[0], (float)settings.Crop[1], (float)settings.Crop[2], (float)settings.Crop[3]);
        RefreshStatic();

        timer.Tick += (_, _) => Tick();
        timer.Start();
        Shown += async (_, _) => await ScanAsync(true);
        FormClosing += (_, _) =>
        {
            timer.Stop();
            engine.SetArmed(false);
            engine.SyncToSettings();
            SettingsStore.Save(settings);
            engine.Dispose();
        };
    }

    // ------------------------------------------------------------------ UI-Aufbau

    private void BuildUi()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Theme.Bg, ColumnCount = 2, RowCount = 2, Padding = new Padding(18, 10, 18, 18) };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 410));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(root);

        // Kopfzeile
        var header = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
        int titleX = 0;
        if (AppIcon.Logo != null)
        {
            header.Controls.Add(new PictureBox { Image = AppIcon.Logo, SizeMode = PictureBoxSizeMode.Zoom, Bounds = new Rectangle(0, 4, 42, 42), BackColor = Theme.Bg });
            titleX = 50;
        }
        header.Controls.Add(new Label { Text = "Shift Tracker", Font = Theme.Ui(17, FontStyle.Bold), ForeColor = Theme.Ink, AutoSize = true, Location = new Point(titleX, 8), BackColor = Theme.Bg });
        header.Controls.Add(new Label { Text = Loc.T("V3 · Kamera-Schaltung"), Font = Theme.Ui(9.5f), ForeColor = Theme.Muted, AutoSize = true, Location = new Point(titleX + 158, 17), BackColor = Theme.Bg });
        statusLabel.AutoSize = true; statusLabel.Font = Theme.Ui(10, FontStyle.Bold); statusLabel.BackColor = Theme.Bg;
        statusLabel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        header.Controls.Add(statusLabel);
        logBtn.Size = new Size(64, 32); logBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        logBtn.Click += (_, _) => ToggleLog();
        header.Controls.Add(logBtn);
        header.Resize += (_, _) =>
        {
            logBtn.Location = new Point(header.Width - logBtn.Width - 410, 10);
            statusLabel.Location = new Point(logBtn.Left - statusLabel.Width - 16, 16);
        };
        root.Controls.Add(header, 0, 0);
        root.SetColumnSpan(header, 2);

        // Hauptbereich: Vorschau + Statusleiste + Log
        mainGrid.Dock = DockStyle.Fill; mainGrid.BackColor = Theme.Bg; mainGrid.ColumnCount = 1; mainGrid.RowCount = 3;
        mainGrid.Padding = new Padding(0, 0, 16, 0);
        mainGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        mainGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 116));
        mainGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
        root.Controls.Add(mainGrid, 0, 1);

        var previewHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Padding = new Padding(0, 0, 0, 12) };
        preview.Dock = DockStyle.Fill;
        preview.CropChanged += r =>
        {
            settings.Crop = new double[] { r.X, r.Y, r.Width, r.Height };
            Log(Loc.T("Ausschnitt gesetzt: ") + (int)(r.Width * 100) + " % × " + (int)(r.Height * 100) + " %");
        };
        preview.ColorPicked += (hue, sat) =>
        {
            if (sat < 0.15f)
            {
                MessageBox.Show(this, Loc.T("Farbe zu blass – bitte auf die farbige Fläche klicken."), "Shift Tracker");
                preview.PickMode = true;
                return;
            }
            engine.SetMarkerHue((int)Math.Round(hue) % 180);
        };
        previewHost.Controls.Add(preview);
        mainGrid.Controls.Add(previewHost, 0, 0);
        mainGrid.Controls.Add(BuildStatusBar(), 0, 1);

        logBox.Multiline = true; logBox.ReadOnly = true; logBox.ScrollBars = ScrollBars.Vertical; logBox.Dock = DockStyle.Fill;
        logBox.BackColor = Theme.Surface; logBox.ForeColor = Theme.Muted; logBox.BorderStyle = BorderStyle.None; logBox.Font = new Font("Consolas", 9);
        mainGrid.Controls.Add(logBox, 0, 2);

        // Seitenleiste
        var side = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, AutoScroll = true };
        side.Controls.Add(BuildCameraCard(0));
        side.Controls.Add(BuildLearnCard(240));
        side.Controls.Add(BuildOutputCard(240 + 396));
        root.Controls.Add(side, 1, 1);
    }

    private Control BuildStatusBar()
    {
        var bar = new Card { Dock = DockStyle.Fill, Margin = new Padding(0) };
        gearLabel.Font = Theme.Ui(34, FontStyle.Bold); gearLabel.ForeColor = Theme.Muted; gearLabel.Text = "—";
        gearLabel.TextAlign = ContentAlignment.MiddleCenter; gearLabel.BackColor = Theme.Surface; gearLabel.Bounds = new Rectangle(14, 16, 150, 84);
        infoLabel.Font = Theme.Ui(10); infoLabel.ForeColor = Theme.Muted; infoLabel.BackColor = Theme.Surface; infoLabel.TextAlign = ContentAlignment.MiddleLeft;
        realignBtn.Size = new Size(150, 44);
        realignBtn.Click += (_, _) => engine.RequestRealign();
        armBtn.Size = new Size(250, 60); armBtn.Font = Theme.Ui(11, FontStyle.Bold);
        armBtn.Click += (_, _) => ToggleArm();
        bar.Controls.AddRange(new Control[] { gearLabel, infoLabel, realignBtn, armBtn });
        bar.Resize += (_, _) =>
        {
            armBtn.Location = new Point(bar.Width - 18 - armBtn.Width, (bar.Height - armBtn.Height) / 2);
            realignBtn.Location = new Point(armBtn.Left - 12 - realignBtn.Width, (bar.Height - realignBtn.Height) / 2);
            infoLabel.Bounds = new Rectangle(180, 16, Math.Max(40, realignBtn.Left - 190), 84);
        };
        UpdateArmButton();
        return bar;
    }

    private Control BuildCameraCard(int top)
    {
        var c = new Card { Title = Loc.T("1 · Kamera & Bildausschnitt"), Bounds = new Rectangle(0, top, 380, 226) };
        StyleCombo(cameraCombo);
        cameraCombo.Bounds = new Rectangle(16, 46, 190, 30);
        cameraCombo.DropDownWidth = 360;
        scanBtn.Bounds = new Rectangle(214, 44, 66, 34);
        scanBtn.Click += async (_, _) => await ScanAsync(false);
        connectBtn.Bounds = new Rectangle(288, 44, 76, 34);
        connectBtn.Click += (_, _) => ToggleConnect();

        rotateBtn.Bounds = new Rectangle(16, 90, 108, 34);
        rotateBtn.Click += (_, _) => { if (ConfirmInvalidate()) { settings.Rotation = (settings.Rotation + 1) % 4; RefreshStatic(); } };
        mirrorHBtn.Bounds = new Rectangle(132, 90, 108, 34);
        mirrorHBtn.Click += (_, _) => { if (ConfirmInvalidate()) { settings.MirrorH = !settings.MirrorH; RefreshStatic(); } };
        mirrorVBtn.Bounds = new Rectangle(248, 90, 108, 34);
        mirrorVBtn.Click += (_, _) => { if (ConfirmInvalidate()) { settings.MirrorV = !settings.MirrorV; RefreshStatic(); } };

        cropBtn.Bounds = new Rectangle(16, 134, 220, 34);
        cropBtn.Click += (_, _) =>
        {
            preview.EditCrop = !preview.EditCrop;
            cropBtn.Toggled = preview.EditCrop;
            cropBtn.Text = preview.EditCrop ? Loc.T("Fertig – Ausschnitt übernehmen") : Loc.T("Ausschnitt wählen");
            cropBtn.Invalidate();
            preview.Invalidate();
        };
        cropResetBtn.Bounds = new Rectangle(244, 134, 112, 34);
        cropResetBtn.Click += (_, _) =>
        {
            settings.Crop = new double[] { 0, 0, 1, 1 };
            preview.Crop = new RectangleF(0, 0, 1, 1);
            Log(Loc.T("Ausschnitt zurückgesetzt (ganzes Bild)"));
        };
        var hint = new Label
        {
            Text = Loc.T("Tipp: Den Ausschnitt so wählen, dass nur Knauf und Führung sichtbar sind. Hand und Hintergrund werden dann ignoriert."),
            Bounds = new Rectangle(16, 176, 348, 42), ForeColor = Theme.Muted, BackColor = Theme.Surface, Font = Theme.Ui(8.5f)
        };
        c.Controls.AddRange(new Control[] { cameraCombo, scanBtn, connectBtn, rotateBtn, mirrorHBtn, mirrorVBtn, cropBtn, cropResetBtn, hint });
        return c;
    }

    private Control BuildLearnCard(int top)
    {
        var c = new Card { Title = Loc.T("2 · Schaltbelegung einlernen"), Bounds = new Rectangle(0, top, 380, 384) };
        for (int i = 0; i < TileLayout.Length; i++)
        {
            var t = new GearTile(TileLayout[i]) { Bounds = new Rectangle(16 + (i % 3) * 116, 46 + (i / 3) * 78, 108, 70) };
            string st = TileLayout[i];
            t.Click += (_, _) => LearnOne(st);
            tiles[st] = t;
            c.Controls.Add(t);
        }
        learnAllBtn.Bounds = new Rectangle(16, 284, 236, 38);
        learnAllBtn.Click += (_, _) => LearnAll();
        clearBtn.Bounds = new Rectangle(260, 284, 104, 38);
        clearBtn.Click += (_, _) =>
        {
            if (MessageBox.Show(this, Loc.T("Alle gelernten Positionen löschen?"), "Shift Tracker", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            engine.CancelLearning();
            engine.Model.Clear();
            engine.ModelDirty = true;
        };
        learnHint.Bounds = new Rectangle(16, 330, 348, 46); learnHint.ForeColor = Theme.Muted; learnHint.BackColor = Theme.Surface; learnHint.Font = Theme.Ui(9);
        c.Controls.AddRange(new Control[] { learnAllBtn, clearBtn, learnHint });
        return c;
    }

    private Control BuildOutputCard(int top)
    {
        var c = new Card { Title = Loc.T("3 · Ausgabe"), Bounds = new Rectangle(0, top, 380, 196) };
        versionSeg.Items = new[] { Loc.T("V1 direkt"), "V2 + N-L/N-R", Loc.T("V3 halten") };
        versionSeg.Bounds = new Rectangle(16, 46, 348, 36);
        versionSeg.Selected = settings.HoldMode ? 2 : settings.V2 ? 1 : 0;
        versionSeg.SelectionChanged += (_, _) =>
        {
            if (engine.Armed) { engine.SetArmed(false); UpdateArmButton(); }
            settings.V2 = versionSeg.Selected == 1;
            settings.HoldMode = versionSeg.Selected == 2;
            engine.CancelLearning();
            engine.ReleaseOutputs();
            Log(Loc.T("Modus: ") + (settings.HoldMode ? Loc.T("V3 (Taste halten, N kurz)") : settings.V2 ? Loc.T("V2 (mit N-L / N-R)") : Loc.T("V1 (direkt)")));
        };
        outputSeg.Items = new[] { Loc.T("Tastatur"), "vJoy", "Xbox 360" };
        outputSeg.Bounds = new Rectangle(16, 90, 348, 36);
        outputSeg.Selected = settings.Output == "vjoy" ? 1 : settings.Output == "xbox" ? 2 : 0;
        outputSeg.SelectionChanged += (_, _) =>
        {
            settings.Output = outputSeg.Selected == 1 ? "vjoy" : outputSeg.Selected == 2 ? "xbox" : "keys";
            engine.ReleaseOutputs();
        };
        var keysBtn = new FlatButton { Text = Loc.T("Tasten belegen …"), Bounds = new Rectangle(16, 138, 170, 38) };
        keysBtn.Click += (_, _) =>
        {
            using var f = new KeysForm(settings);
            if (f.ShowDialog(this) == DialogResult.OK) { f.ApplyTo(settings); SettingsStore.Save(settings); }
        };
        var setBtn = new FlatButton { Text = Loc.T("Einstellungen …"), Bounds = new Rectangle(194, 138, 170, 38) };
        setBtn.Click += (_, _) =>
        {
            using var f = new SettingsForm(settings);
            if (f.ShowDialog(this) != DialogResult.OK) return;
            bool langChanged = f.Language != settings.Language;
            f.ApplyTo(settings);
            if (f.ColorChanged) engine.SetMarkerHue(f.ChosenHue);
            if (f.PickRequested) preview.PickMode = true;
            SettingsStore.Save(settings);
            if (langChanged && MessageBox.Show(this, "Die Sprache gilt nach einem Neustart. Jetzt neu starten?\nThe language applies after a restart. Restart now?", "Shift Tracker", MessageBoxButtons.YesNo) == DialogResult.Yes)
                Application.Restart();
        };
        c.Controls.AddRange(new Control[] { versionSeg, outputSeg, keysBtn, setBtn });
        return c;
    }

    // ------------------------------------------------------------------ Aktionen

    private void SafeInvoke(Action a)
    {
        if (IsDisposed || !IsHandleCreated) return;
        try { BeginInvoke(a); } catch { }
    }

    private void OnEngineLog(string s) => SafeInvoke(() => Log(s));

    private void Log(string s)
    {
        logBox.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + s + Environment.NewLine);
    }

    private void ToggleLog()
    {
        logVisible = !logVisible;
        mainGrid.RowStyles[2].Height = logVisible ? 170 : 0;
        logBtn.Toggled = logVisible;
        logBtn.Invalidate();
    }

    private bool ConfirmInvalidate()
    {
        if (engine.Model.LearnedCount(States.All) == 0) return true;
        var r = MessageBox.Show(this, Loc.T("Eine Änderung der Bildausrichtung verwirft die gelernten Positionen (neu einlernen nötig). Fortfahren?"),
            "Shift Tracker", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (r != DialogResult.Yes) return false;
        engine.CancelLearning();
        engine.Model.Clear();
        engine.ModelDirty = true;
        return true;
    }

    private void RefreshStatic()
    {
        rotateBtn.Text = Loc.T("Drehen ") + settings.Rotation * 90 + "°";
        mirrorHBtn.Toggled = settings.MirrorH; mirrorHBtn.Invalidate();
        mirrorVBtn.Toggled = settings.MirrorV; mirrorVBtn.Invalidate();
        SetConnected(engine.Running);
    }

    private void SetConnected(bool on)
    {
        statusLabel.Text = on ? Loc.T("●  Kamera verbunden") : Loc.T("●  Keine Kamera");
        statusLabel.ForeColor = on ? Theme.Accent : Theme.Warn;
        connectBtn.Text = on ? Loc.T("Trennen") : Loc.T("Verbinden");
        connectBtn.Kind = on ? ButtonKind.Secondary : ButtonKind.Primary;
        connectBtn.Invalidate();
        preview.Hint = cameraCombo.Items.Count == 0 ? Loc.T("Keine Kamera gefunden – „Suchen“ klicken") : Loc.T("Kamera auswählen und „Verbinden“ klicken");
        if (!on) preview.SetFrame(null);
        if (statusLabel.Parent != null) statusLabel.Parent.PerformLayout();
    }

    private async Task ScanAsync(bool autoConnect)
    {
        scanBtn.Enabled = false;
        cameras = await Task.Run(TrackerEngine.ScanCameras);
        scanBtn.Enabled = true;
        cameraCombo.Items.Clear();
        foreach (var cam in cameras) cameraCombo.Items.Add(cam.Name);
        int idx = cameras.FindIndex(cam => cam.Index == settings.Camera);
        if (cameraCombo.Items.Count > 0) cameraCombo.SelectedIndex = idx >= 0 ? idx : 0;
        SetConnected(engine.Running);
        if (autoConnect && cameraCombo.Items.Count > 0 && !engine.Running) ToggleConnect();
    }

    private async void ToggleConnect()
    {
        if (engine.Running) { engine.SetArmed(false); UpdateArmButton(); engine.Disconnect(); SetConnected(false); return; }
        if (cameraCombo.SelectedItem == null) { MessageBox.Show(this, Loc.T("Bitte zuerst eine Kamera auswählen."), "Shift Tracker"); return; }
        int index = cameras[cameraCombo.SelectedIndex].Index;
        connectBtn.Enabled = false;
        statusLabel.Text = Loc.T("●  Verbinde …");
        statusLabel.ForeColor = Theme.Warn;
        string? error = null;
        bool connected = false;
        try { connected = await Task.Run(() => engine.Connect(index, out error)); }
        catch (Exception ex) { error = ex.Message; }
        finally { connectBtn.Enabled = true; }
        if (!connected) { SetConnected(false); MessageBox.Show(this, error ?? "", "Shift Tracker"); return; }
        settings.Camera = index;
        SetConnected(true);
    }

    private string[] ActiveStates => States.Active(settings.V2);

    private void LearnOne(string state)
    {
        if (!engine.Running) { MessageBox.Show(this, Loc.T("Bitte zuerst die Kamera verbinden."), "Shift Tracker"); return; }
        if (!settings.V2 && (state == "NL" || state == "NR")) return;
        engine.StartLearning(new[] { state });
    }

    private void LearnAll()
    {
        if (engine.Learning != null) { engine.CancelLearning(); return; }
        if (!engine.Running) { MessageBox.Show(this, Loc.T("Bitte zuerst die Kamera verbinden."), "Shift Tracker"); return; }
        engine.StartLearning(settings.V2 ? LearnOrderV2 : LearnOrderV1);
    }

    private void ToggleArm()
    {
        if (!engine.Armed)
        {
            if (!engine.Running) { MessageBox.Show(this, Loc.T("Bitte zuerst die Kamera verbinden."), "Shift Tracker"); return; }
            int missing = ActiveStates.Count(s => !engine.Model.IsLearned(s));
            if (missing > 0) { MessageBox.Show(this, Loc.T("Es fehlen noch ") + missing + Loc.T(" eingelernte Position(en)."), "Shift Tracker"); return; }
            engine.SetArmed(true);
        }
        else engine.SetArmed(false);
        UpdateArmButton();
    }

    private void UpdateArmButton()
    {
        bool on = engine.Armed;
        armBtn.Text = on ? Loc.T("●  AUSGABE AKTIV") : Loc.T("▶  AUSGABE STARTEN");
        armBtn.Toggled = on;
        armBtn.Kind = on ? ButtonKind.Secondary : ButtonKind.Primary;
        armBtn.Invalidate();
    }

    // ------------------------------------------------------------------ Takt

    private void Tick()
    {
        var fi = engine.TakeLatest();
        if (fi != null) preview.SetFrame(fi);

        var ls = engine.Learning;
        foreach (var kv in tiles)
        {
            var t = kv.Value;
            t.Disabled = !settings.V2 && (kv.Key == "NL" || kv.Key == "NR");
            t.Learned = engine.Model.IsLearned(kv.Key);
            t.IsLearning = ls != null && !ls.Done && ls.Current == kv.Key;
            t.IsActive = fi != null ? fi.Active == kv.Key : t.IsActive;
            t.Invalidate();
        }

        if (ls != null && !ls.Done)
        {
            learnHint.Text = ls.Message + (ls.Progress > 0 ? "  (" + (int)(ls.Progress * 100) + " %)" : "");
            learnHint.ForeColor = Theme.Warn;
            learnAllBtn.Text = Loc.T("Einlernen abbrechen");
            learnAllBtn.Kind = ButtonKind.Danger;
        }
        else
        {
            int learned = ActiveStates.Count(s => engine.Model.IsLearned(s));
            learnHint.Text = learned == ActiveStates.Length ? Loc.T("Alle Positionen gelernt – bereit.") : learned + Loc.T(" von ") + ActiveStates.Length + Loc.T(" gelernt. „Alle einlernen“ führt Schritt für Schritt durch.");
            learnHint.ForeColor = learned == ActiveStates.Length ? Theme.Accent : Theme.Muted;
            learnAllBtn.Text = Loc.T("Alle einlernen");
            learnAllBtn.Kind = ButtonKind.Primary;
        }
        learnAllBtn.Invalidate();

        if (fi != null)
        {
            string? act = fi.Active;
            gearLabel.Text = act == null ? "—" : States.Display(act);
            gearLabel.ForeColor = act == null ? Theme.Muted : (engine.Armed ? Theme.Accent : Theme.Ink);
            if (ls != null && !ls.Done) infoLabel.Text = Loc.T("Einlernen: ") + ls.Message;
            else if (fi.Obs == null) infoLabel.Text = Loc.T("Knauf nicht gefunden.\nAusschnitt und Beleuchtung prüfen.");
            else if (engine.Model.LearnedCount(ActiveStates) == 0) infoLabel.Text = Loc.T("Knauf erkannt – jetzt die Positionen einlernen.");
            else if (fi.Cls.Accepted) infoLabel.Text = States.LongName(fi.Cls.State!) + Loc.T("\nSicherheit ") + Quality(fi.Cls) + (engine.Armed ? Loc.T(" · Ausgabe aktiv") : Loc.T(" · Ausgabe pausiert"));
            else infoLabel.Text = Loc.T("Zwischenposition\n(letzter Zustand bleibt erhalten)");
        }
        else if (!engine.Running) { gearLabel.Text = "—"; infoLabel.Text = Loc.T("Keine Kamera verbunden."); }

        if (engine.ModelDirty)
        {
            engine.ModelDirty = false;
            engine.SyncToSettings();
            SettingsStore.Save(settings);
        }
    }

    private static string Quality(Classification c)
    {
        double ratio = double.IsInfinity(c.D2) ? 0 : c.D1 / c.D2;
        return ratio < .25 ? Loc.T("sehr hoch") : ratio < .45 ? Loc.T("hoch") : Loc.T("mittel");
    }
}
