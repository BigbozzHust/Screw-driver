using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ScrewBll;
using ScrewCommon;
using ScrewModel;

namespace ScrewGuard
{
    /// <summary>
    /// Entry points called from the patched ScrewUI.exe:
    ///   FormMain_Load        -> Hooks.Attach(this)
    ///   guarded handlers     -> if (!Hooks.Allow(this, "Action")) return;
    ///   FormFactory .ctor    -> Hooks.AttachFactory(this)
    /// </summary>
    public static class Hooks
    {
        // ---- settings ----
        private const int IdleLogoutSeconds = 300;   // 5 minutes without mouse/keyboard
        private const int TabHome = 0;
        private const int TabPara = 2;

        private static Form _main;
        private static TabControl _tabs;
        private static Timer _timer;
        private static int _lastTab = -1;
        private static bool _visitedPara;
        private static bool _busy;              // re-entrancy guard
        private static bool _sessionOk;          // parameter password accepted
        private static UserData _sessionUser;    // user who unlocked the session
        private static UserData _lastUser;
        private static string _pendingLogout;    // logout requested while a run was in progress
        private static int _tickCount;
        private static bool _guardReading;
        private static int _guardHits;
        private static DateTime _guardLastLog = DateTime.MinValue;
        private const ushort RegDriverEnable = 3927;   // 1 = driver may start, 0 = blocked (written by ScrewUI)

        // ================================================================ After scan guard
        /// <summary>
        /// "Driver enable = After scan": the driver must be blocked whenever no product cycle is running.
        /// Every 3 s, while idle, read the enable register; if the driver is enabled, block it again and log it.
        /// The read runs in the background; the decision and the write run on the UI thread, where a new
        /// cycle is started, so a cycle that starts in between is never blocked.
        /// </summary>
        private static void AfterScanGuard()
        {
            try
            {
                var sd = GlobalData.IniStatusData.SystemData;
                if (!Settings.AfterScanGuard || sd.EnableModel != 1 || !sd.EnableScan || _guardReading) return;
                if (!ScrewMotion.CardNet.NetSucceed || ProcessRunning()) return;
                _guardReading = true;
                System.Threading.Tasks.Task.Run(() =>
                {
                    short v = 0;
                    try { v = ScrewMotion.SendToSlave.GetAddressValue(RegDriverEnable); } catch { }
                    try
                    {
                        _main.BeginInvoke((Action)(() =>
                        {
                            _guardReading = false;
                            try
                            {
                                if (v == 0) return;
                                if (GlobalData.IniStatusData.SystemData.EnableModel != 1 || ProcessRunning()) return;
                                ScrewMotion.SendToSlave.SetBaseValue(new ScrewMotion.BaseData(RegDriverEnable, new short[] { 0 }));
                                _guardHits++;
                                if ((DateTime.Now - _guardLastLog).TotalSeconds >= 60)
                                {
                                    Log("AfterScan: driver was ENABLED while no product was running (reg 3927=" + v + ") -> blocked" +
                                        (_guardHits > 1 ? " [" + _guardHits + " times since last log]" : ""));
                                    _guardLastLog = DateTime.Now;
                                    _guardHits = 0;
                                }
                            }
                            catch (Exception ex) { Log("AfterScan: guard error " + ex.Message); }
                        }));
                    }
                    catch { _guardReading = false; }
                });
            }
            catch (Exception ex)
            {
                _guardReading = false;
                Log("AfterScan: guard error " + ex.Message);
            }
        }

        // ================================================================ Para toolbar
        private static void AddControlLimitButton(Form main)
        {
            var bar = GetField<ToolStrip>(main, "toolStripMain");
            if (bar == null) return;
            var btn = new ToolStripButton(T.S("Control Limit", "控制限")) { Name = "ButtonControlLimit" };
            btn.Click += (s, e) =>
            {
                using (var f = new ControlLimitForm()) f.ShowDialog(main);
            };
            var export = GetField<ToolStripItem>(main, "ButtonSaveAsPro");
            int idx = export != null ? bar.Items.IndexOf(export) : -1;
            if (idx >= 0) bar.Items.Insert(idx + 1, btn); else bar.Items.Add(btn);
        }

