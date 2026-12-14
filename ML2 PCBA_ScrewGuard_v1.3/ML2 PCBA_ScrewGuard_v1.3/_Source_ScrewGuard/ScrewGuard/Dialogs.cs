using System;
using System.Drawing;
using System.Windows.Forms;

namespace ScrewGuard
{
    internal static class Ui
    {
        public static TextBox PwdBox(int x, int y, int w)
        {
            // Shown as ****
            return new TextBox { Location = new Point(x, y), Width = w, PasswordChar = '*', MaxLength = 64 };
        }

        public static Label Lbl(string text, int x, int y)
        {
            return new Label { Text = text, Location = new Point(x, y + 3), AutoSize = true };
        }

        public static void Msg(IWin32Window owner, string text, bool error)
        {
            MessageBox.Show(owner, text, T.Info, MessageBoxButtons.OK, error ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        }
    }

    /// <summary>Asks for the parameter password. Returns true when it is correct.</summary>
    internal sealed class PasswordPrompt : Form
    {
        private readonly TextBox _pwd;

        private PasswordPrompt()
        {
            Text = T.PromptTitle;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            Font = new Font("Microsoft YaHei", 10f);
            ClientSize = new Size(360, 130);

            Controls.Add(new Label { Text = T.PromptText, Location = new Point(14, 14), AutoSize = true });
            _pwd = Ui.PwdBox(16, 44, 326);
            Controls.Add(_pwd);
            var ok = new Button { Text = T.Ok, Location = new Point(166, 84), Size = new Size(84, 32), DialogResult = DialogResult.OK };
            var cancel = new Button { Text = T.Cancel, Location = new Point(258, 84), Size = new Size(84, 32), DialogResult = DialogResult.Cancel };
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
            Shown += (s, e) => _pwd.Focus();
        }

        /// <summary>Test hook only (set by the test program through InternalsVisibleTo).</summary>
        internal static Func<IWin32Window, bool> TestOverride;

        public static bool Ask(IWin32Window owner)
        {
            if (TestOverride != null) return TestOverride(owner);
            if (!PasswordStore.IsSet)
            {
                Ui.Msg(owner, T.NotSet, true);
                return false;
            }
            while (true)
            {
                int lockLeft = PasswordStore.LockSecondsLeft;
                if (lockLeft > 0)
                {
                    Ui.Msg(owner, T.Locked(lockLeft), true);
                    return false;
                }
                using (var dlg = new PasswordPrompt())
                {
                    if (dlg.ShowDialog(owner) != DialogResult.OK) return false;
                    if (PasswordStore.Verify(dlg._pwd.Text)) return true;
                    Hooks.Log("ParamGuard: wrong parameter password");
                    if (PasswordStore.LockSecondsLeft == 0) Ui.Msg(owner, T.Wrong, true);
                }
            }
        }
    }

    /// <summary>A button that must be held for a given time; fires Completed only after the full hold.</summary>
    internal sealed class HoldButton : UserControl
    {
        private readonly Button _btn;
        private readonly ProgressBar _bar;
        private readonly Timer _timer;
        private readonly string _idleText;
        private DateTime _start;
        private readonly int _holdMs;

        public event EventHandler Completed;

        public HoldButton(string text, int holdMs)
        {
            _idleText = text;
            _holdMs = holdMs;
            _btn = new Button { Text = text, Dock = DockStyle.Fill };
            _bar = new ProgressBar { Dock = DockStyle.Bottom, Height = 8, Maximum = holdMs, Value = 0 };
            Controls.Add(_btn);
            Controls.Add(_bar);
            _timer = new Timer { Interval = 50 };
            _timer.Tick += OnTick;
            _btn.MouseDown += (s, e) => { if (e.Button == MouseButtons.Left) Begin(); };
            _btn.MouseUp += (s, e) => Reset();
            _btn.MouseLeave += (s, e) => Reset();
            // Keyboard (Enter/Space) does nothing: the action requires a deliberate 3 s hold.
        }

        private void Begin()
        {
            _start = DateTime.Now;
            _btn.Text = T.Holding;
            _timer.Start();
        }

        private void Reset()
        {
            _timer.Stop();
            _bar.Value = 0;
            _btn.Text = _idleText;
        }

        private void OnTick(object sender, EventArgs e)
        {
            int ms = (int)(DateTime.Now - _start).TotalMilliseconds;
            _bar.Value = Math.Min(ms, _holdMs);
            if (ms >= _holdMs)
            {
                Reset();
                var h = Completed;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _timer.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>Change parameter password. Needs the old password (unless none is set yet).</summary>
    internal sealed class ChangePasswordForm : Form
    {
        private readonly TextBox _old, _new, _confirm;
        private readonly bool _hasOld;

        public ChangePasswordForm()
        {
            _hasOld = PasswordStore.IsSet;
            Text = T.ChangeTitle;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            Font = new Font("Microsoft YaHei", 10f);
            ClientSize = new Size(420, 230);

            Controls.Add(Ui.Lbl(T.OldPwd, 14, 18));
            _old = Ui.PwdBox(190, 18, 214);
            if (!_hasOld)
            {
                _old.Enabled = false;
                Controls.Add(Ui.Lbl(T.NoOldYet, 190, 44));
            }
            Controls.Add(_old);
            Controls.Add(Ui.Lbl(T.NewPwd, 14, 74));
            _new = Ui.PwdBox(190, 74, 214);
            Controls.Add(_new);
            Controls.Add(Ui.Lbl(T.Confirm, 14, 110));
            _confirm = Ui.PwdBox(190, 110, 214);
            Controls.Add(_confirm);

            var hold = new HoldButton(T.Hold, 3000) { Location = new Point(190, 156), Size = new Size(214, 50) };
            hold.Completed += OnSave;
            Controls.Add(hold);
            var cancel = new Button { Text = T.Cancel, Location = new Point(14, 166), Size = new Size(100, 32), DialogResult = DialogResult.Cancel };
            Controls.Add(cancel);
            CancelButton = cancel;
        }

        private void OnSave(object sender, EventArgs e)
        {
            int lockLeft = PasswordStore.LockSecondsLeft;
            if (lockLeft > 0) { Ui.Msg(this, T.Locked(lockLeft), true); return; }
            if (_hasOld && !PasswordStore.Verify(_old.Text))
            {
                Hooks.Log("ParamGuard: wrong old password when changing parameter password");
                lockLeft = PasswordStore.LockSecondsLeft;
                Ui.Msg(this, lockLeft > 0 ? T.Locked(lockLeft) : T.Wrong, true);
                _old.SelectAll();
                _old.Focus();
                return;
            }
            if (_new.Text.Length < 4) { Ui.Msg(this, T.TooShort, true); return; }
            if (_new.Text != _confirm.Text) { Ui.Msg(this, T.Mismatch, true); return; }
            try
            {
                PasswordStore.Save(_new.Text);
            }
            catch (Exception ex)
            {
                Ui.Msg(this, T.SaveFail + ex.Message, true);
                return;
            }
            Hooks.Log("ParamGuard: parameter password " + (_hasOld ? "changed" : "set") + " by " + Hooks.CurrentUserName());
            Hooks.ClearSession();
            Ui.Msg(this, T.Saved, false);
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
