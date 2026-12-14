using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace ScrewUIGuard
{
    /// <summary>
    /// Starts the vendor ScrewUI.exe (unchanged) in this process and attaches ScrewGuard to it.
    /// Must be in the same folder as ScrewUI.exe.
    /// </summary>
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            Directory.SetCurrentDirectory(dir);            // ScrewUI uses paths relative to its folder
            string exe = Path.Combine(dir, "ScrewUI.exe");
            if (!File.Exists(exe))
            {
                MessageBox.Show("ScrewUI.exe not found in\n" + dir, "ScrewUI Guard", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
            if (Process.GetProcessesByName("ScrewUI").Length > 0)
            {
                MessageBox.Show("ScrewUI.exe is already running (started without ScrewUI Guard).\nClose it first.",
                                "ScrewUI Guard", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return 1;
            }
            MethodInfo main;
            try
            {
                Assembly asm = Assembly.LoadFrom(exe);
                Type prog = asm.GetType("ScrewUI.Program", true);
                main = prog.GetMethod("Main", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if (main == null) throw new MissingMethodException("ScrewUI.Program", "Main");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Cannot load ScrewUI.exe:\n" + ex.Message, "ScrewUI Guard", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
            ScrewGuard.Launch.Install();                   // attaches when ScrewUI's main window is up
            try
            {
                main.Invoke(null, main.GetParameters().Length == 0 ? null : new object[] { args });
            }
            catch (TargetInvocationException ex)
            {
                MessageBox.Show((ex.InnerException ?? ex).ToString(), "ScrewUI Guard", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
            return 0;
        }
    }
}
