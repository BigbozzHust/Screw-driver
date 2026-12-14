using System;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using ScrewBll;
using ScrewModel;
using ScrewMotion;

namespace ScrewGuard
{
    /// <summary>
    /// Launcher mode: the vendor ScrewUI.exe is NOT modified. ScrewUI_Guard.exe loads it, runs its Main, and when
    /// FormMain is up this class re-wires FormMain's own event handlers so that the protected actions go through
    /// ScrewGuard first. Nothing in the vendor files is changed.
    /// </summary>
    public static class Launch
    {
        private const BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static bool _wired;

        /// <summary>Call before running ScrewUI's Main (must not create any window).</summary>
        public static void Install()
        {
            Application.Idle += OnIdle;
        }

        private static void OnIdle(object sender, EventArgs e)
        {
            if (_wired) return;
            Form main = Application.OpenForms.Cast<Form>().FirstOrDefault(f => f.GetType().FullName == "ScrewUI.FormMain");
            if (main == null || !main.IsHandleCreated) return;
            _wired = true;
            Application.Idle -= OnIdle;
            Wire(main);
        }

        internal static void Wire(Form main)
        {
            Hooks.Attach(main);   // auto logout, grid edit password, Control Limit button, After-scan guard

            // protected actions: replace the original handler by "password first, then original"
            Guard(main, "button2", "button2_Click", "DownLoad");
            Guard(main, "ButtonWriteCard", "ButtonWriteCard_Click", "SaveFlash");
            Guard(main, "ButtonRecovery", "toolStripButton2_Click", "Recovery");
            Guard(main, "ButtonOpenPro", "toolStripButton4_Click", "ImportPro");
            Guard(main, "button24", "button24_Click", "ImportProduct");
            Guard(main, "MenuItemAddTask", "MenuItemAddTask_Click", "AddTask");
            Guard(main, "MenuItemDelateTask", "MenuItemDelateTask_Click", "DeleteTask");

            // Develop window: open it ourselves so the "Parameter password..." button can be added
            Replace(main, "MenuItemDeveloper", "MenuItemDeveloper_Click", (s, e) => OpenFactory(main));

            // per-screw result (row added to the result table) and end of product
            var grid = Field<DataGridView>(main, "dataGridViewMachinePrm");
            if (grid != null) grid.RowsAdded += (s, e) => Results.OnScrewResult(main);
            else Hooks.Log("ParamGuard: result table not found - report/Control Limit disabled");
            var worker = Field<BackgroundWorker>(main, "ThreadProcess");
            if (worker != null) worker.RunWorkerCompleted += (s, e) => Results.OnProductResult(main, ProductPassed(main));

            // scanned code that matches no product must not start a cycle (ScrewUI bug)
            WrapScan(main);

            // Product page: add screws with the selected task, drag & drop screws
            ProductEditor.Attach(main);
            Hooks.Log("ParamGuard: launcher mode (vendor ScrewUI.exe unmodified)");
        }

        // ------------------------------------------------------------ handlers
        private static void Guard(Form main, string field, string handler, string action)
        {
            Replace(main, field, handler, null, action);
        }

        private static void Replace(Form main, string field, string handler, EventHandler replacement, string action = null)
        {
            try
            {
                object item = Field<object>(main, field);
                MethodInfo mi = main.GetType().GetMethod(handler, Inst, null, new[] { typeof(object), typeof(EventArgs) }, null);
                if (item == null || mi == null) { Hooks.Log("ParamGuard: cannot guard " + field + " (not found)"); return; }
                var orig = (EventHandler)Delegate.CreateDelegate(typeof(EventHandler), main, mi);
                EventHandler wrapper = replacement ?? ((s, e) => { if (Hooks.Allow(main, action)) orig(s, e); });
                EventInfo click = item.GetType().GetEvent("Click");
                click.RemoveEventHandler(item, orig);
                click.AddEventHandler(item, wrapper);
                if (StillAttached(item, orig))
                {
                    // could not take the original off: disable the action rather than leave it unprotected
                    Hooks.Log("ParamGuard: ERROR original handler of " + field + " still attached");
                    click.RemoveEventHandler(item, wrapper);
                    var ctl = item as Control; var tsi = item as ToolStripItem;
                    if (ctl != null) ctl.Visible = false;
                    if (tsi != null) tsi.Visible = false;
                }
            }
            catch (Exception ex)
            {
                Hooks.Log("ParamGuard: guard " + field + " error " + ex.Message);
            }
        }

