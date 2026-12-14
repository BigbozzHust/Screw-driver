using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using ScrewBll;
using ScrewGuard;
using ScrewModel;

// Stand-in for ScrewUI.FormMain: same private member names that ScrewGuard uses.
class FakeMain : Form
{
    private TabControl tabControl1 = new TabControl { Dock = DockStyle.Fill };
    private DataGridView dataGridView1 = new DataGridView(), dataGridView2 = new DataGridView(), dataGridView3 = new DataGridView(),
        dataGridView4 = new DataGridView(), dataGridView5 = new DataGridView(), dataGridView6 = new DataGridView(), dataGridView7 = new DataGridView();
    private BackgroundWorker ThreadProcess = new BackgroundWorker();
    public int QuitCount, LoginCount;

    public FakeMain()
    {
        foreach (var n in new[] { "Home", "Chart", "Para", "Product", "System" }) tabControl1.TabPages.Add(n);
        dataGridView2.Columns.Add("v", "Value");
        dataGridView2.Rows.Add("15");
        tabControl1.TabPages[2].Controls.Add(dataGridView2);
        Controls.Add(tabControl1);
        ThreadProcess.DoWork += (s, e) => Thread.Sleep(2500);
        Size = new Size(400, 300);
    }
    public TabControl Tabs { get { return tabControl1; } }
    public BackgroundWorker Worker { get { return ThreadProcess; } }

    // like the original: writes quit, clears user, goes Home
    private void UserMgrIntialize() { QuitCount++; GlobalData.IniStatusData.CurrentUser = null; tabControl1.SelectedIndex = 0; }
    private void Login(bool state = true) { LoginCount++; }
}

class FakeFactory : Form
{
    public FakeFactory()
    {
        Text = "Develop (test stand-in)";
        Font = new Font("DejaVu Sans", 9f);
        ClientSize = new Size(420, 150);
        Controls.Add(new Label { Text = "Company", Location = new Point(12, 15), AutoSize = true });
        Controls.Add(new TextBox { Text = "ML2 PCBA", Location = new Point(100, 12), Width = 200 });
        Controls.Add(new GroupBox { Text = "Scan", Location = new Point(12, 45), Size = new Size(390, 90) });
        Hooks.AttachFactory(this);
    }
}

static class Program
{
    static int pass, fail;
    static void Check(string name, bool ok)
    {
        Console.WriteLine((ok ? "PASS " : "FAIL ") + name);
        if (ok) pass++; else fail++;
    }

    static void Pump(int ms)
    {
        var end = DateTime.Now.AddMilliseconds(ms);
        while (DateTime.Now < end) { Application.DoEvents(); Thread.Sleep(20); }
    }

    static object SF(string name) { return typeof(Hooks).GetField(name, BindingFlags.NonPublic | BindingFlags.Static).GetValue(null); }
    static void SSF(string name, object v) { typeof(Hooks).GetField(name, BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, v); }
    static void ResetLock()
    {
        var t = typeof(Hooks).Assembly.GetType("ScrewGuard.PasswordStore");
        t.GetField("_fails", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, 0);
        t.GetField("_lockedUntil", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, DateTime.MinValue);
    }

