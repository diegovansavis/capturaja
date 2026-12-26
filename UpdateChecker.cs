using System;
using System.Net;

namespace CapturaJa
{
    public class UpdateChecker
    {
        public const string UpdateUrl = "https://capturaja.diegovansaviscabal.workers.dev/version.json";

        public static void Check(int currentVersionCode, Action<string, string, int> onNew)
        {
            try
            {
                using (var wc = new WebClient())
                {
                    wc.Headers.Add("Cache-Control", "no-cache");
                    wc.Headers.Add("User-Agent", "CapturaJa");
                    string json = wc.DownloadString(UpdateUrl);
                    int newCode = ExtractInt(json, "versionCode");
                    if (newCode > currentVersionCode)
                    {
                        string url = ExtractString(json, "url");
                        string name = ExtractString(json, "versionName");
                        onNew?.Invoke(url, name, newCode);
                    }
                }
            }
            catch (Exception ex)
            {
                Program.Log("Update check: " + ex.Message);
            }
        }

        private static int ExtractInt(string json, string key)
        {
            int i = json.IndexOf("\"" + key + "\"");
            if (i < 0) return 0;
            int c = json.IndexOf(':', i);
            if (c < 0) return 0;
            int p = c + 1;
            while (p < json.Length && (json[p] == ' ' || json[p] == '\t'))
                p++;
            int end = p;
            while (end < json.Length && char.IsDigit(json[end]))
                end++;
            string s = json.Substring(p, end - p);
            int v = 0;
            int.TryParse(s, out v);
            return v;
        }

        private static string ExtractString(string json, string key)
        {
            int i = json.IndexOf("\"" + key + "\"");
            if (i < 0) return null;
            int c = json.IndexOf(':', i);
            if (c < 0) return null;
            int q = json.IndexOf('"', c);
            if (q < 0) return null;
            int q2 = json.IndexOf('"', q + 1);
            if (q2 < 0) return null;
            return json.Substring(q + 1, q2 - q - 1);
        }

        private static int ParseVersion(string v)
        {
            var parts = v.Split('.');
            int n = 0;
            for (int i = 0; i < parts.Length; i++)
            {
                int x;
                if (!int.TryParse(parts[i], out x)) x = 0;
                n = n * 100 + x;
            }
            return n;
        }
    }
}