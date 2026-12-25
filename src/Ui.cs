// 夜あかり — 画面、トレイ、ショートカット
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Reflection;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace YoruAkari
{
    public static class Theme
    {
        // 寝る前に開いても眩しくないよう、画面自体を暗く保つ
        public static readonly Color Back = Color.FromArgb(24, 22, 20);
        public static readonly Color Card = Color.FromArgb(36, 33, 30);
        public static readonly Color Hover = Color.FromArgb(48, 44, 39);
        public static readonly Color Line = Color.FromArgb(70, 64, 57);
        public static readonly Color Text = Color.FromArgb(222, 212, 196);
        public static readonly Color Dim = Color.FromArgb(158, 147, 131);
        public static readonly Color Lamp = Color.FromArgb(226, 163, 84);
        public static readonly Color Ink = Color.FromArgb(30, 22, 12);
        private static string family;

        public static Font Font(float px, bool bold)
        {
            if (family == null)
            {
                family = "Segoe UI";
                foreach (string f in new string[] { "Yu Gothic UI", "Meiryo UI", "Meiryo", "Noto Sans CJK JP" })
                {
                    try
                    {
                        using (Font t = new Font(f, 12f, GraphicsUnit.Pixel))
                            if (string.Equals(t.Name, f, StringComparison.OrdinalIgnoreCase)) { family = f; break; }
                    }
                    catch (ArgumentException) { }
                }
            }
            return new Font(family, px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        }

        public static GraphicsPath Round(RectangleF r, float d)
        {
            GraphicsPath p = new GraphicsPath();
            d = Math.Min(d, Math.Min(r.Width, r.Height));
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Fill(Graphics g, RectangleF r, float d, Color c)
        {
            using (GraphicsPath p = Round(r, d)) using (Brush b = new SolidBrush(c)) g.FillPath(b, p);
        }

        public static void Outline(Graphics g, RectangleF r, float d, Color c, float w)
        {
            using (GraphicsPath p = Round(r, d)) using (Pen n = new Pen(c, w)) g.DrawPath(n, p);
        }
    }

    public abstract class Painted : Control
    {
        public float K = 1f;
        protected bool Over;
        protected Painted()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Theme.Back;
            TabStop = true;
        }
        protected override void OnMouseEnter(EventArgs e) { Over = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Over = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { OnClick(EventArgs.Empty); e.Handled = true; }
            base.OnKeyDown(e);
        }
        protected void FocusRing(Graphics g, float d)
        {
            if (Focused) Theme.Outline(g, new RectangleF(K, K, Width - 2 * K - 1, Height - 2 * K - 1), d, Theme.Text, 1.5f * K);
        }
    }

    public class PillButton : Painted
    {
        public string Sub = "";
        public bool Active;
        public bool Quiet;

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color bg = Active ? Theme.Lamp : (Over && Enabled ? Theme.Hover : Theme.Card);
            Color fg = Active ? Theme.Ink : (Enabled ? Theme.Text : Theme.Line);
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            if (!Quiet || Over) Theme.Fill(g, r, 14 * K, bg);
            if (Quiet) Theme.Outline(g, r, 14 * K, Theme.Line, K);
            TextFormatFlags f = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
            if (Sub.Length == 0) TextRenderer.DrawText(g, Text, Font, ClientRectangle, fg, f);
            else
            {
                int h = Height / 2;
                using (Font s = Theme.Font(12 * K, false))
                {
                    TextRenderer.DrawText(g, Text, Font, new Rectangle(0, (int)(9 * K), Width, h - (int)(4 * K)), fg, f);
                    TextRenderer.DrawText(g, Sub, s, new Rectangle(0, h + (int)(4 * K), Width, h - (int)(12 * K)), Active ? Theme.Ink : Theme.Dim, f);
                }
            }
            FocusRing(g, 14 * K);
        }
    }

    public class Switch : Painted
    {
        public bool On;
        public bool SwitchRight = true;

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float w = 34 * K, h = 18 * K, y = (Height - h) / 2f;
            float x = Width - w - 3 * K;
            Theme.Fill(g, new RectangleF(x, y, w, h), h, On ? Theme.Lamp : Theme.Line);
            float d = h - 6 * K;
            using (Brush b = new SolidBrush(On ? Theme.Ink : Theme.Text))
                g.FillEllipse(b, On ? x + w - d - 3 * K : x + 3 * K, y + 3 * K, d, d);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, (int)(x - 8 * K), Height), Theme.Text,
                (SwitchRight ? TextFormatFlags.Left : TextFormatFlags.Right) | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            FocusRing(g, 8 * K);
        }
    }

    public class LevelSlider : Painted
    {
        public int Min = -80, Max = 100, Value, Step = 1;
        public bool Warm; // 色温度用の見た目
        public event EventHandler Changed;
        private bool drag;

        protected override bool IsInputKey(Keys k)
        {
            return k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down || base.IsInputKey(k);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            int d = 0;
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down) d = -1;
            if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up) d = 1;
            if (e.KeyCode == Keys.PageDown) d = -10;
            if (e.KeyCode == Keys.PageUp) d = 10;
            if (d != 0) { Set(Value + d * Step); e.Handled = true; }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { Focus(); drag = true; FromX(e.X); }
            base.OnMouseDown(e);
        }
        protected override void OnMouseMove(MouseEventArgs e) { if (drag) FromX(e.X); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { drag = false; base.OnMouseUp(e); }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            Set(Value + (e.Delta > 0 ? 2 : -2) * (Step > 1 ? Step / 2 : 1));
            HandledMouseEventArgs h = e as HandledMouseEventArgs;
            if (h != null) h.Handled = true;
        }

        private float Pad { get { return 9 * K; } }
        private float X(int v) { return Pad + (Width - 2 * Pad) * (v - Min) / (float)Math.Max(1, Max - Min); }
        private void FromX(int x)
        {
            int v = Min + (int)Math.Round((x - Pad) * (Max - Min) / (Width - 2 * Pad));
            if (Min < 0 && Max > 0 && Math.Abs(v) <= 2) v = 0; // 本体0%の位置で止まりやすくする
            Set(v);
        }
        private void Set(int v)
        {
            v = Math.Max(Min, Math.Min(Max, (int)Math.Round(v / (double)Step) * Step));
            if (v == Value || !Enabled) return;
            Value = v;
            Invalidate();
            if (Changed != null) Changed(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (!Enabled) return;
            float y = Height / 2f, t = 4 * K, x = X(Value);
            RectangleF track = new RectangleF(Pad, y - t / 2, Width - 2 * Pad, t);
            if (Warm)
                using (GraphicsPath p = Theme.Round(track, t))
                using (Brush b = new LinearGradientBrush(new RectangleF(track.X - 1, track.Y - 1, track.Width + 2, track.Height + 2),
                    Color.FromArgb(214, 122, 48), Color.FromArgb(196, 204, 214), 0f)) g.FillPath(b, p);
            else Theme.Fill(g, track, t, Theme.Line);
            if (!Warm && x - Pad > t) Theme.Fill(g, new RectangleF(Pad, y - t / 2, x - Pad, t), t, Theme.Lamp);
            if (Min < 0 && Max > 0)
                using (Pen p = new Pen(Theme.Dim, 1.5f * K)) g.DrawLine(p, X(0), y - 8 * K, X(0), y + 8 * K);
            float r = (Over || drag ? 8 : 7) * K;
            using (Brush b = new SolidBrush(Theme.Text)) g.FillEllipse(b, x - r, y - r, 2 * r, 2 * r);
            if (Focused) using (Pen p = new Pen(Theme.Lamp, 2 * K)) g.DrawEllipse(p, x - r, y - r, 2 * r, 2 * r);
        }
    }

    public class MainForm : Form, IOutput
    {
        private readonly string settingsPath;
        private readonly IHardware hw;
        private readonly bool demo;
        private readonly Controller c;
        private readonly HardwareWorker worker;
        private readonly NotifyIcon tray;
        private readonly Dictionary<string, VeilForm> veils = new Dictionary<string, VeilForm>();
        private readonly HashSet<string> failed = new HashSet<string>();
        private readonly System.Windows.Forms.Timer clock = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer rescan = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer saver = new System.Windows.Forms.Timer();
        private readonly EventWaitHandle showSignal, quitSignal;
        private bool scanned, quitting, hotkeysOk = true, startHidden;
        private float k = 1f;

        private PillButton[] presetButtons = new PillButton[3];
        private PillButton saveButton, restoreButton, updateButton;
        private Label updateLabel;
        private UpdateInfo update;
        private bool updating;
        private string updateText = "バージョン " + AppVersion.Current;
        private Label status, searching;
        private readonly DateTime started = DateTime.Now;
        private readonly Dictionary<string, LevelSlider> sliders = new Dictionary<string, LevelSlider>();
        private readonly Dictionary<string, LevelSlider> temps = new Dictionary<string, LevelSlider>();
        private readonly Dictionary<string, Label> tempValues = new Dictionary<string, Label>();
        private readonly HashSet<string> tempFailed = new HashSet<string>();
        private readonly Dictionary<string, Label> values = new Dictionary<string, Label>();

        public MainForm(string path, IHardware hardware, bool isDemo, bool hidden, EventWaitHandle signal, EventWaitHandle quit)
        {
            settingsPath = path; hw = hardware; demo = isDemo; startHidden = hidden; showSignal = signal; quitSignal = quit;
            c = new Controller(Settings.Load(path), this);

            Text = demo ? "夜あかり(デモ)" : "夜あかり";
            Icon = MakeIcon();
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            KeyPreview = true;

            IntPtr force = Handle; // トレイだけで起動してもBeginInvokeとホットキーを使えるようにする
            tray = new NotifyIcon { Icon = Icon, Text = Text, Visible = true };
            tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Popup(); };
            tray.ContextMenuStrip = new ContextMenuStrip();
            tray.ContextMenuStrip.Opening += delegate(object s, System.ComponentModel.CancelEventArgs e) { FillMenu(); e.Cancel = false; };
            FillMenu();

            worker = new HardwareWorker(hw, this, OnScanned, OnWritten);
            Build();
            Place();

            clock.Interval = 5000;
            clock.Tick += delegate { OnClock(); };
            clock.Start();
            rescan.Interval = 2500;
            rescan.Tick += delegate { rescan.Stop(); worker.RequestScan(); };
            saver.Interval = 800;
            saver.Tick += delegate { saver.Stop(); SaveNow(); };
            SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
            SystemEvents.PowerModeChanged += OnPower;

            Thread t = new Thread(delegate()
            {
                while (true)
                {
                    bool show = WaitHandle.WaitAny(new WaitHandle[] { showSignal, quitSignal }) == 0;
                    try { BeginInvoke(show ? (MethodInvoker)Popup : (MethodInvoker)delegate { quitting = true; Close(); }); } catch (InvalidOperationException) { return; }
                }
            });
            t.IsBackground = true;
            t.Start();
            if (Native.IsWindows && !demo) FixAutoStart();
            worker.RequestScan();
        }

        protected override void SetVisibleCore(bool v)
        {
            if (startHidden) { startHidden = false; v = false; }
            base.SetVisibleCore(v);
        }

        // ---- 出力 ----
        public void SetHardware(MonitorInfo m, int percent) { worker.Write(m.Key, percent); }

        public void SetVeil(MonitorInfo m, int percent)
        {
            VeilForm v;
            veils.TryGetValue(m.Key, out v);
            if (percent <= 0 || m.Bounds.Width == 0)
            {
                if (v != null) { v.Dispose(); veils.Remove(m.Key); }
                return;
            }
            if (v == null) veils[m.Key] = v = new VeilForm();
            v.Cover(m.Bounds, percent);
        }

        public void SetTemp(MonitorInfo m, int kelvin)
        {
            if (m.Device == null) return; // デモ用の仮想モニター
            bool ok = GammaOutput.Set(m.Device, c.State(m), kelvin, SaveNow);
            if (ok) tempFailed.Remove(m.Key); else tempFailed.Add(m.Key);
        }

        // ---- イベント ----
        private void OnScanned(List<MonitorInfo> found)
        {
            List<string> gone = new List<string>();
            foreach (string key in veils.Keys)
                if (!found.Exists(delegate(MonitorInfo m) { return m.Key == key; })) gone.Add(key);
            foreach (string key in gone) { veils[key].Dispose(); veils.Remove(key); }
            failed.Clear();
            c.SetMonitors(found);
            scanned = true;
            Changed();
            Build();
            OnClock();
        }

        private void OnWritten(string key, bool ok)
        {
            if (ok ? failed.Remove(key) : failed.Add(key)) RefreshValues();
        }

        private void OnClock()
        {
            foreach (MonitorInfo m in c.Monitors)
            {
                VeilForm v;
                if (veils.TryGetValue(m.Key, out v)) v.Raise(m.Bounds); // 後から開いた最前面ウィンドウの上へ戻す
                // ゲームやスリープで階調表が戻されていたら、かけ直す
                if (!c.State(m).Protect && c.State(m).Temp < Warmth.Neutral) SetTemp(m, c.State(m).Temp);
            }
            if (!scanned && searching != null)
            {
                if (worker.Error.Length > 0) searching.Text = "モニターの検出でエラーが起きました。「診断情報をコピー」の内容を送ってください。";
                else if ((DateTime.Now - started).TotalSeconds > 15) searching.Text = "モニターからの応答がありません。「診断情報をコピー」の内容を送ってください。";
            }
            if (!scanned || !c.Tick(DateTime.Now)) return;
            Changed();
            RefreshValues();
            List<MonitorInfo> off = c.OffReference();
            if (c.S.Active == 0 && off.Count > 0)
                Balloon(off[0].Name + " は昼の明るさに戻っていません", "色を塗る前に Ctrl+Alt+F8 で戻してください。");
        }

        private void OnDisplayChanged(object s, EventArgs e) { rescan.Stop(); rescan.Start(); }
        private void OnPower(object s, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume) { rescan.Stop(); rescan.Start(); }
        }

        private void UsePreset(int i) { c.Apply(i, false); Changed(); RefreshValues(); }
        private void Restore() { c.RestoreReference(); Changed(); RefreshValues(); }

        private void Changed() { saver.Stop(); saver.Start(); }
        private void SaveNow()
        {
            try { c.S.Save(settingsPath); }
            catch (Exception ex) { status.Text = "設定を保存できません: " + ex.Message; }
        }

        private void Balloon(string title, string text) { tray.ShowBalloonTip(6000, title, text, ToolTipIcon.None); }

        // ---- ショートカット ----
        private void RegisterKeys()
        {
            if (!Native.IsWindows) return;
            // Ctrl+Alt+F8..F11(押しっぱなしでは繰り返さない)
            hotkeysOk = true;
            for (int i = 0; i < 4; i++) hotkeysOk &= Native.RegisterHotKey(Handle, 100 + i, 0x4003, (uint)(0x77 + i));
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312)
            {
                int id = m.WParam.ToInt32() - 100;
                if (id == 0) Restore();
                else if (id >= 1 && id <= 3) UsePreset(id - 1);
            }
            else if (m.Msg == 0x02E0 && presetButtons[0] != null) // WM_DPICHANGED
            {
                float nk = (m.WParam.ToInt32() & 0xFFFF) / 96f;
                if (Math.Abs(nk - k) > 0.01f) { k = nk; Build(); }
                return;
            }
            base.WndProc(ref m);
        }

        // ---- 画面 ----
        private int P(float v) { return (int)Math.Round(v * k); }

        private Label AddLabel(string text, float size, bool bold, Color color, float x, float y, float w, float h, ContentAlignment a)
        {
            Label l = new Label { Text = text, Font = Theme.Font(size * k, bold), ForeColor = color, BackColor = Theme.Back,
                AutoSize = false, TextAlign = a, UseMnemonic = false };
            l.SetBounds(P(x), P(y), P(w), P(h));
            Controls.Add(l);
            return l;
        }

        private T Add<T>(T p, string text, float size, float x, float y, float w, float h, EventHandler click) where T : Painted
        {
            p.K = k; p.Text = text; p.AccessibleName = text; p.Font = Theme.Font(size * k, false);
            p.SetBounds(P(x), P(y), P(w), P(h));
            if (click != null) p.Click += click;
            Controls.Add(p);
            return p;
        }

        private void Build()
        {
            const float W = 420, X = 20, IW = W - 2 * X;
            SuspendLayout();
            AutoScroll = false;
            while (Controls.Count > 0) Controls[0].Dispose();
            sliders.Clear();
            values.Clear();
            temps.Clear();
            tempValues.Clear();
            float y = 18;

            float bw = (IW - 16) / 3;
            for (int i = 0; i < 3; i++)
            {
                int n = i;
                presetButtons[i] = Add(new PillButton(), c.S.Presets[i].Name, 16, X + i * (bw + 8), y, bw, 62, delegate { UsePreset(n); });
                presetButtons[i].Sub = "Ctrl+Alt+F" + (9 + i);
            }
            y += 74;

            status = AddLabel("", 12.5f, false, Theme.Dim, X, y, IW, 44, ContentAlignment.MiddleLeft);
            y += 50;
            saveButton = Add(new PillButton { Quiet = true }, "", 13, X, y, 220, 32, delegate
            {
                c.SaveToPreset(Math.Max(0, c.S.Active)); c.FirstRun = false; Changed(); RefreshValues();
            });
            restoreButton = Add(new PillButton { Quiet = true }, "色の基準に戻す", 13, X + 228, y, IW - 228, 32, delegate { Restore(); });
            y += 48;

            if (!scanned) { searching = AddLabel("モニターを探しています…", 13, false, Theme.Dim, X, y, IW, 64, ContentAlignment.MiddleLeft); y += 74; }
            foreach (MonitorInfo mon in c.Monitors)
            {
                MonitorInfo m = mon;
                Rule(y); y += 12;
                AddLabel(m.Name, 15, true, Theme.Text, X, y - 4, 230, 28, ContentAlignment.MiddleLeft);
                Add(new Switch { On = c.State(m).Protect, SwitchRight = false }, "色を守る", 12.5f, X + 240, y - 1, IW - 240, 24, delegate
                {
                    c.SetProtect(m, !c.State(m).Protect); Changed(); BeginInvoke((MethodInvoker)Build);
                });
                y += 22;
                AddLabel(m.Detail, 12, false, Theme.Dim, X, y, 230, 22, ContentAlignment.MiddleLeft);
                y += 23;
                if (c.Controllable(m))
                {
                    LevelSlider s = Add(new LevelSlider { Min = c.Min(m), Max = c.Max(m), Value = c.State(m).Level }, "", 12, X + 44, y, 250, 30, null);
                    AddLabel("明るさ", 12.5f, false, Theme.Dim, X, y, 50, 30, ContentAlignment.MiddleLeft);
                    s.AccessibleName = m.Name + "の明るさ";
                    s.Changed += delegate { c.SetLevel(m, s.Value); Changed(); RefreshValues(); };
                    sliders[m.Key] = s;
                    values[m.Key] = AddLabel("", 13, false, Theme.Text, X + 290, y, IW - 290, 30, ContentAlignment.MiddleRight);
                    y += 34;
                }
                else
                {
                    AddLabel("PCから明るさを変えられません。本体のメニューでDDC/CIをオンにするか、本体側で調整してください。", 12.5f, false, Theme.Dim, X, y, IW, 44, ContentAlignment.MiddleLeft);
                    y += 50;
                }
                if (!c.State(m).Protect)
                {
                    LevelSlider t = Add(new LevelSlider { Min = Warmth.Warmest, Max = Warmth.Neutral, Step = 100, Warm = true, Value = c.State(m).Temp }, "", 12, X + 44, y, 250, 30, null);
                    AddLabel("色温度", 12.5f, false, Theme.Dim, X, y, 50, 30, ContentAlignment.MiddleLeft);
                    t.AccessibleName = m.Name + "の色温度";
                    t.Changed += delegate { c.SetTemp(m, t.Value); Changed(); RefreshValues(); };
                    temps[m.Key] = t;
                    tempValues[m.Key] = AddLabel("", 13, false, Theme.Text, X + 290, y, IW - 290, 30, ContentAlignment.MiddleRight);
                    y += 34;
                }
                y += 6;
            }

            Rule(y); y += 10;
            Add(new Switch { On = c.S.Auto }, "時刻で自動切り替え(「色を守る」は除く)", 13.5f, X, y, IW, 28, delegate
            {
                c.S.Auto = !c.S.Auto; c.S.LastSlot = ""; if (scanned) c.Tick(DateTime.Now); Changed(); BeginInvoke((MethodInvoker)Build);
            });
            y += 34;
            if (c.S.Auto)
            {
                for (int i = 0; i < 3; i++)
                {
                    int n = i;
                    float x = X + i * (bw + 8);
                    AddLabel(c.S.Presets[i].Name, 12.5f, false, Theme.Dim, x - 3, y, 72, 26, ContentAlignment.MiddleLeft);
                    TextBox tb = new TextBox { Text = c.S.Presets[i].Time, Font = Theme.Font(14 * k, false), BackColor = Theme.Card, ForeColor = Theme.Text,
                        BorderStyle = BorderStyle.FixedSingle, TextAlign = HorizontalAlignment.Center, MaxLength = 5, AccessibleName = c.S.Presets[i].Name + "の開始時刻" };
                    tb.SetBounds(P(x + 69), P(y), P(52), P(26));
                    EventHandler commit = delegate
                    {
                        int min;
                        if (Schedule.TryParse(tb.Text, out min) && Schedule.Format(min) != c.S.Presets[n].Time)
                        {
                            c.S.Presets[n].Time = Schedule.Format(min);
                            c.SkipCurrentSlot(DateTime.Now);
                            Changed();
                        }
                        tb.Text = c.S.Presets[n].Time;
                    };
                    tb.Leave += commit;
                    tb.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { commit(s, e); e.SuppressKeyPress = true; } };
                    Controls.Add(tb);
                }
                y += 36;
            }
            if (!demo && Native.IsWindows)
            {
                Add(new Switch { On = AutoStart }, "Windowsの起動時に常駐する", 13.5f, X, y, IW, 28, delegate(object s, EventArgs e)
                {
                    AutoStart = !AutoStart; ((Switch)s).On = AutoStart; ((Switch)s).Invalidate();
                });
                y += 36;
            }
            y += 4;
            Add(new PillButton { Quiet = true }, "モニターを再検出", 12.5f, X, y, 150, 28, delegate { worker.RequestScan(); });
            Add(new PillButton { Quiet = true }, "診断情報をコピー", 12.5f, X + 158, y, 150, 28, delegate
            {
                try { Clipboard.SetText(Diagnostics()); status.Text = "診断情報をコピーしました。"; }
                catch (Exception) { status.Text = "コピーできませんでした。もう一度押してください。"; }
            });
            y += 38;
            updateButton = Add(new PillButton { Quiet = true }, "", 12.5f, X, y, 150, 28, delegate { UpdateStep(); });
            updateLabel = AddLabel("", 12.5f, false, Theme.Dim, X + 158, y - 4, IW - 158, 36, ContentAlignment.MiddleLeft);
            ShowUpdate();
            y += 44;

            // 画面に収まらないときは縦スクロールにする
            int room = Screen.FromControl(this).WorkingArea.Height - (Height - ClientSize.Height) - P(8);
            bool scroll = P(y) > room;
            ClientSize = new Size(P(W) + (scroll ? SystemInformation.VerticalScrollBarWidth : 0), scroll ? room : P(y));
            AutoScrollMinSize = scroll ? new Size(0, P(y)) : Size.Empty;
            AutoScroll = scroll;
            ResumeLayout();
            RefreshValues();
            KeepOnScreen();
        }

        // 1回目: 新しい版があるか確認する。見つかったら、2回目で更新する
        private void UpdateStep()
        {
            if (updating || demo) return;
            UpdateInfo found = update;
            updating = true;
            updateText = found == null ? "確認しています…" : "ダウンロードしています…";
            ShowUpdate();
            ThreadPool.QueueUserWorkItem(delegate
            {
                UpdateInfo next = found;
                string text;
                try
                {
                    if (found == null)
                    {
                        next = Updater.Check();
                        text = next == null ? AppVersion.Current + " は最新です。" : next.Version + " があります(今は " + AppVersion.Current + ")。";
                    }
                    else
                    {
                        Updater.Apply(found);
                        text = "入れ替えています…";
                    }
                }
                catch (Exception ex) { text = "失敗しました: " + ex.Message; }
                try { BeginInvoke((MethodInvoker)delegate { updating = false; update = next; updateText = text; ShowUpdate(); }); }
                catch (InvalidOperationException) { }
            });
        }

        private void ShowUpdate()
        {
            updateButton.Text = update == null ? "アップデートを確認" : update.Version + " に更新";
            updateButton.Enabled = !updating && !demo;
            updateLabel.Text = updateText;
        }

        private void Rule(float y)
        {
            Label l = new Label { BackColor = Theme.Line, AutoSize = false };
            l.SetBounds(P(20), P(y), P(380), Math.Max(1, P(1)));
            Controls.Add(l);
        }

        private void RefreshValues()
        {
            int a = c.S.Active;
            for (int i = 0; i < 3; i++) { presetButtons[i].Active = i == a; presetButtons[i].Invalidate(); }
            foreach (MonitorInfo m in c.Monitors)
            {
                if (temps.ContainsKey(m.Key))
                {
                    temps[m.Key].Value = c.State(m).Temp;
                    temps[m.Key].Invalidate();
                    bool no = tempFailed.Contains(m.Key);
                    tempValues[m.Key].Text = no ? "変更不可" : c.State(m).Temp + "K";
                    tempValues[m.Key].ForeColor = no ? Theme.Lamp : Theme.Text;
                }
                if (!sliders.ContainsKey(m.Key)) continue;
                int v = c.State(m).Level;
                sliders[m.Key].Value = v;
                sliders[m.Key].Invalidate();
                Label l = values[m.Key];
                bool bad = failed.Contains(m.Key);
                l.ForeColor = bad ? Theme.Lamp : Theme.Text;
                l.Text = bad ? "応答なし" : v < 0 ? "暗幕 " + (-v) + "%" : m.Ddc ? v + "%" : "標準";
            }
            bool mod = c.Modified();
            List<MonitorInfo> off = c.OffReference();
            saveButton.Text = a < 0 ? "今の設定を「昼」に保存" : "今の設定を「" + c.S.Presets[a].Name + "」に保存";
            saveButton.Enabled = scanned && (a < 0 || mod);
            restoreButton.Enabled = off.Count > 0;
            if (off.Count > 0) status.Text = off[0].Name + " は「昼」と違う明るさです。色を決める前に戻してください(Ctrl+Alt+F8)。";
            else if (c.FirstRun && a < 0) status.Text = "起動時の明るさを「昼」として記録しました。普段の昼と違うなら、調整して保存してください。";
            else if (!hotkeysOk) status.Text = "ほかのアプリが使っているため、一部のショートカットが効きません。";
            else if (mod) status.Text = "「" + c.S.Presets[a].Name + "」から変更しています。";
            else status.Text = "";
        }

        private void Place()
        {
            Screen s = Screen.FromPoint(Cursor.Position);
            float nk = Native.ScaleAt(Cursor.Position);
            if (Math.Abs(nk - k) > 0.01f) { k = nk; Build(); }
            Rectangle w = s.WorkingArea;
            Location = new Point(w.Right - Width - P(12), w.Bottom - Height - P(12));
            KeepOnScreen();
        }

        private void KeepOnScreen()
        {
            Rectangle w = Screen.FromControl(this).WorkingArea;
            int x = Math.Max(w.Left, Math.Min(Left, w.Right - Width));
            int y = Math.Max(w.Top, Math.Min(Top, w.Bottom - Height));
            if (x != Left || y != Top) Location = new Point(x, y);
        }

        private void Popup()
        {
            if (!Visible) { Place(); Show(); }
            WindowState = FormWindowState.Normal;
            Activate();
            if (Native.IsWindows) Native.SetForegroundWindow(Handle);
        }

        private void FillMenu()
        {
            ContextMenuStrip m = tray.ContextMenuStrip;
            m.Items.Clear();
            for (int i = 0; i < 3; i++)
            {
                int n = i;
                ToolStripMenuItem it = new ToolStripMenuItem(c.S.Presets[i].Name, null, delegate { UsePreset(n); });
                it.Checked = c.S.Active == i;
                it.ShortcutKeyDisplayString = "Ctrl+Alt+F" + (9 + i);
                m.Items.Add(it);
            }
            m.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem r = new ToolStripMenuItem("色の基準に戻す", null, delegate { Restore(); });
            r.ShortcutKeyDisplayString = "Ctrl+Alt+F8";
            m.Items.Add(r);
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("開く", null, delegate { Popup(); });
            m.Items.Add("アップデートを確認", null, delegate { Popup(); if (update == null) UpdateStep(); });
            m.Items.Add("終了", null, delegate { quitting = true; Close(); });
        }

        private string Diagnostics()
        {
            return "夜あかり " + AppVersion.Current + " / " + Environment.OSVersion + " / hotkeys=" + hotkeysOk + Environment.NewLine + hw.Log
                + "色温度を変更不可: " + string.Join(", ", new List<string>(tempFailed).ToArray()) + Environment.NewLine
                + "応答なし: " + string.Join(", ", new List<string>(failed).ToArray())
                + (worker.Error.Length > 0 ? Environment.NewLine + "エラー: " + worker.Error : "");
        }

        private const string RunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";
        private static bool AutoStart
        {
            get
            {
                using (RegistryKey r = Registry.CurrentUser.OpenSubKey(RunKey))
                    return r != null && string.Equals(r.GetValue("YoruAkari") as string, RunCommand, StringComparison.OrdinalIgnoreCase);
            }
            set
            {
                using (RegistryKey r = Registry.CurrentUser.CreateSubKey(RunKey))
                    if (value) r.SetValue("YoruAkari", RunCommand); else r.DeleteValue("YoruAkari", false);
            }
        }
        // 以前の版で自動起動を登録していたら、今の場所に付け替える
        private static void FixAutoStart()
        {
            try
            {
                bool registered;
                using (RegistryKey r = Registry.CurrentUser.OpenSubKey(RunKey)) registered = r != null && r.GetValue("YoruAkari") != null;
                if (registered && !AutoStart) AutoStart = true;
            }
            catch (Exception) { }
        }

        private static string RunCommand { get { return "\"" + Application.ExecutablePath + "\" --tray"; } }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (!Native.IsWindows) return;
            RegisterKeys(); // ウィンドウが作り直されても登録し直す
            try { int on = 1; Native.DwmSetWindowAttribute(Handle, 20, ref on, 4); } catch (Exception) { }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) Close();
            base.OnKeyDown(e);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!quitting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                if (!c.S.ClosedOnce)
                {
                    c.S.ClosedOnce = true;
                    Changed();
                    Balloon("夜あかりは動き続けています", "終了するときは、トレイのアイコンを右クリックしてください。");
                }
                return;
            }
            SaveNow();
            // 元の色に戻す(次に起動したときは、保存した色温度をかけ直す)
            foreach (MonitorInfo m in c.Monitors) SetTemp(m, Warmth.Neutral);
            SaveNow();
            tray.Visible = false;
            SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
            SystemEvents.PowerModeChanged -= OnPower;
            foreach (VeilForm v in veils.Values) v.Dispose();
            veils.Clear();
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e) { base.OnFormClosed(e); Application.Exit(); }

        private static Icon MakeIcon()
        {
            using (Stream s = typeof(MainForm).Assembly.GetManifestResourceStream("app.ico"))
                return new Icon(s, SystemInformation.SmallIconSize);
        }
    }

    // どこから開いても、決まった場所へ自分をコピーしてそこから動く。
    // 新しい版をダウンロードして開くだけで、古い版の終了と入れ替えが済む。
    public static class Installer
    {
        public const string QuitEvent = "YoruAkari.Quit";
        public static readonly string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs\\YoruAkari\\YoruAkari.exe");

        // true: 入れ替えた先を起動したので、このプロセスは終わってよい
        public static bool Run(string[] args)
        {
            string self = Application.ExecutablePath;
            if (string.Equals(Path.GetFullPath(self), Path.GetFullPath(Home), StringComparison.OrdinalIgnoreCase)) return false;
            try
            {
                StopOthers();
                Directory.CreateDirectory(Path.GetDirectoryName(Home));
                for (int i = 0; ; i++)
                {
                    try { File.Copy(self, Home, true); break; }
                    catch (IOException) { if (i == 10) throw; Thread.Sleep(300); }
                }
                Shortcut();
                Process.Start(new ProcessStartInfo(Home, string.Join(" ", args)) { UseShellExecute = false });
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("所定の場所に入れられなかったので、このまま起動します。\n\n" + ex.Message, "夜あかり");
                return false;
            }
        }

        private static void StopOthers()
        {
            EventWaitHandle q;
            if (EventWaitHandle.TryOpenExisting(QuitEvent, out q)) using (q) q.Set();
            Process me = Process.GetCurrentProcess();
            foreach (Process p in Process.GetProcesses())
            {
                using (p)
                {
                    try
                    {
                        if (p.Id == me.Id || p.SessionId != me.SessionId
                            || !p.ProcessName.StartsWith("YoruAkari", StringComparison.OrdinalIgnoreCase)) continue;
                        // 1.0系は終了の合図を知らないので、待っても残っていれば止める(設定は保存済み)
                        if (!p.WaitForExit(q == null ? 0 : 4000)) { p.Kill(); p.WaitForExit(3000); }
                    }
                    catch (InvalidOperationException) { }
                    catch (System.ComponentModel.Win32Exception) { }
                }
            }
        }

        private static void Shortcut()
        {
            try
            {
                string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "夜あかり.lnk");
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                object shell = Activator.CreateInstance(t);
                object link = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { path });
                Type l = link.GetType();
                l.InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { Home });
                l.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
            }
            catch (Exception) { } // 作れなくてもアプリは使える
        }
    }

    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            if (Array.IndexOf(args, "--update") >= 0)
            {
                try
                {
                    UpdateInfo u = Updater.Check();
                    if (u != null) Updater.Apply(u);
                    return 0;
                }
                catch (Exception) { return 1; }
            }
            bool demo = Array.IndexOf(args, "--demo") >= 0;
            bool trayOnly = Array.IndexOf(args, "--tray") >= 0;
            if (!demo && Native.IsWindows && Array.IndexOf(args, "--portable") < 0 && Installer.Run(args)) return 0;
            bool isNew;
            string id = "YoruAkari.Show" + (demo ? ".Demo" : "");
            using (EventWaitHandle quit = new EventWaitHandle(false, EventResetMode.AutoReset, Installer.QuitEvent + (demo ? ".Demo" : "")))
            using (EventWaitHandle signal = new EventWaitHandle(false, EventResetMode.AutoReset, id, out isNew))
            {
                if (!isNew) { signal.Set(); return 0; } // すでに動いていれば、その画面を開く
                Native.EnableDpi();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "YoruAkari");
                IHardware hw = demo ? (IHardware)new DemoHardware() : new DdcHardware();
                Application.Run(new MainForm(Path.Combine(dir, demo ? "demo.json" : "settings.json"), hw, demo, trayOnly, signal, quit));
            }
            return 0;
        }
    }
}
