using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using ScrewBll;
using ScrewGuard;
using ScrewModel;
using ScrewMotion;

class FakeZed
{
    public Image GetImage() { var b = new Bitmap(120, 60); using (var g = Graphics.FromImage(b)) g.Clear(Color.LightBlue); return b; }
}

// Stand-in for ScrewUI.FormMain with the private members ScrewGuard reads.
class FakeMain : Form
{
    private TabControl tabControl1 = new TabControl { Dock = DockStyle.Fill };
    private ToolStrip toolStripMain = new ToolStrip();
    private ToolStripButton ButtonOpenPro = new ToolStripButton("Import");
    private ToolStripButton ButtonSaveAsPro = new ToolStripButton("Export");
    private ToolStripButton ButtonWriteCard = new ToolStripButton("Save");
    private BackgroundWorker ThreadProcess = new BackgroundWorker();
    public int countProcess;
    public string codeSN = "";
    public ProductList currentProduct = new ProductList { Name = "ML2-PCBA-TEST" };
    public string wavePath = "";
    private List<short> channel1Copy = new List<short> { 1, 5, 9, 12 };
    private List<short> channel2Copy = new List<short> { 0, 2, 4 };
    private FakeZed zedGraphControl2 = new FakeZed();
    private List<string[]> AlarmStringListEN = new List<string[]> { new[] { "No", "Name" }, new[] { "1", "Floating" } };
    private List<string[]> AlarmStringList = new List<string[]> { new[] { "No", "Name" }, new[] { "1", "浮高" } };
    public volatile bool Hold;

    public FakeMain()
    {
        foreach (var n in new[] { "Home", "Chart", "Para" }) tabControl1.TabPages.Add(n);
        toolStripMain.Items.AddRange(new ToolStripItem[] { ButtonOpenPro, ButtonSaveAsPro, ButtonWriteCard });
        Controls.Add(tabControl1);
        Controls.Add(toolStripMain);
        ThreadProcess.WorkerSupportsCancellation = true;
        ThreadProcess.DoWork += (s, e) => { while (Hold) Thread.Sleep(20); };
    }
    public BackgroundWorker Worker { get { return ThreadProcess; } }
    public ToolStrip Bar { get { return toolStripMain; } }
    // same as ScrewUI with Units = Kgf.cm, UnitIndex 0: raw * 0.01
    private double TorqueValToShow(short v) { return v * 0.01; }
    private void UserMgrIntialize() { }
    private void Login(bool state = true) { }
}

