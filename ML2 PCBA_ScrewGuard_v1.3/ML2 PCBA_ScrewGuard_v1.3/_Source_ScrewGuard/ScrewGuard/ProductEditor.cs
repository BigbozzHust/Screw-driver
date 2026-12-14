using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using ScrewBll;
using ScrewModel;

namespace ScrewGuard
{
    /// <summary>
    /// Product page improvements (works on ScrewUI's own DrawPoint object, nothing in ScrewUI is changed):
    ///  - "Start to add screws": every screw clicked on the picture gets the task selected in the "Task" box
    ///    next to "Add" (ScrewUI always gave task 0).
    ///  - Drag &amp; drop: press the left button on a screw and drag it to a new position.
    ///  - Right-click menu of the picture shown in English when the program is in English.
    /// Changes are kept in memory like ScrewUI's own edits: press "Save" on the Product page to store them.
    /// </summary>
    internal static class ProductEditor
    {
        private const BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private static Form _main;
        private static object _dp;              // ScrewUI.DrawPoint
        private static PictureBox _pic;
        private static int _drag = -1;
        private static Point _dragFrom;
        private static bool _dragMoved;
        private static Button _startBtn;
        private static string _startText;

        public static void Attach(Form main)
        {
            _main = main;
            if (!TryHook())
            {
                // DrawPoint is created when the product page is initialised; retry when tabs change
                var tabs = Field<TabControl>(main, "tabControl1");
                if (tabs != null) tabs.SelectedIndexChanged += (s, e) => TryHook();
            }
        }

        private static bool TryHook()
        {
            if (_dp != null) return true;
            try
            {
                object dp = Field<object>(_main, "screwPosition");
                if (dp == null) return false;
                var pic = Field<PictureBox>(dp, "pic");
                if (pic == null) return false;
                _dp = dp;
                _pic = pic;
                // added after DrawPoint's own handlers -> run after them
                pic.MouseDown += OnDown;
                pic.MouseMove += OnMove;
                pic.MouseUp += OnUp;

                _startBtn = Field<Button>(_main, "button18");          // Start to add screws
                if (_startBtn != null) { _startText = _startBtn.Text; _startBtn.Click += (s, e) => UpdateStartText(); }
                var stop = Field<Button>(_main, "button16");           // Stop add
                if (stop != null) stop.Click += (s, e) => UpdateStartText();
                var taskBox = Field<ComboBox>(_main, "comboBox8");      // Task (next to Add)
                if (taskBox != null) taskBox.SelectedIndexChanged += (s, e) => UpdateStartText();
                TranslateMenu(pic);
                Hooks.Log("ParamGuard: product editor attached");
                return true;
            }
            catch (Exception ex)
            {
                Hooks.Log("ParamGuard: product editor error " + ex.Message);
                return true;   // do not retry endlessly
            }
        }

        // ------------------------------------------------------------ mouse
        private static void OnDown(object sender, MouseEventArgs e)
        {
            try
            {
                var pts = Points();
                if (pts == null) return;
                if (e.Button == MouseButtons.Right) { UpdateStartText(); return; }   // right click ends add/move mode
                if (e.Button != MouseButtons.Left) return;

                if (Flag("drawUnit"))
                {
                    // ScrewUI has just added the clicked point at the end of the list with task 0
                    if (pts.Count > 0)
                    {
                        short task = SelectedTask();
                        pts[pts.Count - 1].TaskNumber = task;
                        Call("LoadProductGridView");
                        Invalidate();
                        Hooks.Log("ProductEdit: screw " + pts.Count + " added with task " + task);
                    }
                    UpdateStartText();
                    return;
                }
                if (Flag("moveUnit")) return;   // ScrewUI's own "move" mode keeps working

                int i = HitTest(pts, e.Location);
                if (i < 0) return;
                _drag = i;
                _dragFrom = e.Location;
                _dragMoved = false;
                ClearFrame();
            }
            catch (Exception ex) { Hooks.Log("ProductEdit: mouse error " + ex.Message); }
        }

