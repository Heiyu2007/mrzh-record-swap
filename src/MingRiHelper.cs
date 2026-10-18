// 明日助手 v1.2   by 许灵
// 原理：mklink /J 把游戏 Record 目录重定向到全新空目录（1、2、3…递增，绝不复用旧的），
//       游戏写出文件名的瞬间就抢：删联接 → 建真 Record → 把自己的文件改名放进去。
//       完成后不再修补（游戏自己会读取更正），并删掉这次用的递增目录（下次又从 1 开始）。
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MingRiHelper
{
    // ───────────────────────────── 主题 ─────────────────────────────
    internal static class T
    {
        public static bool Dark = false;

        public static Color Window { get { return Dark ? Color.FromArgb(20, 22, 28) : Color.FromArgb(238, 244, 253); } }
        public static Color CardFill { get { return Dark ? Color.FromArgb(168, 30, 34, 44) : Color.FromArgb(140, 255, 255, 255); } }
        public static Color CardBorder { get { return Dark ? Color.FromArgb(58, 66, 84, 106) : Color.FromArgb(110, 255, 255, 255); } }
        public static Color InputBg { get { return Dark ? Color.FromArgb(26, 30, 40) : Color.FromArgb(250, 252, 255); } }
        public static Color InputBorder { get { return Dark ? Color.FromArgb(255, 46, 52, 68) : Color.FromArgb(255, 210, 226, 246); } }
        public static Color Text { get { return Dark ? Color.FromArgb(236, 239, 247) : Color.FromArgb(22, 35, 58); } }
        public static Color Sub { get { return Dark ? Color.FromArgb(146, 156, 178) : Color.FromArgb(88, 104, 130); } }
        public static Color Hint { get { return Dark ? Color.FromArgb(150, 160, 182) : Color.FromArgb(150, 166, 192); } }
        public static Color Accent { get { return Dark ? Color.FromArgb(74, 140, 255) : Color.FromArgb(47, 107, 255); } }
        public static Color AccentHover { get { return Dark ? Color.FromArgb(98, 160, 255) : Color.FromArgb(70, 128, 255); } }
        public static Color AccentDown { get { return Dark ? Color.FromArgb(56, 112, 224) : Color.FromArgb(36, 88, 222); } }
        public static Color Green { get { return Dark ? Color.FromArgb(52, 216, 170) : Color.FromArgb(22, 163, 74); } }
        public static Color Warn { get { return Dark ? Color.FromArgb(255, 184, 76) : Color.FromArgb(217, 119, 6); } }
        public static Color Danger { get { return Dark ? Color.FromArgb(242, 100, 100) : Color.FromArgb(200, 40, 40); } }
        public static Color LogText { get { return Dark ? Color.FromArgb(180, 196, 218) : Color.FromArgb(56, 72, 100); } }
        public static Color TitBarFill { get { return Dark ? Color.FromArgb(175, 22, 25, 32) : Color.FromArgb(190, 255, 255, 255); } }
        public static Color HoverBg { get { return Dark ? Color.FromArgb(60, 255, 255, 255) : Color.FromArgb(46, 30, 60, 110); } }

        public const string FontName = "微软雅黑";
        public static readonly Font FontNormal = new Font(FontName, 8F);
        public static readonly Font FontSmall = new Font(FontName, 7.5F);
        public static readonly Font FontTiny = new Font(FontName, 6.5F);
        public static readonly Font FontBold = new Font(FontName, 8.5F, FontStyle.Bold);
        public static readonly Font FontTitle = new Font(FontName, 9F, FontStyle.Bold);
        public static readonly Font FontState = new Font(FontName, 9.5F, FontStyle.Bold);
        public static readonly Font FontMono = new Font("Consolas", 7.5F);
    }

    // ───────────────────────────── 自绘控件 ─────────────────────────────
    internal class RoundPanel : Panel
    {
        public int Radius = 12;
        public Color Fill = Color.White;
        public Color Border = Color.Gray;

        public RoundPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        public static GraphicsPath Round(Rectangle r, int radius)
        {
            GraphicsPath gp = new GraphicsPath();
            if (radius <= 0) { gp.AddRectangle(r); return gp; }
            int d = radius * 2;
            if (r.Width < d) d = r.Width;
            if (r.Height < d) d = r.Height;
            gp.AddArc(r.X, r.Y, d, d, 180, 90);
            gp.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            gp.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            gp.CloseFigure();
            return gp;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath gp = Round(r, Radius))
            {
                using (SolidBrush b = new SolidBrush(Fill)) g.FillPath(b, gp);
                if (Border.A > 0)
                {
                    using (Pen p = new Pen(Border)) g.DrawPath(p, gp);
                }
            }
            base.OnPaint(e);
        }
    }

    internal sealed class FlatButton : Control
    {
        private bool _hover, _down;
        public Color Fill = Color.SteelBlue;
        public Color FillHover = Color.CornflowerBlue;
        public Color FillDown = Color.RoyalBlue;
        public Color TextColor = Color.White;
        public int Radius = 8;

        public FlatButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.StandardClick |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Font = T.FontNormal;
            Size = new Size(72, 28);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color fill = _down ? FillDown : (_hover ? FillHover : Fill);
            if (fill.A > 0)
            {
                using (GraphicsPath gp = RoundPanel.Round(new Rectangle(0, 0, Width - 1, Height - 1), Radius))
                using (SolidBrush b = new SolidBrush(fill))
                    g.FillPath(b, gp);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, TextColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    // 标题栏用的线型图标按钮（无底色，悬停才淡背景）
    internal sealed class IconButton : Control
    {
        public enum Glyph { Minus, Cross, Moon, Sun, Gear }
        private bool _hover, _down;
        public Glyph Icon = Glyph.Minus;
        public Color Strokes = Color.Gray;
        public Color HoverBg = Color.FromArgb(40, 120, 120, 120);
        public Color HoverDanger = Color.FromArgb(220, 70, 70);

        public IconButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.StandardClick |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Size = new Size(30, 26);
            Font = T.FontTiny;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (_hover || _down)
            {
                Color bg = (Icon == Glyph.Cross && _hover) ? Color.FromArgb(70, HoverDanger) : HoverBg;
                using (GraphicsPath gp = RoundPanel.Round(new Rectangle(0, 0, Width - 1, Height - 1), 8))
                using (SolidBrush b = new SolidBrush(bg))
                    g.FillPath(b, gp);
            }

            float cx = Width / 2f, cy = Height / 2f;
            using (Pen p = new Pen(Strokes, 1.6f))
            {
                p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                switch (Icon)
                {
                    case Glyph.Minus:
                        g.DrawLine(p, cx - 5, cy, cx + 5, cy);
                        break;
                    case Glyph.Cross:
                        g.DrawLine(p, cx - 5, cy - 5, cx + 5, cy + 5);
                        g.DrawLine(p, cx - 5, cy + 5, cx + 5, cy - 5);
                        break;
                    case Glyph.Moon:
                        using (GraphicsPath mp = new GraphicsPath())
                        {
                            mp.AddEllipse(cx - 6, cy - 6, 12, 12);
                            mp.AddEllipse(cx - 3, cy - 8, 11, 11);   // 交替填充 → 月牙
                            using (SolidBrush b = new SolidBrush(Strokes))
                                g.FillPath(b, mp);
                        }
                        break;
                    case Glyph.Sun:
                        using (SolidBrush b = new SolidBrush(Strokes))
                            g.FillEllipse(b, cx - 3.5f, cy - 3.5f, 7, 7);
                        for (int i = 0; i < 8; i++)
                        {
                            double a = Math.PI * i / 4;
                            float x1 = cx + (float)Math.Cos(a) * 6.5f, y1 = cy + (float)Math.Sin(a) * 6.5f;
                            float x2 = cx + (float)Math.Cos(a) * 9f, y2 = cy + (float)Math.Sin(a) * 9f;
                            g.DrawLine(p, x1, y1, x2, y2);
                        }
                        break;                    case Glyph.Gear:
                        using (Pen gp2 = new Pen(Strokes, 1.5f))
                            g.DrawEllipse(gp2, cx - 4.2f, cy - 4.2f, 8.4f, 8.4f);
                        using (SolidBrush gb = new SolidBrush(Strokes))
                            g.FillEllipse(gb, cx - 1.5f, cy - 1.5f, 3f, 3f);
                        for (int i = 0; i < 8; i++)
                        {
                            double ga = Math.PI * i / 4;
                            float gx1 = cx + (float)Math.Cos(ga) * 5.8f, gy1 = cy + (float)Math.Sin(ga) * 5.8f;
                            float gx2 = cx + (float)Math.Cos(ga) * 8.2f, gy2 = cy + (float)Math.Sin(ga) * 8.2f;
                            g.DrawLine(p, gx1, gy1, gx2, gy2);
                        }
                        break;
                }
            }
        }
    }

    internal sealed class ArrowDown : Control
    {
        public Color Strokes = Color.Gray;

        public ArrowDown()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float cx = Width / 2f, cy = Height / 2f;
            using (Pen p = new Pen(Strokes, 1.4f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                g.DrawLines(p, new PointF[] {
                    new PointF(cx - 3.5f, cy - 1.6f),
                    new PointF(cx, cy + 2.0f),
                    new PointF(cx + 3.5f, cy - 1.6f)
                });
            }
        }
    }
    // 整条选择行：圆点 + 标签 + 状态 + 右侧「选择」胶囊，和「已完成」那一栏同款
    internal sealed class SlotRow : RoundPanel
    {
        public string TagText = "";
        public string Value = "待选择";
        public bool Ready = false;
        public Color TagColor = Color.Gray;
        public Color DotColor = Color.Gray;
        public Color DragHintColor = Color.FromArgb(150, 150, 150);
        public bool ShowDragHint = false;
        public string PillText = "选择";
        public bool ShowDot = true;
        public bool ShowPill = true;
        public string RightText = "";
        public Color RightColor = Color.Gray;
        public int TagWidth = 48;

        public SlotRow()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            Cursor = Cursors.Hand;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int tx = 10;
            if (ShowDot)
            {
                float cx = 10f, cy = Height / 2f;
                using (SolidBrush halo = new SolidBrush(Color.FromArgb(46, DotColor)))
                    g.FillEllipse(halo, cx - 8, cy - 8, 16, 16);
                using (SolidBrush b = new SolidBrush(DotColor))
                    g.FillEllipse(b, cx - 4f, cy - 4f, 8, 8);
                tx = 18;
            }
            TextRenderer.DrawText(g, TagText, T.FontTiny, new Rectangle(tx, 0, TagWidth, Height), TagColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            Color vc = Ready ? T.Green : T.Hint;
            int vx = tx + 1 + TagWidth;
            int vw = TextRenderer.MeasureText(Value, T.FontTiny).Width;
            TextRenderer.DrawText(g, Value, T.FontTiny, new Rectangle(vx, 0, Width - vx - 8, Height), vc,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            if (ShowDragHint)
            {
                TextRenderer.DrawText(g, "可拖拽", T.FontTiny,
                    new Rectangle(vx, 0, 40, Height), DragHintColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }

            if (ShowPill)
            {
                Rectangle pill = new Rectangle(Width - 42, (Height - 18) / 2, 36, 18);
                using (GraphicsPath gp = RoundPanel.Round(pill, 5))
                using (SolidBrush b = new SolidBrush(T.Accent))
                    g.FillPath(b, gp);
                TextRenderer.DrawText(g, PillText, T.FontTiny, pill, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            else if (!string.IsNullOrEmpty(RightText))
            {
                TextRenderer.DrawText(g, RightText, T.FontTiny,
                    new Rectangle(Width - 78, 0, 70, Height), RightColor,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
    }
    internal sealed class Dot : Control
    {
        public Color DotColor = Color.Gray;

        public Dot()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int s = Math.Min(Width, Height);
            float cx = Width / 2f, cy = Height / 2f;
            using (SolidBrush halo = new SolidBrush(Color.FromArgb(48, DotColor)))
                g.FillEllipse(halo, cx - s / 2f, cy - s / 2f, s, s);
            float d = s * 0.52f;
            using (SolidBrush b = new SolidBrush(DotColor))
                g.FillEllipse(b, cx - d / 2f, cy - d / 2f, d, d);
        }
    }

    // 标题栏：自带标题文字绘制
    internal sealed class TitleBar : RoundPanel
    {
        public string Title = "明日助手";
        public string Ver = "v1.2";
        public string By = "by 许灵";

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            TextRenderer.DrawText(g, Title, T.FontTitle, new Rectangle(28, 0, 200, Height), T.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            int tw = TextRenderer.MeasureText(Title, T.FontTitle).Width;
            TextRenderer.DrawText(g, Ver, T.FontTiny, new Rectangle(30 + tw, 1, 40, Height), T.Sub,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            int vw = TextRenderer.MeasureText(Ver, T.FontTiny).Width;
            TextRenderer.DrawText(g, By, T.FontTiny, new Rectangle(32 + tw + vw, 1, 90, Height), T.Hint,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }
    // 状态卡片：自带状态文字绘制（不用透明 Label，避免透出壁纸）
    internal sealed class StatePanel : RoundPanel
    {
        public string State = "待命";
        public Color StateColor = Color.Gray;
        public string Sub = "";
        public Font StateFont = T.FontState;
        public Font SubFont = T.FontSmall;

        public StatePanel()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float dcx = 18f, dcy = Height / 2f;
            using (SolidBrush halo = new SolidBrush(Color.FromArgb(46, StateColor)))
                g.FillEllipse(halo, dcx - 9, dcy - 9, 18, 18);
            using (SolidBrush db = new SolidBrush(StateColor))
                g.FillEllipse(db, dcx - 4.5f, dcy - 4.5f, 9, 9);
            TextRenderer.DrawText(g, State, StateFont, new Rectangle(33, 0, Width - 40, Height), StateColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            if (!string.IsNullOrEmpty(Sub))
            {
                int sw = TextRenderer.MeasureText(State, StateFont).Width;
                TextRenderer.DrawText(g, Sub, SubFont, new Rectangle(41 + sw, 0, Width - 49 - sw, Height), T.Sub,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            }
        }
    }
    internal sealed class PlayBadge : Control
    {
        public PlayBadge()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath gp = RoundPanel.Round(new Rectangle(0, 0, Width - 1, Height - 1), 7))
            using (SolidBrush b = new SolidBrush(T.Accent))
                g.FillPath(b, gp);
            PointF[] tri = new PointF[] {
                new PointF(Width * 0.38f, Height * 0.28f),
                new PointF(Width * 0.38f, Height * 0.72f),
                new PointF(Width * 0.74f, Height * 0.50f)
            };
            using (SolidBrush w = new SolidBrush(Color.White))
                g.FillPolygon(w, tri);
        }
    }

    // 透明背景的日志视图（能透出壁纸）
    internal sealed class TransparentLog : Control
    {
        private readonly List<string> _lines = new List<string>();
        private int _scrollUp = 0;
        public string Placeholder = "";

        public TransparentLog()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = T.FontMono;
        }

        public void Clear() { _lines.Clear(); _scrollUp = 0; Invalidate(); }

        public void SetLines(List<string> lines)
        {
            _lines.Clear();
            if (lines != null) _lines.AddRange(lines);
            if (_lines.Count > 400) _lines.RemoveRange(0, _lines.Count - 400);
            _scrollUp = 0;
            Invalidate();
        }

        public void Add(string line)
        {
            _lines.Add(line);
            if (_lines.Count > 400) _lines.RemoveRange(0, _lines.Count - 400);
            if (_scrollUp == 0) Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            _scrollUp += e.Delta > 0 ? 3 : -3;
            if (_scrollUp < 0) _scrollUp = 0;
            if (_scrollUp > Math.Max(0, _lines.Count - 1)) _scrollUp = Math.Max(0, _lines.Count - 1);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (_lines.Count == 0 && !string.IsNullOrEmpty(Placeholder))
            {
                TextRenderer.DrawText(g, Placeholder, T.FontSmall, new Rectangle(4, 6, Width - 10, 20),
                    T.Hint, TextFormatFlags.Left | TextFormatFlags.NoPadding);
                return;
            }
            float lineH = Font.GetHeight(g) + 2f;
            int fit = Math.Max(1, (int)((Height - 8) / lineH));
            int end = _lines.Count - _scrollUp;
            int start = Math.Max(0, end - fit);
            float y = 4;
            for (int i = start; i < end && y < Height - lineH + 4; i++)
            {
                TextRenderer.DrawText(g, _lines[i], Font, new Rectangle(2, (int)y, Width - 6, (int)lineH),
                    T.LogText, TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                y += lineH;
            }
        }
    }

    // ───────────────────────────── 使用方法教程窗口 ─────────────────────────────
    internal sealed class TutorialForm : Form
    {
        private static readonly string[] Steps = new string[]
        {
            "① 先在本程序里选中「游戏目录」，再选中要替换的照片或视频。",
            "② 照片 / 视频也可以直接拖到本窗口上，拖进来就算选中。",
            "③ 打开游戏 → 主页 → 主页相册 → 选中三张以上照片 → 点「智能成片」。",
            "④ 名片里的图片比例不对或上传失败：点本程序的「改比例」，一键补成 16:9（画面不变形，只加黑边），改完自动替换。",
            "⑤ 之后不用管：游戏一写出文件，本程序立刻替换，用完的工作目录自动删掉。"
        };

        private const int Pad = 16;
        private const int Width0 = 410;
        private readonly int[] _heights = new int[Steps.Length];
        private readonly IconButton _btnClose = new IconButton();
        private Bitmap _avatar;

        public TutorialForm()
        {
            Text = "使用方法";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            BackColor = T.Window;
            Font = T.FontNormal;

            int textW = Width0 - Pad * 2;
            int contentH = 0;
            for (int i = 0; i < Steps.Length; i++)
            {
                Size sz = TextRenderer.MeasureText(Steps[i], T.FontSmall, new Size(textW, int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                _heights[i] = sz.Height + 9;
                contentH += _heights[i];
            }
            ClientSize = new Size(Width0, 54 + contentH + 34);

            _btnClose.Icon = IconButton.Glyph.Cross;
            _btnClose.SetBounds(ClientSize.Width - 34, 8, 24, 22);
            _btnClose.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnClose.MouseUp += delegate { Close(); };
            Controls.Add(_btnClose);

            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("AppIco"))
                {
                    if (s != null)
                    {
                        // 用 48×48 的 DIB 帧（.NET 解析 PNG 帧会花屏，128/256 不可用）
                        using (Icon ic = new Icon(s, 48, 48)) _avatar = ic.ToBitmap();
                    }
                }
            }
            catch { }

            MouseDown += delegate(object o, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                ReleaseCapture();
                SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
            };

            KeyPreview = true;
            KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };
        }

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath gp = RoundPanel.Round(new Rectangle(0, 0, Width - 1, Height - 1), 12))
            {
                using (SolidBrush b = new SolidBrush(T.Window)) g.FillPath(b, gp);
                using (Pen p = new Pen(T.CardBorder)) g.DrawPath(p, gp);
            }

            if (_avatar != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                using (GraphicsPath clip = RoundPanel.Round(new Rectangle(Pad, 14, 26, 26), 7))
                {
                    Region old = g.Clip;
                    g.SetClip(clip);
                    g.DrawImage(_avatar, new Rectangle(Pad - 3, 11, 32, 32));
                    g.Clip = old;
                }
            }
            TextRenderer.DrawText(g, "使用方法", T.FontState, new Rectangle(Pad + 32, 14, Width - Pad - 60, 26), T.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            int y = 48;
            for (int i = 0; i < Steps.Length; i++)
            {
                TextRenderer.DrawText(g, Steps[i], T.FontSmall, new Rectangle(Pad, y, Width - Pad * 2, _heights[i]), T.Text,
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.Left);
                y += _heights[i];
            }

            TextRenderer.DrawText(g, "模式：相册名片　·　Esc 关闭", T.FontTiny,
                new Rectangle(Pad, Height - 24, Width - Pad * 2, 18), T.Hint,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }
    }

    // ───────────────────────────── 开屏：是否加入作者 QQ 群 ─────────────────────────────
    internal sealed class GroupPromptForm : Form
    {
        private const int W = 344;
        private const int H = 170;
        private readonly FlatButton _btnYes = new FlatButton();
        private readonly FlatButton _btnNo = new FlatButton();
        private Bitmap _avatar;

        public GroupPromptForm()
        {
            Text = "加入作者QQ群";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            BackColor = T.Window;
            Font = T.FontNormal;
            ClientSize = new Size(W, H);

            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("AppIco"))
                {
                    if (s != null)
                    {
                        // 48×48 是 DIB 帧，.NET 的 Icon 解析 PNG 帧会花屏
                        using (Icon ic = new Icon(s, 48, 48)) _avatar = ic.ToBitmap();
                    }
                }
            }
            catch { }

            _btnNo.Text = "以后再说";
            _btnNo.Font = T.FontTiny;
            _btnNo.Radius = 7;
            _btnNo.Fill = T.Dark ? Color.FromArgb(52, 58, 74) : Color.FromArgb(232, 238, 250);
            _btnNo.FillHover = T.Dark ? Color.FromArgb(76, 84, 104) : Color.FromArgb(214, 225, 244);
            _btnNo.FillDown = _btnNo.FillHover;
            _btnNo.TextColor = T.Sub;
            _btnNo.SetBounds(W - 196, H - 46, 90, 28);
            _btnNo.MouseUp += delegate { DialogResult = DialogResult.No; };
            Controls.Add(_btnNo);

            _btnYes.Text = "现在加群";
            _btnYes.Font = T.FontSmall;
            _btnYes.Radius = 7;
            _btnYes.Fill = T.Accent;
            _btnYes.FillHover = T.AccentHover;
            _btnYes.FillDown = T.AccentDown;
            _btnYes.TextColor = Color.White;
            _btnYes.SetBounds(W - 100, H - 46, 84, 28);
            _btnYes.MouseUp += delegate { DialogResult = DialogResult.Yes; };
            Controls.Add(_btnYes);

            MouseDown += delegate(object o, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                ReleaseCapture();
                SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
            };

            KeyPreview = true;
            KeyDown += delegate(object o, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.No;
            };
        }

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath gp = RoundPanel.Round(new Rectangle(0, 0, Width - 1, Height - 1), 12))
            {
                using (SolidBrush b = new SolidBrush(T.Window)) g.FillPath(b, gp);
                using (Pen p = new Pen(T.CardBorder)) g.DrawPath(p, gp);
            }

            if (_avatar != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                using (GraphicsPath clip = RoundPanel.Round(new Rectangle(18, 18, 34, 34), 9))
                {
                    Region old = g.Clip;
                    g.SetClip(clip);
                    g.DrawImage(_avatar, new Rectangle(15, 15, 40, 40));
                    g.Clip = old;
                }
            }

            TextRenderer.DrawText(g, "加入作者 QQ 群", T.FontState, new Rectangle(62, 18, W - 62 - 16, 24), T.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            TextRenderer.DrawText(g, "群里第一时间发新版本、使用说明，也能直接反馈问题。",
                T.FontSmall, new Rectangle(18, 62, W - 36, 20), T.Sub,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            TextRenderer.DrawText(g, "要现在加群吗？", T.FontSmall, new Rectangle(18, 84, W - 36, 20), T.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            TextRenderer.DrawText(g, "点了以后不再提示", T.FontTiny, new Rectangle(18, H - 42, 120, 22), T.Hint,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }
    }

    // ───────────────────────────── 资源管理器风格的选择框 ─────────────────────────────
    internal static class FilePicker
    {
        [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileOpenDialog
        {
            [PreserveSig] int Show(IntPtr parent);
            void SetFileTypes(uint cFileTypes, IntPtr rgFilterSpec);
            void SetFileTypeIndex(uint iFileType);
            void GetFileTypeIndex(out uint piFileType);
            void Advise(IntPtr pfde, out uint pdwCookie);
            void Unadvise(uint dwCookie);
            void SetOptions(uint fos);
            void GetOptions(out uint pfos);
            void SetDefaultFolder(IShellItem psi);
            void SetFolder(IShellItem psi);
            void GetFolder(out IShellItem ppsi);
            void GetCurrentSelection(out IShellItem ppsi);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string pszName);
            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string pszName);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string pszTitle);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string pszText);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
            void GetResult(out IShellItem ppsi);
            void AddPlace(IShellItem psi, int fdap);
            void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string pszDefaultExtension);
            void Close([MarshalAs(UnmanagedType.Error)] int hr);
            void SetClientGuid(ref Guid guid);
            void ClearClientData();
            void SetFilter(IntPtr pFilter);
        }

        [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem
        {
            void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
            void GetParent(out IShellItem ppsi);
            void GetDisplayName(uint sigdnName, [MarshalAs(UnmanagedType.LPWStr)] out string ppszName);
            void GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
            void Compare(IShellItem psi, uint hint, out int piOrder);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        private static extern void SHCreateItemFromParsingName(
            string pszPath, IntPtr pbc,
            [MarshalAs(UnmanagedType.LPStruct)] Guid riid,
            [MarshalAs(UnmanagedType.Interface)] out IShellItem ppv);

        public static string Pick(IntPtr owner, bool folder, string title, string initial)
        {
            const uint FOS_PICKFOLDERS = 0x20;
            const uint FOS_FORCEFILESYSTEM = 0x40;
            const uint FOS_FILEMUSTEXIST = 0x1000;
            const uint FOS_PATHMUSTEXIST = 0x800;
            const uint SIGDN_FILESYSPATH = 0x80058000;

            object com = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")));
            IFileOpenDialog dlg = (IFileOpenDialog)com;
            uint opts;
            dlg.GetOptions(out opts);
            opts |= FOS_FORCEFILESYSTEM | FOS_PATHMUSTEXIST;
            if (folder) { opts |= FOS_PICKFOLDERS; opts &= ~FOS_FILEMUSTEXIST; }
            else { opts |= FOS_FILEMUSTEXIST; opts &= ~FOS_PICKFOLDERS; }
            dlg.SetOptions(opts);
            dlg.SetTitle(title);

            if (!string.IsNullOrEmpty(initial))
            {
                try
                {
                    Guid iid = new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe");
                    string seed = folder ? initial : Path.GetDirectoryName(initial);
                    if (!string.IsNullOrEmpty(seed) && Directory.Exists(seed))
                    {
                        IShellItem item;
                        SHCreateItemFromParsingName(seed, IntPtr.Zero, iid, out item);
                        dlg.SetFolder(item);
                    }
                }
                catch { }
            }

            if (dlg.Show(owner) != 0) return null;
            IShellItem res;
            dlg.GetResult(out res);
            string path;
            res.GetDisplayName(SIGDN_FILESYSPATH, out path);
            return path;
        }
    }

    // ───────────────────────────── 入口 ─────────────────────────────
    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main(string[] args)
        {
            if (args != null && args.Length >= 4 && string.Equals(args[0], "--cli", StringComparison.OrdinalIgnoreCase))
            {
                CliRunner.Run(args);
                return;
            }
            try { SetProcessDPIAware(); }
            catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    internal static class CliRunner
    {
        public static void Run(string[] args)
        {
            string game = args[1];
            string media = args[2];
            int guard = 10;
            int.TryParse(args[3], out guard);

            StringBuilder buf = new StringBuilder();
            Watcher w = new Watcher(
                delegate(string line) { try { Console.WriteLine(line); } catch { } buf.AppendLine(line); },
                delegate(string st, Color c, string sub) { try { Console.WriteLine("[" + st + "] " + sub); } catch { } buf.AppendLine("[" + st + "] " + sub); });

            w.Start(game, media);
            DateTime end = DateTime.Now.AddSeconds(guard);
            while (DateTime.Now < end && w.Running) Thread.Sleep(200);
            w.Stop();

            try
            {
                File.WriteAllText(Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "last-run.log"), buf.ToString(), Encoding.UTF8);
            }
            catch { }
            Environment.ExitCode = w.Success ? 0 : 2;
        }
    }

    // ───────────────────────────── 主界面 ─────────────────────────────
    internal sealed class MainForm : Form
    {
        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        private const string HelpUrl = "https://qun.qq.com/universal-share/share?ac=1&authKey=9sWIOOkN9RJsrxn5suT4HahFCnQlV07p%2FBRY%2BVsBsoyzad4JkNQIDfJMq742ZfIA&busi_data=eyJncm91cENvZGUiOiIxNTc2Njk1NzYiLCJ0b2tlbiI6IlFzRFhjd1FLYm5rY3Yxc010TTBhbWU4ZG1aVlcxMjRwYXYzSjVDYWs4cERZUU8wSUh5OVFSenJOdEpTZVlUSXAiLCJ1aW4iOiIyMDgwNjE0NDAwIn0%3D&data=d5ISpTlC7ij9ZPvmv1PGuMHeANCTE4V2EnxktdqoKd2fQ9NKBlZ-5loI2xTMGHLzXefHFljfBDwfTN52ezDWAg&svctype=4&tempid=h5_group_info";
        private const string FfmpegUrl = "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip";

        private readonly SlotRow _rowGame = new SlotRow();
        private readonly SlotRow _rowMedia = new SlotRow();
        private readonly FlatButton _btnHelp = new FlatButton();
        private readonly FlatButton _btnGroup = new FlatButton();
        private readonly SlotRow _rowRatio = new SlotRow();
        private readonly Label _lblFoot = new Label();
        private readonly PlayBadge _badge = new PlayBadge();
        private readonly TitleBar _title = new TitleBar();
        private readonly StatePanel _stateCard = new StatePanel();
        private readonly RoundPanel _modeCard = new RoundPanel();
        private readonly Label _modeTag = new Label();
        private readonly Label _modeValue = new Label();
        private readonly ArrowDown _modeArrow = new ArrowDown();
        private readonly IconButton _btnMin = new IconButton();
        private readonly IconButton _btnClose = new IconButton();
        private readonly IconButton _btnSet = new IconButton();
        private readonly ToolTip _tip = new ToolTip();

        private readonly RoundPanel _settings = new RoundPanel();
        private readonly Label _setTitle = new Label();
        private readonly Label _rowLook = new Label();
        private readonly Label _rowTop = new Label();
        private readonly Label _rowErr = new Label();
        private readonly Label _rowAll = new Label();
        private readonly Label _rowGroup = new Label();
        private readonly FlatButton _btnLight = new FlatButton();
        private readonly FlatButton _btnDark = new FlatButton();
        private readonly FlatButton _btnTopMost = new FlatButton();
        private readonly FlatButton _btnExpErr = new FlatButton();
        private readonly FlatButton _btnExpAll = new FlatButton();
        private readonly FlatButton _btnGroupReset = new FlatButton();
        private readonly IconButton _btnSetClose = new IconButton();

        private readonly List<string> _all = new List<string>();
        private readonly List<string> _errors = new List<string>();
        private Watcher _watcher;
        private bool _suppressAuto;
        private bool _picking;
        private bool _converting;
        private bool _groupAsked;
        private Bitmap _wall;
        private string _gameFull = "";
        private string _mediaFull = "";
        private string _stateText = "待选择";
        private Color _stateColor = Color.Gray;
        private string _stateSub = "";

        public MainForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(320, 196);
            MinimumSize = new Size(300, 188);
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = T.Window;
            TopMost = true;
            Font = T.FontNormal;
            Text = "明日助手";
            try { Icon = LoadAppIcon(); }
            catch { }
            LoadWall();

            _title.Radius = 10;
            _title.SetBounds(0, 0, ClientSize.Width, 34);
            _title.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _title.MouseDown += DragMove;
            Controls.Add(_title);

            _badge.SetBounds(8, 9, 16, 16);
            _badge.MouseDown += DragMove;
            _title.Controls.Add(_badge);

            _btnSet.Icon = IconButton.Glyph.Gear;
            _btnSet.SetBounds(ClientSize.Width - 90, 6, 24, 22);
            _btnSet.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            Bind(_btnSet, delegate { ToggleSettings(); });
            Controls.Add(_btnSet);

            _btnMin.Icon = IconButton.Glyph.Minus;
            _btnMin.SetBounds(ClientSize.Width - 62, 6, 24, 22);
            _btnMin.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            Bind(_btnMin, delegate { WindowState = FormWindowState.Minimized; });
            Controls.Add(_btnMin);

            _btnClose.Icon = IconButton.Glyph.Cross;
            _btnClose.SetBounds(ClientSize.Width - 34, 6, 24, 22);
            _btnClose.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            Bind(_btnClose, delegate { Close(); });
            Controls.Add(_btnClose);
            _btnSet.BringToFront();
            _btnMin.BringToFront();
            _btnClose.BringToFront();

            // 两行选择条（和「已完成」同款）
            _rowGame.Radius = 9;
            _rowGame.TagText = "游戏目录";
            _rowGame.ShowPill = false;
            _rowGame.SetBounds(10, 38, 146, 30);
            _rowGame.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Bind(_rowGame, delegate { PickGameDir(); });
            _rowGame.MouseUp += RightPaste;
            Controls.Add(_rowGame);

            _rowMedia.Radius = 9;
            _rowMedia.TagText = "文件";
            _rowMedia.TagWidth = 22;
            _rowMedia.ShowDragHint = true;
            _rowMedia.ShowPill = false;
            _rowMedia.SetBounds(164, 38, 146, 30);
            _rowMedia.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Bind(_rowMedia, delegate { PickMedia(); });
            _rowMedia.MouseUp += RightPaste;
            Controls.Add(_rowMedia);

            // 更改模式
            _modeCard.Radius = 9;
            _modeCard.SetBounds(10, 72, 146, 28);
            _modeCard.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(_modeCard);

            _modeTag.Text = "更改模式";
            _modeTag.Font = T.FontTiny;
            _modeTag.AutoSize = false;
            _modeTag.BackColor = Color.Transparent;
            _modeTag.SetBounds(8, 0, 46, 28);
            _modeCard.Controls.Add(_modeTag);

            _modeValue.Text = "相册名片";
            _modeValue.Font = T.FontTiny;
            _modeValue.AutoSize = false;
            _modeValue.BackColor = Color.Transparent;
            _modeValue.TextAlign = ContentAlignment.MiddleRight;
            _modeValue.SetBounds(54, 0, 146 - 54 - 22, 28);
            _modeValue.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _modeCard.Controls.Add(_modeValue);

            _modeArrow.SetBounds(146 - 20, 0, 14, 28);
            _modeArrow.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _modeCard.Controls.Add(_modeArrow);

            // 状态
            _stateCard.Radius = 9;
            _stateCard.SetBounds(10, 106, ClientSize.Width - 20, 30);
            _stateCard.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(_stateCard);

            // 操作行
            _btnHelp.Text = "使用方法教程";
            _btnHelp.Font = T.FontTiny;
            _btnHelp.Radius = 6;
            _btnHelp.SetBounds(10, 144, 82, 20);
            Bind(_btnHelp, delegate { OpenHelp(); });
            Controls.Add(_btnHelp);

            // 教程旁边的加群入口（预留位，随时可改文案/尺寸）
            _btnGroup.Text = "加入QQ群";
            _btnGroup.Font = T.FontTiny;
            _btnGroup.Radius = 6;
            _btnGroup.SetBounds(96, 144, 66, 20);
            Bind(_btnGroup, delegate { OpenGroup(); });
            Controls.Add(_btnGroup);

            _rowRatio.Radius = 9;
            _rowRatio.TagText = "改比例";
            _rowRatio.TagWidth = 44;
            _rowRatio.ShowDot = false;
            _rowRatio.Value = "";
            _rowRatio.ShowPill = false;
            _rowRatio.RightText = "原版";
            _rowRatio.SetBounds(164, 72, 146, 28);
            Bind(_rowRatio, delegate { ConvertTo169(); });
            Controls.Add(_rowRatio);

            _lblFoot.Text = "若出现异常请导出错误日志和运行日志联系作者反馈";
            _lblFoot.Font = T.FontTiny;
            _lblFoot.AutoSize = false;
            _lblFoot.BackColor = Color.Transparent;
            _lblFoot.SetBounds(12, 170, ClientSize.Width - 24, 16);
            _lblFoot.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(_lblFoot);

            BuildSettings();

            EnableDrop(this);
            ApplyTheme();
            LoadConfig();
            RenderState();
            CenterSettings();
            SyncRows();

            Shown += delegate
            {
                if (_watcher == null && _gameFull.Length > 0 && _mediaFull.Length > 0)
                {
                    Note("已载入上次的路径，自动开始");
                    TryAutoStart();
                }
                // 开屏问一次要不要加群；问过就不再打扰（设置里可以重新打开）
                if (!_groupAsked) BeginInvoke(new Action(AskJoinGroup));
            };

            Resize += delegate { ApplyRoundRegion(); CenterSettings(); };
            ApplyRoundRegion();
        }

        private void Bind(Control c, Action action)
        {
            DateTime last = DateTime.MinValue;
            c.MouseUp += delegate(object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                DateTime now = DateTime.Now;
                if ((now - last).TotalMilliseconds < 800) return;
                last = now;
                action();
            };
        }

        // 右键：把剪贴板里的路径填进去
        private void RightPaste(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right) return;
            try
            {
                string txt = Clipboard.GetText().Trim().Trim('"');
                if (txt.Length == 0) return;
                if (Directory.Exists(txt))
                {
                    _gameFull = txt;
                    SyncRows();
                    SaveConfig();
                    TryAutoStart();
                }
                else if (File.Exists(txt))
                {
                    _mediaFull = txt;
                    SyncRows();
                    SaveConfig();
                    TryAutoStart();
                }
            }
            catch { }
        }

        private void SyncRows()
        {
            _rowGame.Value = _gameFull.Length > 0 ? "已选择" : "待选择";
            _rowGame.Ready = _gameFull.Length > 0;
            _rowGame.DotColor = _gameFull.Length > 0 ? T.Green : T.Sub;
            _rowGame.Invalidate();
            _tip.SetToolTip(_rowGame, _gameFull.Length > 0 ? _gameFull : "左键选择 · 右键粘贴路径");

            _rowMedia.Value = _mediaFull.Length > 0 ? "已选择" : "待选择";
            _rowMedia.Ready = _mediaFull.Length > 0;
            _rowMedia.DotColor = _mediaFull.Length > 0 ? T.Green : T.Sub;
            _rowMedia.Invalidate();
            _tip.SetToolTip(_rowMedia, _mediaFull.Length > 0 ? _mediaFull : "左键选择 · 右键粘贴路径");
        }

        private void OpenHelp()
        {
            try
            {
                using (TutorialForm f = new TutorialForm())
                {
                    f.TopMost = TopMost;
                    f.ShowDialog(this);
                }
            }
            catch (Exception ex) { Note("✗ 打开教程失败：" + ex.Message); }
        }

        // 打开作者 QQ 群（教程按钮右边那个，以及开屏提示都会走这里）
        private void OpenGroup()
        {
            try
            {
                Process.Start(new ProcessStartInfo(HelpUrl) { UseShellExecute = true });
                Note("已打开作者 QQ 群");
            }
            catch (Exception ex) { Note("✗ 打开 QQ 群失败：" + ex.Message); }
        }

        // 开屏：问一次要不要加群，问过就记住
        private void AskJoinGroup()
        {
            try
            {
                DialogResult r;
                using (GroupPromptForm f = new GroupPromptForm())
                {
                    f.TopMost = TopMost;
                    r = f.ShowDialog(this);
                }
                _groupAsked = true;
                SaveConfig();
                if (r == DialogResult.Yes) OpenGroup();
            }
            catch { }
        }

        // ── 一键改成 16:9 ──
        private void ConvertTo169()
        {
            if (_converting) return;
            if (_mediaFull.Length == 0 || !File.Exists(_mediaFull))
            {
                MessageBox.Show(this, "先在「文件」里选一个视频或图片", "还没选文件", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            EnsureFfmpeg(delegate(string ff)
            {
                if (ff == null)
                {
                    MessageBox.Show(this,
                        "下载 ffmpeg 失败或已取消。\n\n你也可以手动下载 ffmpeg.exe 放到程序目录下，再点一次「改比例」。",
                        "需要 ffmpeg", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                RunConvert169(ff);
            });
        }

        private void RunConvert169(string ff)
        {
            Size? sz = MediaSize(_mediaFull);
            if (sz == null) { Note("✗ 读不出素材尺寸"); return; }

            int w, h;
            CalcTarget(sz.Value.Width, sz.Value.Height, 16.0 / 9.0, out w, out h);

            string src = _mediaFull;
            string ext = Path.GetExtension(src);
            string outPath = Path.Combine(Path.GetDirectoryName(src),
                Path.GetFileNameWithoutExtension(src) + "_16x9" + ext);

            string vf = "scale=" + w + ":" + h + ":force_original_aspect_ratio=decrease,pad=" + w + ":" + h + ":(ow-iw)/2:(oh-ih)/2:black";
            string args = "-y -i \"" + src + "\" -vf \"" + vf + "\"";
            if (IsImageExt(ext)) args += " -frames:v 1 -q:v 2";
            else args += " -c:v libx264 -preset veryfast -crf 20 -c:a copy";
            args += " \"" + outPath + "\"";

            _converting = true;
            SetRatioState("修改中", false);
            Note("开始改 16:9：" + Path.GetFileName(src));

            Thread t = new Thread(delegate()
            {
                string output;
                int rc = RunProcess(ff, args, 900, out output);
                BeginInvoke(new Action(delegate
                {
                    _converting = false;
                    if (rc == 0 && File.Exists(outPath) && new FileInfo(outPath).Length > 0)
                    {
                        _mediaFull = outPath;
                        SyncRows();
                        SaveConfig();
                        TryAutoStart();
                        SetRatioState("已更改", true);
                        Note("已改成 16:9：" + w + "×" + h + " → " + Path.GetFileName(outPath));
                    }
                    else
                    {
                        SetRatioState("已更改", true);
                        Note("✗ 改比例失败（" + rc + "）：" + (output == null ? "" : output.Trim()));
                    }
                }));
            });
            t.IsBackground = true;
            t.Start();
        }

        private void SetRatioState(string state, bool enabled)
        {
            _rowRatio.RightText = state;
            if (state == "已更改") _rowRatio.RightColor = T.Green;
            else if (state == "修改中" || state == "下载中") _rowRatio.RightColor = T.Warn;
            else if (state == "失败") _rowRatio.RightColor = T.Danger;
            else _rowRatio.RightColor = T.Sub;
            _rowRatio.Enabled = enabled;
            _rowRatio.Invalidate();
        }
        // ── ffmpeg：找不到就自动下载 ──
        private void EnsureFfmpeg(Action<string> done)
        {
            string ff = FindFfmpeg();
            if (ff != null) { done(ff); return; }

            DialogResult r = MessageBox.Show(this,
                "改比例需要 ffmpeg（约 80MB，只需下载一次）。\n\n现在自动下载吗？",
                "下载 ffmpeg", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (r != DialogResult.Yes) { done(null); return; }

            _converting = true;
            SetRatioState("下载中", false);
            Note("开始下载 ffmpeg…");

            Thread t = new Thread(delegate()
            {
                string target = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "tools");
                string zipPath = Path.Combine(target, "ffmpeg_download.zip");
                string ok = null;
                try
                {
                    Directory.CreateDirectory(target);
                    using (WebClient wc = new WebClient())
                    {
                        wc.DownloadProgressChanged += delegate(object s, DownloadProgressChangedEventArgs ev)
                        {
                            int pct = ev.ProgressPercentage;
                            BeginInvoke(new Action(delegate { SetRatioState("下载" + pct + "%", false); }));
                        };
                        wc.DownloadFile(FfmpegUrl, zipPath);
                    }

                    using (ZipArchive ar = ZipFile.OpenRead(zipPath))
                    {
                        foreach (ZipArchiveEntry en in ar.Entries)
                        {
                            string n = en.FullName.Replace('\\', '/').ToLowerInvariant();
                            if (n.EndsWith("/bin/ffmpeg.exe"))
                            {
                                en.ExtractToFile(Path.Combine(target, "ffmpeg.exe"), true);
                                break;
                            }
                        }
                    }
                    try { File.Delete(zipPath); } catch { }
                    string cand = Path.Combine(target, "ffmpeg.exe");
                    if (File.Exists(cand)) ok = cand;
                }
                catch (Exception ex)
                {
                    try { File.Delete(zipPath); } catch { }
                    BeginInvoke(new Action(delegate { Note("✗ 下载 ffmpeg 失败：" + ex.Message); }));
                }

                BeginInvoke(new Action(delegate
                {
                    _converting = false;
                    SetRatioState("已更改", true);
                    if (ok != null) Note("ffmpeg 已就绪：" + ok);
                    done(ok);
                }));
            });
            t.IsBackground = true;
            t.Start();
        }

        private static Size? MediaSize(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".mp4" || ext == ".mov" || ext == ".m4v")
            {
                int[] s = Mp4Probe.Size(path);
                if (s != null) return new Size(s[0], s[1]);
            }
            try
            {
                using (Image img = Image.FromFile(path)) return new Size(img.Width, img.Height);
            }
            catch { }
            return null;
        }

        private static bool IsImageExt(string ext)
        {
            ext = ext.ToLowerInvariant();
            return ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp" || ext == ".gif";
        }

        private static void CalcTarget(int ow, int oh, double r, out int w, out int h)
        {
            if (r <= 0) { w = ow; h = oh; }
            else if ((double)ow / oh > r) { w = ow; h = (int)Math.Round(ow / r); }
            else { h = oh; w = (int)Math.Round(oh * r); }
            if (w < 2) w = 2;
            if (h < 2) h = 2;
            int maxSide = Math.Max(w, h);
            if (maxSide > 1920)
            {
                double f = 1920.0 / maxSide;
                w = (int)Math.Round(w * f);
                h = (int)Math.Round(h * f);
            }
            if (w < 2) w = 2;
            if (h < 2) h = 2;
            if ((w & 1) != 0) w--;
            if ((h & 1) != 0) h--;
        }

        private static string FindFfmpeg()
        {
            string dir = Path.GetDirectoryName(Application.ExecutablePath);
            string[] cands = new string[] {
                Path.Combine(dir, "ffmpeg.exe"),
                Path.Combine(dir, "tools", "ffmpeg.exe"),
                Path.Combine(dir, "bin", "ffmpeg.exe")
            };
            foreach (string c in cands) if (File.Exists(c)) return c;
            try
            {
                string pv = Environment.GetEnvironmentVariable("PATH");
                if (pv != null)
                {
                    foreach (string d in pv.Split(';'))
                    {
                        string dd = d.Trim().Trim('"');
                        if (dd.Length == 0) continue;
                        try
                        {
                            string f = Path.Combine(dd, "ffmpeg.exe");
                            if (File.Exists(f)) return f;
                        }
                        catch { }
                    }
                }
            }
            catch { }
            return null;
        }

        private static int RunProcess(string exe, string args, int timeoutSec, out string output)
        {
            StringBuilder sb = new StringBuilder();
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(exe, args);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                try
                {
                    Encoding enc = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage);
                    psi.StandardOutputEncoding = enc;
                    psi.StandardErrorEncoding = enc;
                }
                catch { }
                using (Process pr = Process.Start(psi))
                {
                    pr.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
                    {
                        if (e.Data != null) { lock (sb) sb.AppendLine(e.Data); }
                    };
                    pr.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
                    {
                        if (e.Data != null) { lock (sb) sb.AppendLine(e.Data); }
                    };
                    pr.BeginOutputReadLine();
                    pr.BeginErrorReadLine();
                    if (!pr.WaitForExit(timeoutSec * 1000))
                    {
                        try { pr.Kill(); } catch { }
                        output = sb.ToString();
                        return -1;
                    }
                    pr.WaitForExit();
                    output = sb.ToString();
                    return pr.ExitCode;
                }
            }
            catch (Exception ex)
            {
                output = ex.Message;
                return -2;
            }
        }

        // ── 设置 ──
        private void BuildSettings()
        {
            _settings.Radius = 12;
            _settings.Visible = false;
            Controls.Add(_settings);

            _setTitle.Text = "设置";
            _setTitle.Font = T.FontBold;
            _setTitle.AutoSize = false;
            _setTitle.SetBounds(10, 6, 80, 16);
            _settings.Controls.Add(_setTitle);

            _btnSetClose.Icon = IconButton.Glyph.Cross;
            _btnSetClose.SetBounds(266, 4, 24, 22);
            Bind(_btnSetClose, delegate { HideSettings(); });
            _settings.Controls.Add(_btnSetClose);

            MakeRowLabel(_rowLook, "外观（点击切换）");
            _rowLook.SetBounds(10, 30, 92, 18);
            _settings.Controls.Add(_rowLook);

            _btnLight.Text = "浅色";
            _btnLight.Font = T.FontTiny;
            _btnLight.Radius = 6;
            _btnLight.SetBounds(104, 26, 84, 22);
            Bind(_btnLight, delegate { T.Dark = false; ApplyTheme(); SaveConfig(); });
            _settings.Controls.Add(_btnLight);

            _btnDark.Text = "深色";
            _btnDark.Font = T.FontTiny;
            _btnDark.Radius = 6;
            _btnDark.SetBounds(194, 26, 84, 22);
            Bind(_btnDark, delegate { T.Dark = true; ApplyTheme(); SaveConfig(); });
            _settings.Controls.Add(_btnDark);

            MakeRowLabel(_rowTop, "窗口置顶");
            _rowTop.SetBounds(10, 56, 92, 18);
            _settings.Controls.Add(_rowTop);

            _btnTopMost.Font = T.FontTiny;
            _btnTopMost.Radius = 6;
            _btnTopMost.SetBounds(104, 52, 174, 22);
            Bind(_btnTopMost, delegate { TopMost = !TopMost; RefreshTopMost(); SaveConfig(); });
            _settings.Controls.Add(_btnTopMost);

            MakeRowLabel(_rowErr, "导出错误日志");
            _rowErr.SetBounds(10, 82, 92, 18);
            _settings.Controls.Add(_rowErr);

            _btnExpErr.Text = "导出到桌面";
            _btnExpErr.Font = T.FontTiny;
            _btnExpErr.Radius = 6;
            _btnExpErr.SetBounds(104, 78, 174, 22);
            Bind(_btnExpErr, delegate { ExportLog(true); });
            _settings.Controls.Add(_btnExpErr);

            MakeRowLabel(_rowAll, "导出运行日志");
            _rowAll.SetBounds(10, 108, 92, 18);
            _settings.Controls.Add(_rowAll);

            _btnExpAll.Text = "导出到桌面";
            _btnExpAll.Font = T.FontTiny;
            _btnExpAll.Radius = 6;
            _btnExpAll.SetBounds(104, 104, 174, 22);
            Bind(_btnExpAll, delegate { ExportLog(false); });
            _settings.Controls.Add(_btnExpAll);

            MakeRowLabel(_rowGroup, "加群提示");
            _rowGroup.SetBounds(10, 134, 92, 18);
            _settings.Controls.Add(_rowGroup);

            _btnGroupReset.Text = "重新问一次（下次开屏）";
            _btnGroupReset.Font = T.FontTiny;
            _btnGroupReset.Radius = 6;
            _btnGroupReset.SetBounds(104, 130, 174, 22);
            Bind(_btnGroupReset, delegate
            {
                _groupAsked = false;
                SaveConfig();
                Note("下次开屏会再问一次要不要加群");
            });
            _settings.Controls.Add(_btnGroupReset);
        }

        private void MakeRowLabel(Label lb, string text)
        {
            lb.Text = text;
            lb.Font = T.FontTiny;
            lb.AutoSize = false;
        }

        private void ToggleSettings()
        {
            if (_settings.Visible) HideSettings(); else ShowSettings();
        }

        private void ShowSettings()
        {
            CenterSettings();
            _settings.Visible = true;
            _settings.BringToFront();
            RefreshTopMost();
            ApplyTheme();
        }

        private void HideSettings()
        {
            _settings.Visible = false;
        }

        private void CenterSettings()
        {
            _settings.SetBounds((ClientSize.Width - 300) / 2, (ClientSize.Height - 164) / 2, 300, 164);
        }

        private void RefreshTopMost()
        {
            _btnTopMost.Text = TopMost ? "已开启（默认）" : "已关闭";
        }

        private void LoadWall()
        {
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("WallJpg"))
                {
                    if (s != null) _wall = new Bitmap(s);
                }
            }
            catch { _wall = null; }
        }

        // 程序头像：优先用嵌进 exe 的 AppIco（多尺寸 ico），退回去读 exe 自带图标
        private static MemoryStream _iconStream;

        private static Icon LoadAppIcon()
        {
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("AppIco"))
                {
                    if (s != null)
                    {
                        MemoryStream ms = new MemoryStream();
                        s.CopyTo(ms);
                        ms.Position = 0;
                        _iconStream = ms;
                        return new Icon(ms, 32, 32);
                    }
                }
            }
            catch { }
            try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { }
            return null;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            using (SolidBrush b = new SolidBrush(T.Window)) g.FillRectangle(b, ClientRectangle);

            if (_wall != null)
            {
                float sw = (float)ClientSize.Width / _wall.Width;
                float sh = (float)ClientSize.Height / _wall.Height;
                float sc = Math.Max(sw, sh);
                int w = (int)(_wall.Width * sc), h = (int)(_wall.Height * sc);
                g.DrawImage(_wall, new Rectangle((ClientSize.Width - w) / 2, (ClientSize.Height - h) / 2, w, h));
            }

            Color veil = T.Dark ? Color.FromArgb(118, 14, 16, 22) : Color.FromArgb(84, 255, 255, 255);
            using (SolidBrush b2 = new SolidBrush(veil)) g.FillRectangle(b2, ClientRectangle);
        }

        private void EnableDrop(Control c)
        {
            c.AllowDrop = true;
            c.DragEnter += DragEnterHandler;
            c.DragDrop += DragDropHandler;
            foreach (Control k in c.Controls) EnableDrop(k);
        }

        private void DragEnterHandler(object s, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
        }

        private void DragDropHandler(object s, DragEventArgs e)
        {
            string[] p = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (p == null || p.Length == 0) return;
            foreach (string one in p)
            {
                if (Directory.Exists(one)) _gameFull = one;
                else if (File.Exists(one)) _mediaFull = one;
            }
            SyncRows();
            TryAutoStart();
        }

        private void ApplyTheme()
        {
            BackColor = T.Window;

            _title.Fill = T.TitBarFill;
            _title.Border = Color.Transparent;
            _title.Invalidate();

            _rowGame.Fill = T.CardFill; _rowGame.Border = T.CardBorder;
            _rowGame.TagColor = T.Sub; _rowGame.DragHintColor = T.Hint; _rowGame.Invalidate();
            _rowMedia.Fill = T.CardFill; _rowMedia.Border = T.CardBorder;
            _rowMedia.TagColor = T.Sub; _rowMedia.DragHintColor = T.Hint; _rowMedia.Invalidate();

            _stateCard.Fill = T.CardFill; _stateCard.Border = T.CardBorder; _stateCard.Invalidate();
            _modeCard.Fill = T.CardFill; _modeCard.Border = T.CardBorder; _modeCard.Invalidate();

            _modeTag.ForeColor = T.Sub;
            _modeValue.ForeColor = T.Text;
            _modeArrow.Strokes = T.Hint;
            _modeArrow.Invalidate();
            _lblFoot.ForeColor = T.Sub;

            _btnHelp.Fill = T.Dark ? Color.FromArgb(60, 74, 140, 255) : Color.FromArgb(38, 47, 107, 255);
            _btnHelp.FillHover = T.Dark ? Color.FromArgb(110, 90, 150, 255) : Color.FromArgb(76, 47, 107, 255);
            _btnHelp.FillDown = _btnHelp.FillHover;
            _btnHelp.TextColor = T.Dark ? Color.FromArgb(190, 214, 255) : Color.FromArgb(47, 107, 255);
            _btnHelp.Invalidate();

            _btnGroup.Fill = _btnHelp.Fill;
            _btnGroup.FillHover = _btnHelp.FillHover;
            _btnGroup.FillDown = _btnHelp.FillHover;
            _btnGroup.TextColor = _btnHelp.TextColor;
            _btnGroup.Invalidate();

            _rowRatio.Fill = T.CardFill; _rowRatio.Border = T.CardBorder;
            _rowRatio.TagColor = T.Sub;
            _rowRatio.DotColor = T.Sub;
            if (_rowRatio.RightText == "已更改") _rowRatio.RightColor = T.Green;
            else if (_rowRatio.RightText == "原版") _rowRatio.RightColor = T.Sub;
            _rowRatio.Invalidate();

            StyleGhost(_btnTopMost);
            StyleGhost(_btnExpErr);
            StyleGhost(_btnExpAll);
            StyleGhost(_btnGroupReset);

            _settings.Fill = T.Dark ? Color.FromArgb(250, 34, 39, 50) : Color.FromArgb(252, 255, 255, 255);
            _settings.Border = T.CardBorder;
            _settings.Invalidate();

            Color panelBg = T.Dark ? Color.FromArgb(34, 39, 50) : Color.FromArgb(255, 255, 255);
            Label[] rows = new Label[] { _setTitle, _rowLook, _rowTop, _rowErr, _rowAll, _rowGroup };
            foreach (Label lb in rows) { lb.BackColor = panelBg; lb.Invalidate(); }
            _setTitle.ForeColor = T.Text;
            _rowLook.ForeColor = T.Sub; _rowTop.ForeColor = T.Sub; _rowErr.ForeColor = T.Sub;
            _rowAll.ForeColor = T.Sub; _rowGroup.ForeColor = T.Sub;

            RefreshLookButtons();
            RefreshTopMost();
            SyncRows();

            IconButton[] icons = new IconButton[] { _btnMin, _btnClose, _btnSet, _btnSetClose };
            foreach (IconButton b in icons)
            {
                b.Strokes = T.Text;
                b.HoverBg = T.HoverBg;
                b.Invalidate();
            }

            _badge.Invalidate();
            RenderState();
            Invalidate(true);
        }

        private void StyleGhost(FlatButton b)
        {
            b.Fill = T.Dark ? Color.FromArgb(52, 58, 74) : Color.FromArgb(230, 240, 252);
            b.FillHover = T.Dark ? Color.FromArgb(68, 76, 96) : Color.FromArgb(212, 228, 248);
            b.FillDown = b.FillHover;
            b.TextColor = T.Dark ? Color.FromArgb(222, 230, 244) : Color.FromArgb(42, 62, 96);
            b.Invalidate();
        }

        private void RefreshLookButtons()
        {
            FlatButton on, off;
            if (!T.Dark) { on = _btnLight; off = _btnDark; }
            else { on = _btnDark; off = _btnLight; }

            on.Fill = T.Accent; on.FillHover = T.AccentHover; on.FillDown = T.AccentDown;
            on.TextColor = Color.White; on.Invalidate();

            off.Fill = T.Dark ? Color.FromArgb(52, 58, 74) : Color.FromArgb(232, 240, 252);
            off.FillHover = off.Fill; off.FillDown = off.Fill;
            off.TextColor = T.Sub; off.Invalidate();
        }

        private void RenderState()
        {
            _stateCard.State = _stateText;
            _stateCard.StateColor = _stateColor;
            _stateCard.Sub = _stateSub;
            _stateCard.Invalidate();
        }

        private void DragMove(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { ReleaseCapture(); SendMessage(Handle, 0xA1, 0x2, 0); }
        }

        private void ApplyRoundRegion()
        {
            try
            {
                using (GraphicsPath gp = RoundPanel.Round(new Rectangle(0, 0, Width, Height), 10))
                    Region = new Region(gp);
            }
            catch { }
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x84)
            {
                int lp = m.LParam.ToInt32();
                int sx = (short)(lp & 0xFFFF);
                int sy = (short)((lp >> 16) & 0xFFFF);
                Point pt = PointToClient(new Point(sx, sy));
                const int g = 5;
                bool left = pt.X <= g, right = pt.X >= ClientSize.Width - g;
                bool top = pt.Y <= g, bottom = pt.Y >= ClientSize.Height - g;
                if (top && left) m.Result = (IntPtr)13;
                else if (top && right) m.Result = (IntPtr)14;
                else if (bottom && left) m.Result = (IntPtr)16;
                else if (bottom && right) m.Result = (IntPtr)17;
                else if (left) m.Result = (IntPtr)10;
                else if (right) m.Result = (IntPtr)11;
                else if (top) m.Result = (IntPtr)12;
                else if (bottom) m.Result = (IntPtr)15;
            }
        }

        private static string ConfigPath
        {
            get { return Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "config.ini"); }
        }

        private void LoadConfig()
        {
            try
            {
                if (!File.Exists(ConfigPath)) return;
                _suppressAuto = true;
                foreach (string line in File.ReadAllLines(ConfigPath))
                {
                    int i = line.IndexOf('=');
                    if (i <= 0) continue;
                    string k = line.Substring(0, i).Trim();
                    string v = line.Substring(i + 1).Trim();
                    if (k == "game_dir" && v.Length > 0) _gameFull = v;
                    else if (k == "media_path" && v.Length > 0) _mediaFull = v;
                    else if (k == "dark") T.Dark = v == "1";
                    else if (k == "topmost") TopMost = v != "0";
                    else if (k == "group_asked") _groupAsked = v == "1";
                }
                _suppressAuto = false;
                SyncRows();
                ApplyTheme();
            }
            catch { _suppressAuto = false; }
        }

        private void SaveConfig()
        {
            try
            {
                File.WriteAllText(ConfigPath,
                    "game_dir=" + _gameFull + "\r\nmedia_path=" + _mediaFull +
                    "\r\ndark=" + (T.Dark ? "1" : "0") +
                    "\r\ntopmost=" + (TopMost ? "1" : "0") +
                    "\r\ngroup_asked=" + (_groupAsked ? "1" : "0") + "\r\n", Encoding.UTF8);
            }
            catch { }
        }

        private void PickGameDir()
        {
            if (_picking) return;
            _picking = true;
            try
            {
                string picked = FilePicker.Pick(Handle, true, "选择明日之后的游戏目录（例如 C:\\mrzh）", _gameFull);
                if (picked != null)
                {
                    _gameFull = picked;
                    SyncRows();
                    SaveConfig();
                    TryAutoStart();
                }
            }
            catch (Exception ex) { Note("✗ 选择目录出错：" + ex.Message); }
            finally { _picking = false; }
        }

        private void PickMedia()
        {
            if (_picking) return;
            _picking = true;
            try
            {
                string picked = FilePicker.Pick(Handle, false, "选择要替换进去的视频或图片", _mediaFull);
                if (picked != null)
                {
                    _mediaFull = picked;
                    SyncRows();
                    SaveConfig();
                    TryAutoStart();
                }
            }
            catch (Exception ex) { Note("✗ 选择文件出错：" + ex.Message); }
            finally { _picking = false; }
        }

        private void TryAutoStart()
        {
            if (_suppressAuto) return;
            if (_gameFull.Length == 0 || _mediaFull.Length == 0) return;
            if (!Directory.Exists(_gameFull)) { SetState("路径无效", T.Danger, ""); return; }
            if (!File.Exists(_mediaFull)) { SetState("路径无效", T.Danger, ""); return; }

            SaveConfig();
            if (_watcher != null) _watcher.Stop();
            _watcher = new Watcher(Note, SetState);
            _watcher.Start(_gameFull, _mediaFull);
        }

        private void Note(string line)
        {
            if (InvokeRequired) { BeginInvoke(new Action<string>(Note), line); return; }
            string stamped = DateTime.Now.ToString("HH:mm:ss") + "  " + line;
            _all.Add(stamped);
            if (IsError(line)) _errors.Add(stamped);
        }

        private static bool IsError(string line)
        {
            return line.IndexOf("✗") >= 0 || line.IndexOf("失败") >= 0 || line.IndexOf("出错") >= 0 ||
                   line.IndexOf("错误") >= 0 || line.IndexOf("删不掉") >= 0 || line.IndexOf("无效") >= 0;
        }

        private void SetState(string state, Color color, string sub)
        {
            if (InvokeRequired) { BeginInvoke(new Action<string, Color, string>(SetState), state, color, sub); return; }
            _stateText = state;
            _stateColor = color;
            _stateSub = sub;
            _stateCard.State = state;
            _stateCard.StateColor = color;
            _stateCard.Sub = sub;
            _stateCard.Invalidate();
        }

        private void ExportLog(bool errorsOnly)
        {
            try
            {
                string ts = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                string desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string kind = errorsOnly ? "错误日志" : "运行日志";
                string path = Path.Combine(desk, "明日助手_" + kind + "_" + ts + ".txt");

                List<string> src = errorsOnly ? _errors : _all;
                StringBuilder body = new StringBuilder();
                body.AppendLine("明日助手 " + kind);
                body.AppendLine("时间: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                body.AppendLine("格式: BASE64(UTF-8)，每行 76 字符");
                body.AppendLine("----------------------------------------");
                string raw = src.Count == 0 ? "（没有记录）" : string.Join("\r\n", src.ToArray());
                string b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(raw));
                for (int i = 0; i < b64.Length; i += 76)
                    body.AppendLine(b64.Substring(i, Math.Min(76, b64.Length - i)));

                File.WriteAllText(path, body.ToString(), new UTF8Encoding(true));

                _btnExpAll.Text = "已导出";
                _rowAll.Text = "已存桌面：" + Path.GetFileName(path);
            }
            catch (Exception ex)
            {
                _rowAll.Text = "导出失败：" + ex.Message;
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_watcher != null) _watcher.Stop();
            base.OnFormClosing(e);
        }
    }

