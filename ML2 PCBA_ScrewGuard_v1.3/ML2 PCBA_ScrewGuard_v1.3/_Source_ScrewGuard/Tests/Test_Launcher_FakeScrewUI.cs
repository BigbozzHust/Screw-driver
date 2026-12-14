// TEST-ONLY stand-in for the vendor ScrewUI.exe: same type names, private member names, handler names and
// event wiring that ScrewGuard's launcher mode relies on. It also runs the test script once the launcher has
// attached. Never shipped.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using ScrewBll;
using ScrewModel;
using ScrewMotion;

namespace ScrewUI
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);   // throws if a window was created before (launcher must not)
            GlobalData.IniStatusData = new IniStatusData();           // vendor: GlobalData.InitializeData()
            GlobalData.productDataList = new IniStatusProduct();
            Application.Run(new FormMain());
        }
    }

    class FakeZed { public Image GetImage() { return new Bitmap(40, 20); } }

    public class FormFactory : Form
    {
        public static int Opened;
        public static bool HadPasswordButton;
        public FormFactory()
        {
            Controls.Add(new TextBox { Location = new Point(10, 10) });
            Shown += (s, e) =>
            {
                Opened++;
                HadPasswordButton = Controls.OfType<Button>().Any(b => b.Name == "ButtonParamPassword");
                BeginInvoke((Action)Close);
            };
        }
    }

    public class FormMain : Form
    {
        private TabControl tabControl1 = new TabControl();
        private ToolStrip toolStripMain = new ToolStrip();
        private ToolStripButton ButtonOpenPro = new ToolStripButton("Import");
        private ToolStripButton ButtonSaveAsPro = new ToolStripButton("Export");
        private ToolStripButton ButtonRecovery = new ToolStripButton("Recovery");
        private ToolStripButton ButtonWriteCard = new ToolStripButton("Save");
        private Button button2 = new Button { Text = "DownLoad" };
        private Button button24 = new Button { Text = "Import product" };
        private ToolStripMenuItem MenuItemAddTask = new ToolStripMenuItem("Add task");
        private ToolStripMenuItem MenuItemDelateTask = new ToolStripMenuItem("Delete task");
        private ToolStripMenuItem MenuItemDeveloper = new ToolStripMenuItem("Develop");
        private DataGridView dataGridView1 = new DataGridView(), dataGridView2 = new DataGridView(), dataGridView3 = new DataGridView(),
            dataGridView4 = new DataGridView(), dataGridView5 = new DataGridView(), dataGridView6 = new DataGridView(), dataGridView7 = new DataGridView();
        private DataGridView dataGridViewMachinePrm = new DataGridView();
        private BackgroundWorker ThreadProcess = new BackgroundWorker();
        private PictureBox pictureBox1 = new PictureBox { Size = new Size(400, 300) }, pictureBox9 = new PictureBox { Size = new Size(200, 150) };
        private DataGridView dataGridView10 = new DataGridView();
        private DrawPoint screwPosition;
        private Button button18 = new Button { Text = "Start to add screws" }, button16 = new Button { Text = "Stop add" };
        private ComboBox comboBox8 = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private TextBox textBox3 = new TextBox();
        private int countProcess;
        private string codeSN = "";
        private ProductList currentProduct;
        private string wavePath = "";
        private List<short> channel1Copy = new List<short> { 1, 2 }, channel2Copy = new List<short>();
        private FakeZed zedGraphControl2 = new FakeZed();
        private List<string[]> AlarmStringListEN = new List<string[]> { new[] { "No", "Name" } };
        public volatile bool Hold;
        public static readonly Dictionary<string, int> Calls = new Dictionary<string, int>();
        static void Hit(string n) { int v; Calls.TryGetValue(n, out v); Calls[n] = v + 1; }
        static int N(string n) { int v; return Calls.TryGetValue(n, out v) ? v : 0; }

        public FormMain()
        {
            foreach (var n in new[] { "Home", "Chart", "Para" }) tabControl1.TabPages.Add(n);
            toolStripMain.Items.AddRange(new ToolStripItem[] { ButtonOpenPro, ButtonSaveAsPro, ButtonRecovery, ButtonWriteCard });
            var menu = new MenuStrip(); menu.Items.Add(MenuItemDeveloper);
            Controls.Add(tabControl1); Controls.Add(toolStripMain); Controls.Add(menu); Controls.Add(button2); Controls.Add(button24); Controls.Add(textBox3);
            dataGridViewMachinePrm.Columns.Add("a", "a");
            dataGridView10.Columns.Add("t", "Task");
            for (int i = 0; i < 8; i++) comboBox8.Items.Add(i.ToString());
            Controls.Add(pictureBox1); Controls.Add(pictureBox9); Controls.Add(dataGridView10); Controls.Add(button18); Controls.Add(button16); Controls.Add(comboBox8);
            screwPosition = new DrawPoint(pictureBox1, pictureBox9, dataGridView10);
            screwPosition.BlingData(new ProductList { Name = "Edit" });
            button18.Click += (s, e) => screwPosition.AddPoint(null, null);
            button16.Click += (s, e) => screwPosition.CancelAddPoint(null, null);
            Controls.Add(dataGridViewMachinePrm);
            // same wiring as the vendor InitializeComponent
            button2.Click += button2_Click;
            ButtonWriteCard.Click += ButtonWriteCard_Click;
            ButtonRecovery.Click += toolStripButton2_Click;
            ButtonOpenPro.Click += toolStripButton4_Click;
            button24.Click += button24_Click;
            MenuItemAddTask.Click += MenuItemAddTask_Click;
            MenuItemDelateTask.Click += MenuItemDelateTask_Click;
            MenuItemDeveloper.Click += MenuItemDeveloper_Click;
            ThreadProcess.WorkerSupportsCancellation = true;
            ThreadProcess.DoWork += (s, e) => { while (Hold) Thread.Sleep(20); };
            ThreadProcess.RunWorkerCompleted += ThreadProcess_RunWorkerCompleted;
            Load += FormMain_Load;
            Shown += (s, e) => { var t = new System.Windows.Forms.Timer { Interval = 1500 }; t.Tick += (a, b) => { t.Stop(); RunTests(); }; t.Start(); };
        }

        private void FormMain_Load(object sender, EventArgs e) { ScanString.ValueChanged += ScanString_ValueChanged; }
        private void button2_Click(object sender, EventArgs e) { Hit("DownLoad"); }
        private void ButtonWriteCard_Click(object sender, EventArgs e) { Hit("SaveFlash"); }
        private void toolStripButton2_Click(object sender, EventArgs e) { Hit("Recovery"); }
        private void toolStripButton4_Click(object sender, EventArgs e) { Hit("ImportPro"); }
        private void button24_Click(object sender, EventArgs e) { Hit("ImportProduct"); }
        private void MenuItemAddTask_Click(object sender, EventArgs e) { Hit("AddTask"); }
        private void MenuItemDelateTask_Click(object sender, EventArgs e) { Hit("DeleteTask"); }
        private void MenuItemDeveloper_Click(object sender, EventArgs e) { Hit("DeveloperOriginal"); }
        private void ScanString_ValueChanged(object sender, ValueChangedEventArgs e) { Hit("Scan:" + ScanString.CurrTestStatus); }
        private void ThreadProcess_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e) { Hit("Completed"); countProcess = 0; }
        private double TorqueValToShow(short v) { return v * 0.01; }
        private void UserMgrIntialize() { }
        private void Login(bool state = true) { }

        // ---------------------------------------------------------------- tests
        int pass, fail;
        void Check(string name, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + name); if (ok) pass++; else fail++; }
        static void Pump(int ms) { var end = DateTime.Now.AddMilliseconds(ms); while (DateTime.Now < end) { Application.DoEvents(); Thread.Sleep(20); } }
        static Type G(string n) { return AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "ScrewGuard").GetType(n); }

        void RunTests()
        {
            try { Tests(); } catch (Exception ex) { Check("exception: " + ex, false); }
            Console.WriteLine("RESULT: " + pass + " passed, " + fail + " failed");
            Environment.Exit(fail == 0 ? 0 : 1);
        }

        void Tests()
        {
            var prompts = 0; bool answer = false;
            var ov = G("ScrewGuard.PasswordPrompt").GetField("TestOverride", BindingFlags.Static | BindingFlags.NonPublic);
            ov.SetValue(null, (Func<IWin32Window, bool>)(w => { prompts++; return answer; }));
            var eng = new UserData("Engineer", "x", "3", "");
            GlobalData.IniStatusData.UserList.Add(eng);
            GlobalData.IniStatusData.CurrentUser = eng;
            Pump(1200);

            Check("launcher attached (Control Limit button on Para toolbar)", toolStripMain.Items.Cast<ToolStripItem>().Any(i => i.Name == "ButtonControlLimit"));
            var recent = (List<string>)G("ScrewGuard.Hooks").GetField("Recent", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            string log = string.Join("\n", recent);
            Console.WriteLine("     guard log: " + log.Replace("\n", " | "));
            Check("log: launcher mode, no wiring error", log.Contains("launcher mode") && !log.Contains("ERROR original handler") && !log.Contains("cannot guard"));

            // ---- guarded actions: wrong/cancelled password -> original NOT called
            tabControl1.SelectedIndex = 2; Pump(200);
            answer = false;
            button2.PerformClick(); ButtonWriteCard.PerformClick(); ButtonRecovery.PerformClick(); ButtonOpenPro.PerformClick();
            button24.PerformClick(); MenuItemAddTask.PerformClick(); MenuItemDelateTask.PerformClick();
            Pump(200);
            Check("no password: none of the 7 protected actions ran", new[] { "DownLoad", "SaveFlash", "Recovery", "ImportPro", "ImportProduct", "AddTask", "DeleteTask" }.All(n => N(n) == 0));
            Check("password asked for each attempt", prompts == 7);
            // ---- correct password -> original called exactly once, session reused
            answer = true; prompts = 0;
            button2.PerformClick(); ButtonWriteCard.PerformClick(); ButtonRecovery.PerformClick(); ButtonOpenPro.PerformClick();
            button24.PerformClick(); MenuItemAddTask.PerformClick(); MenuItemDelateTask.PerformClick();
            Pump(200);
            Check("with password: each original handler ran exactly once (original removed, not doubled)",
                  new[] { "DownLoad", "SaveFlash", "Recovery", "ImportPro", "ImportProduct", "AddTask", "DeleteTask" }.All(n => N(n) == 1));
            Check("password asked once, then session reused", prompts == 1);
            tabControl1.SelectedIndex = 1; Pump(200); answer = false; prompts = 0;
            button2.PerformClick(); Pump(100);
            Check("after leaving Para the password is asked again", prompts == 1 && N("DownLoad") == 1);

            // ---- Develop window gets the password button, original handler replaced
            MenuItemDeveloper.PerformClick(); Pump(500);
            Console.WriteLine("     develop: opened=" + FormFactory.Opened + " btn=" + FormFactory.HadPasswordButton + " orig=" + N("DeveloperOriginal") + " log=" + string.Join(" | ", recent.Skip(Math.Max(0, recent.Count - 3))));
            Check("Develop opens FormFactory with 'Parameter password...' button", FormFactory.Opened == 1 && FormFactory.HadPasswordButton && N("DeveloperOriginal") == 0);

            // ---- scan: unknown product blocked, known product passes, single subscription
            Check("scan event: original replaced by wrapper (1 handler)", ScanString.HandlerCount == 1);
            tabControl1.SelectedIndex = 0; Pump(200);
            GlobalData.IniStatusData.SystemData.ScanSelectTask = true;
            GlobalData.IniStatusData.SystemData.MesEnable = false;
            GlobalData.productDataList = new IniStatusProduct();
            GlobalData.productDataList.ProductData.Add(new ProductList { Name = "PCBA", DiscernCode = "P51-G9" });
            bool msgSeen = false;
            var closer = new System.Windows.Forms.Timer { Interval = 300 };   // message box is modal: close it from a timer
            closer.Tick += (a, b) => { foreach (var f in Application.OpenForms.Cast<Form>().Where(f => f != this).ToList()) { msgSeen = true; f.Close(); } };
            closer.Start();
            ScanString.Raise("XYZ-UNKNOWN-1"); Pump(1200);
            closer.Stop();
            Check("unknown product: message shown", msgSeen);
            Check("scan of unknown product does not start (original not called)", N("Scan:XYZ-UNKNOWN-1") == 0);
            ScanString.Raise("P51-G90000-AB:S2616"); Pump(300);
            Check("scan of known product goes to ScrewUI", N("Scan:P51-G90000-AB:S2616") == 1);
            GlobalData.IniStatusData.SystemData.ScanSelectTask = false;
            ScanString.Raise("ANY-CODE"); Pump(300);
            Check("recipe-by-SN off: scan always goes to ScrewUI", N("Scan:ANY-CODE") == 1);

            // ---- report via RowsAdded + RunWorkerCompleted
            string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "testdata");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            GlobalData.IniStatusData.SystemData.DataPath = Path.Combine(root, "Rec");
            GlobalData.IniStatusData.SystemData.Units = "Kgf.cm";
            var t = new List<DataMode>();
            foreach (var no in new short[] { 2, 7, 8, 20, 21 }) t.Add(new DataMode { Index = no });
            t[0].Value = 1500; t[1].Value = 200; t[2].Value = 300; t[3].Value = 150; t[4].Value = 150;
            GlobalData.IniStatusData.ScrewDataList = new List<ScrewData> { new ScrewData { TightenModel = new TightenData { Tighten = t, TightenStep = new List<StepData> { new StepData { Turns = 600 } } } } };
            currentProduct = new ProductList { Name = "PCBA" };
            currentProduct.PointList.Add(new PointData()); currentProduct.PointList.Add(new PointData());
            codeSN = "SN-L1";
            Hold = true; ThreadProcess.RunWorkerAsync(); Pump(100);
            var v = ReadData.ControlMode.ShortValue;
            v[(int)ReadEnum.TaskNum] = 0; v[(int)ReadEnum.TotalTurnNum] = 600; v[(int)ReadEnum.FarceValue] = 1490; v[(int)ReadEnum.TightenTime] = 800; v[(int)ReadEnum.TightenResult] = 19387;
            countProcess = 0; dataGridViewMachinePrm.Rows.Add("1"); currentProduct.PointList[0].State = 2;
            countProcess = 1; dataGridViewMachinePrm.Rows.Add("2"); currentProduct.PointList[1].State = 2;
            Hold = false; Pump(600);
            var rep = Directory.Exists(root) ? Directory.GetFiles(root, "report.csv", SearchOption.AllDirectories).FirstOrDefault() : null;
            Check("report written at end of product (RunWorkerCompleted)", rep != null && N("Completed") == 1);
            if (rep != null)
            {
                string r = File.ReadAllText(rep);
                Check("report: SN, PASS, 2 screws, limits", r.Contains("SN,SN-L1") && r.Contains("Result,PASS") && r.Contains("1,0,") && r.Contains("2,0,") && r.Contains(",14.9,13.5,16.5,P,"));
            }
            // ---- Product page: add with task, drag & drop, menu, planned task check
            ProductTests(recent);
            ov.SetValue(null, null);
        }

        static void Mouse(Control c, string what, MouseButtons b, int x, int y)
        {
            var m = typeof(Control).GetMethod("On" + what, BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(MouseEventArgs) }, null);
            m.Invoke(c, new object[] { new MouseEventArgs(b, 1, x, y, 0) });
        }

        void ProductTests(List<string> recent)
        {
            var pts = screwPosition.dPoint;
            pts.Clear();
            comboBox8.SelectedIndex = 2;
            button18.PerformClick(); Pump(100);
            Check("Start to add shows the selected task", button18.Text.Contains("Task 2") || button18.Text.Contains("任务 2"));
            Mouse(pictureBox1, "MouseDown", MouseButtons.Left, 100, 80); Mouse(pictureBox1, "MouseUp", MouseButtons.Left, 100, 80);
            comboBox8.SelectedIndex = 5;
            Mouse(pictureBox1, "MouseDown", MouseButtons.Left, 250, 90); Mouse(pictureBox1, "MouseUp", MouseButtons.Left, 250, 90);
            Check("screws added at clicked positions with the selected task (2, then 5)",
                  pts.Count == 2 && pts[0].TaskNumber == 2 && pts[1].TaskNumber == 5 && pts[0].PixelPoint == new PointF(100, 80) && pts[1].PixelPoint == new PointF(250, 90));
            Check("point table shows the new tasks", dataGridView10.Rows.Count >= 2 && Convert.ToInt32(dataGridView10.Rows[1].Cells[0].Value) == 5);
            button16.PerformClick(); Pump(100);
            Check("Stop add restores the button text", button18.Text == "Start to add screws");
            Mouse(pictureBox1, "MouseDown", MouseButtons.Left, 300, 200); Mouse(pictureBox1, "MouseUp", MouseButtons.Left, 300, 200);
            Check("after Stop add, clicking does not add screws", pts.Count == 2);

            // drag screw 1 from (100,80) to (160,130)
            int reloads = screwPosition.GridReloads;
            Mouse(pictureBox1, "MouseDown", MouseButtons.Left, 102, 81);
            Mouse(pictureBox1, "MouseMove", MouseButtons.Left, 130, 100);
            Mouse(pictureBox1, "MouseMove", MouseButtons.Left, 160, 130);
            Mouse(pictureBox1, "MouseUp", MouseButtons.Left, 160, 130);
            Check("drag & drop moves the screw", pts[0].PixelPoint == new PointF(160, 130) && pts[1].PixelPoint == new PointF(250, 90));
            Check("home picture position follows (scaled)", Math.Abs(pts[0].PixelPointShow.X - 80) < 0.01 && Math.Abs(pts[0].PixelPointShow.Y - 65) < 0.01);
            Check("no selection frame left after drag", screwPosition.FrameArea.Width == 0 && screwPosition.FrameArea.Height == 0);
            Check("table refreshed after drop", screwPosition.GridReloads > reloads);
            Mouse(pictureBox1, "MouseDown", MouseButtons.Left, 250, 90); Mouse(pictureBox1, "MouseUp", MouseButtons.Left, 250, 90);
            Check("simple click does not move a screw", pts[1].PixelPoint == new PointF(250, 90));
            Mouse(pictureBox1, "MouseMove", MouseButtons.None, 10, 10);
            Check("moving without button does not drag", pts[1].PixelPoint == new PointF(250, 90));
            GlobalData.IniStatusData.SystemData.Language = 1;

            // planned vs driver task
            currentProduct = new ProductList { Name = "PCBA" };
            var p0 = new PointData(); p0.TaskNumber = 0; var p1 = new PointData(); p1.TaskNumber = 1;
            currentProduct.PointList.Add(p0); currentProduct.PointList.Add(p1);
            codeSN = "SN-T2"; Hold = true; ThreadProcess.RunWorkerAsync(); Pump(100);
            var v = ReadData.ControlMode.ShortValue;
            v[(int)ReadEnum.TaskNum] = 0; v[(int)ReadEnum.FarceValue] = 1500; v[(int)ReadEnum.TightenResult] = 19387;
            countProcess = 0; dataGridViewMachinePrm.Rows.Add("1"); p0.State = 2;
            countProcess = 1; dataGridViewMachinePrm.Rows.Add("2"); p1.State = 2;      // driver still reports task 0
            Hold = false; Pump(600);
            string all = string.Join("\n", recent);
            Check("task mismatch logged (screw 2 planned task 1, driver task 0)", all.Contains("TaskCheck: screw 2 planned task 1 but driver reports task 0"));
            Check("no false alarm for screw 1", !all.Contains("TaskCheck: screw 1 "));
            var rep = Directory.GetFiles(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "testdata"), "report.csv", SearchOption.AllDirectories)
                               .First(f => f.Contains("SN-T2"));
            string r = File.ReadAllText(rep);
            Check("report has 'Planned task' column (driver task, planned task)", r.Contains("No,Task,Planned task,Time") && r.Contains("\n2,0,1,"));
        }

        static string LogFile()
        {
            string d = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Logs");
            return Directory.Exists(d) ? Directory.GetFiles(d).OrderBy(x => x).LastOrDefault() ?? "" : "";
        }
    }
}
