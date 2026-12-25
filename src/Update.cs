// 夜あかり — GitHub Releasesを使ったアップデート。通信するのは、利用者が確認を押したときだけ
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace YoruAkari
{
    public class UpdateInfo
    {
        public Version Version;
        public string Url;
        public string Sha256;
    }

    public static class Updater
    {
        private const string Api = "https://api.github.com/repos/supaman4561/yoru-akari/releases/latest";
        private const string Downloads = "https://github.com/supaman4561/yoru-akari/releases/download/";
        private const string Asset = "YoruAkari.exe";

        // 新しい版があればその情報、なければnull
        public static UpdateInfo Check()
        {
            using (WebClient w = Client())
                return Parse(w.DownloadString(Api), new Version(AppVersion.Current));
        }

        public static UpdateInfo Parse(string json, Version current)
        {
            Dictionary<string, object> r = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
            object tag, assets;
            Version v;
            if (r == null || !r.TryGetValue("tag_name", out tag) || !r.TryGetValue("assets", out assets)
                || !Version.TryParse(((tag as string) ?? "").TrimStart('v'), out v))
                throw new InvalidDataException("リリース情報を読めません");
            if (v <= current) return null;
            foreach (object o in (assets as object[]) ?? new object[0])
            {
                Dictionary<string, object> a = o as Dictionary<string, object>;
                if (a == null || Text(a, "name") != Asset) continue;
                string url = Text(a, "browser_download_url"), digest = Text(a, "digest");
                if (!url.StartsWith(Downloads, StringComparison.Ordinal) || !digest.StartsWith("sha256:", StringComparison.Ordinal))
                    throw new InvalidDataException("配布ファイルの情報が正しくありません");
                return new UpdateInfo { Version = v, Url = url, Sha256 = digest.Substring(7) };
            }
            throw new InvalidDataException("リリースにexeがありません");
        }

        private static string Text(Dictionary<string, object> d, string key)
        {
            object v;
            return d.TryGetValue(key, out v) ? (v as string) ?? "" : "";
        }

        // ダウンロードして照合し、新しいexeを起動する。古い版の終了と入れ替えはInstallerが行う
        public static void Apply(UpdateInfo u)
        {
            byte[] exe;
            using (WebClient w = Client()) exe = w.DownloadData(u.Url);
            if (!Matches(exe, u.Sha256)) throw new InvalidDataException("ダウンロードしたファイルが壊れています");
            string dir = Path.Combine(Path.GetTempPath(), "YoruAkari-update");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, Asset);
            File.WriteAllBytes(path, exe);
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = false });
        }

        public static bool Matches(byte[] data, string sha256)
        {
            using (SHA256 h = SHA256.Create())
                return string.Equals(BitConverter.ToString(h.ComputeHash(data)).Replace("-", ""), sha256, StringComparison.OrdinalIgnoreCase);
        }

        private static WebClient Client()
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
            WebClient w = new WebClient();
            w.Encoding = Encoding.UTF8;
            w.Headers.Add("User-Agent", "YoruAkari/" + AppVersion.Current);
            return w;
        }
    }
}
