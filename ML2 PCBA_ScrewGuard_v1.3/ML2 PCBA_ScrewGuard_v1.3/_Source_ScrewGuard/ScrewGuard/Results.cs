using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using ScrewBll;
using ScrewModel;
using ScrewMotion;

namespace ScrewGuard
{
    internal sealed class ScrewRecord
    {
        public int No;
        public int Task;
        public int? PlannedTask; // task set for this screw in the Product page
        public int LapsRaw;      // 0.01 r
        public int TorqueRaw;    // driver units
        public int TimeMs;
        public string Result;    // OK / NG / UN
        public string Alarm;
        public string Image;     // file name inside the product folder
        public string Data;
        public string ClWarning = "";
        public int? ClLow, ClHigh;
        public DateTime At;
    }

    /// <summary>
    /// Called from the patched program:
    ///   FormMain.DataGridViewAddTable (once per tightened screw) -> OnScrewResult
    ///   FormMain.UploadResult(result) (end of product, MES on or off) -> OnProductResult
    /// Writes a report folder per product: chart (image + data) for every screw and report.csv with all
    /// values, limits and P/F - the same data that goes to MES, but always, even when Upload is off.
    /// </summary>
    public static class Results
    {
        private static readonly object Sync = new object();
        private static readonly List<ScrewRecord> Records = new List<ScrewRecord>();
        private static string _folder;
        private static string _sn = "";
        private static string _product = "";
        private static DateTime _start;
        private static string _lastWave = "";
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static string ReportRoot
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(Settings.ReportPath)) return Settings.ReportPath.Trim();
                string data = "";
                try { data = GlobalData.IniStatusData.SystemData.DataPath ?? ""; } catch { }
                string parent = null;
                try { parent = Path.GetDirectoryName(data.TrimEnd('\\', '/')); } catch { }
                if (string.IsNullOrEmpty(parent)) parent = AppDomain.CurrentDomain.BaseDirectory;
                return Path.Combine(parent, "ScrewReport");
            }
        }

        // ------------------------------------------------------------ per screw
        public static void OnScrewResult(Form main)
        {
            try
            {
                Machine.Main = main;
                var rec = new ScrewRecord
                {
                    Task = ReadData.GetParamater(ReadEnum.TaskNum),
                    LapsRaw = ReadData.GetParamater(ReadEnum.TotalTurnNum),
                    TorqueRaw = ReadData.GetParamater(ReadEnum.FarceValue),
                    TimeMs = ReadData.GetParamater(ReadEnum.TightenTime),
                    At = DateTime.Now
                };
                int res = ReadData.GetParamater(ReadEnum.TightenResult);
                rec.Result = res == 19114 ? "NG" : (res == 19387 ? "OK" : "UN");
                rec.Alarm = Machine.AlarmText(ReadData.GetParamater(ReadEnum.Alarm));

                CheckControlLimit(main, rec);

                var worker = Machine.Field<BackgroundWorker>("ThreadProcess");
                bool inProduct = worker != null && worker.IsBusy;
                if (inProduct)
                {
                    // which task should this screw have used? (Product page) -> tells software vs driver problems apart
                    int cpNow = Machine.IntField("countProcess");
                    var prod = Machine.Field<ProductList>("currentProduct");
                    if (prod != null && cpNow >= 0 && cpNow < prod.PointList.Count)
                    {
                        rec.PlannedTask = prod.PointList[cpNow].TaskNumber;
                        if (rec.PlannedTask.Value != rec.Task)
                            Hooks.Log("TaskCheck: screw " + (cpNow + 1) + " planned task " + rec.PlannedTask.Value +
                                      " but driver reports task " + rec.Task + " (product " + prod.Name + ")");
                    }
                }
                if (!inProduct || !Settings.ReportEnabled) return;   // single shots outside a product: record only in the original CSV

                lock (Sync)
                {
                    int cp = Machine.IntField("countProcess");
                    string sn = Machine.Field<string>("codeSN") ?? "";
                    if (Records.Count > 0 && ((cp == 0 && Records.Any(r => r.No > 1)) || sn != _sn))
                        WriteReport("INCOMPLETE");                     // previous product never finished
                    if (Records.Count == 0) StartProduct();
                    rec.No = cp + 1;
                    int attempt = Records.Count(r => r.No == rec.No) + 1;
                    string baseName = "Screw" + rec.No.ToString("00") + (attempt > 1 ? "_try" + attempt : "");
                    ExportChart(baseName, rec);
                    Records.Add(rec);
                }
            }
            catch (Exception ex)
            {
                Hooks.Log("ParamGuard: result hook error " + ex.Message);
            }
        }

        // ------------------------------------------------------------ end of product
        public static void OnProductResult(Form main, bool pass)
        {
            try
            {
                Machine.Main = main;
                lock (Sync)
                {
                    if (Records.Count > 0) WriteReport(pass ? "PASS" : "FAIL");
                }
            }
            catch (Exception ex)
            {
                Hooks.Log("ParamGuard: report error " + ex.Message);
            }
        }

        private static void StartProduct()
        {
            _start = DateTime.Now;
            _sn = Machine.Field<string>("codeSN") ?? "";
            var p = Machine.Field<ProductList>("currentProduct");
            _product = p != null ? p.Name ?? "" : "";
            string name = Safe(string.IsNullOrWhiteSpace(_sn) ? "NoSN" : _sn) + "_" + _start.ToString("HHmmss");
            _folder = Path.Combine(ReportRoot, _start.ToString("yyyy-MM-dd"), name);
            Directory.CreateDirectory(_folder);
        }

        private static void ExportChart(string baseName, ScrewRecord rec)
        {
            // wavePath is only updated when "Wave File"/"Wave image" is ticked; never reuse an old one
            string wave = Machine.Field<string>("wavePath") ?? "";
            if (wave == _lastWave) wave = "";
            else _lastWave = wave;
            // image
            try
            {
                string dst = Path.Combine(_folder, baseName + ".jpg");
                if (wave != "" && File.Exists(wave + ".jpg"))
                    File.Copy(wave + ".jpg", dst, true);
                else
                {
                    object zg = Machine.Field<object>("zedGraphControl2");
                    var gi = zg == null ? null : zg.GetType().GetMethod("GetImage", Type.EmptyTypes);
                    using (var img = gi == null ? null : gi.Invoke(zg, null) as Image)
                        if (img != null) img.Save(dst, ImageFormat.Jpeg);
                }
                if (File.Exists(dst)) rec.Image = Path.GetFileName(dst);
            }
            catch (Exception ex) { Hooks.Log("ParamGuard: chart image export error " + ex.Message); }
            // data
            try
            {
                string dst = Path.Combine(_folder, baseName + ".csv");
                if (wave != "" && File.Exists(wave + ".csv"))
                    File.Copy(wave + ".csv", dst, true);
                else
                {
                    var ch1 = Machine.Field<List<short>>("channel1Copy") ?? new List<short>();
                    var ch2 = Machine.Field<List<short>>("channel2Copy") ?? new List<short>();
                    var sb = new StringBuilder("Index,CHN1,CHN2\r\n");
                    int n = Math.Max(ch1.Count, ch2.Count);
                    for (int i = 0; i < n; i++)
                        sb.Append(i).Append(',').Append(i < ch1.Count ? ch1[i].ToString(Inv) : "")
                          .Append(',').Append(i < ch2.Count ? ch2[i].ToString(Inv) : "").Append("\r\n");
                    File.WriteAllText(dst, sb.ToString(), new UTF8Encoding(true));
                }
                if (File.Exists(dst)) rec.Data = Path.GetFileName(dst);
            }
            catch (Exception ex) { Hooks.Log("ParamGuard: chart data export error " + ex.Message); }
        }

        private static void WriteReport(string result)
        {
            try
            {
                if (_folder == null) return;
                string unit = Machine.Units;
                bool mes = false;
                try { mes = GlobalData.IniStatusData.SystemData.MesEnable; } catch { }
                var sb = new StringBuilder();
                sb.AppendLine("SN," + Csv(_sn));
                sb.AppendLine("Product," + Csv(_product));
                sb.AppendLine("Result," + result);
                sb.AppendLine("Start," + _start.ToString("yyyy-MM-dd HH:mm:ss"));
                sb.AppendLine("End," + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                sb.AppendLine("User," + Csv(Hooks.CurrentUserName()));
                sb.AppendLine("MES upload," + (mes ? "ON" : "OFF"));
                sb.AppendLine("Torque unit," + Csv(unit));
                sb.AppendLine();
                sb.AppendLine("No,Task,Planned task,Time,Laps[r],Laps Lo,Laps Up,Laps P/F,Torque[" + unit + "],Torque Lo,Torque Up,Torque P/F," +
                              "CL Lo,CL Up,CL warning,Tighten time[ms],Result,Alarm,Chart image,Chart data");
                foreach (var r in Records)
                {
                    int lLo, lHi, tLo, tHi;
                    bool hasL = Machine.SpecLaps(r.Task, out lLo, out lHi);
                    bool hasT = Machine.SpecTorque(r.Task, out tLo, out tHi);
                    string lapsPf = r.Result == "OK" ? "P" : (hasL && r.LapsRaw >= lLo && r.LapsRaw <= lHi ? "P" : "F");
                    string torquePf = r.Result == "OK" ? "P" : (hasT && r.TorqueRaw >= tLo && r.TorqueRaw <= tHi ? "P" : "F");
                    sb.Append(r.No).Append(',').Append(r.Task).Append(',').Append(r.PlannedTask.HasValue ? r.PlannedTask.Value.ToString() : "").Append(',').Append(r.At.ToString("HH:mm:ss.fff")).Append(',')
                      .Append(Laps(r.LapsRaw)).Append(',').Append(hasL ? Laps(lLo) : "").Append(',').Append(hasL ? Laps(lHi) : "").Append(',').Append(lapsPf).Append(',')
                      .Append(Tq(r.TorqueRaw)).Append(',').Append(hasT ? Tq(tLo) : "").Append(',').Append(hasT ? Tq(tHi) : "").Append(',').Append(torquePf).Append(',')
                      .Append(r.ClLow.HasValue ? Tq(r.ClLow.Value) : "").Append(',').Append(r.ClHigh.HasValue ? Tq(r.ClHigh.Value) : "").Append(',').Append(Csv(r.ClWarning)).Append(',')
                      .Append(r.TimeMs).Append(',').Append(r.Result).Append(',').Append(Csv(r.Alarm)).Append(',')
                      .Append(Csv(r.Image ?? "")).Append(',').Append(Csv(r.Data ?? "")).Append("\r\n");
                }
                File.WriteAllText(Path.Combine(_folder, "report.csv"), sb.ToString(), new UTF8Encoding(true));
                Hooks.Log("ParamGuard: report " + result + " " + _folder);
            }
            finally
            {
                Records.Clear();
                _folder = null;
            }
        }

        // ------------------------------------------------------------ control limit
        private static void CheckControlLimit(Form main, ScrewRecord rec)
        {
            if (!Settings.ControlLimitEnabled) return;
            int?[] cl = Settings.LimitsFor(rec.Task);
            rec.ClLow = cl[0];
            rec.ClHigh = cl[1];
            if (rec.Result != "OK") return;   // NG is already handled by the program (NG lock); CL is a pre-warning for OK screws
            string side = null;
            if (cl[1].HasValue && rec.TorqueRaw > cl[1].Value) side = "UPPER";
            else if (cl[0].HasValue && rec.TorqueRaw < cl[0].Value) side = "LOWER";
            if (side == null) return;

            rec.ClWarning = "Over CL " + side.ToLowerInvariant();
            string unit = Machine.Units;
            int sLo, sHi;
            bool spec = Machine.SpecTorque(rec.Task, out sLo, out sHi);
            string sn = Machine.Field<string>("codeSN") ?? "";
            int cp = Machine.IntField("countProcess");
            string msg = string.Format(Inv, "{0:HH:mm:ss}  SN {1}  Screw {2}  Task {3}:  torque {4} {5}  >  Control Limit {6} = {7}{8}",
                rec.At, sn == "" ? "-" : sn, cp + 1, rec.Task, Tq(rec.TorqueRaw), unit,
                side == "UPPER" ? "Upper" : "Lower", Tq(side == "UPPER" ? cl[1].Value : cl[0].Value),
                spec ? "   (spec " + Tq(sLo) + " ~ " + Tq(sHi) + ")" : "");
            if (side == "LOWER") msg = msg.Replace(">  Control", "<  Control");
            Hooks.Log("ControlLimit: " + msg);
            try { main.BeginInvoke((Action)(() => ControlLimitAlarm.Add(main, msg))); } catch { }
        }

        // ------------------------------------------------------------ helpers
        internal static string Tq(int raw)
        {
            return Machine.TorqueToShow(raw).ToString("0.###", Inv);
        }

        private static string Laps(int raw)
        {
            return (raw * 0.01).ToString("0.00", Inv);
        }

        private static string Csv(string s)
        {
            if (s == null) return "";
            return s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        }

        private static string Safe(string s)
        {
            var bad = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder();
            foreach (char c in s.Trim()) sb.Append(bad.Contains(c) || c == ',' ? '-' : c);
            string r = sb.ToString();
            return r.Length > 80 ? r.Substring(0, 80) : r;
        }
    }
}