    [STAThread]
    static int Main(string[] args)
    {
        string shots = args.Length > 0 ? args[0] : null;
        var cfg = typeof(Hooks).Assembly.GetType("ScrewGuard.PasswordStore");
        string file = (string)cfg.GetProperty("FilePath", BindingFlags.Static | BindingFlags.Public).GetValue(null);
        if (File.Exists(file)) File.Delete(file);

        // ---------------- password store
        Func<bool> isSet = () => (bool)cfg.GetProperty("IsSet").GetValue(null);
        Func<string, bool> verify = p => (bool)cfg.GetMethod("Verify").Invoke(null, new object[] { p });
        Func<int> lockLeft = () => (int)cfg.GetProperty("LockSecondsLeft").GetValue(null);
        Check("no password file -> not set (no default password)", !isSet());
        Check("verify fails when not set", !verify("1234"));
        cfg.GetMethod("Save").Invoke(null, new object[] { "Ab12xy" });
        Check("password saved -> set", isSet());
        Check("file does not contain plain password", !File.ReadAllText(file).Contains("Ab12xy"));
        Check("correct password accepted", verify("Ab12xy"));
        Check("wrong password rejected", !verify("ab12xy"));
        for (int i = 0; i < 4; i++) verify("bad" + i);
        Check("locked after 5 wrong attempts", lockLeft() > 0);
        Check("correct password refused while locked", !verify("Ab12xy"));
        ResetLock();
        Check("accepted again after lock expires", verify("Ab12xy"));

        // ---------------- auto logout with a stand-in main form
        var data = new IniStatusData();
        var op = new UserData("Operator", "x", "0", "");
        var eng = new UserData("工程师", "x", "2", "");
        data.UserList.Add(new UserData("Developer", "x", "4", ""));
        data.UserList.Add(op);
        data.UserList.Add(eng);
        GlobalData.IniStatusData = data;

        var main = new FakeMain();
        main.Show();
        Hooks.Attach(main);
        Pump(300);

        data.CurrentUser = eng; Pump(1200);
        var other = new Form { Text = "IO window left open" }; other.Show(); Pump(200);
        main.Tabs.SelectedIndex = 2; Pump(200);
        main.Tabs.SelectedIndex = 0; Pump(500);
        Check("Engineer: Para -> Home logs out to Operator", data.CurrentUser == op && main.QuitCount == 1 && main.LoginCount == 1);
        Check("other open windows closed on auto logout", other.IsDisposed);

        main.Tabs.SelectedIndex = 2; Pump(200);
        main.Tabs.SelectedIndex = 0; Pump(500);
        Check("Operator: Para -> Home does nothing", data.CurrentUser == op && main.QuitCount == 1);

        data.CurrentUser = eng; Pump(1200);
        main.Tabs.SelectedIndex = 1; Pump(200);
        main.Tabs.SelectedIndex = 0; Pump(500);
        Check("Engineer: Chart -> Home (Para not visited) stays logged in", data.CurrentUser == eng);

        main.Tabs.SelectedIndex = 2; Pump(200);
        main.Worker.RunWorkerAsync();
        main.Tabs.SelectedIndex = 0; Pump(600);
        Check("logout postponed while a run is in progress", data.CurrentUser == eng);
        Pump(3500);
        Check("postponed logout done after the run finishes", data.CurrentUser == op && main.QuitCount == 2);

        // ---------------- session (password valid only while on Para, for the same user)
        data.CurrentUser = eng; Pump(1200);
        main.Tabs.SelectedIndex = 2; Pump(200);
        SSF("_sessionOk", true); SSF("_sessionUser", eng);
        Check("unlocked session: action allowed without asking again", Hooks.Allow(main, "DownLoad"));
        main.Tabs.SelectedIndex = 3; Pump(300);
        Check("leaving Para clears the password session", (bool)SF("_sessionOk") == false);
        data.CurrentUser = op; Pump(1200);
        Check("Operator: Add/Delete task does not prompt (original code ignores it)", Hooks.Allow(main, "AddTask") && Hooks.Allow(main, "DeleteTask"));
        Check("Operator: Recovery does not prompt (original code ignores it)", Hooks.Allow(main, "Recovery"));

        // ---------------- screenshots of the new UI
        if (shots != null)
        {
            Directory.CreateDirectory(shots);
            var fac = new FakeFactory(); fac.StartPosition = FormStartPosition.Manual; fac.Location = new Point(20, 20); fac.Show(); Pump(500);
            Snap(fac, Path.Combine(shots, "1_develop_button.png"));
            var cpf = (Form)Activator.CreateInstance(typeof(Hooks).Assembly.GetType("ScrewGuard.ChangePasswordForm"), true);
            cpf.StartPosition = FormStartPosition.Manual; cpf.Location = new Point(470, 20); cpf.Show(); Pump(300);
            foreach (Control c in cpf.Controls) if (c is TextBox && c.Enabled) c.Text = "Secret12";
            Pump(300);
            Snap(cpf, Path.Combine(shots, "2_change_password.png"));
            var pp = (Form)Activator.CreateInstance(typeof(Hooks).Assembly.GetType("ScrewGuard.PasswordPrompt"), true);
            pp.StartPosition = FormStartPosition.Manual; pp.Location = new Point(470, 320); pp.Show(); Pump(300);
            foreach (Control c in pp.Controls) if (c is TextBox) c.Text = "Ab12xy";
            Pump(300);
            Snap(pp, Path.Combine(shots, "3_password_prompt.png"));
            main.Hide();
            Console.WriteLine("SHOWING"); Pump(6000);
        }

        Console.WriteLine("RESULT: " + pass + " passed, " + fail + " failed");
        Environment.Exit(fail == 0 ? 0 : 1);
        return 0;
    }

    static void Snap(Form f, string path)
    {
        using (var bmp = new Bitmap(f.Width, f.Height))
        {
            f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
            bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        }
    }
}
