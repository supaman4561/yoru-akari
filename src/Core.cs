// 夜あかり — 設定・プリセット・スケジュールのロジック(画面にもWindows APIにも依存しない)
// Windows標準のcsc.exeでビルドできるよう、C# 5の構文だけを使っている。
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace YoruAkari
{
    // 明るさの「レベル」:
    //   0..100  = モニター本体のバックライト(DDC/CI)
    //   -80..-1 = 本体は0%のまま、暗幕を重ねてさらに暗くする
    public static class Level
    {
        public const int MaxVeil = 80;
        public static int Hardware(int level) { return Math.Max(0, level); }
        public static int Veil(int level) { return Math.Min(MaxVeil, Math.Max(0, -level)); }
    }

    // 色温度。GPUの階調表に掛ける赤・緑・青の倍率として扱う
    public static class Warmth
    {
        public const int Neutral = 6500;
        public const int Warmest = 3400; // これより低いと、Windowsの既定の制限で拒否される
        private static readonly int[] Defaults = new int[] { Neutral, 4500, Warmest };
        public static int Default(int preset) { return Defaults[preset]; }
        public static int Clamp(int k) { return Math.Max(Warmest, Math.Min(Neutral, k)); }

        // 黒体放射の色の近似式。6500Kでちょうど1になるように割っている
        public static double[] Gains(int kelvin)
        {
            double t = Clamp(kelvin) / 100.0, n = Neutral / 100.0;
            return new double[] {
                1.0,
                (99.4708 * Math.Log(t) - 161.1196) / (99.4708 * Math.Log(n) - 161.1196),
                (138.5177 * Math.Log(t - 10) - 305.0448) / (138.5177 * Math.Log(n - 10) - 305.0448) };
        }

        public static ushort[] Identity()
        {
            ushort[] r = new ushort[768];
            for (int i = 0; i < 768; i++) r[i] = (ushort)((i % 256) * 257);
            return r;
        }

        public static ushort[] Tint(ushort[] baseRamp, int kelvin)
        {
            double[] g = Gains(kelvin);
            ushort[] r = new ushort[768];
            for (int i = 0; i < 768; i++) r[i] = (ushort)Math.Round(baseRamp[i] * g[i / 256]);
            return r;
        }

        // ドライバーが値を丸めることがあるので、わずかな差は同じとみなす
        public static bool Same(ushort[] a, ushort[] b)
        {
            for (int i = 0; i < 768; i++) if (Math.Abs(a[i] - b[i]) > 768) return false;
            return true;
        }

        public static string Pack(ushort[] r)
        {
            byte[] b = new byte[1536];
            Buffer.BlockCopy(r, 0, b, 0, 1536);
            return Convert.ToBase64String(b);
        }

        public static ushort[] Unpack(string s)
        {
            try
            {
                byte[] b = Convert.FromBase64String(s);
                if (b.Length != 1536) return Identity();
                ushort[] r = new ushort[768];
                Buffer.BlockCopy(b, 0, r, 0, 1536);
                return r;
            }
            catch (FormatException) { return Identity(); }
        }
    }

    public class MonitorInfo
    {
        public string Key;
        public string Name;
        public string Device;     // \\.\DISPLAY1 など
        public string Detail;
        public Rectangle Bounds;
        public bool Ddc;          // 本体の明るさをPCから操作できるか
        public int Brightness;    // 検出時の本体の明るさ(0..100)
        public bool IsPenDisplay; // Wacom製か
    }

    public class MonitorState
    {
        public string Name { get; set; }
        public bool Protect { get; set; }  // 色を守る: 暗幕を使わない、自動で変えない
        public bool DdcSeen { get; set; }
        public int Level { get; set; }
        public int Temp { get; set; }        // 色温度(K)。6500=変更なし
        public string BaseRamp { get; set; } // 色温度を変える前の階調表。異常終了しても元に戻せるように残す
        public MonitorState() { Temp = Warmth.Neutral; }
    }

    public class Preset
    {
        public string Name { get; set; }
        public string Time { get; set; }
        public Dictionary<string, int> Levels { get; set; }
        public Dictionary<string, int> Temps { get; set; }
        public Preset() { Levels = new Dictionary<string, int>(); Temps = new Dictionary<string, int>(); }
    }

    public class Settings
    {
        public bool Auto { get; set; }
        public bool ClosedOnce { get; set; }
        public string LastSlot { get; set; }
        public bool ByAuto { get; set; }     // 選択中のプリセットが時刻で適用されたものか
        public int Active { get; set; }
        public List<Preset> Presets { get; set; }
        public Dictionary<string, MonitorState> Monitors { get; set; }

        public Settings()
        {
            Active = -1;
            LastSlot = "";
            Presets = new List<Preset>();
            Monitors = new Dictionary<string, MonitorState>();
        }

        public static Settings Default()
        {
            Settings s = new Settings();
            s.Presets.Add(new Preset { Name = "昼", Time = "07:00" });
            s.Presets.Add(new Preset { Name = "夜の作業", Time = "19:00" });
            s.Presets.Add(new Preset { Name = "寝る前", Time = "23:30" });
            return s;
        }

        public static Settings Load(string path)
        {
            if (!File.Exists(path)) return Default();
            try
            {
                Settings s = new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(path, Encoding.UTF8));
                if (s == null || s.Presets == null || s.Presets.Count != 3 || s.Monitors == null)
                    throw new InvalidDataException("設定の形式が違います");
                foreach (Preset p in s.Presets)
                {
                    int m;
                    if (p.Temps == null) p.Temps = new Dictionary<string, int>();
                    if (p.Levels == null || !Schedule.TryParse(p.Time, out m))
                        throw new InvalidDataException("プリセットの形式が違います");
                }
                return s;
            }
            catch (Exception)
            {
                // 壊れた設定は捨てずに退避してから初期値で始める
                try { File.Copy(path, path + ".broken", true); } catch (Exception) { }
                return Default();
            }
        }

        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, new JavaScriptSerializer().Serialize(this), new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }
    }

    public static class Schedule
    {
        public static bool TryParse(string text, out int minutes)
        {
            minutes = 0;
            if (text == null) return false;
            string[] p = text.Trim().Replace('\uFF1A', ':').Split(':');
            int h, m;
            if (p.Length != 2 || !int.TryParse(p[0], out h) || !int.TryParse(p[1], out m)) return false;
            if (h < 0 || h > 23 || m < 0 || m > 59) return false;
            minutes = h * 60 + m;
            return true;
        }

        public static string Format(int minutes)
        {
            return (minutes / 60).ToString("00") + ":" + (minutes % 60).ToString("00");
        }

        // いまの時刻が属するプリセットと、その開始日時
        public static int Current(DateTime now, List<Preset> presets, out DateTime start)
        {
            int best = 0;
            start = DateTime.MinValue;
            for (int i = 0; i < presets.Count; i++)
            {
                int min;
                if (!TryParse(presets[i].Time, out min)) continue;
                DateTime t = now.Date.AddMinutes(min);
                if (t > now) t = t.AddDays(-1);
                if (t >= start) { start = t; best = i; }
            }
            return best;
        }
    }

    // 画面・ハードウェアへの出力口
    public interface IOutput
    {
        void SetHardware(MonitorInfo m, int percent);
        void SetVeil(MonitorInfo m, int percent);
        void SetTemp(MonitorInfo m, int kelvin);
    }

    public class Controller
    {
        public readonly Settings S;
        public List<MonitorInfo> Monitors = new List<MonitorInfo>();
        public bool FirstRun;
        private readonly IOutput output;

        public Controller(Settings s, IOutput o) { S = s; output = o; }

        public MonitorState State(MonitorInfo m) { return S.Monitors[m.Key]; }
        public int Min(MonitorInfo m) { return State(m).Protect ? 0 : -Level.MaxVeil; }
        public int Max(MonitorInfo m) { return m.Ddc ? 100 : 0; }
        public bool Controllable(MonitorInfo m) { return Max(m) > Min(m); }

        public void SetMonitors(List<MonitorInfo> found)
        {
            foreach (MonitorInfo m in found)
            {
                MonitorState st;
                if (!S.Monitors.TryGetValue(m.Key, out st))
                {
                    st = new MonitorState { Name = m.Name, Protect = m.IsPenDisplay, DdcSeen = m.Ddc };
                    st.Level = m.Ddc ? m.Brightness : 0;
                    S.Monitors[m.Key] = st;
                    Seed(m, st);
                    FirstRun = true;
                }
                else if (m.Ddc && !st.DdcSeen)
                {
                    // あとからDDC/CIがオンになった。暗幕用の値(0以下)が残っていると真っ暗になるので作り直す
                    st.DdcSeen = true;
                    st.Level = m.Brightness;
                    Seed(m, st);
                }
                else if (!m.Ddc && st.DdcSeen)
                {
                    // 一時的に読めないだけのことが多い(スリープ復帰直後など)。操作可能として扱い続ける
                    m.Ddc = true;
                    m.Brightness = Level.Hardware(st.Level);
                }
                else if (m.Ddc && !(st.Level < 0 && m.Brightness == 0))
                {
                    // 本体のボタンで変えられていたら、実際の値に合わせる
                    st.Level = m.Brightness;
                }
                st.Name = m.Name;
                st.Level = Clamp(m, st.Level);
            }
            Monitors = found;
            foreach (MonitorInfo m in found)
            {
                output.SetVeil(m, Level.Veil(State(m).Level));
                output.SetTemp(m, State(m).Protect ? Warmth.Neutral : State(m).Temp);
            }
        }

        private void Seed(MonitorInfo m, MonitorState st)
        {
            int[] v;
            if (!m.Ddc) v = st.Protect ? new int[] { 0, 0, 0 } : new int[] { 0, -25, -50 };
            else if (st.Protect) v = new int[] { m.Brightness, m.Brightness, m.Brightness / 2 };
            else v = new int[] { m.Brightness, Math.Min(m.Brightness, 25), Math.Min(m.Brightness, 5) };
            for (int i = 0; i < 3; i++) S.Presets[i].Levels[m.Key] = v[i];
        }

        public int Clamp(MonitorInfo m, int level)
        {
            return Math.Max(Min(m), Math.Min(Max(m), level));
        }

        public void SetLevel(MonitorInfo m, int level)
        {
            if (!Controllable(m)) return;
            level = Clamp(m, level);
            State(m).Level = level;
            if (m.Ddc) output.SetHardware(m, Level.Hardware(level));
            output.SetVeil(m, Level.Veil(level));
        }

        public void SetTemp(MonitorInfo m, int kelvin)
        {
            if (State(m).Protect) return; // 「色を守る」モニターの色は絶対に変えない
            State(m).Temp = Warmth.Clamp(kelvin);
            output.SetTemp(m, State(m).Temp);
        }

        public int PresetTemp(int preset, MonitorInfo m)
        {
            int k;
            return S.Presets[preset].Temps.TryGetValue(m.Key, out k) ? Warmth.Clamp(k) : Warmth.Default(preset);
        }

        // auto=true(時刻による切り替え)のときは「色を守る」モニターに一切触らない
        public void Apply(int preset, bool auto)
        {
            S.Active = preset;
            S.ByAuto = auto;
            foreach (MonitorInfo m in Monitors)
            {
                if (auto && State(m).Protect) continue;
                int v;
                if (S.Presets[preset].Levels.TryGetValue(m.Key, out v)) SetLevel(m, v);
                SetTemp(m, PresetTemp(preset, m));
            }
        }

        public void SaveToPreset(int preset)
        {
            foreach (MonitorInfo m in Monitors)
            {
                if (!LeftAlone(m)) S.Presets[preset].Levels[m.Key] = State(m).Level;
                if (!State(m).Protect) S.Presets[preset].Temps[m.Key] = State(m).Temp;
            }
            S.Active = preset;
        }

        // 自動切り替えで意図的に触らず、基準のままにしてあるモニター。変更扱いにも保存対象にもしない
        private bool LeftAlone(MonitorInfo m)
        {
            return S.Active > 0 && S.ByAuto && State(m).Protect && State(m).Level == Reference(m);
        }

        // いまの明るさが選択中のプリセットとずれているか
        public bool Modified()
        {
            if (S.Active < 0) return false;
            foreach (MonitorInfo m in Monitors)
            {
                int v;
                if (!State(m).Protect && State(m).Temp != PresetTemp(S.Active, m)) return true;
                if (Controllable(m) && !LeftAlone(m) && S.Presets[S.Active].Levels.TryGetValue(m.Key, out v)
                    && Clamp(m, v) != State(m).Level) return true;
            }
            return false;
        }

        // 「昼」の値を色の基準とみなす
        public int Reference(MonitorInfo m)
        {
            int v;
            return S.Presets[0].Levels.TryGetValue(m.Key, out v) ? Clamp(m, v) : State(m).Level;
        }

        public List<MonitorInfo> OffReference()
        {
            List<MonitorInfo> r = new List<MonitorInfo>();
            foreach (MonitorInfo m in Monitors)
                if (State(m).Protect && Controllable(m) && State(m).Level != Reference(m)) r.Add(m);
            return r;
        }

        public void RestoreReference()
        {
            foreach (MonitorInfo m in Monitors)
                if (State(m).Protect) SetLevel(m, Reference(m));
        }

        public void SetProtect(MonitorInfo m, bool on)
        {
            State(m).Protect = on;
            State(m).Temp = Warmth.Neutral;
            output.SetTemp(m, Warmth.Neutral);
            if (!m.Ddc) Seed(m, State(m));
            State(m).Level = Clamp(m, State(m).Level);
            if (m.Ddc) output.SetHardware(m, Level.Hardware(State(m).Level));
            output.SetVeil(m, Level.Veil(State(m).Level));
        }

        // 切り替え時刻をまたいでいたら適用する。手動で変えた明るさは次の時刻まで保たれる
        public bool Tick(DateTime now)
        {
            if (!S.Auto || Monitors.Count == 0) return false;
            DateTime start;
            int i = Schedule.Current(now, S.Presets, out start);
            string slot = Slot(start);
            if (slot == S.LastSlot) return false;
            S.LastSlot = slot;
            Apply(i, true);
            return true;
        }

        // 時刻を編集した直後に、いきなり明るさが変わらないようにする
        public void SkipCurrentSlot(DateTime now)
        {
            DateTime start;
            Schedule.Current(now, S.Presets, out start);
            S.LastSlot = Slot(start);
        }

        private static string Slot(DateTime start)
        {
            return start.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
