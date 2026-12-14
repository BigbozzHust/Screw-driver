// TEST-ONLY copy of the relevant parts of ScrewUI.DrawPoint / SelectFrame (same field and method names,
// same mouse handling order as the vendor code). Never shipped.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using ScrewModel;

namespace ScrewUI
{
    public class SelectFrame
    {
        private RectangleF area = RectangleF.Empty;
        public RectangleF Area { get { return area; } }
        public void MouseDown(PointF pf) { area = new RectangleF(pf, SizeF.Empty); }
        public void MouseMove(PointF pf, bool capture) { if (capture) { area.Width = pf.X - area.X; area.Height = pf.Y - area.Y; } }
        public void MouseUp(PointF pf) { }
    }

    public class DrawPoint
    {
        private PictureBox pic; private PictureBox pictureShow; private DataGridView dtGrid;
        public List<PointData> dPoint;
        private SelectFrame picSelectFrame = new SelectFrame();
        private bool drawUnit, moveUnit;
        private int rad = 30, selectIndex = -1;
        public int GridReloads;
        public DrawPoint(PictureBox pBox, PictureBox pBox1, DataGridView dt)
        {
            pic = pBox; pictureShow = pBox1; dtGrid = dt;
            var ctx = new ContextMenu(); pic.ContextMenu = ctx;
            ctx.MenuItems.Add(new MenuItem("添加螺丝", AddPoint));
            ctx.MenuItems.Add(new MenuItem("移动螺丝", MovePoint));
            ctx.MenuItems.Add(new MenuItem("设置任务", (s, e) => { }));
            pic.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    ClickedOnPoint(e.X, e.Y);
                    if (drawUnit) AddPointToEnd(e.X, e.Y);
                    else if (moveUnit) { }
                    else picSelectFrame.MouseDown(new PointF(e.X, e.Y));
                }
                if (e.Button == MouseButtons.Right) { drawUnit = false; moveUnit = false; }
            };
            pic.MouseMove += (s, e) => picSelectFrame.MouseMove(new PointF(e.X, e.Y), e.Button == MouseButtons.Left);
            pic.MouseUp += (s, e) => picSelectFrame.MouseUp(new PointF(e.X, e.Y));
        }
        public void BlingData(ProductList p) { dPoint = p.PointList; }
        private void ClickedOnPoint(float x, float y)
        {
            selectIndex = -1;
            var r = new RectangleF(x - rad / 2, y - rad / 2, rad, rad);
            for (int i = 0; i < dPoint.Count; i++) if (r.Contains(dPoint[i].PixelPoint)) { PointSelected(i); break; }
        }
        private void AddPointToEnd(float X, float Y) { var p = new PointData(); p.PixelPoint.X = X; p.PixelPoint.Y = Y; dPoint.Add(p); ChangePoistion(); LoadProductGridView(); }
        private void ChangePoistion()
        {
            float w = (float)pictureShow.Width / pic.Width, h = (float)pictureShow.Height / pic.Height;
            foreach (var p in dPoint) { p.PixelPointShow.X = w * p.PixelPoint.X; p.PixelPointShow.Y = h * p.PixelPoint.Y; }
        }
        private void LoadProductGridView() { GridReloads++; dtGrid.Rows.Clear(); foreach (var p in dPoint) dtGrid.Rows.Add((object)p.TaskNumber.ToString()); }
        private void PointSelected(int index) { selectIndex = index; }
        public void AddPoint(object sender, EventArgs e) { drawUnit = true; }
        public void CancelAddPoint(object sender, EventArgs e) { drawUnit = false; }
        public void MovePoint(object sender, EventArgs e) { moveUnit = true; }
        public RectangleF FrameArea { get { return picSelectFrame.Area; } }
    }
}