        private static void OnMove(object sender, MouseEventArgs e)
        {
            try
            {
                if (_drag < 0 || (e.Button & MouseButtons.Left) == 0) return;
                var pts = Points();
                if (pts == null || _drag >= pts.Count) { _drag = -1; return; }
                if (!_dragMoved && Math.Abs(e.X - _dragFrom.X) + Math.Abs(e.Y - _dragFrom.Y) < 4) return;
                _dragMoved = true;
                float x = Math.Max(0, Math.Min(_pic.ClientSize.Width - 1, e.X));
                float y = Math.Max(0, Math.Min(_pic.ClientSize.Height - 1, e.Y));
                pts[_drag].PixelPoint = new PointF(x, y);
                Call("ChangePoistion");
                ClearFrame();
                Invalidate();
            }
            catch (Exception ex) { Hooks.Log("ProductEdit: drag error " + ex.Message); _drag = -1; }
        }

        private static void OnUp(object sender, MouseEventArgs e)
        {
            if (_drag < 0) return;
            int i = _drag;
            _drag = -1;
            try
            {
                ClearFrame();
                if (_dragMoved)
                {
                    Call("LoadProductGridView");
                    Call("PointSelected", i);
                    Hooks.Log("ProductEdit: screw " + (i + 1) + " moved");
                }
                Invalidate();
            }
            catch (Exception ex) { Hooks.Log("ProductEdit: drop error " + ex.Message); }
        }

        // ------------------------------------------------------------ helpers
        internal static short SelectedTask()
        {
            var box = Field<ComboBox>(_main, "comboBox8");
            int i = box == null ? 0 : box.SelectedIndex;
            return (short)(i < 0 ? 0 : i);
        }

        private static void UpdateStartText()
        {
            if (_startBtn == null) return;
            _startBtn.Text = Flag("drawUnit")
                ? T.S("Adding: Task " + SelectedTask() + "  (click picture)", "添加中：任务 " + SelectedTask() + "（点击图片）")
                : _startText;
        }

        private static int HitTest(List<PointData> pts, Point p)
        {
            int rad = 30;
            try { rad = Convert.ToInt32(_dp.GetType().GetField("rad", Inst).GetValue(_dp)); } catch { }
            var r = new RectangleF(p.X - rad / 2f, p.Y - rad / 2f, rad, rad);
            for (int i = pts.Count - 1; i >= 0; i--)          // topmost (last drawn) first
                if (r.Contains(pts[i].PixelPoint)) return i;
            return -1;
        }

        private static void ClearFrame()
        {
            try
            {
                object frame = _dp.GetType().GetField("picSelectFrame", Inst).GetValue(_dp);
                frame.GetType().GetField("area", Inst).SetValue(frame, RectangleF.Empty);
            }
            catch { }
        }

        private static void TranslateMenu(PictureBox pic)
        {
            if (pic.ContextMenu == null) return;
            bool cn = false;
            try { cn = GlobalData.IniStatusData.SystemData.Language == 0; } catch { }
            if (cn) return;
            var map = new Dictionary<string, string>
            {
                { "添加螺丝", "Add screws (task from Task box)" }, { "移动螺丝", "Move screw" }, { "删除螺丝", "Delete screw" },
                { "删除全部螺丝", "Delete all screws" }, { "设置任务", "Set task" }, { "获取坐标", "Get position" },
                { "添加产品图", "Set product image" }, { "清除产品图", "Clear product image" }
            };
            foreach (MenuItem mi in pic.ContextMenu.MenuItems)
            {
                string en;
                if (map.TryGetValue(mi.Text, out en)) mi.Text = en;
            }
        }

        private static List<PointData> Points() { return _dp == null ? null : Field<List<PointData>>(_dp, "dPoint"); }

        private static bool Flag(string name)
        {
            try { return (bool)_dp.GetType().GetField(name, Inst).GetValue(_dp); } catch { return false; }
        }

        private static void Call(string method, params object[] args)
        {
            foreach (var m in _dp.GetType().GetMethods(Inst))
                if (m.Name == method && m.GetParameters().Length == args.Length) { m.Invoke(_dp, args); return; }
        }

        private static void Invalidate()
        {
            _pic.Invalidate();
            var show = Field<PictureBox>(_dp, "pictureShow");
            if (show != null) show.Invalidate();
        }

        private static TV Field<TV>(object o, string name) where TV : class
        {
            var f = o.GetType().GetField(name, Inst);
            return f == null ? null : f.GetValue(o) as TV;
        }
    }
}
