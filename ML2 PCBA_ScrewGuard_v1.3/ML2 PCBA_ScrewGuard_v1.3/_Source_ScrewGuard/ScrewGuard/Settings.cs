using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace ScrewGuard
{
    /// <summary>
    /// AppSet\ScrewGuard.cfg  (key=value, invariant culture)
    ///   ControlLimit.Enabled=1
    ///   ControlLimit.T0=lowRaw;highRaw      raw driver torque units, empty side = not used
    ///   Report.Enabled=1
    ///   Report.Path=C:\Screwdiver\ScrewReport   (empty = next to the record folder)
    ///   AfterScanGuard.Enabled=1
    /// Torque is stored in raw driver units so a later change of the display unit keeps the limits correct.
    /// </summary>
    internal static class Settings
    {
        private static readonly object Sync = new object();

        public static bool ControlLimitEnabled;
        public static readonly Dictionary<int, int?[]> ControlLimits = new Dictionary<int, int?[]>(); // task -> [low, high] raw
        public static bool ReportEnabled = true;
        public static string ReportPath = "";
        public static bool AfterScanGuard = true;

        public static string FilePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "AppSet", "ScrewGuard.cfg"); }
        }

        public static void Load()
        {
            lock (Sync)
            {
                ControlLimitEnabled = false;
                ControlLimits.Clear();
                ReportEnabled = true;
                ReportPath = "";
                AfterScanGuard = true;
                try
                {
                    if (!File.Exists(FilePath)) return;
                    foreach (string raw in File.ReadAllLines(FilePath, Encoding.UTF8))
                    {
                        string line = raw.Trim();
                        int eq = line.IndexOf('=');
                        if (line.Length == 0 || line.StartsWith("#") || eq < 0) continue;
                        string k = line.Substring(0, eq).Trim();
                        string v = line.Substring(eq + 1).Trim();
                        if (k == "ControlLimit.Enabled") ControlLimitEnabled = v == "1";
                        else if (k == "Report.Enabled") ReportEnabled = v != "0";
                        else if (k == "Report.Path") ReportPath = v;
                        else if (k == "AfterScanGuard.Enabled") AfterScanGuard = v != "0";
                        else if (k.StartsWith("ControlLimit.T"))
                        {
                            int task;
                            if (!int.TryParse(k.Substring("ControlLimit.T".Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out task)) continue;
                            string[] p = v.Split(';');
                            ControlLimits[task] = new[] { ParseInt(p.Length > 0 ? p[0] : ""), ParseInt(p.Length > 1 ? p[1] : "") };
                        }
                    }
                }
                catch (Exception ex)
                {
                    Hooks.Log("ParamGuard: settings load error " + ex.Message);
                }
            }
        }

        public static void Save()
        {
            lock (Sync)
            {
                var sb = new StringBuilder();
                sb.AppendLine("# ScrewGuard settings - edit from the program (Para > Control Limit)");
                sb.AppendLine("ControlLimit.Enabled=" + (ControlLimitEnabled ? "1" : "0"));
                foreach (var kv in ControlLimits.OrderBy(x => x.Key))
                    sb.AppendLine("ControlLimit.T" + kv.Key + "=" + Fmt(kv.Value[0]) + ";" + Fmt(kv.Value[1]));
                sb.AppendLine("Report.Enabled=" + (ReportEnabled ? "1" : "0"));
                sb.AppendLine("Report.Path=" + ReportPath);
                sb.AppendLine("AfterScanGuard.Enabled=" + (AfterScanGuard ? "1" : "0"));
                string dir = Path.GetDirectoryName(FilePath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(tmp, FilePath);
            }
        }

        public static int?[] LimitsFor(int task)
        {
            lock (Sync)
            {
                int?[] v;
                return ControlLimits.TryGetValue(task, out v) ? new[] { v[0], v[1] } : new int?[] { null, null };
            }
        }

        private static int? ParseInt(string s)
        {
            int v;
            return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? (int?)v : null;
        }

        private static string Fmt(int? v)
        {
            return v.HasValue ? v.Value.ToString(CultureInfo.InvariantCulture) : "";
        }
    }
}
