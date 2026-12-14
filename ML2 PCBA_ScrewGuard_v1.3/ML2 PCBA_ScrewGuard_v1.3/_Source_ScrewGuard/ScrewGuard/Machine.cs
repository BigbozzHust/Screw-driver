using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ScrewBll;
using ScrewModel;

namespace ScrewGuard
{
    /// <summary>Read-only access to ScrewUI data (task parameters, units, FormMain private fields).</summary>
    internal static class Machine
    {
        private const BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        public static object Main;   // ScrewUI.FormMain

        // Parameter numbers (No column in Para > Tighten)
        public const int PTarget = 2, PFloatLaps = 7, PLoosenLaps = 8, PDevUpper = 20, PDevLower = 21;

        public static string Units
        {
            get { try { return GlobalData.IniStatusData.SystemData.Units ?? ""; } catch { return ""; } }
        }

        /// <summary>Raw driver torque -> value shown in the program (same conversion as ScrewUI).</summary>
        public static double TorqueToShow(int raw)
        {
            try
            {
                var m = Main.GetType().GetMethod("TorqueValToShow", Inst);
                if (m != null && raw >= short.MinValue && raw <= short.MaxValue)
                    return (double)m.Invoke(Main, new object[] { (short)raw });
            }
            catch { }
            return raw * Factor();
        }

        /// <summary>Display value per raw unit (conversion is linear).</summary>
        public static double Factor()
        {
            try
            {
                var m = Main.GetType().GetMethod("TorqueValToShow", Inst);
                if (m != null)
                {
                    double f = (double)m.Invoke(Main, new object[] { (short)1000 }) / 1000.0;
                    if (f > 0) return f;
                }
            }
            catch { }
            return 1.0;
        }

        public static int ShowToRaw(double shown)
        {
            return (int)Math.Round(shown / Factor());
        }

        public static int TaskCount
        {
            get { try { return GlobalData.IniStatusData.ScrewDataList.Count; } catch { return 0; } }
        }

        public static int? Param(int task, int no)
        {
            try
            {
                var list = GlobalData.IniStatusData.ScrewDataList;
                if (task < 0 || task >= list.Count) return null;
                DataMode d = list[task].TightenModel.Tighten.FirstOrDefault(x => x.Index == no);
                return d == null ? (int?)null : d.Value;
            }
            catch { return null; }
        }

        /// <summary>Spec torque limits (raw): target - lower deviation .. target + upper deviation.</summary>
        public static bool SpecTorque(int task, out int low, out int high)
        {
            low = high = 0;
            int? t = Param(task, PTarget), up = Param(task, PDevUpper), lo = Param(task, PDevLower);
            if (!t.HasValue || !up.HasValue || !lo.HasValue) return false;
            low = t.Value - lo.Value;
            high = t.Value + up.Value;
            return true;
        }

        /// <summary>Spec laps limits in 0.01 r, same rule as the MES upload of ScrewUI.</summary>
        public static bool SpecLaps(int task, out int low, out int high)
        {
            low = high = 0;
            try
            {
                var list = GlobalData.IniStatusData.ScrewDataList;
                if (task < 0 || task >= list.Count) return false;
                int total = list[task].TightenModel.TightenStep.Sum(s => (int)s.Turns);
                int? fl = Param(task, PFloatLaps), sl = Param(task, PLoosenLaps);
                if (!fl.HasValue || !sl.HasValue) return false;
                low = total - fl.Value;
                high = total + sl.Value;
                return true;
            }
            catch { return false; }
        }

        public static T Field<T>(string name) where T : class
        {
            try
            {
                var f = Main.GetType().GetField(name, Inst);
                return f == null ? null : f.GetValue(Main) as T;
            }
            catch { return null; }
        }

        public static int IntField(string name)
        {
            try
            {
                var f = Main.GetType().GetField(name, Inst);
                return f == null ? 0 : Convert.ToInt32(f.GetValue(Main));
            }
            catch { return 0; }
        }

        public static string AlarmText(int code)
        {
            if (code <= 0) return "";
            bool cn = false;
            try { cn = GlobalData.IniStatusData.SystemData.Language == 0; } catch { }
            var list = Field<List<string[]>>(cn ? "AlarmStringList" : "AlarmStringListEN");
            if (list != null && code < list.Count && list[code].Length > 1) return list[code][1];
            return "Alarm " + code;
        }
    }
}