        /// <summary>Checks the component's event list (both .NET Framework and Mono key names).</summary>
        internal static bool StillAttached(object component, Delegate d)
        {
            try
            {
                var events = typeof(Component).GetProperty("Events", Inst).GetValue(component, null) as EventHandlerList;
                if (events == null) return false;
                for (Type t = component.GetType(); t != null; t = t.BaseType)
                {
                    foreach (string keyName in new[] { "EventClick", "ClickEvent" })
                    {
                        FieldInfo kf = t.GetField(keyName, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
                        if (kf == null) continue;
                        Delegate cur = events[kf.GetValue(null)];
                        return cur != null && cur.GetInvocationList().Any(x => x.Equals(d));
                    }
                }
            }
            catch { }
            return false;
        }

        private static void OpenFactory(Form main)
        {
            try
            {
                Type ft = main.GetType().Assembly.GetType("ScrewUI.FormFactory");
                using (var f = (Form)Activator.CreateInstance(ft))
                {
                    f.Owner = main;
                    Hooks.AttachFactory(f);
                    f.ShowDialog();
                }
            }
            catch (Exception ex)
            {
                Hooks.Log("ParamGuard: Develop window error " + ex.Message);
                MessageBox.Show(main, ex.Message);
            }
        }

        // ------------------------------------------------------------ product result
        private static bool ProductPassed(Form main)
        {
            var p = Field<ProductList>(main, "currentProduct");
            if (p == null) return false;
            bool result = false;
            foreach (var pt in p.PointList)
            {
                if (pt.Skip) continue;
                if (pt.State != 2) return false;   // same rule as ScrewUI
                result = true;
            }
            return result;
        }

        // ------------------------------------------------------------ scan
        private static void WrapScan(Form main)
        {
            try
            {
                EventInfo ev = typeof(ScanString).GetEvent("ValueChanged");
                MethodInfo mi = main.GetType().GetMethod("ScanString_ValueChanged", Inst);
                if (ev == null || mi == null) { Hooks.Log("ParamGuard: scan hook not found"); return; }
                var orig = (ValueChangedEventHandler)Delegate.CreateDelegate(typeof(ValueChangedEventHandler), main, mi);
                ValueChangedEventHandler wrapper = (s, e) =>
                {
                    bool block = false;
                    try { main.Invoke((Action)(() => block = UnknownProduct(main))); } catch { }
                    if (!block) { orig(s, e); return; }
                    main.BeginInvoke((Action)(() =>
                    {
                        var tb = Field<TextBox>(main, "textBox3");
                        if (tb != null) { tb.Text = ""; tb.Focus(); }
                        bool cn = GlobalData.IniStatusData.SystemData.Language == 0;
                        MessageBox.Show(main, cn ? "当前编码产品没有存档，请手动添加后再扫码" : "No product please new");
                    }));
                };
                ev.RemoveEventHandler(null, orig);
                ev.AddEventHandler(null, wrapper);
            }
            catch (Exception ex)
            {
                Hooks.Log("ParamGuard: scan hook error " + ex.Message);
            }
        }

        /// <summary>
        /// True when ScrewUI would reach "No product please new" and then (bug) still start with the previous product:
        /// logged in, on Home, idle, recipe-by-serial-number on, and the scanned code matches no product.
        /// </summary>
        internal static bool UnknownProduct(Form main)
        {
            var sd = GlobalData.IniStatusData;
            if (sd.CurrentUser == null || !sd.SystemData.ScanSelectTask) return false;
            var tabs = Field<TabControl>(main, "tabControl1");
            if (tabs == null || tabs.SelectedIndex != 0) return false;
            var worker = Field<BackgroundWorker>(main, "ThreadProcess");
            if (worker == null || worker.IsBusy) return false;
            if (sd.SystemData.MesEnable && string.IsNullOrEmpty(sd.SystemData.Token)) return false;   // ScrewUI asks for MES login first
            string code = (ScanString.CurrTestStatus ?? "").ToUpper();
            var list = GlobalData.productDataList == null ? null : GlobalData.productDataList.ProductData;
            if (list == null) return false;
            bool match = list.Any(u => code.Contains((u.DiscernCode ?? "").ToUpper()));
            if (!match) Hooks.Log("ParamGuard: scanned code matches no product -> not started: " + code);
            return !match;
        }

        private static T Field<T>(object o, string name) where T : class
        {
            var f = o.GetType().GetField(name, Inst);
            return f == null ? null : f.GetValue(o) as T;
        }
    }
}