        private const BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        // ================================================================ attach
        public static void Attach(Form main)
        {
            try
            {
                if (_main != null) return;
                _main = main;
                _tabs = GetField<TabControl>(main, "tabControl1");
                if (_tabs != null)
                {
                    _lastTab = _tabs.SelectedIndex;
                    _tabs.SelectedIndexChanged += OnTabChanged;
                }
                foreach (string g in new[] { "dataGridView1", "dataGridView2", "dataGridView3", "dataGridView4",
                                             "dataGridView5", "dataGridView6", "dataGridView7" })
                {
                    var grid = GetField<DataGridView>(main, g);
                    if (grid != null) grid.CellBeginEdit += OnCellBeginEdit;
                }
                Machine.Main = main;
                Settings.Load();
                AddControlLimitButton(main);
                _timer = new Timer { Interval = 1000 };
                _timer.Tick += OnTick;
                _timer.Start();
                main.FormClosed += (s, e) => _timer.Stop();
                Log("ParamGuard: started v" + typeof(Hooks).Assembly.GetName().Version);
            }
            catch (Exception ex)
            {
                Log("ParamGuard: attach error " + ex.Message);
            }
        }

        // ================================================================ guard
        /// <summary>Returns false when the action must be cancelled.</summary>
        public static bool Allow(Form owner, string action)
        {
            try
            {
                UserData u = CurrentUser();
                // Do not prompt where the original program would do nothing anyway
                int type = UserType(u);
                if ((action == "AddTask" || action == "DeleteTask") && type < 3) return true;
                if (action == "Recovery" && type < 2) return true;

                if (_sessionOk && ReferenceEquals(_sessionUser, u)) return true;

                if (!PasswordPrompt.Ask(owner))
                {
                    Log("ParamGuard: " + action + " cancelled (no password) - user " + CurrentUserName());
                    return false;
                }
                _sessionOk = true;
                _sessionUser = u;
                Log("ParamGuard: unlocked for " + action + " - user " + CurrentUserName());
                return true;
            }
            catch (Exception ex)
            {
                Log("ParamGuard: allow error " + ex.Message);
                return false;   // fail closed
            }
        }

        private static void OnCellBeginEdit(object sender, DataGridViewCellCancelEventArgs e)
        {
            if (!Allow(_main, "EditParam")) e.Cancel = true;
        }

        public static void ClearSession()
        {
            _sessionOk = false;
            _sessionUser = null;
        }

        // ================================================================ auto logout
        private static void OnTabChanged(object sender, EventArgs e)
        {
            if (_busy || _tabs == null) return;
            int now = _tabs.SelectedIndex;
            if (_lastTab == TabPara && now != TabPara) ClearSession();   // password valid only while on Para
            if (now == TabPara) _visitedPara = true;
            _lastTab = now;
            if (now == TabHome && _visitedPara)
            {
                _visitedPara = false;
                _pendingLogout = "left Para page";
                // let the menu click finish before switching user
                _main.BeginInvoke((Action)(() => LogoutToOperator(_pendingLogout)));
            }
        }

        private static void OnTick(object sender, EventArgs e)
        {
            if (_busy) return;
            try
            {
                UserData u = CurrentUser();
                if (!ReferenceEquals(u, _lastUser))
                {
                    _lastUser = u;
                    _visitedPara = _tabs != null && _tabs.SelectedIndex == TabPara;
                    ClearSession();
                }
                if (IdleSeconds() >= IdleLogoutSeconds)
                {
                    ClearSession();
                    LogoutToOperator("idle " + IdleLogoutSeconds / 60 + " min");
                }
                else if (_pendingLogout != null)
                {
                    LogoutToOperator(_pendingLogout);   // deferred because a run was in progress
                }
                if (++_tickCount % 3 == 0) AfterScanGuard();
            }
            catch (Exception ex)
            {
                Log("ParamGuard: timer error " + ex.Message);
            }
        }