static class Program
{
    static int pass, fail;
    static void Check(string name, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + name); if (ok) pass++; else fail++; }
    static void Pump(int ms) { var end = DateTime.Now.AddMilliseconds(ms); while (DateTime.Now < end) { Application.DoEvents(); Thread.Sleep(20); } }

    static void Shot(int task, int laps, int torque, int time, int result, int alarm = 0)
    {
        var v = ReadData.ControlMode.ShortValue;
        v[(int)ReadEnum.TaskNum] = (short)task;
        v[(int)ReadEnum.TotalTurnNum] = (short)laps;
        v[(int)ReadEnum.FarceValue] = (short)torque;
        v[(int)ReadEnum.TightenTime] = (short)time;
        v[(int)ReadEnum.TightenResult] = (short)result;
        v[(int)ReadEnum.Alarm] = (short)alarm;
    }

    static ScrewData Task(short target, short devUp, short devLo)
    {
        var t = new List<DataMode>();
        foreach (var no in new short[] { 0, 1, 2, 7, 8, 20, 21 })
            t.Add(new DataMode { Index = no, Value = 0 });
        t.First(x => x.Index == 2).Value = target;
        t.First(x => x.Index == 7).Value = 200;    // floating laps 2.00
        t.First(x => x.Index == 8).Value = 300;    // loosen laps 3.00
        t.First(x => x.Index == 20).Value = devUp;
        t.First(x => x.Index == 21).Value = devLo;
        var steps = new List<StepData> { new StepData { Turns = 100 }, new StepData { Turns = 400 }, new StepData { Turns = 100 } };
        return new ScrewData { TightenModel = new TightenData { Tighten = t, TightenStep = steps } };
    }

    [STAThread]
    static int Main(string[] args)
    {
        string shots = args.Length > 0 ? args[0] : null;
        string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "testdata");
        if (Directory.Exists(root)) Directory.Delete(root, true);
        Directory.CreateDirectory(root);
        if (File.Exists(Settings.FilePath)) File.Delete(Settings.FilePath);
        if (!PasswordStore.IsSet) PasswordStore.Save("Ab12xy");

        var data = new IniStatusData();
        data.SystemData.Units = "Kgf.cm";
        data.SystemData.Language = 1;
        data.SystemData.MesEnable = false;               // Upload OFF
        data.SystemData.DataPath = Path.Combine(root, "ScrewRecordata");
        data.ScrewDataList = new List<ScrewData> { Task(1500, 150, 150), Task(1000, 100, 100) };  // task0: 15 +-1.5 Kgf.cm
        var eng = new UserData("工程师", "x", "2", "");
        data.UserList.Add(eng);
        data.CurrentUser = eng;
        GlobalData.IniStatusData = data;
        ReadData.ControlMode = new BaseData(0, new short[40]);

        // ---------------- settings round trip
        Settings.ControlLimitEnabled = true;
        Settings.ControlLimits.Clear();
        Settings.ControlLimits[0] = new int?[] { 1400, 1600 };   // CL 14.0 .. 16.0
        Settings.ControlLimits[1] = new int?[] { null, 1050 };   // upper only
        Settings.Save();
        Settings.ControlLimits.Clear(); Settings.ControlLimitEnabled = false;
        Settings.Load();
        Check("settings saved and loaded", Settings.ControlLimitEnabled && Settings.LimitsFor(0)[0] == 1400 && Settings.LimitsFor(0)[1] == 1600
                                            && Settings.LimitsFor(1)[0] == null && Settings.LimitsFor(1)[1] == 1050);
        Check("default report folder next to record folder", Results.ReportRoot == Path.Combine(root, "ScrewReport"));

        var main = new FakeMain();
        main.Show();
        Hooks.Attach(main);
        Pump(300);
        Check("'Control Limit' button added after Export on the Para toolbar",
              main.Bar.Items.Count == 4 && main.Bar.Items[2].Name == "ButtonControlLimit");

        // ---------------- product 1: Upload OFF, 3 screws (one over CL upper, one NG retry)
        main.codeSN = "SN-0001"; main.Hold = true; main.Worker.RunWorkerAsync(); Pump(100);
        // screw 1: wave files saved by ScrewUI ("Wave File"/"Wave image" ticked)
        string waveDir = Path.Combine(root, "wave"); Directory.CreateDirectory(waveDir);
        main.wavePath = Path.Combine(waveDir, "SN-0001-12-00-001");
        File.WriteAllText(main.wavePath + ".csv", "Data,original wave\r\n");
        new Bitmap(10, 10).Save(main.wavePath + ".jpg");
        main.countProcess = 0; Shot(0, 600, 1620, 900, 19387);          // OK, 16.20 > CL upper 16.0
        Results.OnScrewResult(main); Pump(300);
        Check("CL popup shown for OK screw above CL Upper", ControlLimitAlarm.IsOpen);
        main.countProcess = 1; Shot(0, 590, 1500, 880, 19114, 1);         // NG floating (no CL popup for NG)
        Results.OnScrewResult(main); Pump(200);
        main.countProcess = 1; Shot(0, 600, 1480, 870, 19387);           // retry OK, inside CL
        Results.OnScrewResult(main); Pump(200);
        main.countProcess = 2; Shot(1, 600, 1060, 850, 19387);           // task1 OK, above upper-only CL 10.5
        Results.OnScrewResult(main); Pump(300);
        main.Hold = false; Pump(200);
        Results.OnProductResult(main, true);

        var dayDir = Path.Combine(root, "ScrewReport", DateTime.Now.ToString("yyyy-MM-dd"));
        var prod = Directory.Exists(dayDir) ? Directory.GetDirectories(dayDir).FirstOrDefault(d => Path.GetFileName(d).StartsWith("SN-0001_")) : null;
        Check("report folder created per product (SN_time) although Upload is OFF", prod != null);
        if (prod != null)
        {
            var files = Directory.GetFiles(prod).Select(Path.GetFileName).OrderBy(x => x).ToList();
            Console.WriteLine("     files: " + string.Join(", ", files));
            Check("chart image + data exported for every screw (incl. NG retry)",
                  files.Contains("Screw01.jpg") && files.Contains("Screw01.csv") && files.Contains("Screw02.jpg") && files.Contains("Screw02_try2.jpg") && files.Contains("Screw03.csv"));
            Check("screw 1 uses the wave file saved by ScrewUI", File.ReadAllText(Path.Combine(prod, "Screw01.csv")).Contains("original wave"));
            Check("screw 2 (no wave file) exported from the program's chart data", File.ReadAllText(Path.Combine(prod, "Screw02.csv")).StartsWith("Index,CHN1,CHN2"));
            string rep = File.ReadAllText(Path.Combine(prod, "report.csv"));
            Console.WriteLine("----- report.csv -----\n" + rep + "----------------------");
            var lines = rep.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            Check("report header: SN, PASS, MES upload OFF, unit", rep.Contains("SN,SN-0001") && rep.Contains("Result,PASS") && rep.Contains("MES upload,OFF") && rep.Contains("Torque unit,Kgf.cm"));
            var row1 = lines.First(l => l.StartsWith("1,0,"));
            Check("screw 1 row: torque 16.2, spec 13.5~16.5, CL 14~16, warning", row1.Contains(",16.2,13.5,16.5,P,14,16,Over CL upper,"));
            Check("screw 1 row: laps 6.00 with limits 4.00~9.00 (MES rule)", row1.Contains(",6.00,4.00,9.00,P,"));
            var ng = lines.First(l => l.StartsWith("2,0,") && l.Contains(",NG,"));
            Check("NG screw row kept with alarm text and F/P per value", ng.Contains("Floating") && ng.Contains(",5.90,4.00,9.00,P,15,13.5,16.5,P,"));
            Check("4 screw rows (incl. retry)", lines.Count(l => char.IsDigit(l[0]) && l.Contains(",Screw")) == 4);
        }

        // ---------------- popup behaviour
        var alarm = Application.OpenForms.OfType<Form>().FirstOrDefault(f => f.GetType().Name == "ControlLimitAlarm");
        int items = alarm == null ? 0 : alarm.Controls.OfType<ListBox>().First().Items.Count;
        Check("2 warnings collected in one popup (task0 upper, task1 upper-only)", items == 2);
        alarm.Close(); Pump(200);
        Check("popup cannot be closed without password (Close/X ignored)", ControlLimitAlarm.IsOpen && !alarm.IsDisposed);

        // ---------------- single shot outside a product: no report, CL still checked
        int before = Directory.GetDirectories(dayDir).Length;
        main.countProcess = 0; Shot(0, 600, 1390, 900, 19387);          // below CL lower 14.0
        Results.OnScrewResult(main); Pump(300);
        Check("shot outside a product: no report folder", Directory.GetDirectories(dayDir).Length == before);
        Check("shot outside a product: CL lower still warned", alarm.Controls.OfType<ListBox>().First().Items.Count == 3);

        // ---------------- CL disabled -> no popup
        Settings.ControlLimitEnabled = false;
        main.countProcess = 0; Shot(0, 600, 1640, 900, 19387);
        Results.OnScrewResult(main); Pump(200);
        Check("CL disabled: no new warning", alarm.Controls.OfType<ListBox>().First().Items.Count == 3);
        Settings.ControlLimitEnabled = true;

        // ---------------- aborted product followed by a new SN -> INCOMPLETE report
        main.codeSN = "SN-0002"; main.Hold = true; main.Worker.RunWorkerAsync(); Pump(100);
        main.countProcess = 0; Shot(0, 600, 1500, 900, 19387); Results.OnScrewResult(main);
        main.countProcess = 1; Shot(0, 600, 1500, 900, 19387); Results.OnScrewResult(main);
        main.codeSN = "SN-0003"; main.countProcess = 0; Shot(0, 600, 1500, 900, 19387); Results.OnScrewResult(main);
        main.Hold = false; Pump(200);
        Results.OnProductResult(main, false);
        var p2 = Directory.GetDirectories(dayDir).First(d => Path.GetFileName(d).StartsWith("SN-0002_"));
        var p3 = Directory.GetDirectories(dayDir).First(d => Path.GetFileName(d).StartsWith("SN-0003_"));
        Check("unfinished product written as INCOMPLETE", File.ReadAllText(Path.Combine(p2, "report.csv")).Contains("Result,INCOMPLETE"));
        Check("next product written as FAIL", File.ReadAllText(Path.Combine(p3, "report.csv")).Contains("Result,FAIL"));

        // ---------------- After scan guard (stub driver registers)
        data.SystemData.EnableScan = true;
        data.SystemData.EnableModel = 1;                 // After scan
        CardNet.NetSucceed = true;
        SendToSlave.Writes.Clear();
        SendToSlave.Regs[3927] = 1;                      // driver left enabled while idle
        Pump(4500);
        Check("After scan: driver enabled while idle -> blocked (3927=0)", SendToSlave.Regs[3927] == 0 && SendToSlave.Writes.Contains("3927=0"));
        main.Hold = true; main.Worker.RunWorkerAsync(); Pump(100);
        SendToSlave.Regs[3927] = 1; SendToSlave.Writes.Clear();   // product running: ScrewUI enabled it
        Pump(4500);
        Check("After scan: never blocks while a product is running", SendToSlave.Regs[3927] == 1 && SendToSlave.Writes.Count == 0);
        main.Hold = false; Pump(300);
        data.SystemData.EnableModel = 0;                 // Always
        SendToSlave.Regs[3927] = 1; SendToSlave.Writes.Clear();
        Pump(4500);
        Check("Always mode: guard does nothing", SendToSlave.Regs[3927] == 1 && SendToSlave.Writes.Count == 0);
        data.SystemData.EnableModel = 1;
        CardNet.NetSucceed = false; SendToSlave.Regs[3927] = 1; SendToSlave.Writes.Clear();
        Pump(4500);
        Check("Driver offline: guard does nothing", SendToSlave.Writes.Count == 0);

        if (shots != null)
        {
            Directory.CreateDirectory(shots);
            alarm.StartPosition = FormStartPosition.Manual; alarm.Location = new Point(10, 10);
            var cl = new ControlLimitForm { StartPosition = FormStartPosition.Manual, Location = new Point(790, 10) };
            cl.Show(); Pump(400);
            main.Hide();
            Console.WriteLine("SHOWING"); Pump(5000);
        }
        Console.WriteLine("RESULT: " + pass + " passed, " + fail + " failed");
        Environment.Exit(fail == 0 ? 0 : 1);
        return 0;
    }
}