// ───────────────────────────── 文件系统 / 视频探测 / 核心流程（供 MingRiHelper.cs 合并使用）─────────────────────────────
    internal static class Fs
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool RemoveDirectoryW(string lpPathName);

        public static bool DeleteReparsePoint(string path)
        {
            bool ok = false;
            try { ok = RemoveDirectoryW(path); }
            catch { ok = false; }
            if (!ok)
            {
                string o;
                RunCmd("rmdir \"" + path + "\"", out o);
            }
            for (int i = 0; i < 12 && Exists(path); i++) Thread.Sleep(100);
            return !Exists(path);
        }

        public static string ResolveRecordRoot(string input)
        {
            if (string.IsNullOrEmpty(input)) throw new Exception("游戏目录为空");
            string p = input.Trim().Trim('"').Replace('/', '\\').TrimEnd('\\');
            if (!Directory.Exists(p)) throw new Exception("路径不存在：" + p);

            if (p.EndsWith("\\Documents\\Record", StringComparison.OrdinalIgnoreCase)) return p;
            if (p.EndsWith("\\Documents", StringComparison.OrdinalIgnoreCase)) return Path.Combine(p, "Record");

            string a = Path.Combine(p, "Documents", "Record");
            if (Directory.Exists(a)) return a;
            if (Directory.Exists(Path.Combine(p, "Documents"))) return a;
            throw new Exception("在 " + p + " 里没找到 Documents\\Record，请填游戏根目录（例如 C:\\mrzh）");
        }

        public static bool Exists(string path)
        {
            try { File.GetAttributes(path); return true; }
            catch { return false; }
        }

        public static bool IsReparsePoint(string path)
        {
            try { return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0; }
            catch { return false; }
        }

        public static string FormatSize(long bytes)
        {
            string[] u = new string[] { "B", "KB", "MB", "GB", "TB" };
            double v = bytes;
            int i = 0;
            while (v >= 1024 && i < u.Length - 1) { v /= 1024; i++; }
            return v.ToString("0.##", CultureInfo.InvariantCulture) + " " + u[i];
        }

        public static bool Ignored(string path)
        {
            string n = Path.GetFileName(path).ToLowerInvariant();
            if (n == "desktop.ini" || n == "thumbs.db") return true;
            string e = Path.GetExtension(n);
            return e == ".tmp" || e == ".part" || e == ".crdownload" || e == ".download" || e == ".dat";
        }

        public static string[] ListFiles(string dir)
        {
            try { return Directory.GetFiles(dir, "*", SearchOption.AllDirectories); }
            catch { return new string[0]; }
        }

        public static string PickRecordFile(string[] files)
        {
            foreach (string f in files)
            {
                if (Ignored(f)) continue;
                string n = Path.GetFileName(f).ToLowerInvariant();
                if (n.StartsWith("mrzh-record-") && (n.EndsWith(".mp4") || n.EndsWith(".mov"))) return f;
            }
            string best = null;
            DateTime bt = DateTime.MinValue;
            foreach (string f in files)
            {
                if (Ignored(f)) continue;
                DateTime w;
                try { w = File.GetLastWriteTime(f); }
                catch { continue; }
                if (w > bt) { bt = w; best = f; }
            }
            return best;
        }

        /// <summary>在所有数字工作目录里找最新的游戏原片，用来读它的分辨率</summary>
        public static string FindLatestOriginal(string recordRoot)
        {
            string best = null;
            DateTime bt = DateTime.MinValue;
            try
            {
                foreach (string d in Directory.GetDirectories(recordRoot))
                {
                    if (IsReparsePoint(d)) continue;
                    int num;
                    if (!int.TryParse(Path.GetFileName(d), out num)) continue;
                    foreach (string f in Directory.GetFiles(d, "*.mp4"))
                    {
                        DateTime w;
                        try { w = File.GetLastWriteTime(f); }
                        catch { continue; }
                        if (w > bt) { bt = w; best = f; }
                    }
                }
            }
            catch { }
            return best;
        }

        public static int RunCmd(string args, out string output)
        {
            ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", "/c " + args);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            try
            {
                Encoding enc = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage);
                psi.StandardOutputEncoding = enc;
                psi.StandardErrorEncoding = enc;
            }
            catch { }
            StringBuilder sb = new StringBuilder();
            using (Process pr = Process.Start(psi))
            {
                sb.Append(pr.StandardOutput.ReadToEnd());
                sb.Append(pr.StandardError.ReadToEnd());
                if (!pr.WaitForExit(60000))
                {
                    try { pr.Kill(); } catch { }
                    output = sb.ToString().Trim();
                    return -1;
                }
                output = sb.ToString().Trim();
                return pr.ExitCode;
            }
        }
    }

    // MP4 盒子解析：从 moov/trak/tkhd 里拿画面宽高（16.16 定点）
    internal static class Mp4Probe
    {
        public static int[] Size(string path)
        {
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    long len = fs.Length;
                    const int chunk = 4 * 1024 * 1024;
                    byte[] buf = new byte[chunk];
                    long pos = 0;
                    while (pos < len && pos < 64L * 1024 * 1024)
                    {
                        fs.Position = pos;
                        int got = fs.Read(buf, 0, chunk);
                        if (got < 16) break;
                        for (int i = 0; i < got - 12; i++)
                        {
                            if (buf[i] == 0x74 && buf[i + 1] == 0x6B && buf[i + 2] == 0x68 && buf[i + 3] == 0x64)
                            {
                                int ver = buf[i + 4];
                                int off = ver == 1 ? i + 4 + 92 : i + 4 + 76;
                                if (off + 8 <= got)
                                {
                                    long w = ((long)buf[off] << 24) | ((long)buf[off + 1] << 16) | ((long)buf[off + 2] << 8) | buf[off + 3];
                                    long h = ((long)buf[off + 4] << 24) | ((long)buf[off + 5] << 16) | ((long)buf[off + 6] << 8) | buf[off + 7];
                                    int wi = (int)(w >> 16), hi = (int)(h >> 16);
                                    if (wi > 0 && hi > 0) return new int[] { wi, hi };
                                }
                            }
                        }
                        if (got < chunk) break;
                        pos += got - 3;
                    }
                }
            }
            catch { }
            return null;
        }

        private static int Gcd(int a, int b) { while (b != 0) { int t = a % b; a = b; b = t; } return a == 0 ? 1 : a; }

        public static string Describe(string path)
        {
            int[] s = Size(path);
            if (s == null) return null;
            int w = s[0], h = s[1];
            int g = Gcd(w, h);
            double r = (double)w / h;
            return w + " × " + h + "（比例 " + (w / g) + ":" + (h / g) +
                   "，约 " + r.ToString("0.00", CultureInfo.InvariantCulture) + " : 1）";
        }
    }

    // ───────────────────────────── 核心流程 ─────────────────────────────
    internal sealed class Watcher
    {
        public delegate void LogHandler(string line);
        public delegate void StateHandler(string state, Color color, string sub);

        private readonly LogHandler _logCb;
        private readonly StateHandler _stateCb;
        private volatile bool _stop;
        private Thread _thread;
        private string _root, _link, _media;
        private string _stage;
        private string _target;

        public bool Running { get { return _thread != null && _thread.IsAlive; } }
        public bool Success { get { return _target != null; } }

        public Watcher(LogHandler log, StateHandler state)
        {
            _logCb = log;
            _stateCb = state;
        }

        private void Log(string s) { try { _logCb(s); } catch { } }
        private void State(string s, Color c, string sub) { try { _stateCb(s, c, sub); } catch { } }

        public void Start(string gameDir, string mediaPath)
        {
            Stop();
            _root = Fs.ResolveRecordRoot(gameDir);
            _link = Path.Combine(_root, "Record");
            _media = mediaPath;
            _target = null;
            _stop = false;
            _thread = new Thread(Run);
            _thread.IsBackground = true;
            _thread.Start();
        }

        public void Stop()
        {
            _stop = true;
            Thread t = _thread;
            _thread = null;
            if (t != null) { try { t.Join(2000); } catch { } }
        }

        private void Run()
        {
            try { RunCore(); }
            catch (Exception ex)
            {
                Log("✗ " + ex.Message);
                State("出错", T.Danger, ex.Message);
            }
            finally
            {
                // 兜底：无论是完成、出错还是被点停止，都把递增工作目录收掉
                CleanupStage("⑩");
            }
        }

        private void RunCore()
        {
            long mlen = 0;
            try { mlen = new FileInfo(_media).Length; } catch { }

            // 日志最上面：游戏原片比例（只报这一次）
            string orig = Fs.FindLatestOriginal(_root);
            string ratio = orig != null ? Mp4Probe.Describe(orig) : null;
            bool ratioLogged = ratio != null;
            if (ratio != null) Log("【游戏原片】" + ratio + "   " + Path.GetFileName(orig));
            else Log("【游戏原片】还没找到游戏生成的录像，比例待第一次录完后可见");

            State("已读取", T.Accent, "");
            Log("① Record 根目录：" + _root);
            Log("② 替换文件：" + _media + "（" + Fs.FormatSize(mlen) + "）");

            if (!RemoveRecord("③")) { State("失败", T.Danger, "Record 删不掉，先关掉游戏"); return; }
            _stage = PickFreeDir();
            Directory.CreateDirectory(_stage);
            Log("④ 新建工作目录：" + _stage + "（递增编号，旧目录一律不碰）");
            if (!MakeJunction()) { State("失败", T.Danger, "建立目录联接失败"); return; }
            Log("⑤ 联接就绪：" + _link + "  →  " + _stage);

            // 阶段一：死盯，文件名出现瞬间就抢
            State("已读取", T.Accent, "");
            DateTime t0 = DateTime.Now;
            DateTime beat = DateTime.Now;
            DateTime linkCheck = DateTime.Now;
            int rebuilds = 0;

            while (!_stop)
            {
                string hit = Fs.PickRecordFile(Fs.ListFiles(_stage));
                if (hit != null)
                {
                    _target = Path.GetFileName(hit);
                    Log("⑥ 出现文件 → " + _target + "（立即替换，不等录制完成）");
                    // 递增目录完成就删，历史原片没了；这轮抓到原片就顺手报一次比例
                    if (!ratioLogged)
                    {
                        ratioLogged = true;
                        try
                        {
                            string r = Mp4Probe.Describe(hit);
                            Log(r != null ? "【游戏原片】" + r + "   " + _target : "【游戏原片】比例读取失败（文件还在写）");
                        }
                        catch { }
                    }
                    break;
                }

                if ((DateTime.Now - beat).TotalSeconds >= 6)
                {
                    Log("· 监视中… 已盯 " + (int)(DateTime.Now - t0).TotalSeconds + " 秒（" +
                        Path.GetFileName(_stage) + " 内 " + Fs.ListFiles(_stage).Length + " 个文件）");
                    beat = DateTime.Now;
                }

                if ((DateTime.Now - linkCheck).TotalSeconds >= 1)
                {
                    linkCheck = DateTime.Now;
                    if (!Fs.IsReparsePoint(_link) && rebuilds < 50)
                    {
                        rebuilds++;
                        Log("· 联接不在了，重新建立");
                        if (!Directory.Exists(_stage)) { try { Directory.CreateDirectory(_stage); } catch { } }
                        RemoveRecord("·");
                        MakeJunction();
                    }
                }

                Thread.Sleep(80);
            }
            if (_stop) return;

            // 阶段二：立刻抢
            State("替换中", T.Warn, "正在写入视频");
            DateTime cap = DateTime.Now;
            if (!RemoveRecord("⑦")) { State("失败", T.Danger, "删除联接失败（游戏占用）"); return; }
            if (!Directory.Exists(_link)) Directory.CreateDirectory(_link);
            if (!CopyIn(_target, mlen))
            {
                Log("✗ 写入失败：" + Path.Combine(_link, _target) + "（游戏可能占着文件）");
                State("失败", T.Danger, "写入失败");
                return;
            }
            int ms = (int)(DateTime.Now - cap).TotalMilliseconds;
            Log("⑧ 已放入：" + Path.Combine(_link, _target) + "（" + Fs.FormatSize(mlen) + "，耗时 " + ms + " ms）");

            State("已完成", T.Green, "替换完成");
            Log("==== 已完成（不再修补，游戏自己会读取）====");

            // 替换已落地：Record 现在是真实目录，递增工作目录（1、2、3…）留着没用，当场删掉
            CleanupStage("⑩");

            // 阶段三：只观察，不改写
            DateTime obs = DateTime.Now;
            DateTime lastLine = obs;
            while (!_stop)
            {
                if ((DateTime.Now - lastLine).TotalSeconds >= 15)
                {
                    int n = 0;
                    try { n = Directory.GetFiles(_link).Length; } catch { }
                    Log("· 观察中… 已 " + (int)(DateTime.Now - obs).TotalSeconds + " 秒，Record 内 " + n + " 个文件");
                    lastLine = DateTime.Now;
                }
                Thread.Sleep(500);
            }
        }

        private bool CopyIn(string name, long mediaLen)
        {
            string dest = Path.Combine(_link, name);
            for (int i = 0; i < 6; i++)
            {
                if (_stop) return false;
                try
                {
                    if (File.Exists(dest)) File.Delete(dest);
                    File.Copy(_media, dest, true);
                    long got = new FileInfo(dest).Length;
                    if (got == mediaLen && got > 0) return true;
                }
                catch { }
                Thread.Sleep(120);
            }
            return false;
        }

        private string PickFreeDir()
        {
            for (int i = 1; i < 9999; i++)
            {
                string p = Path.Combine(_root, i.ToString(CultureInfo.InvariantCulture));
                if (!Fs.Exists(p)) return p;
            }
            throw new Exception("1~9999 都被占用了");
        }

        /// <summary>
        /// 功能完成后清理递增编号的工作目录（1、2、3…），下次从 1 重新开始。
        /// 只删本程序在 Record 根目录下新建的纯数字目录，别的目录一律不碰。
        /// </summary>
        private void CleanupStage(string tag)
        {
            string stage = _stage;
            if (string.IsNullOrEmpty(stage)) return;

            if (!Fs.Exists(stage))
            {
                _stage = null;
                return;
            }

            if (!IsOwnStageDir(stage))
            {
                Log(tag + " 跳过清理（不是本程序新建的递增目录）：" + stage);
                _stage = null;
                return;
            }

            // Record 若还指着这个工作目录，先断开联接并恢复成真实目录，避免留下悬空联接
            if (Fs.Exists(_link) && Fs.IsReparsePoint(_link))
            {
                if (!Fs.DeleteReparsePoint(_link))
                {
                    Log(tag + " Record 联接被占用，工作目录先留着：" + stage);
                    return;
                }
                try { if (!Directory.Exists(_link)) Directory.CreateDirectory(_link); } catch { }
                Log(tag + " Record 已恢复为真实目录：" + _link);
            }

            for (int i = 0; i < 15 && Fs.Exists(stage); i++)
            {
                try
                {
                    if (Fs.IsReparsePoint(stage)) Fs.DeleteReparsePoint(stage);
                    else Directory.Delete(stage, true);
                }
                catch { }
                if (!Fs.Exists(stage)) break;
                Thread.Sleep(200);
            }

            // 二次兜底：先清空里面的东西，再删空目录
            if (Fs.Exists(stage))
            {
                try
                {
                    foreach (string f in Directory.GetFiles(stage)) { try { File.Delete(f); } catch { } }
                    foreach (string d in Directory.GetDirectories(stage)) { try { Directory.Delete(d, true); } catch { } }
                    Directory.Delete(stage, false);
                }
                catch { }
            }

            if (Fs.Exists(stage))
            {
                Log(tag + " 工作目录暂时删不掉（游戏还占着），下次启动会再清：" + stage);
                return;
            }

            Log(tag + " 已删除递增工作目录：" + stage);
            _stage = null;
        }

        /// <summary>判断该目录是不是 PickFreeDir 在 Record 根目录下新建的纯数字目录</summary>
        private bool IsOwnStageDir(string stage)
        {
            try
            {
                string p = stage.TrimEnd('\\');
                if (string.IsNullOrEmpty(_root)) return false;
                string parent = Path.GetDirectoryName(p);
                if (parent == null) return false;
                if (!string.Equals(parent.TrimEnd('\\'), _root.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return false;
                int num;
                return int.TryParse(Path.GetFileName(p), out num);
            }
            catch { return false; }
        }

        private bool RemoveRecord(string tag)
        {
            if (!Fs.Exists(_link))
            {
                Log(tag + " 没有旧 Record，直接新建");
                return true;
            }
            if (Fs.IsReparsePoint(_link))
            {
                Log(tag + " 删除旧联接（不动目标里的内容）");
                return Fs.DeleteReparsePoint(_link);
            }
            try
            {
                Directory.Delete(_link, true);
                Log(tag + " 删除旧的 Record 目录");
                return true;
            }
            catch (Exception ex)
            {
                Log("✗ 删除 Record 失败：" + ex.Message + "（先退出游戏）");
                return false;
            }
        }

        private bool MakeJunction()
        {
            string outp;
            int rc = Fs.RunCmd("mklink /J \"" + _link + "\" \"" + _stage + "\"", out outp);
            if (outp.Length > 0) Log("   " + outp);
            if (rc != 0 || !Fs.IsReparsePoint(_link))
            {
                string ps = "powershell -NoProfile -NonInteractive -Command \"New-Item -ItemType Junction -Path '" +
                            _link + "' -Target '" + _stage + "' | Out-Null\"";
                Fs.RunCmd(ps, out outp);
            }
            return Fs.IsReparsePoint(_link);
        }
    }
}