        private static void LogoutToOperator(string reason)
        {
            if (_busy || _main == null || _main.IsDisposed || reason == null) return;
            UserData u = CurrentUser();
            if (u == null || u.Type == "0")                // nobody / already Operator
            {
                _pendingLogout = null;
                return;
            }
            if (ProcessRunning()) return;                  // keep pending, retry on next tick; never during a run
            _pendingLogout = null;

            _busy = true;
            try
            {
                string who = u.Name;
                CloseOtherForms();
                Invoke(_main, "UserMgrIntialize");         // original Quit: logs quit, clears user, goes Home

                var list = GlobalData.IniStatusData.UserList;
                UserData op = list.FirstOrDefault(x => x.Name == "Operator" && x.Type == "0")
                              ?? list.FirstOrDefault(x => x.Type == "0");
                if (op != null)
                {
                    GlobalData.IniStatusData.CurrentUser = op;
                    Invoke(_main, "Login", true);
                    AppendLoginTime(op.Name + " Login time (auto) " + DateTime.Now);
                }
                _lastUser = GlobalData.IniStatusData.CurrentUser;
                _visitedPara = false;
                _lastTab = _tabs != null ? _tabs.SelectedIndex : -1;
                ClearSession();
                Log("ParamGuard: auto logout (" + reason + ") " + who + " -> " + (op != null ? op.Name : "None"));
            }
            catch (Exception ex)
            {
                Log("ParamGuard: logout error " + ex.Message);
            }
            finally
            {
                _busy = false;
            }
        }

        private static void CloseOtherForms()
        {
            // the Control Limit warning stays until it is closed with the password
            var forms = Application.OpenForms.Cast<Form>().Where(f => f != _main && !(f is ControlLimitAlarm)).ToList();
            foreach (Form f in forms)
            {
                try
                {
                    if (f.Modal) f.DialogResult = DialogResult.Cancel;
                    f.Close();
                }
                catch { }
            }
        }

        private static bool ProcessRunning()
        {
            var bw = GetField<BackgroundWorker>(_main, "ThreadProcess");
            return bw != null && bw.IsBusy;
        }

        // ================================================================ Develop form
        public static void AttachFactory(Form factory)
        {
            try
            {
                int bottom = 0;
                foreach (Control c in factory.Controls) bottom = Math.Max(bottom, c.Bottom);
                var btn = new Button
                {
                    Text = T.ChangeButton,
                    Name = "ButtonParamPassword",
                    Location = new Point(12, bottom + 10),
                    Size = new Size(220, 34)
                };
                btn.Click += (s, e) =>
                {
                    using (var f = new ChangePasswordForm()) f.ShowDialog(factory);
                };
                factory.Controls.Add(btn);
                int need = btn.Bottom + 12;
                if (factory.ClientSize.Height < need)
                    factory.ClientSize = new Size(factory.ClientSize.Width, need);
            }
            catch (Exception ex)
            {
                Log("ParamGuard: factory attach error " + ex.Message);
            }
        }

        // ================================================================ helpers
        internal static UserData CurrentUser()
        {
            try { return GlobalData.IniStatusData.CurrentUser; } catch { return null; }
        }

        internal static string CurrentUserName()
        {
            var u = CurrentUser();
            return u == null ? "None" : u.Name;
        }

        private static int UserType(UserData u)
        {
            int t;
            return u != null && int.TryParse(u.Type, out t) ? t : -1;
        }

        /// <summary>Last messages kept in memory as well (diagnostics/tests); the program log is the real record.</summary>
        internal static readonly List<string> Recent = new List<string>();

        internal static void Log(string msg)
        {
            lock (Recent)
            {
                Recent.Add(DateTime.Now.ToString("HH:mm:ss ") + msg);
                if (Recent.Count > 200) Recent.RemoveAt(0);
            }
            try { WriteLog.AddLog(msg); } catch { }
        }

        private static void AppendLoginTime(string line)
        {
            try
            {
                string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "LoginTime");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "ScrewLoginTime.dt"), line + Environment.NewLine);
            }
            catch { }
        }

        private static TV GetField<TV>(object o, string name) where TV : class
        {
            var f = o.GetType().GetField(name, Inst);
            return f == null ? null : f.GetValue(o) as TV;
        }

        private static void Invoke(object o, string method, params object[] args)
        {
            var m = o.GetType().GetMethods(Inst).FirstOrDefault(x => x.Name == method && x.GetParameters().Length == args.Length);
            if (m == null) throw new MissingMethodException(o.GetType().Name, method);
            m.Invoke(o, args);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }

        [DllImport("user32.dll")]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO info);

        private static double IdleSeconds()
        {
            try
            {
                var li = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO)) };
                if (!GetLastInputInfo(ref li)) return 0;
                uint idleMs = unchecked((uint)Environment.TickCount - li.dwTime);
                return idleMs / 1000.0;
            }
            catch
            {
                return 0;   // never log out because of an API failure
            }
        }
    }
}
