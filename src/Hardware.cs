// 夜あかり — モニターの検出、DDC/CIによる明るさ操作、暗幕
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace YoruAkari
{
    public interface IHardware
    {
        List<MonitorInfo> Scan();
        bool Write(string key, int percent);
        string Log { get; }
    }

    public class DdcHardware : IHardware
    {
        // モニターへ書き込むのは、このVCPコード(輝度)だけ。
        // 色温度・ゲイン・コントラスト・ガンマを変えるコードは、このアプリには存在しない。
        private const byte VcpLuminance = 0x10;

        private class Panel { public IntPtr Handle; public uint Max; }
        private readonly Dictionary<string, List<Panel>> panels = new Dictionary<string, List<Panel>>();
        private readonly Dictionary<string, uint> knownMax = new Dictionary<string, uint>();
        private volatile string log = "";
        public string Log { get { return log; } }

        public List<MonitorInfo> Scan()
        {
            foreach (List<Panel> l in panels.Values)
                foreach (Panel p in l) Native.DestroyPhysicalMonitor(p.Handle);
            panels.Clear();

            log = "";
            List<MonitorInfo> result = new List<MonitorInfo>();
            List<IntPtr> handles = new List<IntPtr>();
            Native.MonitorEnumProc cb = delegate(IntPtr h, IntPtr dc, ref Native.RECT r, IntPtr d) { handles.Add(h); return true; };
            Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, cb, IntPtr.Zero);

            foreach (IntPtr h in handles)
            {
                Native.MONITORINFOEX mi = new Native.MONITORINFOEX();
                mi.cbSize = Marshal.SizeOf(typeof(Native.MONITORINFOEX));
                if (!Native.GetMonitorInfo(h, ref mi)) continue;

                MonitorInfo m = new MonitorInfo();
                m.Bounds = Rectangle.FromLTRB(mi.rcMonitor.Left, mi.rcMonitor.Top, mi.rcMonitor.Right, mi.rcMonitor.Bottom);
                string number = mi.szDevice.Replace("\\\\.\\DISPLAY", "");
                m.Detail = "画面" + number + "  " + m.Bounds.Width + "×" + m.Bounds.Height;
                m.Key = mi.szDevice;
                m.Device = mi.szDevice;
                m.Name = "モニター" + number;
                Identify(mi.szDevice, m);
                if (panels.ContainsKey(m.Key)) m.Key += "/" + number;
                // 1台ごとに書き足す。途中で止まっても、最後の行でどのモニターか分かる
                Note(m.Name + "  " + m.Detail + "  " + m.Bounds + "  key=" + m.Key);

                List<Panel> list = new List<Panel>();
                panels[m.Key] = list;
                uint count;
                if (Native.GetNumberOfPhysicalMonitorsFromHMONITOR(h, out count) && count > 0)
                {
                    Native.PHYSICAL_MONITOR[] pm = new Native.PHYSICAL_MONITOR[count];
                    if (Native.GetPhysicalMonitorsFromHMONITOR(h, count, pm))
                    {
                        foreach (Native.PHYSICAL_MONITOR p in pm)
                        {
                            uint cur, max;
                            if (Read(p.hPhysicalMonitor, out cur, out max))
                            {
                                list.Add(new Panel { Handle = p.hPhysicalMonitor, Max = max });
                                knownMax[m.Key] = max;
                                if (!m.Ddc) m.Brightness = (int)Math.Round(cur * 100.0 / max);
                                m.Ddc = true;
                                Note("  DDC/CI OK " + cur + "/" + max);
                            }
                            else
                            {
                                Note("  DDC/CI 応答なし (error 0x" + Marshal.GetLastWin32Error().ToString("X") + ")");
                                // 一時的な不調なら書き込みは通ることがあるので、以前の最大値で残しておく
                                uint km;
                                if (knownMax.TryGetValue(m.Key, out km)) list.Add(new Panel { Handle = p.hPhysicalMonitor, Max = km });
                                else Native.DestroyPhysicalMonitor(p.hPhysicalMonitor);
                            }
                        }
                    }
                }
                else Note("  物理モニターを取得できません");
                result.Add(m);
            }
            result.Sort(delegate(MonitorInfo a, MonitorInfo b)
            {
                int c = a.Bounds.X.CompareTo(b.Bounds.X);
                return c != 0 ? c : a.Bounds.Y.CompareTo(b.Bounds.Y);
            });
            return result;
        }

        private void Note(string line) { log = log + line + Environment.NewLine; }

        private static bool Read(IntPtr h, out uint cur, out uint max)
        {
            cur = 0; max = 0;
            for (int i = 0; i < 3; i++)
            {
                uint type;
                if (Native.GetVCPFeatureAndVCPFeatureReply(h, VcpLuminance, out type, out cur, out max) && max > 0) return true;
                Thread.Sleep(60);
            }
            return false;
        }

        public bool Write(string key, int percent)
        {
            List<Panel> list;
            if (!panels.TryGetValue(key, out list) || list.Count == 0) return false;
            bool all = true;
            foreach (Panel p in list)
            {
                uint v = (uint)Math.Round(p.Max * Math.Max(0, Math.Min(100, percent)) / 100.0);
                bool ok = false;
                for (int i = 0; i < 3 && !ok; i++)
                {
                    ok = Native.SetVCPFeature(p.Handle, VcpLuminance, v);
                    if (!ok) Thread.Sleep(80);
                }
                all &= ok;
            }
            return all;
        }

        // EDID(モニターの自己紹介データ)から製品名とメーカーを読む
        private void Identify(string device, MonitorInfo m)
        {
            Native.DISPLAY_DEVICE dd = new Native.DISPLAY_DEVICE();
            dd.cb = Marshal.SizeOf(typeof(Native.DISPLAY_DEVICE));
            for (uint i = 0; Native.EnumDisplayDevices(device, i, ref dd, 1); i++)
            {
                string[] p = (dd.DeviceID ?? "").Split('#');
                bool active = (dd.StateFlags & 1) != 0;
                if (active && p.Length >= 3)
                {
                    m.Key = p[1] + "#" + p[2];
                    try
                    {
                        using (RegistryKey k = Registry.LocalMachine.OpenSubKey(
                            "SYSTEM\\CurrentControlSet\\Enum\\DISPLAY\\" + p[1] + "\\" + p[2] + "\\Device Parameters"))
                        {
                            byte[] edid = k == null ? null : k.GetValue("EDID") as byte[];
                            string name = EdidName(edid);
                            m.Name = name ?? p[1];
                        }
                    }
                    catch (Exception ex) { m.Name = p[1]; Note("  EDIDを読めません: " + ex.Message); }
                    m.IsPenDisplay = IsWacom(p[1], m.Name);
                    return;
                }
                dd.cb = Marshal.SizeOf(typeof(Native.DISPLAY_DEVICE));
            }
        }

        public static bool IsWacom(string model, string name)
        {
            string n = name.ToLowerInvariant();
            return model.StartsWith("WAC", StringComparison.OrdinalIgnoreCase) || n.Contains("cintiq") || n.Contains("wacom");
        }

        public static string EdidName(byte[] e)
        {
            if (e == null || e.Length < 128) return null;
            for (int o = 54; o <= 108; o += 18)
            {
                if (e[o] == 0 && e[o + 1] == 0 && e[o + 3] == 0xFC)
                {
                    string s = Encoding.ASCII.GetString(e, o + 5, 13);
                    int nl = s.IndexOf('\n');
                    if (nl >= 0) s = s.Substring(0, nl);
                    s = s.Trim();
                    return s.Length > 0 ? s : null;
                }
            }
            return null;
        }
    }

    // 操作を試すための仮想モニター(--demo)
    public class DemoHardware : IHardware
    {
        public string Log { get { return "デモ"; } }
        public List<MonitorInfo> Scan()
        {
            Rectangle b = Screen.PrimaryScreen.Bounds;
            List<MonitorInfo> l = new List<MonitorInfo>();
            l.Add(new MonitorInfo { Key = "D1", Name = "メインモニター", Detail = "画面1  2560×1440", Ddc = true, Brightness = 70, Bounds = b });
            l.Add(new MonitorInfo { Key = "D2", Name = "Cintiq", Detail = "画面2  1920×1080", Ddc = true, Brightness = 80, IsPenDisplay = true });
            l.Add(new MonitorInfo { Key = "D3", Name = "サブモニター", Detail = "画面3  1920×1080", Ddc = false });
            return l;
        }
        public bool Write(string key, int percent) { return true; }
    }

    // DDC/CIは1回に数十ミリ秒かかるので、専用スレッドで順番に処理する。
    // スライダー操作中は最後の値だけを送り、モニター内のメモリへの書き込み回数を抑える。
    public class HardwareWorker
    {
        private readonly IHardware hw;
        private readonly Control ui;
        private readonly Action<List<MonitorInfo>> scanned;
        private readonly Action<string, bool> written;
        private volatile string error = "";
        public string Error { get { return error; } }
        private readonly object gate = new object();
        private readonly AutoResetEvent signal = new AutoResetEvent(false);
        private readonly Dictionary<string, int> pending = new Dictionary<string, int>();
        private bool scan;

        public HardwareWorker(IHardware h, Control uiThread, Action<List<MonitorInfo>> onScan, Action<string, bool> onWrite)
        {
            hw = h; ui = uiThread; scanned = onScan; written = onWrite;
            Thread t = new Thread(Run);
            t.IsBackground = true;
            t.Start();
        }

        public void RequestScan() { lock (gate) scan = true; signal.Set(); }
        public void Write(string key, int percent) { lock (gate) pending[key] = percent; signal.Set(); }

        private void Run()
        {
            while (true)
            {
                signal.WaitOne();
                while (signal.WaitOne(120)) { }
                Dictionary<string, int> work;
                bool doScan;
                lock (gate)
                {
                    work = new Dictionary<string, int>(pending);
                    pending.Clear();
                    doScan = scan;
                    scan = false;
                }
                foreach (KeyValuePair<string, int> w in work)
                {
                    string key = w.Key;
                    bool ok = false;
                    try { ok = hw.Write(key, w.Value); } catch (Exception ex) { error = ex.ToString(); }
                    Post(delegate { written(key, ok); });
                }
                if (doScan)
                {
                    List<MonitorInfo> r = null;
                    try { r = hw.Scan(); error = ""; } catch (Exception ex) { error = ex.ToString(); }
                    if (r != null) Post(delegate { scanned(r); });
                }
            }
        }

        private void Post(MethodInvoker a)
        {
            try { ui.BeginInvoke(a); } catch (InvalidOperationException) { }
        }
    }

    // GPUの階調表で色温度を変える。画面(\\.\DISPLAYn)ごとに別なので、ほかのモニターには影響しない
    public static class GammaOutput
    {
        // 戻り値: Windowsに受け付けられたか。beforeChangeは、元の階調表を控えた直後(変更の前)に呼ばれる
        public static bool Set(string device, MonitorState st, int kelvin, Action beforeChange)
        {
            bool neutral = kelvin >= Warmth.Neutral;
            if (neutral && st.BaseRamp == null) return true; // 一度も変えていないなら触らない
            IntPtr dc = Native.CreateDC(device, null, null, IntPtr.Zero);
            if (dc == IntPtr.Zero) return false;
            try
            {
                ushort[] now = new ushort[768];
                bool read = Native.GetDeviceGammaRamp(dc, now) && now[255] > 0;
                if (neutral)
                {
                    if (!Native.SetDeviceGammaRamp(dc, Warmth.Unpack(st.BaseRamp))) return false;
                    st.BaseRamp = null;
                    return true;
                }
                if (st.BaseRamp == null)
                {
                    st.BaseRamp = Warmth.Pack(read ? now : Warmth.Identity());
                    beforeChange();
                }
                ushort[] want = Warmth.Tint(Warmth.Unpack(st.BaseRamp), kelvin);
                if (read && Warmth.Same(now, want)) return true;
                return Native.SetDeviceGammaRamp(dc, want);
            }
            finally { Native.DeleteDC(dc); }
        }
    }

    // クリックもペンも素通しする暗幕。対応するWindowsではスクリーンショットにも写らない
    public class VeilForm : Form
    {
        public VeilForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.Black;
            Opacity = 0;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                // LAYERED | TRANSPARENT | TOOLWINDOW | NOACTIVATE | TOPMOST
                p.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x08000000 | 0x8;
                return p;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (Native.IsWindows)
                try { Native.SetWindowDisplayAffinity(Handle, 0x11); } catch (EntryPointNotFoundException) { }
        }

        public void Cover(Rectangle r, int percent)
        {
            Opacity = percent / 100.0;
            if (!Visible) Show();
            // 不透明のまま表示される事故を防ぐため、透過率をWindowsへ直接も指定する
            if (Native.IsWindows) Native.SetLayeredWindowAttributes(Handle, 0, (byte)(255 * percent / 100), 2);
            Raise(r);
            Raise(r); // 拡大率の違う画面へ移った直後の寸法ずれを直す
        }

        public void Raise(Rectangle r)
        {
            if (Native.IsWindows)
                Native.SetWindowPos(Handle, new IntPtr(-1), r.X, r.Y, r.Width, r.Height, 0x0010); // NOACTIVATE
            else Bounds = r;
        }
    }

    public static class Native
    {
        public static readonly bool IsWindows = Environment.OSVersion.Platform == PlatformID.Win32NT;

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct MONITORINFOEX
        {
            public int cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct DISPLAY_DEVICE
        {
            public int cb;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
            public uint StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1, CharSet = CharSet.Unicode)]
        public struct PHYSICAL_MONITOR
        {
            public IntPtr hPhysicalMonitor;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szPhysicalMonitorDescription;
        }

        public delegate bool MonitorEnumProc(IntPtr h, IntPtr dc, ref RECT r, IntPtr data);

        [DllImport("user32.dll")] public static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorEnumProc cb, IntPtr data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfo(IntPtr h, ref MONITORINFOEX mi);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool EnumDisplayDevices(string dev, uint i, ref DISPLAY_DEVICE dd, uint flags);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
        [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr h, uint affinity);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr c);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(Point p, uint flags);
        [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(IntPtr h, int type, out uint x, out uint y);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr CreateDC(string driver, string device, string port, IntPtr mode);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern bool GetDeviceGammaRamp(IntPtr dc, [Out] ushort[] ramp);
        [DllImport("gdi32.dll")] public static extern bool SetDeviceGammaRamp(IntPtr dc, [In] ushort[] ramp);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);

        [DllImport("dxva2.dll", SetLastError = true)] public static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr h, out uint n);
        [DllImport("dxva2.dll", SetLastError = true, CharSet = CharSet.Unicode)] public static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr h, uint n, [Out] PHYSICAL_MONITOR[] a);
        [DllImport("dxva2.dll", SetLastError = true)] public static extern bool DestroyPhysicalMonitor(IntPtr h);
        [DllImport("dxva2.dll", SetLastError = true)] public static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr h, byte code, out uint type, out uint cur, out uint max);
        [DllImport("dxva2.dll", SetLastError = true)] public static extern bool SetVCPFeature(IntPtr h, byte code, uint value);

        public static void EnableDpi()
        {
            if (!IsWindows) return;
            try { if (SetProcessDpiAwarenessContext(new IntPtr(-4))) return; } catch (EntryPointNotFoundException) { }
            SetProcessDPIAware();
        }

        public static float ScaleAt(Point p)
        {
            if (!IsWindows) return 1f;
            try
            {
                uint x, y;
                if (GetDpiForMonitor(MonitorFromPoint(p, 2), 0, out x, out y) == 0 && x > 0) return x / 96f;
            }
            catch (Exception) { }
            return 1f;
        }
    }
}
