using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Windows.Forms;

namespace CapturaJa
{
    public class UpdateChecker
    {
        public const string UpdateUrl = "https://capturaja.diegovansaviscabal.workers.dev/version.json";

        public static void Check(string currentVersion, Action<string, string> onNew)
        {
            try
            {
                using (var wc = new WebClient()) { wc.Headers.Add("Cache-Control", "no-cache"); wc.Headers.Add("User-Agent", "CapturaJa"); }
                using (var wc = new WebClient())
                {
                    wc.Headers.Add("Cache-Control", "no-cache");
                    wc.Headers.Add("User-Agent", "CapturaJa");
                    string json = wc.DownloadString(UpdateUrl);
                    int newCode = ExtractInt(json, "versionCode");
                    if (newCode > ParseVersion(currentVersion))
                    {
                        string url = ExtractString(json, "url");
                        onNew?.Invoke(url, json);
                    }
                }
            }
            catch (Exception ex) { Program.Log("Update check: " + ex.Message); }
        }

        private static int ExtractInt(string json, string key)
        {
            int i = json.IndexOf("\"" + key + "\"");
            if (i < 0) return 0;
            int c = json.IndexOf(':', i);
            if (c < 0) return 0;
            string s = json.Substring(c + 1).TrimStart(' ', '\t');
            int v = 0; int.TryParse(s, out v);
            return v;
        }

        private static string ExtractString(string json, string key)
        {
            int i = json.IndexOf("\"" + key + "\"");
            if (i < 0) return null;
            int c = json.IndexOf(':', i);
            if (c < 0) return null;
            int q = json.IndexOf('"', c);
            int q2 = json.IndexOf('"', q + 1);
            return json.Substring(q + 1, q2 - q - 1);
        }

        private static int ParseVersion(string v)
        {
            var parts = v.Split('.');
            int n = 0;
            for (int i = 0; i < parts.Length; i++) { n = n * 100 + int.Parse(parts[i]); }
            return n;
        }
    }
}
