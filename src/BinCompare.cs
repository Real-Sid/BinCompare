// BinCompare - side-by-side binary compare and edit tool (native Windows, no browser engine).
// Builds with the C# 5 compiler that ships with Windows: see build.ps1. MIT licence.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

static class Z { public static float F = 1f; public static int P(int v) { return (int)Math.Round(v * F); } }

// ---------------------------------------------------------------- theme
static class T
{
    public static bool Light;
    public static Color Bg, Panel, Panel2, Line, Text, Dim, Faint, Accent, AccentBtn, Red, RedBg, Green, GreenBg, Amber,
        Hover, Act, Off, SelFg, MapTrack, MapCur, ItLine, Thumb, ViewFill;
    static Color H(string s) { return ColorTranslator.FromHtml(s); }
    public static void Set(bool light)
    {
        Light = light;
        if (!light)
        {
            Bg = H("#0b0e13"); Panel = H("#12161d"); Panel2 = H("#171c25"); Line = H("#232b37"); Text = H("#c8d1dc"); Dim = H("#6c7889");
            Faint = H("#3d4654"); Accent = H("#35a7ff"); AccentBtn = H("#1d6fb8"); Red = H("#ff7b7b"); RedBg = H("#3c1e22");
            Green = H("#6fe39a"); GreenBg = H("#163125"); Amber = H("#ffb84a"); Hover = H("#1c2330"); Act = H("#16283a");
            Off = H("#5c8fc0"); SelFg = H("#04121f"); MapTrack = H("#1a212b"); MapCur = Color.White; ItLine = H("#1a2029");
            Thumb = H("#2a3340"); ViewFill = H("#17304a");
        }
        else
        {
            Bg = H("#f3f5f8"); Panel = H("#ffffff"); Panel2 = H("#edf0f4"); Line = H("#d3d9e2"); Text = H("#1b2330"); Dim = H("#5a6575");
            Faint = H("#a4adba"); Accent = H("#0b76d1"); AccentBtn = H("#0b76d1"); Red = H("#c62828"); RedBg = H("#f1d7d9");
            Green = H("#1a7a39"); GreenBg = H("#cfe6d7"); Amber = H("#b26a00"); Hover = H("#e2e7ee"); Act = H("#dbeafa");
            Off = H("#2f6fa8"); SelFg = Color.White; MapTrack = H("#e2e6ec"); MapCur = Color.Black; ItLine = H("#e6eaef");
            Thumb = H("#c2c9d3"); ViewFill = H("#cfe3f7");
        }
    }
}

// ---------------------------------------------------------------- drawing helpers
static class U
{
    public static Font Ui, UiB, UiS, Mono, MonoS, Brand;
    public const TextFormatFlags TF = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
    public static void Init()
    {
        Ui = new Font("Segoe UI", 9f); UiB = new Font("Segoe UI", 9f, FontStyle.Bold); UiS = new Font("Segoe UI", 7.5f, FontStyle.Bold);
        Mono = new Font("Consolas", 9.75f); MonoS = new Font("Consolas", 8.25f); Brand = new Font("Segoe UI", 11.5f, FontStyle.Bold);
    }
    public static void Tx(Graphics g, string s, Font f, int x, int y, Color c) { TextRenderer.DrawText(g, s, f, new Point(x, y), c, TF); }
    public static int W(Graphics g, string s, Font f) { return TextRenderer.MeasureText(g, s, f, new Size(9999, 99), TF).Width; }
    public static void TxR(Graphics g, string s, Font f, int right, int y, Color c) { Tx(g, s, f, right - W(g, s, f), y, c); }
    public static void Fill(Graphics g, Color c, int x, int y, int w, int h) { using (SolidBrush b = new SolidBrush(c)) g.FillRectangle(b, x, y, w, h); }
}

// ---------------------------------------------------------------- document state
class Ed { public int Side, Off, Group; public byte[] Old, Neu; }

static class D
{
    public static byte[][] F = new byte[2][];
    public static string[] Name = { "", "" }, FPath = { "", "" };
    public static uint[] Crc = new uint[2];
    public static bool[] Dirty = new bool[2];
    public static List<int> Bs = new List<int>(), Be = new List<int>();
    public static long DiffBytes;
    public static int Total, Gap = 8, Bpr = 16, Top, Cursor = -1, SelLen = 1, Side, Nib;
    public static bool Edit;
    public static List<Ed> Undo = new List<Ed>(), Redo = new List<Ed>();
    public static string[] HEX = new string[256];
    static uint[] ct = new uint[256];

    static D()
    {
        for (int i = 0; i < 256; i++) HEX[i] = i.ToString("X2");
        for (uint n = 0; n < 256; n++) { uint c = n; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1; ct[n] = c; }
    }
    public static uint Crc32(byte[] u) { uint c = 0xFFFFFFFF; for (int i = 0; i < u.Length; i++) c = ct[(c ^ u[i]) & 255] ^ (c >> 8); return c ^ 0xFFFFFFFF; }
    public static int TotalRows { get { return (Total + Bpr - 1) / Bpr; } }
    public static bool Both { get { return F[0] != null && F[1] != null; } }

    public static void Compute()
    {
        byte[] a = F[0], b = F[1];
        Total = Math.Max(a == null ? 0 : a.Length, b == null ? 0 : b.Length);
        Bs.Clear(); Be.Clear(); DiffBytes = 0;
        if (a != null && b != null)
        {
            int n = Math.Min(a.Length, b.Length), s = -1, last = -1; long cnt = 0;
            for (int i = 0; i < n; i++)
            {
                if (a[i] != b[i])
                {
                    cnt++;
                    if (s < 0) s = i; else if (i - last > Gap + 1) { Bs.Add(s); Be.Add(last + 1); s = i; }
                    last = i;
                }
            }
            if (s >= 0) { Bs.Add(s); Be.Add(last + 1); }
            if (a.Length != b.Length)
            {
                cnt += Total - n; int c = Bs.Count;
                if (c > 0 && n - Be[c - 1] <= Gap) Be[c - 1] = Total; else { Bs.Add(n); Be.Add(Total); }
            }
            DiffBytes = cnt;
        }
        if (Cursor >= Total) Cursor = -1;
    }
    public static int FirstAfter(int o) { int lo = 0, hi = Bs.Count; while (lo < hi) { int m = (lo + hi) >> 1; if (Bs[m] > o) hi = m; else lo = m + 1; } return lo; }
    public static int BlockAt(int o) { if (o < 0) return -1; int i = FirstAfter(o) - 1; return i >= 0 && o < Be[i] ? i : -1; }
}

// ---------------------------------------------------------------- small controls
class Btn : Button
{
    public bool Primary, Warn;
    public Btn(string t)
    {
        Text = t; Font = U.Ui; FlatStyle = FlatStyle.Flat; SetStyle(ControlStyles.Selectable, false); UseVisualStyleBackColor = false;
        Size = new Size(TextRenderer.MeasureText(t, U.Ui).Width + Z.P(20), Z.P(28)); Margin = new Padding(Z.P(3)); Restyle();
    }
    public void Restyle()
    {
        FlatAppearance.BorderSize = 1;
        if (Warn) { BackColor = T.Panel2; ForeColor = T.Amber; FlatAppearance.BorderColor = T.Amber; FlatAppearance.MouseOverBackColor = T.Hover; }
        else if (Primary) { BackColor = T.AccentBtn; ForeColor = Color.White; FlatAppearance.BorderColor = T.Accent; FlatAppearance.MouseOverBackColor = T.Accent; }
        else { BackColor = T.Panel2; ForeColor = T.Text; FlatAppearance.BorderColor = T.Line; FlatAppearance.MouseOverBackColor = T.Hover; }
        FlatAppearance.MouseDownBackColor = T.Bg;
    }
}

// button that cycles through a few fixed choices (themed replacement for a drop-down)
class Cyc : Btn
{
    string[] items; public int Index; public event Action Changed;
    public Cyc(int sel, params string[] it) : base(it[0])
    {
        items = it; Index = sel; int w = 0;
        foreach (string s in it) w = Math.Max(w, TextRenderer.MeasureText(s, U.Ui).Width);
        Width = w + Z.P(20); Text = it[sel];
        Click += delegate { Index = (Index + 1) % items.Length; Text = items[Index]; if (Changed != null) Changed(); };
    }
    public string Value { get { return items[Index]; } }
}

class PaintPanel : Control
{
    public Action<Graphics> Painter;
    public PaintPanel() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); }
    protected override void OnPaint(PaintEventArgs e) { if (Painter != null) Painter(e.Graphics); }
}

// ---------------------------------------------------------------- hex view
class HexView : Control
{
    public int Vis = 1, ScrollX;
    int cw, rowH, headH, barH, anchor = -1; bool dragBar, selecting;
    StringBuilder sh = new StringBuilder(), sa = new StringBuilder();
    static readonly string Zeros = new string('0', 200);

    public HexView()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        cw = TextRenderer.MeasureText(Zeros, U.Mono, new Size(99999, 99), U.TF).Width / Zeros.Length;
        rowH = U.Mono.Height + Z.P(4); headH = Z.P(26); barH = Z.P(10);
    }
    int HexW { get { return (D.Bpr * 3 + (D.Bpr - 1) / 8) * cw; } }
    int PaneW { get { return HexW + cw + D.Bpr * cw; } }
    int PaneX(int p) { int x = Z.P(12) + 10 * cw - ScrollX; return p == 0 ? x : x + PaneW + 4 * cw; }
    int HexX(int p, int i) { return PaneX(p) + (i * 3 + i / 8) * cw; }
    int AscX(int p, int i) { return PaneX(p) + HexW + cw + i * cw; }
    int ContentW { get { return Z.P(12) + 10 * cw + 2 * PaneW + 4 * cw + Z.P(12); } }
    bool HasBar { get { return ContentW > Width; } }
    int RowsY { get { return headH + Z.P(4); } }

    public void Recalc()
    {
        int h = Height - RowsY - (HasBar ? barH : 0);
        Vis = Math.Max(1, h / rowH);
        ScrollX = Math.Max(0, Math.Min(ScrollX, ContentW - Width));
    }
    protected override void OnResize(EventArgs e) { base.OnResize(e); Recalc(); if (Win.I != null) Win.I.RefreshView(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; g.Clear(T.Bg);
        int real = TextRenderer.MeasureText(g, Zeros, U.Mono, new Size(99999, 99), U.TF).Width / Zeros.Length;
        if (real > 0 && real != cw) { cw = real; Recalc(); }
        int ty = (rowH - U.Mono.Height) / 2;
        if (D.Total > 0)
        {
            int rows = D.TotalRows, y = RowsY, end = Math.Min(D.Top + Vis + 1, rows);
            using (Pen ap = new Pen(T.Accent))
            using (SolidBrush br = new SolidBrush(T.Bg))
                for (int r = D.Top; r < end; r++, y += rowH)
                {
                    int off = r * D.Bpr;
                    U.Tx(g, off.ToString("X8"), U.Mono, Z.P(12) - ScrollX, y + ty, T.Off);
                    for (int p = 0; p < 2; p++)
                    {
                        byte[] X = D.F[p], Y = D.F[1 - p]; if (X == null) continue;
                        bool both = Y != null; sh.Length = 0; sa.Length = 0;
                        for (int i = 0; i < D.Bpr; i++)
                        {
                            int o = off + i; if (i > 0 && i % 8 == 0) sh.Append(' ');
                            if (o >= D.Total) { sh.Append("   "); sa.Append(' '); }
                            else if (o >= X.Length) { sh.Append("-- "); sa.Append(' '); }
                            else { byte v = X[o]; sh.Append(D.HEX[v]).Append(' '); sa.Append(v >= 32 && v < 127 ? (char)v : '.'); }
                        }
                        U.Tx(g, sh.ToString(), U.Mono, PaneX(p), y + ty, T.Text);
                        U.Tx(g, sa.ToString(), U.Mono, AscX(p, 0), y + ty, T.Dim);
                        for (int i = 0; i < D.Bpr; i++)
                        {
                            int o = off + i; if (o >= D.Total) break;
                            bool inX = o < X.Length;
                            bool d = both && (!inX || o >= Y.Length || X[o] != Y[o]);
                            bool sel = D.Cursor >= 0 && o >= D.Cursor && o < D.Cursor + D.SelLen;
                            if (!d && !sel) continue;
                            string hs = inX ? D.HEX[X[o]] : "--";
                            string cs = inX ? ((X[o] >= 32 && X[o] < 127) ? ((char)X[o]).ToString() : ".") : " ";
                            Color bg, fg; bool outline = false;
                            if (sel && p == D.Side) { bg = T.Accent; fg = T.SelFg; }
                            else { if (d) { bg = p == 0 ? T.RedBg : T.GreenBg; fg = p == 0 ? T.Red : T.Green; } else { bg = T.Bg; fg = T.Text; } outline = sel; }
                            br.Color = bg;
                            Rectangle rh = new Rectangle(HexX(p, i) - cw / 2, y, 3 * cw, rowH);
                            g.FillRectangle(br, rh); U.Tx(g, hs, U.Mono, HexX(p, i), y + ty, fg);
                            Rectangle ra = new Rectangle(AscX(p, i), y, cw, rowH);
                            g.FillRectangle(br, ra); U.Tx(g, cs, U.Mono, ra.X, y + ty, fg);
                            if (outline) { g.DrawRectangle(ap, rh.X, rh.Y, rh.Width - 1, rh.Height - 1); g.DrawRectangle(ap, ra.X, ra.Y, ra.Width - 1, ra.Height - 1); }
                        }
                    }
                }
            using (Pen lp = new Pen(T.Line)) g.DrawLine(lp, PaneX(1) - 2 * cw, headH, PaneX(1) - 2 * cw, Height);
        }
        else
        {
            string m1 = "Drop two .bin files anywhere", m2 = "or use the Open buttons above";
            U.Tx(g, m1, U.Brand, (Width - U.W(g, m1, U.Brand)) / 2, Height / 2 - Z.P(20), T.Faint);
            U.Tx(g, m2, U.Ui, (Width - U.W(g, m2, U.Ui)) / 2, Height / 2 + Z.P(8), T.Faint);
        }
        // header
        U.Fill(g, T.Panel, 0, 0, Width, headH);
        int hy = (headH - U.Mono.Height) / 2;
        U.Tx(g, "Offset", U.Mono, Z.P(12) - ScrollX, hy, T.Dim);
        sh.Length = 0;
        for (int i = 0; i < D.Bpr; i++) { if (i > 0 && i % 8 == 0) sh.Append(' '); sh.Append(D.HEX[i]).Append(' '); }
        string cols = sh.ToString();
        for (int p = 0; p < 2; p++)
        {
            U.Tx(g, cols, U.Mono, PaneX(p), hy, T.Dim);
            U.Tx(g, p == 0 ? "File A" : "File B", U.UiB, AscX(p, 0), (headH - U.UiB.Height) / 2, p == 0 ? T.Red : T.Green);
        }
        U.Fill(g, T.Line, 0, headH - 1, Width, 1);
        if (HasBar)
        {
            U.Fill(g, T.Panel, 0, Height - barH, Width, barH);
            int tw = Math.Max(Z.P(30), (int)((long)Width * Width / ContentW)), tx = (int)((long)ScrollX * (Width - tw) / Math.Max(1, ContentW - Width));
            U.Fill(g, T.Thumb, tx, Height - barH + 2, tw, barH - 4);
        }
    }

    int Hit(int x, int y, out int side)
    {
        side = 0;
        if (y < RowsY || D.Total == 0) return -1;
        int r = D.Top + (y - RowsY) / rowH;
        for (int p = 0; p < 2; p++)
        {
            if (D.F[p] == null) continue;
            for (int i = 0; i < D.Bpr; i++)
            {
                int hx = HexX(p, i) - cw / 2, ax = AscX(p, i);
                if ((x >= hx && x < hx + 3 * cw) || (x >= ax && x < ax + cw))
                {
                    long o = (long)r * D.Bpr + i; side = p;
                    return o < D.Total ? (int)o : -1;
                }
            }
        }
        return -1;
    }
    void BarSeek(int x)
    {
        int tw = Math.Max(Z.P(30), (int)((long)Width * Width / ContentW));
        ScrollX = (int)((long)(x - tw / 2) * (ContentW - Width) / Math.Max(1, Width - tw));
        ScrollX = Math.Max(0, Math.Min(ScrollX, ContentW - Width)); Invalidate();
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        Focus();
        if (HasBar && e.Y >= Height - barH) { dragBar = true; BarSeek(e.X); return; }
        int side; int o = Hit(e.X, e.Y, out side);
        if (o < 0 || e.Button != MouseButtons.Left) return;
        if ((ModifierKeys & Keys.Shift) != 0 && D.Cursor >= 0 && side == D.Side) { if (D.SelLen == 1) anchor = D.Cursor; SelectTo(o); }
        else { anchor = o; D.Cursor = o; D.SelLen = 1; D.Nib = 0; D.Side = side; }
        selecting = true; Win.I.RefreshView();
    }
    void SelectTo(int o) { D.Cursor = Math.Min(anchor, o); D.SelLen = Math.Abs(o - anchor) + 1; D.Nib = 0; }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (dragBar) { BarSeek(e.X); return; }
        int side; int o = Hit(e.X, e.Y, out side);
        if (o < 0) return;
        Win.I.SetHover(o);
        if (selecting && e.Button == MouseButtons.Left && side == D.Side && anchor >= 0 && (o != anchor || D.SelLen > 1)) { SelectTo(o); Win.I.RefreshView(); }
    }
    protected override void OnMouseUp(MouseEventArgs e) { dragBar = false; selecting = false; }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if ((ModifierKeys & Keys.Shift) != 0 && HasBar) { ScrollX = Math.Max(0, Math.Min(ScrollX - Math.Sign(e.Delta) * 6 * cw, ContentW - Width)); Invalidate(); return; }
        D.Top -= Math.Sign(e.Delta) * 3; Win.I.RefreshView();
    }
}

// ---------------------------------------------------------------- difference list
class DiffList : Control
{
    public int Scroll; int itemH, cw; bool drag;
    public DiffList()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        itemH = Z.P(40); cw = TextRenderer.MeasureText(new string('0', 200), U.Mono, new Size(99999, 99), U.TF).Width / 200;
    }
    int MaxScroll { get { return Math.Max(0, D.Bs.Count * itemH - Height); } }
    public void Clamp() { Scroll = Math.Max(0, Math.Min(Scroll, MaxScroll)); }
    public void Ensure(int i) { int y = i * itemH; if (y < Scroll || y + itemH > Scroll + Height) Scroll = y - Height / 2 + itemH / 2; Clamp(); }
    static string Pv(byte[] X, int s, int e)
    {
        StringBuilder b = new StringBuilder(); int m = Math.Min(e, s + 4);
        for (int o = s; o < m; o++) b.Append(o < X.Length ? D.HEX[X[o]] : "--").Append(' ');
        if (e - s > 4) b.Append("... ");
        return b.ToString();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; g.Clear(T.Panel);
        int n = D.Bs.Count, x = Z.P(12), right = Width - Z.P(16);
        if (n == 0) { if (D.Both) U.Tx(g, "No differences.", U.Ui, x, Z.P(8), T.Faint); return; }
        for (int i = Scroll / itemH; i < n; i++)
        {
            int y = i * itemH - Scroll; if (y >= Height) break;
            int s = D.Bs[i], en = D.Be[i];
            if (i == Win.I.Active) { U.Fill(g, T.Act, 0, y, Width, itemH); U.Fill(g, T.Accent, 0, y, Z.P(3), itemH); }
            U.Tx(g, "#" + (i + 1), U.Mono, x, y + Z.P(4), T.Dim);
            U.Tx(g, "0x" + s.ToString("X8"), U.Mono, x + 7 * cw, y + Z.P(4), T.Accent);
            U.TxR(g, (en - s).ToString("N0") + " B", U.Mono, right, y + Z.P(4), T.Dim);
            string a = Pv(D.F[0], s, en), b = Pv(D.F[1], s, en); int y2 = y + Z.P(21);
            U.Tx(g, a, U.MonoS, x, y2, T.Red);
            int ax = x + U.W(g, a, U.MonoS);
            U.Tx(g, "> ", U.MonoS, ax, y2, T.Dim);
            U.Tx(g, b, U.MonoS, ax + U.W(g, "> ", U.MonoS), y2, T.Green);
            U.Fill(g, T.ItLine, 0, y + itemH - 1, Width, 1);
        }
        if (MaxScroll > 0)
        {
            int th = Math.Max(Z.P(24), (int)((long)Height * Height / ((long)n * itemH)));
            int tyy = (int)((long)Scroll * (Height - th) / MaxScroll);
            U.Fill(g, T.Thumb, Width - Z.P(8), tyy, Z.P(6), th);
        }
    }
    void Seek(int y)
    {
        int n = D.Bs.Count; int th = Math.Max(Z.P(24), (int)((long)Height * Height / ((long)n * itemH)));
        Scroll = (int)((long)(y - th / 2) * MaxScroll / Math.Max(1, Height - th)); Clamp(); Invalidate();
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (MaxScroll > 0 && e.X >= Width - Z.P(12)) { drag = true; Seek(e.Y); return; }
        int i = (e.Y + Scroll) / itemH; if (i >= 0 && i < D.Bs.Count) Win.I.GotoBlock(i);
    }
    protected override void OnMouseMove(MouseEventArgs e) { if (drag) Seek(e.Y); }
    protected override void OnMouseUp(MouseEventArgs e) { drag = false; }
    protected override void OnMouseWheel(MouseEventArgs e) { Scroll -= Math.Sign(e.Delta) * itemH * 3; Clamp(); Invalidate(); }
}

// ---------------------------------------------------------------- overview map
class MapView : Control
{
    public bool Dirty = true; Bitmap layer;
    public MapView() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); }
    void Build()
    {
        if (layer != null) layer.Dispose();
        layer = new Bitmap(Math.Max(1, Width), Math.Max(1, Height));
        using (Graphics g = Graphics.FromImage(layer))
        {
            g.Clear(T.Panel);
            if (D.Total > 0)
            {
                int x = Z.P(8), w = Width - Z.P(16), H = Height;
                U.Fill(g, T.MapTrack, x, 0, w, H);
                using (SolidBrush b = new SolidBrush(T.Amber))
                    for (int i = 0; i < D.Bs.Count; i++)
                    {
                        int y0 = (int)((long)D.Bs[i] * H / D.Total), y1 = Math.Max(y0 + 1, (int)(((long)D.Be[i] * H + D.Total - 1) / D.Total));
                        g.FillRectangle(b, x, y0, w, y1 - y0);
                    }
            }
        }
        Dirty = false;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        if (Dirty || layer == null || layer.Width != Width || layer.Height != Height) Build();
        Graphics g = e.Graphics; g.DrawImageUnscaled(layer, 0, 0);
        U.Fill(g, T.Line, 0, 0, 1, Height);
        if (D.Total == 0) return;
        int tr = Math.Max(1, D.TotalRows), H = Height;
        int y = (int)((long)D.Top * H / tr), h = Math.Max(Z.P(6), (int)((long)Win.I.Vis * H / tr));
        using (SolidBrush b = new SolidBrush(Color.FromArgb(70, T.Accent))) g.FillRectangle(b, 2, y, Width - 4, h);
        using (Pen p = new Pen(T.Accent)) g.DrawRectangle(p, 2, y, Width - 5, h - 1);
        if (D.Cursor >= 0) U.Fill(g, T.MapCur, 1, (int)((long)D.Cursor * H / D.Total), Width - 1, 1);
    }
    void Seek(int y) { D.Top = (int)((long)y * D.TotalRows / Math.Max(1, Height)) - Win.I.Vis / 2; Win.I.RefreshView(); }
    protected override void OnMouseDown(MouseEventArgs e) { Seek(e.Y); }
    protected override void OnMouseMove(MouseEventArgs e) { if (e.Button == MouseButtons.Left) Seek(e.Y); }
    protected override void OnMouseWheel(MouseEventArgs e) { D.Top -= Math.Sign(e.Delta) * Win.I.Vis; Win.I.RefreshView(); }
}

class MenuColors : ProfessionalColorTable
{
    public override Color MenuItemSelected { get { return T.Hover; } }
    public override Color MenuItemSelectedGradientBegin { get { return T.Hover; } }
    public override Color MenuItemSelectedGradientEnd { get { return T.Hover; } }
    public override Color MenuItemBorder { get { return T.Line; } }
    public override Color MenuBorder { get { return T.Line; } }
    public override Color ToolStripDropDownBackground { get { return T.Panel2; } }
    public override Color ImageMarginGradientBegin { get { return T.Panel2; } }
    public override Color ImageMarginGradientMiddle { get { return T.Panel2; } }
    public override Color ImageMarginGradientEnd { get { return T.Panel2; } }
    public override Color SeparatorDark { get { return T.Line; } }
    public override Color SeparatorLight { get { return T.Line; } }
}

// ---------------------------------------------------------------- main window
class Win : Form, IMessageFilter
{
    public static Win I;
    public int Active = -1;
    public int Vis { get { return hex.Vis; } }

    HexView hex; DiffList list; MapView map;
    PaintPanel stats, insp, status, listHead, brand; Btn toolsB; static int grp;
    Panel header, side, mainArea; FlowLayoutPanel bar;
    Panel[] card = new Panel[2]; Label[] nameL = new Label[2], metaL = new Label[2];
    Btn[] saveB = new Btn[2];
    Btn swapB, themeB, editB;
    Label counter; TextBox gotoT, findT, replT; Cyc fmode, fside, bprC, gapC;
    string hoverS = "-", msgS = ""; Timer msgTimer = new Timer();
    string shotPath, testPath; bool quiet; int scene;

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int v, int size);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    [STAThread]
    static void Main(string[] args)
    {
        try { SetProcessDPIAware(); } catch { }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Z.F = g.DpiX / 96f;
        U.Init();
        bool light = false;
        try { light = File.ReadAllText(ThemeFile).Trim() == "light"; } catch { }
        List<string> files = new List<string>(); string shot = null, test = null; int scene = 0;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--light") light = true;
            else if (args[i] == "--dark") light = false;
            else if (args[i] == "--scene" && i + 1 < args.Length) int.TryParse(args[++i], out scene);
            else if (args[i] == "--shot" && i + 1 < args.Length) shot = args[++i];
            else if (args[i] == "--selftest" && i + 1 < args.Length) test = args[++i];
            else files.Add(args[i]);
        }
        T.Set(light);
        Win f = new Win(); f.shotPath = shot; f.testPath = test; f.scene = scene;
        if (files.Count > 0) f.LoadFile(0, files[0]);
        if (files.Count > 1) f.LoadFile(1, files[1]);
        Application.AddMessageFilter(f);
        Application.Run(f);
    }
    static string ThemeFile { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BinCompare", "theme.txt"); } }

    // route the mouse wheel to whatever is under the pointer
    public bool PreFilterMessage(ref Message m)
    {
        if (m.Msg == 0x20A)
        {
            IntPtr h = WindowFromPoint(Cursor.Position);
            if (h != IntPtr.Zero && h != m.HWnd && Control.FromHandle(h) != null) { SendMessage(h, m.Msg, m.WParam, m.LParam); return true; }
        }
        return false;
    }

    Label Lab(string t) { return new Label { Text = t, AutoSize = true, Font = U.UiS, Tag = "dim", Margin = new Padding(Z.P(8), Z.P(11), 0, 0) }; }
    Panel Sep(DockStyle d) { return new Panel { Dock = d, Height = 1, Width = 1, Tag = "line" }; }
    Panel VSep() { return new Panel { Width = 1, Height = Z.P(20), Tag = "line", Margin = new Padding(Z.P(6), Z.P(7), Z.P(6), 0) }; }
    TextBox Box(int w)
    {
        return new TextBox { Font = U.Mono, Width = Z.P(w), BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(Z.P(3), Z.P(6), Z.P(3), 0) };
    }
    Btn Cmd(string t, string tip, Action a) { Btn b = new Btn(t); b.Click += delegate { a(); }; tips.SetToolTip(b, tip); return b; }
    ToolTip tips = new ToolTip();

    public Win()
    {
        I = this;
        Text = "BinCompare"; Font = U.Ui; StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(Z.P(1500), Z.P(900)); MinimumSize = new Size(Z.P(900), Z.P(560));
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        AllowDrop = true; KeyPreview = true;

        // ---- header
        header = new Panel { Dock = DockStyle.Top, Height = Z.P(58), Tag = "panel" };
        brand = new PaintPanel(); brand.Painter = delegate(Graphics g)
        {
            g.Clear(T.Panel); int y = (brand.Height - U.Brand.Height) / 2;
            U.Tx(g, "BIN", U.Brand, 0, y, T.Text); U.Tx(g, "COMPARE", U.Brand, U.W(g, "BIN", U.Brand) + 1, y, T.Accent);
        };
        header.Controls.Add(brand);
        for (int k = 0; k < 2; k++) header.Controls.Add(MakeCard(k));
        swapB = Cmd("<>", "Swap A and B", Swap); themeB = Cmd("Light", "Switch between dark and light theme", delegate { SetTheme(!T.Light); });
        header.Controls.Add(swapB); header.Controls.Add(themeB);
        header.Resize += delegate { LayoutHeader(); };

        // ---- toolbar
        bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Padding = new Padding(Z.P(8), Z.P(3), Z.P(8), Z.P(4)), Tag = "panel" };
        bar.Controls.Add(Cmd("◀ Prev", "Previous difference (F7 / P)", PrevDiff));
        counter = new Label { AutoSize = false, Size = new Size(Z.P(140), Z.P(28)), TextAlign = ContentAlignment.MiddleCenter, Font = U.Mono, Tag = "amber", Margin = new Padding(Z.P(3)), Text = "-" };
        bar.Controls.Add(counter);
        Btn nx = Cmd("Next ▶", "Next difference (F8 / N)", NextDiff); nx.Primary = true; nx.Restyle(); bar.Controls.Add(nx);
        bar.Controls.Add(VSep());
        editB = Cmd("Edit: OFF", "Edit mode: click a byte in A or B, then type hex digits (F2)", delegate { SetEdit(!D.Edit); }); bar.Controls.Add(editB);
        bar.Controls.Add(Cmd("Copy A → B", "Copy the current difference block from A into B (Alt+Right)", delegate { CopyBlock(0, 1); }));
        bar.Controls.Add(Cmd("Copy B → A", "Copy the current difference block from B into A (Alt+Left)", delegate { CopyBlock(1, 0); }));
        bar.Controls.Add(Cmd("Undo", "Undo last change (Ctrl+Z, redo Ctrl+Y)", delegate { UndoRedo(false); }));
        bar.Controls.Add(VSep());
        bar.Controls.Add(Lab("GO TO")); gotoT = Box(100); bar.Controls.Add(gotoT);
        gotoT.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; DoGoto(); } };
        tips.SetToolTip(gotoT, "Hex offset, Enter to jump (Ctrl+G)");
        bar.Controls.Add(VSep());
        bar.Controls.Add(Lab("FIND")); findT = Box(170); bar.Controls.Add(findT);
        findT.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Find(!e.Shift); } };
        tips.SetToolTip(findT, "Hex bytes (DE AD BE EF) or text. Enter = find next, Shift+Enter = find previous");
        fmode = new Cyc(0, "Hex", "Text"); fside = new Cyc(0, "in A", "in B"); tips.SetToolTip(fmode, "Search for hex bytes or text (click to switch)"); tips.SetToolTip(fside, "Which file to search (click to switch)");
        bar.Controls.Add(fmode); bar.Controls.Add(fside);
        bar.Controls.Add(Cmd("Find next", "Find the next match after the cursor (Enter in the Find box)", DoFind));
        bar.Controls.Add(Cmd("Find prev", "Find the previous match before the cursor (Shift+Enter in the Find box)", delegate { Find(false); }));
        Btn cnt = Cmd("Count", "Count all matches in the chosen file", CountMatches); bar.Controls.Add(cnt);
        bar.SetFlowBreak(cnt, true);   // keep the REPLACE label and its box together on the next row
        bar.Controls.Add(Lab("REPLACE")); replT = Box(170); bar.Controls.Add(replT);
        replT.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; ReplaceOne(); } };
        tips.SetToolTip(replT, "Replacement, same number of bytes as the search so the file size never changes. Enter = replace");
        bar.Controls.Add(Cmd("Replace", "Replace the match at the cursor and move to the next one (finds the first match if none is selected)", ReplaceOne));
        bar.Controls.Add(Cmd("Replace all", "Replace every match in the chosen file (one Undo reverts it)", delegate { ReplaceAll(true); }));
        bar.Controls.Add(VSep());
        bar.Controls.Add(Lab("BYTES/ROW")); bprC = new Cyc(1, "8", "16", "32"); tips.SetToolTip(bprC, "Bytes per row (click to change)"); bar.Controls.Add(bprC);
        bprC.Changed += delegate { int o = D.Top * D.Bpr; D.Bpr = int.Parse(bprC.Value); D.Top = o / D.Bpr; hex.Recalc(); RefreshView(); };
        Label gl = Lab("MERGE GAP"); bar.Controls.Add(gl); tips.SetToolTip(gl, "Differences closer than this many bytes are grouped into one block");
        gapC = new Cyc(2, "0", "4", "8", "16", "64"); tips.SetToolTip(gapC, "Differences closer than this many bytes are grouped into one block (click to change)"); bar.Controls.Add(gapC);
        gapC.Changed += delegate { D.Gap = int.Parse(gapC.Value); Recompute(false); };
        bar.Controls.Add(Cmd("Export CSV", "Save the difference list as a CSV file", ExportCsv));
        toolsB = Cmd("Tools ▾", "Checksums, patches, fill, copy all differences, reload", ShowTools); bar.Controls.Add(toolsB);

        // ---- side panel
        side = new Panel { Dock = DockStyle.Left, Width = Z.P(300), Tag = "panel" };
        list = new DiffList { Dock = DockStyle.Fill };
        stats = new PaintPanel { Dock = DockStyle.Top, Height = Z.P(134) }; stats.Painter = PaintStats;
        listHead = new PaintPanel { Dock = DockStyle.Top, Height = Z.P(30) };
        listHead.Painter = delegate(Graphics g)
        {
            g.Clear(T.Panel); U.Fill(g, T.Line, 0, 0, listHead.Width, 1);
            U.Tx(g, "DIFFERENCES" + (D.Bs.Count > 0 ? " (" + D.Bs.Count.ToString("N0") + ")" : ""), U.UiS, Z.P(12), Z.P(10), T.Dim);
        };
        insp = new PaintPanel { Dock = DockStyle.Bottom, Height = Z.P(240) }; insp.Painter = PaintInsp;
        side.Controls.Add(list); side.Controls.Add(insp); side.Controls.Add(listHead); side.Controls.Add(stats);
        side.Controls.Add(Sep(DockStyle.Right));

        // ---- centre
        hex = new HexView { Dock = DockStyle.Fill };
        map = new MapView { Dock = DockStyle.Right, Width = Z.P(38) };
        mainArea = new Panel { Dock = DockStyle.Fill, Tag = "bg" };
        mainArea.Controls.Add(hex); mainArea.Controls.Add(map); mainArea.Controls.Add(side);

        // ---- status bar
        status = new PaintPanel { Dock = DockStyle.Bottom, Height = Z.P(26) }; status.Painter = PaintStatus;

        Controls.Add(mainArea); Controls.Add(Sep(DockStyle.Bottom)); Controls.Add(status);
        Controls.Add(Sep(DockStyle.Top)); Controls.Add(bar); Controls.Add(Sep(DockStyle.Top)); Controls.Add(header);

        msgTimer.Interval = 4500; msgTimer.Tick += delegate { msgTimer.Stop(); msgS = ""; status.Invalidate(); };
        DragEnter += delegate(object s, DragEventArgs e) { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
        DragDrop += OnDrop;
        FormClosing += delegate(object s, FormClosingEventArgs e)
        {
            if ((D.Dirty[0] || D.Dirty[1]) && shotPath == null && !quiet &&
                MessageBox.Show(this, "There are unsaved edits. Close anyway?", "BinCompare", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) e.Cancel = true;
        };
        Shown += delegate
        {
            hex.Focus();
            if (testPath != null) BeginInvoke((Action)delegate
            {   // developer self-test: exercises the edit paths and writes the results to a text file
                StringBuilder r = new StringBuilder();
                r.AppendLine("blocks " + D.Bs.Count + " diff " + D.DiffBytes);
                NextDiff(); CopyBlock(0, 1); r.AppendLine("afterCopy blocks " + D.Bs.Count + " B[12]=" + D.F[1][0x12].ToString("X2"));
                UndoRedo(false); r.AppendLine("afterUndo blocks " + D.Bs.Count + " B[12]=" + D.F[1][0x12].ToString("X2"));
                UndoRedo(true); r.AppendLine("afterRedo blocks " + D.Bs.Count);
                SetEdit(true); D.Side = 0; D.Cursor = 0x100; D.Nib = 0; TypeHex(0xD); TypeHex(0xE); TypeHex(0xA); TypeHex(0xD);
                r.AppendLine("typed " + D.F[0][0x100].ToString("X2") + D.F[0][0x101].ToString("X2") + " cursor " + D.Cursor.ToString("X") + " blocks " + D.Bs.Count + " dirty " + D.Dirty[0] + "/" + D.Dirty[1]);
                findT.Text = "DE AD"; DoFind(); r.AppendLine("find at " + D.Cursor.ToString("X") + " len " + D.SelLen);
                PrevDiff(); r.AppendLine("prev -> " + D.Cursor.ToString("X"));
                Activate(); IntPtr lp = (IntPtr)((5 << 16) | 5); SendMessage(gapC.Handle, 0x201, (IntPtr)1, lp); SendMessage(gapC.Handle, 0x202, IntPtr.Zero, lp); r.AppendLine("gap " + D.Gap + " blocks " + D.Bs.Count);
                D.Side = 0; D.Cursor = 0x5000; D.SelLen = 4; CopyBlock(0, 1);
                r.AppendLine("selcopy B[5000]==A " + (D.F[1][0x5000] == D.F[0][0x5000]) + ", B[5004]!=A " + (D.F[1][0x5004] != D.F[0][0x5004]));
                UndoRedo(false);
                string pt = PatchText(); List<Ed> items = ParsePatch(pt); int[] c = CheckPatch(items, 0);
                r.AppendLine("patch items " + items.Count + " match " + c[0] + " already " + c[1] + " mismatch " + c[2] + " outside " + c[3]);
                ApplyItems(items, 0); r.AppendLine("after patch A: blocks " + D.Bs.Count + " diff " + D.DiffBytes);
                UndoRedo(false); r.AppendLine("after group undo: blocks " + D.Bs.Count);
                CopyAll(1, 0, false); r.AppendLine("copyall B>A: blocks " + D.Bs.Count + " diff " + D.DiffBytes);
                UndoRedo(false); r.AppendLine("after undo: blocks " + D.Bs.Count);
                D.Cursor = 0x200; D.SelLen = 16; D.Side = 0; FillWith(0xFF); r.AppendLine("fill A[200]=" + D.F[0][0x200].ToString("X2") + " A[20F]=" + D.F[0][0x20F].ToString("X2") + " A[210]=" + D.F[0][0x210].ToString("X2"));
                fmode.Index = 0; fside.Index = 0; findT.Text = "FF FF"; replT.Text = "12 34";
                CountMatches(); r.AppendLine("count: " + msgS);
                ReplaceAll(false); r.AppendLine("replaceall A[200..203]=" + HexStr(D.F[0], 0x200, 4) + " A[20E..20F]=" + HexStr(D.F[0], 0x20E, 2) + " | " + msgS);
                UndoRedo(false); r.AppendLine("undo -> A[200..201]=" + HexStr(D.F[0], 0x200, 2));
                D.Cursor = -1; ReplaceOne(); r.AppendLine("replace#1 (jump) cursor " + D.Cursor.ToString("X") + " A[200]=" + D.F[0][0x200].ToString("X2"));
                ReplaceOne(); r.AppendLine("replace#2 A[200..201]=" + HexStr(D.F[0], 0x200, 2) + " cursor " + D.Cursor.ToString("X"));
                Find(false); r.AppendLine("find prev -> " + D.Cursor.ToString("X") + " | " + msgS);
                replT.Text = "12"; ReplaceAll(false); r.AppendLine("length check: " + msgS);
                r.AppendLine(HashText());
                File.WriteAllText(testPath, r.ToString()); quiet = true; Close();
            });
            if (shotPath != null) BeginInvoke((Action)delegate
            {
                NextDiff(); Control target = this; Form dlg = null;
                if (scene == 1)
                {   // editing: a typed change in A, a selected range in B
                    SetEdit(true); D.Side = 0; D.Cursor = 0x5020; TypeHex(0xC); TypeHex(0xA); TypeHex(0xF); TypeHex(0xE);
                    D.Side = 1; D.Cursor = 0x5008; D.SelLen = 12; D.Top = 0x5000 / D.Bpr - 4; list.Ensure(2); msgS = ""; RefreshView();
                }
                if (scene == 2)
                {
                    dlg = TextForm("Checksums and hashes", HashText()); dlg.StartPosition = FormStartPosition.Manual; dlg.Location = Location;
                    dlg.Show(this); dlg.Refresh(); target = dlg;
                }
                Refresh();
                Application.DoEvents(); target.Refresh();
                using (Bitmap b = new Bitmap(target.Width, target.Height))
                {
                    target.DrawToBitmap(b, new Rectangle(0, 0, target.Width, target.Height));
                    Point o = target.PointToScreen(Point.Empty); Size cs = ((Form)target).ClientSize;
                    using (Bitmap c = b.Clone(new Rectangle(o.X - target.Left, o.Y - target.Top, cs.Width, cs.Height), b.PixelFormat)) c.Save(shotPath, System.Drawing.Imaging.ImageFormat.Png);
                }
                if (dlg != null) dlg.Close();
                Close();
            });
        };
        LayoutHeader(); ApplyTheme(); Recompute(false);
    }

    Panel MakeCard(int k)
    {
        Panel c = new Panel { Tag = "panel2" }; card[k] = c;
        Label tag = new Label { Text = k == 0 ? "A" : "B", TextAlign = ContentAlignment.MiddleCenter, Font = U.UiB, Tag = k == 0 ? "tagA" : "tagB" };
        Label name = new Label { AutoEllipsis = true, Font = U.UiB, Tag = "text", TextAlign = ContentAlignment.BottomLeft };
        Label meta = new Label { AutoEllipsis = true, Font = U.MonoS, Tag = "dim", TextAlign = ContentAlignment.TopLeft };
        nameL[k] = name; metaL[k] = meta;
        Btn open = Cmd("Open...", "Open a file as " + (k == 0 ? "A" : "B"), delegate { OpenDialog(k); });
        Btn save = Cmd("Save As...", "Save file " + (k == 0 ? "A" : "B") + " under a new name", delegate { SaveFile(k); }); saveB[k] = save;
        c.Controls.Add(tag); c.Controls.Add(name); c.Controls.Add(meta); c.Controls.Add(open); c.Controls.Add(save);
        c.Resize += delegate
        {
            int H = c.Height, bh = Z.P(26), g = Z.P(8);
            tag.SetBounds(g, (H - Z.P(26)) / 2, Z.P(26), Z.P(26));
            save.SetBounds(c.Width - save.Width - g, (H - bh) / 2, save.Width, bh);
            open.SetBounds(save.Left - open.Width - Z.P(6), (H - bh) / 2, open.Width, bh);
            int ix = Z.P(44), iw = Math.Max(10, open.Left - ix - g);
            name.SetBounds(ix, 0, iw, H / 2 + 1); meta.SetBounds(ix, H / 2 + 1, iw, H / 2 - 1);
        };
        return c;
    }
    void LayoutHeader()
    {
        int h = header.Height, pad = Z.P(10), x = Z.P(150), bh = Z.P(28);
        brand.SetBounds(Z.P(14), 0, Z.P(130), h);
        int avail = header.Width - x - themeB.Width - swapB.Width - pad * 4, cwd = Math.Max(Z.P(120), avail / 2);
        card[0].SetBounds(x, pad, cwd, h - 2 * pad);
        swapB.SetBounds(x + cwd + pad, (h - bh) / 2, swapB.Width, bh);
        card[1].SetBounds(swapB.Right + pad, pad, cwd, h - 2 * pad);
        themeB.SetBounds(card[1].Right + pad, (h - bh) / 2, themeB.Width, bh);
    }

    // ---- theme
    void StyleAll(Control c)
    {
        foreach (Control k in c.Controls)
        {
            Btn b = k as Btn;
            if (b != null) b.Restyle();
            else if (k is TextBox || k is ComboBox) { k.BackColor = T.Panel2; k.ForeColor = T.Text; }
            else
            {
                string t = k.Tag as string;
                if (t == "dim") k.ForeColor = T.Dim; else if (t == "text") k.ForeColor = T.Text; else if (t == "amber") k.ForeColor = T.Amber;
                else if (t == "panel") k.BackColor = T.Panel; else if (t == "panel2") k.BackColor = T.Panel2; else if (t == "line") k.BackColor = T.Line;
                else if (t == "bg") k.BackColor = T.Bg;
                else if (t == "tagA") { k.BackColor = T.RedBg; k.ForeColor = T.Red; }
                else if (t == "tagB") { k.BackColor = T.GreenBg; k.ForeColor = T.Green; }
            }
            StyleAll(k); k.Invalidate();
        }
    }
    void ApplyTheme()
    {
        BackColor = T.Bg; ForeColor = T.Text; themeB.Text = T.Light ? "Dark" : "Light"; map.Dirty = true;
        StyleAll(this); UpdateCards(); SetEdit(D.Edit);
        if (IsHandleCreated) { int v = T.Light ? 0 : 1; try { DwmSetWindowAttribute(Handle, 20, ref v, 4); } catch { } }
        Invalidate(true);
    }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); int v = T.Light ? 0 : 1; try { DwmSetWindowAttribute(Handle, 20, ref v, 4); } catch { } }
    void SetTheme(bool light)
    {
        T.Set(light); ApplyTheme();
        try { Directory.CreateDirectory(Path.GetDirectoryName(ThemeFile)); File.WriteAllText(ThemeFile, light ? "light" : "dark"); } catch { }
    }

    // ---- painting of the small panels
    void KV(Graphics g, string k, string v, Color vc, ref int y, int right)
    {
        U.Tx(g, k, U.Ui, Z.P(12), y, T.Dim); U.TxR(g, v, U.Mono, right, y, vc); y += Z.P(20);
    }
    void PaintStats(Graphics g)
    {
        g.Clear(T.Panel); int y = Z.P(10), right = stats.Width - Z.P(14);
        U.Tx(g, "SUMMARY", U.UiS, Z.P(12), y, T.Dim); y += Z.P(22);
        if (!D.Both) { U.Tx(g, "Load two files to compare.", U.Ui, Z.P(12), y, T.Faint); return; }
        bool same = D.DiffBytes == 0; double pct = D.Total > 0 ? 100.0 * (D.Total - D.DiffBytes) / D.Total : 100;
        KV(g, "Result", same ? "IDENTICAL" : "DIFFERENT", same ? T.Green : T.Amber, ref y, right);
        KV(g, "Differing bytes", D.DiffBytes.ToString("N0"), T.Text, ref y, right);
        KV(g, "Diff blocks", D.Bs.Count.ToString("N0"), T.Text, ref y, right);
        KV(g, "Identical", pct.ToString(pct > 99.9 && pct < 100 ? "F4" : "F2") + " %", T.Text, ref y, right);
        int dl = D.F[1].Length - D.F[0].Length;
        KV(g, "Size", dl == 0 ? "same" : (dl > 0 ? "+" : "") + dl.ToString("N0") + " B", T.Text, ref y, right);
    }
    static string Rd(byte[] X, int o, int n, bool le)
    {
        if (X == null || o + n > X.Length) return "-";
        ulong v = 0; for (int k = 0; k < n; k++) v = v * 256 + X[o + (le ? n - 1 - k : k)];
        return v.ToString();
    }
    static string Val(byte[] X, int o, int kind)
    {
        int[] w = { 1, 1, 2, 2, 2, 4, 4, 4, 4, 1 };
        if (X == null || o + w[kind] > X.Length) return "-";
        switch (kind)
        {
            case 0: return X[o].ToString();
            case 1: return ((sbyte)X[o]).ToString();
            case 2: return Rd(X, o, 2, true);
            case 3: return Rd(X, o, 2, false);
            case 4: return BitConverter.ToInt16(X, o).ToString();
            case 5: return Rd(X, o, 4, true);
            case 6: return Rd(X, o, 4, false);
            case 7: return BitConverter.ToInt32(X, o).ToString();
            case 8: return BitConverter.ToSingle(X, o).ToString("G6");
            default: return Convert.ToString(X[o], 2).PadLeft(8, '0');
        }
    }
    void PaintInsp(Graphics g)
    {
        g.Clear(T.Panel); U.Fill(g, T.Line, 0, 0, insp.Width, 1);
        int y = Z.P(10), o = D.Cursor, colA = insp.Width - Z.P(120), colB = insp.Width - Z.P(14);
        U.Tx(g, "INSPECTOR" + (o >= 0 ? " @ 0x" + o.ToString("X8") : ""), U.UiS, Z.P(12), y, T.Dim); y += Z.P(22);
        if (o < 0) { U.Tx(g, "Click a byte to inspect.", U.Ui, Z.P(12), y, T.Faint); return; }
        U.TxR(g, "A", U.MonoS, colA, y, T.Dim); U.TxR(g, "B", U.MonoS, colB, y, T.Dim); y += Z.P(17);
        string[] nm = { "u8", "i8", "u16 LE", "u16 BE", "i16 LE", "u32 LE", "u32 BE", "i32 LE", "float LE", "binary" };
        for (int i = 0; i < nm.Length; i++)
        {
            string a = Val(D.F[0], o, i), b = Val(D.F[1], o, i);
            U.Tx(g, nm[i], U.MonoS, Z.P(12), y, T.Dim); U.TxR(g, a, U.Mono, colA, y, T.Text);
            U.TxR(g, b, U.Mono, colB, y, a != b && D.Both ? T.Amber : T.Text); y += Z.P(18);
        }
    }
    void PaintStatus(Graphics g)
    {
        g.Clear(T.Panel); int y = (status.Height - U.MonoS.Height) / 2, x = Z.P(12);
        string a = "Hover " + hoverS + "    Cursor " + (D.Cursor >= 0 ? "0x" + D.Cursor.ToString("X8") + " (" + D.Cursor.ToString("N0") + ") in " + (D.Side == 0 ? "A" : "B") + (D.SelLen > 1 ? "  sel " + D.SelLen.ToString("N0") + " B" : "") : "-") + "    ";
        U.Tx(g, a, U.MonoS, x, y, T.Dim); U.Tx(g, msgS, U.MonoS, x + U.W(g, a, U.MonoS), y, T.Amber);
        U.TxR(g, "F7/F8 diffs  |  F2 edit  |  Alt+Left/Right copy block  |  Ctrl+Z undo  |  Ctrl+G go to", U.MonoS, status.Width - Z.P(12), y, T.Dim);
    }
    public void SetHover(int o) { string s = "0x" + o.ToString("X8"); if (s != hoverS) { hoverS = s; status.Invalidate(); } }
    void Msg(string s) { msgS = s; status.Invalidate(); msgTimer.Stop(); msgTimer.Start(); }

    // ---- refresh
    public void RefreshView()
    {
        if (hex == null || map == null || status == null) return; // still constructing
        D.Top = Math.Max(0, Math.Min(D.Top, D.TotalRows - Math.Max(1, hex.Vis - 2)));
        Active = D.BlockAt(D.Cursor);
        counter.Text = D.Bs.Count > 0 ? "Diff " + (Active >= 0 ? (Active + 1).ToString() : "-") + " / " + D.Bs.Count.ToString("N0") : (D.Both ? "No differences" : "-");
        hex.Invalidate(); list.Invalidate(); map.Invalidate(); insp.Invalidate(); status.Invalidate();
    }
    void Recompute(bool keep)
    {
        D.Compute(); UpdateCards();
        if (!keep) list.Scroll = 0; list.Clamp(); map.Dirty = true;
        stats.Invalidate(); listHead.Invalidate();
        Text = D.Both ? D.Name[0] + "  <>  " + D.Name[1] + " - BinCompare" : "BinCompare";
        RefreshView();
    }
    void UpdateCards()
    {
        for (int k = 0; k < 2; k++)
        {
            byte[] X = D.F[k];
            nameL[k].Text = X != null ? D.Name[k] : "No file - drop here or Open";
            nameL[k].ForeColor = X != null ? T.Text : T.Dim;
            metaL[k].Text = X != null ? X.Length.ToString("N0") + " bytes (0x" + X.Length.ToString("X") + ")  CRC32 " + D.Crc[k].ToString("X8") + (D.Dirty[k] ? "  * modified, not saved" : "") : "";
            metaL[k].ForeColor = D.Dirty[k] ? T.Amber : T.Dim;
            saveB[k].Visible = X != null; saveB[k].Warn = D.Dirty[k]; saveB[k].Restyle();
        }
    }
    void ScrollTo(int o) { int r = o / D.Bpr; if (r < D.Top || r >= D.Top + hex.Vis - 1) D.Top = Math.Max(0, r - 3); }
    void SetCursor(int o, int len) { D.Nib = 0; D.Cursor = o; D.SelLen = Math.Max(1, len); ScrollTo(o); RefreshView(); }

    // ---- files
    public void LoadFile(int side, string path)
    {
        if (D.Dirty[side] && MessageBox.Show(this, "File " + (side == 0 ? "A" : "B") + " has unsaved edits. Discard them and load " + Path.GetFileName(path) + "?",
            "BinCompare", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        byte[] u;
        try { u = File.ReadAllBytes(path); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "BinCompare", MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
        D.F[side] = u; D.Name[side] = Path.GetFileName(path); D.FPath[side] = path; D.Crc[side] = D.Crc32(u); D.Dirty[side] = false; D.Nib = 0;
        D.Undo.RemoveAll(delegate(Ed x) { return x.Side == side; }); D.Redo.Clear();
        Recompute(false);
    }
    void OpenDialog(int side)
    {
        using (OpenFileDialog d = new OpenFileDialog())
        {
            d.Title = "Open file " + (side == 0 ? "A" : "B"); d.Filter = "Binary files (*.bin)|*.bin|All files (*.*)|*.*";
            if (d.ShowDialog(this) == DialogResult.OK) LoadFile(side, d.FileName);
        }
    }
    void SaveFile(int side)
    {
        if (D.F[side] == null) return;
        using (SaveFileDialog d = new SaveFileDialog())
        {
            d.Title = "Save file " + (side == 0 ? "A" : "B") + " as"; d.Filter = "Binary files (*.bin)|*.bin|All files (*.*)|*.*";
            d.FileName = Path.GetFileNameWithoutExtension(D.Name[side]) + "_edited" + Path.GetExtension(D.Name[side]);
            try { d.InitialDirectory = Path.GetDirectoryName(D.FPath[side]); } catch { }
            if (d.ShowDialog(this) != DialogResult.OK) return;
            try { File.WriteAllBytes(d.FileName, D.F[side]); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "BinCompare", MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
            D.Name[side] = Path.GetFileName(d.FileName); D.FPath[side] = d.FileName; D.Dirty[side] = false;
            Recompute(true); Msg("Saved " + D.Name[side]);
        }
    }
    void Swap()
    {
        byte[] f = D.F[0]; D.F[0] = D.F[1]; D.F[1] = f;
        string s = D.Name[0]; D.Name[0] = D.Name[1]; D.Name[1] = s; s = D.FPath[0]; D.FPath[0] = D.FPath[1]; D.FPath[1] = s;
        uint c = D.Crc[0]; D.Crc[0] = D.Crc[1]; D.Crc[1] = c; bool b = D.Dirty[0]; D.Dirty[0] = D.Dirty[1]; D.Dirty[1] = b;
        foreach (Ed e in D.Undo) e.Side = 1 - e.Side; foreach (Ed e in D.Redo) e.Side = 1 - e.Side;
        Recompute(false);
    }
    void OnDrop(object s, DragEventArgs e)
    {
        string[] f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f == null || f.Length == 0) return;
        if (f.Length >= 2) { LoadFile(0, f[0]); LoadFile(1, f[1]); return; }
        Point pt = new Point(e.X, e.Y); int side;
        if (card[1].RectangleToScreen(card[1].ClientRectangle).Contains(pt)) side = 1;
        else if (card[0].RectangleToScreen(card[0].ClientRectangle).Contains(pt)) side = 0;
        else side = D.F[0] == null ? 0 : 1;
        LoadFile(side, f[0]);
    }

    // ---- navigation
    public void GotoBlock(int i)
    {
        if (i < 0 || i >= D.Bs.Count) return;
        D.Cursor = D.Bs[i]; D.SelLen = 1; D.Nib = 0; ScrollTo(D.Cursor); list.Ensure(i); RefreshView();
    }
    void NextDiff()
    {
        int n = D.Bs.Count; if (n == 0) { Msg("No differences"); return; }
        int i = D.FirstAfter(D.Cursor); if (i >= n) { i = 0; Msg("Wrapped to first difference"); }
        GotoBlock(i);
    }
    void PrevDiff()
    {
        int n = D.Bs.Count; if (n == 0) { Msg("No differences"); return; }
        int i = D.FirstAfter(D.Cursor < 0 ? 0 : D.Cursor - 1) - 1;
        if (i >= 0 && D.Bs[i] >= D.Cursor) i--;
        if (i < 0) { i = n - 1; Msg("Wrapped to last difference"); }
        GotoBlock(i);
    }
    void DoGoto()
    {
        string t = gotoT.Text.Trim(); if (t.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) t = t.Substring(2);
        int o;
        if (!int.TryParse(t, System.Globalization.NumberStyles.HexNumber, null, out o)) { Msg("Enter a hex offset"); return; }
        if (o >= D.Total) { Msg("Offset beyond end of file"); return; }
        SetCursor(o, 1); hex.Focus();
    }
    static int Scan(byte[] X, byte[] p, int from)
    {
        int last = X.Length - p.Length, i = Math.Max(0, from);
        while (i <= last)
        {
            i = Array.IndexOf(X, p[0], i); if (i < 0 || i > last) return -1;
            int k = 1; while (k < p.Length && X[i + k] == p[k]) k++;
            if (k == p.Length) return i;
            i++;
        }
        return -1;
    }
    byte[] Pattern(string q, string what)
    {
        if (fmode.Index == 0) { byte[] h = HexBytes(q); if (h == null) Msg("Enter " + what + " as hex bytes, e.g. DE AD BE EF"); return h; }
        if (q.Length == 0) { Msg("Enter " + what + " as text"); return null; }
        return Encoding.UTF8.GetBytes(q);
    }
    static int ScanBack(byte[] X, byte[] p, int from)
    {
        int i = Math.Min(from, X.Length - p.Length);
        while (i >= 0)
        {
            i = Array.LastIndexOf(X, p[0], i); if (i < 0) return -1;
            int k = 1; while (k < p.Length && X[i + k] == p[k]) k++;
            if (k == p.Length) return i;
            i--;
        }
        return -1;
    }
    void DoFind() { Find(true); }
    void Find(bool forward)
    {
        int sd = fside.Index; byte[] X = D.F[sd]; if (X == null) { Msg("No file loaded on that side"); return; }
        byte[] p = Pattern(findT.Text, "what to find"); if (p == null) return;
        int at; bool wrapped = false;
        if (forward) { at = Scan(X, p, D.Cursor + 1); if (at < 0) { at = Scan(X, p, 0); wrapped = at >= 0; } }
        else { at = ScanBack(X, p, D.Cursor < 0 ? X.Length : D.Cursor - 1); if (at < 0) { at = ScanBack(X, p, X.Length); wrapped = at >= 0; } }
        if (at < 0) { Msg("Not found"); return; }
        D.Side = sd; SetCursor(at, p.Length);
        Msg((wrapped ? "Wrapped - found at 0x" : "Found at 0x") + at.ToString("X8"));
    }
    void CountMatches()
    {
        int sd = fside.Index; byte[] X = D.F[sd]; if (X == null) { Msg("No file loaded on that side"); return; }
        byte[] p = Pattern(findT.Text, "what to find"); if (p == null) return;
        int c = 0; for (int i = Scan(X, p, 0); i >= 0; i = Scan(X, p, i + p.Length)) c++;   // non-overlapping, same as Replace all
        Msg(c.ToString("N0") + " match(es) in " + (sd == 0 ? "A" : "B"));
    }
    byte[] Replacement(byte[] p)
    {
        byte[] r = Pattern(replT.Text, "the replacement"); if (r == null) return null;
        if (r.Length != p.Length) { Msg("Replacement must be the same length as the search: " + p.Length + " byte(s), not " + r.Length); return null; }
        return r;
    }
    void ReplaceOne()
    {
        int sd = fside.Index; byte[] X = D.F[sd]; if (X == null) { Msg("No file loaded on that side"); return; }
        byte[] p = Pattern(findT.Text, "what to find"); if (p == null) return;
        byte[] r = Replacement(p); if (r == null) return;
        if (D.Side != sd || D.Cursor < 0 || D.Cursor + p.Length > X.Length || !Same(X, D.Cursor, p)) { Find(true); return; }
        int at = D.Cursor; WriteBytes(sd, at, (byte[])r.Clone());
        int nx = Scan(X, p, at + p.Length);
        if (nx >= 0) { SetCursor(nx, p.Length); Msg("Replaced at 0x" + at.ToString("X8") + " - next match at 0x" + nx.ToString("X8")); }
        else { D.Cursor = at; D.SelLen = p.Length; RefreshView(); Msg("Replaced at 0x" + at.ToString("X8") + " - no more matches after it"); }
    }
    void ReplaceAll(bool ask)
    {
        int sd = fside.Index; byte[] X = D.F[sd]; if (X == null) { Msg("No file loaded on that side"); return; }
        byte[] p = Pattern(findT.Text, "what to find"); if (p == null) return;
        byte[] r = Replacement(p); if (r == null) return;
        if (Same(r, 0, p)) { Msg("Search and replacement are the same"); return; }
        List<int> hits = new List<int>();
        for (int i = Scan(X, p, 0); i >= 0; i = Scan(X, p, i + p.Length)) hits.Add(i);
        if (hits.Count == 0) { Msg("Not found"); return; }
        string ab = sd == 0 ? "A" : "B";
        if (ask && MessageBox.Show(this, "Replace " + hits.Count.ToString("N0") + " match(es) in file " + ab + "?\n\nThe file is changed in memory only (one Undo reverts it).",
            "BinCompare", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        int gid = ++grp; foreach (int h in hits) WriteBytes(sd, h, (byte[])r.Clone(), gid);
        AfterEdit(sd); D.Side = sd; SetCursor(hits[0], p.Length);
        Msg("Replaced " + hits.Count.ToString("N0") + " match(es) in " + ab + " (one Undo reverts it)");
    }

    // ---- editing
    void WriteBytes(int side, int off, byte[] data, int group = 0)
    {
        byte[] X = D.F[side], old = new byte[data.Length];
        Buffer.BlockCopy(X, off, old, 0, data.Length); Buffer.BlockCopy(data, 0, X, off, data.Length);
        D.Undo.Add(new Ed { Side = side, Off = off, Old = old, Neu = data, Group = group }); D.Redo.Clear(); if (group == 0) AfterEdit(side);
    }
    void AfterEdit(int side) { D.Dirty[side] = true; D.Crc[side] = D.Crc32(D.F[side]); Recompute(true); }
    void SetEdit(bool on)
    {
        bool changed = on != D.Edit; D.Edit = on; D.Nib = 0; editB.Text = on ? "Edit: ON" : "Edit: OFF"; editB.Warn = on; editB.Restyle();
        if (on && changed) Msg("Edit mode: click a byte in A or B and type hex digits");
    }
    void TypeHex(int v)
    {
        byte[] X = D.F[D.Side]; int o = D.Cursor;
        if (X == null || o < 0) { Msg("Click a byte first"); return; }
        if (o >= X.Length) { Msg("Past the end of file " + (D.Side == 0 ? "A" : "B")); return; }
        byte old = X[o]; bool second = D.Nib == 1;
        byte nv = (byte)(second ? ((old & 0xF0) | v) : ((v << 4) | (old & 0x0F)));
        D.SelLen = 1; WriteBytes(D.Side, o, new byte[] { nv });
        if (second) { D.Nib = 0; if (o + 1 < X.Length) { D.Cursor = o + 1; ScrollTo(D.Cursor); } } else D.Nib = 1;
        RefreshView();
    }
    void CopyBlock(int from, int to)
    {
        byte[] F = D.F[from], To = D.F[to]; if (F == null || To == null) { Msg("Load two files first"); return; }
        int s, e; if (D.SelLen > 1) { s = D.Cursor; e = D.Cursor + D.SelLen; } else { int i = D.BlockAt(D.Cursor); if (i < 0) { Msg("Put the cursor on a difference (F8) or select a range first"); return; } s = D.Bs[i]; e = D.Be[i]; }
        int end = Math.Min(e, Math.Min(F.Length, To.Length));
        if (end <= s) { Msg("That block is past the end of the shorter file - cannot copy"); return; }
        byte[] data = new byte[end - s]; Buffer.BlockCopy(F, s, data, 0, data.Length);
        WriteBytes(to, s, data);
        Msg("Copied " + data.Length.ToString("N0") + " bytes " + (from == 0 ? "A > B" : "B > A") + " at 0x" + s.ToString("X8") + (end < e ? " (rest is past end of file)" : ""));
    }
    void UndoRedo(bool redo)
    {
        List<Ed> src = redo ? D.Redo : D.Undo, dst = redo ? D.Undo : D.Redo;
        if (src.Count == 0) { Msg(redo ? "Nothing to redo" : "Nothing to undo"); return; }
        Ed u = src[src.Count - 1]; int gid = u.Group; byte[] d;
        do
        {
            u = src[src.Count - 1]; src.RemoveAt(src.Count - 1); dst.Add(u);
            d = redo ? u.Neu : u.Old; Buffer.BlockCopy(d, 0, D.F[u.Side], u.Off, d.Length);
        } while (gid != 0 && src.Count > 0 && src[src.Count - 1].Group == gid);
        D.Cursor = u.Off; D.Side = u.Side; D.SelLen = 1; D.Nib = 0; ScrollTo(u.Off); AfterEdit(u.Side);
        Msg((redo ? "Redid" : "Undid") + " change in " + (u.Side == 0 ? "A" : "B") + " at 0x" + u.Off.ToString("X8") + " (" + d.Length.ToString("N0") + " B)");
    }
    void ExportCsv()
    {
        if (D.Bs.Count == 0) { Msg("Nothing to export"); return; }
        using (SaveFileDialog d = new SaveFileDialog())
        {
            d.Filter = "CSV (*.csv)|*.csv"; d.FileName = "compare_" + Path.GetFileNameWithoutExtension(D.Name[0]) + "_vs_" + Path.GetFileNameWithoutExtension(D.Name[1]) + ".csv";
            if (d.ShowDialog(this) != DialogResult.OK) return;
            StringBuilder sb = new StringBuilder("index,offset_hex,offset_dec,length,A_bytes,B_bytes\r\n");
            for (int i = 0; i < D.Bs.Count; i++)
            {
                int s = D.Bs[i], e = D.Be[i];
                sb.Append(i + 1).Append(",0x").Append(s.ToString("X8")).Append(',').Append(s).Append(',').Append(e - s).Append(',');
                for (int p = 0; p < 2; p++)
                {
                    int m = Math.Min(e, s + 64);
                    for (int o = s; o < m; o++) { sb.Append(o < D.F[p].Length ? D.HEX[D.F[p][o]] : "--"); if (o < m - 1) sb.Append(' '); }
                    if (e - s > 64) sb.Append(" ...");
                    sb.Append(p == 0 ? "," : "\r\n");
                }
            }
            try { File.WriteAllText(d.FileName, sb.ToString()); Msg("Exported " + Path.GetFileName(d.FileName)); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "BinCompare", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
    }

    // ---- clipboard, fill, copy all, reload
    static byte[] HexBytes(string q)
    {
        StringBuilder b = new StringBuilder();
        foreach (char ch in q.Replace("0x", "").Replace("0X", "")) if (!char.IsWhiteSpace(ch) && ch != ',' && ch != '-') b.Append(ch);
        string t = b.ToString(); if (t.Length == 0 || t.Length % 2 != 0) return null;
        byte[] p = new byte[t.Length / 2];
        for (int i = 0; i < p.Length; i++)
            if (!byte.TryParse(t.Substring(i * 2, 2), System.Globalization.NumberStyles.HexNumber, null, out p[i])) return null;
        return p;
    }
    static string HexStr(byte[] X, int s, int len)
    {
        StringBuilder b = new StringBuilder(len * 3);
        for (int i = 0; i < len; i++) { if (i > 0) b.Append(' '); b.Append(D.HEX[X[s + i]]); }
        return b.ToString();
    }
    void CopyHex()
    {
        byte[] X = D.F[D.Side]; if (X == null || D.Cursor < 0 || D.Cursor >= X.Length) { Msg("Nothing selected"); return; }
        int len = Math.Min(D.SelLen, X.Length - D.Cursor);
        if (len > 4 * 1024 * 1024) { Msg("Selection too large to copy as text"); return; }
        try { Clipboard.SetText(HexStr(X, D.Cursor, len)); Msg("Copied " + len.ToString("N0") + " byte(s) as hex"); } catch { Msg("Clipboard is busy"); }
    }
    void PasteHex()
    {
        if (!D.Edit) { Msg("Turn on edit mode (F2) to paste"); return; }
        byte[] X = D.F[D.Side]; if (X == null || D.Cursor < 0 || D.Cursor >= X.Length) { Msg("Click a byte first"); return; }
        byte[] p = null; try { p = HexBytes(Clipboard.GetText()); } catch { }
        if (p == null) { Msg("Clipboard does not contain hex bytes"); return; }
        int len = Math.Min(p.Length, X.Length - D.Cursor); byte[] data = new byte[len]; Buffer.BlockCopy(p, 0, data, 0, len);
        D.SelLen = len; WriteBytes(D.Side, D.Cursor, data);
        Msg("Pasted " + len.ToString("N0") + " byte(s) at 0x" + D.Cursor.ToString("X8") + (len < p.Length ? " (clipped at end of file)" : ""));
    }
    void FillSel()
    {
        byte[] X = D.F[D.Side]; if (X == null || D.Cursor < 0 || D.Cursor >= X.Length) { Msg("Select the bytes to fill first"); return; }
        int len = Math.Min(D.SelLen, X.Length - D.Cursor);
        string v = Ask("Fill selection", "Fill " + len.ToString("N0") + " byte(s) at 0x" + D.Cursor.ToString("X8") + " in file " + (D.Side == 0 ? "A" : "B") + " with hex value:", "FF");
        if (v == null) return;
        byte[] b = HexBytes(v); if (b == null || b.Length != 1) { Msg("Enter one hex byte, e.g. FF"); return; }
        FillWith(b[0]);
    }
    void FillWith(byte val)
    {
        byte[] X = D.F[D.Side]; int len = Math.Min(D.SelLen, X.Length - D.Cursor); byte[] data = new byte[len];
        for (int i = 0; i < len; i++) data[i] = val;
        WriteBytes(D.Side, D.Cursor, data); Msg("Filled " + len.ToString("N0") + " byte(s) with " + D.HEX[val]);
    }
    void CopyAll(int from, int to, bool ask)
    {
        byte[] F = D.F[from], To = D.F[to]; if (F == null || To == null) { Msg("Load two files first"); return; }
        if (D.Bs.Count == 0) { Msg("No differences"); return; }
        string dir = from == 0 ? "A to B" : "B to A";
        if (ask && MessageBox.Show(this, "Copy all " + D.Bs.Count.ToString("N0") + " difference blocks from " + dir + "?\n\nFile " + (to == 0 ? "A" : "B") + " will be changed in memory (one Undo reverts it).",
            "BinCompare", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        int n = Math.Min(F.Length, To.Length), gid = ++grp, blocks = 0; long bytes = 0;
        for (int i = 0; i < D.Bs.Count; i++)
        {
            int s = D.Bs[i], e = Math.Min(D.Be[i], n); if (e <= s) continue;
            byte[] data = new byte[e - s]; Buffer.BlockCopy(F, s, data, 0, data.Length);
            WriteBytes(to, s, data, gid); blocks++; bytes += data.Length;
        }
        if (blocks == 0) { Msg("Nothing to copy"); return; }
        AfterEdit(to); Msg("Copied " + blocks.ToString("N0") + " blocks (" + bytes.ToString("N0") + " bytes) " + dir);
    }
    void Reload()
    {
        int done = 0;
        for (int k = 0; k < 2; k++) if (D.FPath[k] != "" && File.Exists(D.FPath[k])) { LoadFile(k, D.FPath[k]); done++; }
        Msg(done > 0 ? "Reloaded from disk" : "Nothing to reload");
    }

    // ---- checksums
    static string HashHex(System.Security.Cryptography.HashAlgorithm h, byte[] X) { using (h) return BitConverter.ToString(h.ComputeHash(X)).Replace("-", ""); }
    static void Sums(byte[] X, int s, int len, out uint sum8, out uint sum16)
    {
        uint a = 0, b = 0;
        for (int i = 0; i < len; i++) a += X[s + i];
        for (int i = 0; i + 1 < len; i += 2) b += (uint)(X[s + i] | (X[s + i + 1] << 8));
        sum8 = a; sum16 = b;
    }
    string HashText()
    {
        StringBuilder sb = new StringBuilder();
        for (int k = 0; k < 2; k++)
        {
            byte[] X = D.F[k]; if (X == null) continue; uint s8, s16; Sums(X, 0, X.Length, out s8, out s16);
            sb.AppendLine("File " + (k == 0 ? "A" : "B") + ": " + D.Name[k] + (D.Dirty[k] ? "  (with unsaved edits)" : ""));
            sb.AppendLine("  Size      " + X.Length.ToString("N0") + " bytes (0x" + X.Length.ToString("X") + ")");
            sb.AppendLine("  CRC32     " + D.Crc[k].ToString("X8"));
            sb.AppendLine("  MD5       " + HashHex(System.Security.Cryptography.MD5.Create(), X));
            sb.AppendLine("  SHA-1     " + HashHex(System.Security.Cryptography.SHA1.Create(), X));
            sb.AppendLine("  SHA-256   " + HashHex(System.Security.Cryptography.SHA256.Create(), X));
            sb.AppendLine("  Sum8      " + s8.ToString("X8") + "   (32-bit sum of all bytes)");
            sb.AppendLine("  Sum16 LE  " + s16.ToString("X8") + "   (32-bit sum of 16-bit little-endian words)");
            sb.AppendLine();
        }
        if (D.Both) sb.AppendLine(D.DiffBytes == 0 ? "The two files are IDENTICAL." : "The two files are DIFFERENT (" + D.DiffBytes.ToString("N0") + " bytes).");
        byte[] S = D.F[D.Side];
        if (S != null && D.SelLen > 1 && D.Cursor >= 0 && D.Cursor < S.Length)
        {
            int len = Math.Min(D.SelLen, S.Length - D.Cursor); byte[] part = new byte[len]; Buffer.BlockCopy(S, D.Cursor, part, 0, len);
            uint s8, s16; Sums(part, 0, len, out s8, out s16);
            sb.AppendLine(); sb.AppendLine("Selection in " + (D.Side == 0 ? "A" : "B") + ": 0x" + D.Cursor.ToString("X8") + " - 0x" + (D.Cursor + len - 1).ToString("X8") + " (" + len.ToString("N0") + " bytes)");
            sb.AppendLine("  CRC32     " + D.Crc32(part).ToString("X8"));
            sb.AppendLine("  Sum8      " + s8.ToString("X8"));
            sb.AppendLine("  Sum16 LE  " + s16.ToString("X8"));
        }
        return sb.ToString();
    }
    void Hashes()
    {
        if (D.F[0] == null && D.F[1] == null) { Msg("Load a file first"); return; }
        Cursor = Cursors.WaitCursor; string t; try { t = HashText(); } finally { Cursor = Cursors.Default; }
        ShowText("Checksums and hashes", t);
    }

    // ---- patches: a text list of "OFFSET: ORIGINAL -> NEW" that can be applied to another file
    string PatchText()
    {
        byte[] A = D.F[0], B = D.F[1]; int n = Math.Min(A.Length, B.Length);
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("# BinCompare patch");
        sb.AppendLine("# from: " + D.Name[0] + " (" + A.Length + " bytes, CRC32 " + D.Crc[0].ToString("X8") + ")");
        sb.AppendLine("# to:   " + D.Name[1] + " (" + B.Length + " bytes, CRC32 " + D.Crc[1].ToString("X8") + ")");
        sb.AppendLine("# format: OFFSET: ORIGINAL BYTES -> NEW BYTES   (all hex)");
        for (int i = 0; i < D.Bs.Count; i++)
        {
            int s = D.Bs[i], e = Math.Min(D.Be[i], n); if (e <= s) continue;
            sb.Append(s.ToString("X8")).Append(": ").Append(HexStr(A, s, e - s)).Append(" -> ").AppendLine(HexStr(B, s, e - s));
        }
        return sb.ToString();
    }
    static List<Ed> ParsePatch(string text)
    {
        List<Ed> items = new List<Ed>(); int ln = 0;
        foreach (string raw in text.Split('\n'))
        {
            ln++; string l = raw.Trim(); if (l.Length == 0 || l[0] == '#') continue;
            int c = l.IndexOf(':'), a = l.IndexOf("->"); int off;
            if (c < 0 || a < c || !int.TryParse(l.Substring(0, c).Trim(), System.Globalization.NumberStyles.HexNumber, null, out off)) throw new FormatException("Line " + ln + " is not a patch line.");
            byte[] o = HexBytes(l.Substring(c + 1, a - c - 1)), nw = HexBytes(l.Substring(a + 2));
            if (o == null || nw == null || o.Length != nw.Length) throw new FormatException("Line " + ln + " has bad or unequal byte lists.");
            items.Add(new Ed { Off = off, Old = o, Neu = nw });
        }
        return items;
    }
    static bool Same(byte[] X, int off, byte[] p) { for (int i = 0; i < p.Length; i++) if (X[off + i] != p[i]) return false; return true; }
    // returns { matches original, already applied, differs from both, outside file }
    static int[] CheckPatch(List<Ed> items, int side)
    {
        byte[] X = D.F[side]; int[] c = new int[4];
        foreach (Ed it in items)
        {
            if (it.Off < 0 || it.Off + it.Old.Length > X.Length) c[3]++;
            else if (Same(X, it.Off, it.Old)) c[0]++;
            else if (Same(X, it.Off, it.Neu)) c[1]++;
            else c[2]++;
        }
        return c;
    }
    void ApplyItems(List<Ed> items, int side)
    {
        byte[] X = D.F[side]; int gid = ++grp, done = 0;
        foreach (Ed it in items)
        {
            if (it.Off < 0 || it.Off + it.Neu.Length > X.Length || Same(X, it.Off, it.Neu)) continue;
            WriteBytes(side, it.Off, it.Neu, gid); done++;
        }
        if (done == 0) { Msg("Patch changed nothing"); return; }
        AfterEdit(side); Msg("Applied " + done.ToString("N0") + " patch block(s) to " + (side == 0 ? "A" : "B") + " (one Undo reverts it)");
    }
    void SavePatch()
    {
        if (!D.Both || D.Bs.Count == 0) { Msg("Need two files with differences"); return; }
        using (SaveFileDialog d = new SaveFileDialog())
        {
            d.Title = "Save differences (A to B) as patch"; d.Filter = "BinCompare patch (*.bcpatch)|*.bcpatch|Text (*.txt)|*.txt";
            d.FileName = Path.GetFileNameWithoutExtension(D.Name[0]) + "_to_" + Path.GetFileNameWithoutExtension(D.Name[1]) + ".bcpatch";
            if (d.ShowDialog(this) != DialogResult.OK) return;
            try { File.WriteAllText(d.FileName, PatchText()); Msg("Saved patch " + Path.GetFileName(d.FileName)); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "BinCompare", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
    }
    void ApplyPatch(int side)
    {
        if (D.F[side] == null) { Msg("Load file " + (side == 0 ? "A" : "B") + " first"); return; }
        using (OpenFileDialog d = new OpenFileDialog())
        {
            d.Title = "Apply patch to file " + (side == 0 ? "A" : "B"); d.Filter = "BinCompare patch (*.bcpatch;*.txt)|*.bcpatch;*.txt|All files (*.*)|*.*";
            if (d.ShowDialog(this) != DialogResult.OK) return;
            List<Ed> items;
            try { items = ParsePatch(File.ReadAllText(d.FileName)); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "BinCompare", MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
            if (items.Count == 0) { Msg("Patch file is empty"); return; }
            int[] c = CheckPatch(items, side);
            string m = items.Count.ToString("N0") + " block(s) in the patch, checked against file " + (side == 0 ? "A" : "B") + ":\n\n" +
                "  " + c[0].ToString("N0") + "  match the expected original bytes\n" +
                "  " + c[1].ToString("N0") + "  are already applied\n" +
                "  " + c[2].ToString("N0") + "  DIFFER from the expected original bytes\n" +
                "  " + c[3].ToString("N0") + "  fall outside the file (skipped)\n\n" +
                (c[2] > 0 ? "Blocks that differ will be overwritten anyway - this patch may not be meant for this file.\n\n" : "") + "Apply the patch?";
            if (MessageBox.Show(this, m, "Apply patch", MessageBoxButtons.YesNo, c[2] > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Question) != DialogResult.Yes) return;
            ApplyItems(items, side);
        }
    }

    // ---- tools menu and small dialogs
    void Mi(ContextMenuStrip m, string text, string keys, Action a)
    {
        ToolStripMenuItem i = new ToolStripMenuItem(text); i.ForeColor = T.Text; i.ShortcutKeyDisplayString = keys; i.Click += delegate { a(); }; m.Items.Add(i);
    }
    void ShowTools()
    {
        ContextMenuStrip m = new ContextMenuStrip(); m.Renderer = new ToolStripProfessionalRenderer(new MenuColors());
        m.ShowImageMargin = false; m.BackColor = T.Panel2; m.ForeColor = T.Text; m.Font = U.Ui;
        Mi(m, "Checksums and hashes...", null, Hashes);
        Mi(m, "Reload files from disk", "F5", Reload);
        m.Items.Add(new ToolStripSeparator());
        Mi(m, "Copy selection as hex", "Ctrl+C", CopyHex);
        Mi(m, "Paste hex at cursor", "Ctrl+V", PasteHex);
        Mi(m, "Fill selection...", null, FillSel);
        m.Items.Add(new ToolStripSeparator());
        Mi(m, "Copy ALL differences A → B", null, delegate { CopyAll(0, 1, true); });
        Mi(m, "Copy ALL differences B → A", null, delegate { CopyAll(1, 0, true); });
        m.Items.Add(new ToolStripSeparator());
        Mi(m, "Save differences as patch...", null, SavePatch);
        Mi(m, "Apply patch to A...", null, delegate { ApplyPatch(0); });
        Mi(m, "Apply patch to B...", null, delegate { ApplyPatch(1); });
        m.Show(toolsB, new Point(0, toolsB.Height));
    }
    string Ask(string title, string label, string def)
    {
        using (Form f = new Form())
        {
            f.Text = title; f.FormBorderStyle = FormBorderStyle.FixedDialog; f.StartPosition = FormStartPosition.CenterParent; f.MinimizeBox = false; f.MaximizeBox = false;
            f.ShowInTaskbar = false; f.BackColor = T.Panel; f.ForeColor = T.Text; f.Font = U.Ui; f.ClientSize = new Size(Z.P(420), Z.P(118));
            Label l = new Label { Text = label, AutoSize = true, Location = new Point(Z.P(14), Z.P(14)) };
            TextBox t = new TextBox { Text = def, Font = U.Mono, BorderStyle = BorderStyle.FixedSingle, BackColor = T.Panel2, ForeColor = T.Text, Location = new Point(Z.P(14), Z.P(42)), Width = Z.P(392) };
            Btn ok = new Btn("OK"); ok.Primary = true; ok.Restyle(); ok.Width = Z.P(80); ok.Location = new Point(Z.P(240), Z.P(78)); ok.DialogResult = DialogResult.OK;
            Btn ca = new Btn("Cancel"); ca.Width = Z.P(80); ca.Location = new Point(Z.P(326), Z.P(78)); ca.DialogResult = DialogResult.Cancel;
            t.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; f.DialogResult = DialogResult.OK; }
                else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; f.DialogResult = DialogResult.Cancel; }
            };
            f.Controls.Add(l); f.Controls.Add(t); f.Controls.Add(ok); f.Controls.Add(ca);
            f.Shown += delegate { t.Focus(); t.SelectAll(); };
            return f.ShowDialog(this) == DialogResult.OK ? t.Text : null;
        }
    }
    Form TextForm(string title, string text)
    {
        Form f = new Form();
        f.Text = title; f.StartPosition = FormStartPosition.CenterParent; f.MinimizeBox = false; f.ShowInTaskbar = false; f.ShowIcon = false;
        f.BackColor = T.Panel; f.ClientSize = new Size(Z.P(760), Z.P(470)); f.Padding = new Padding(Z.P(12));
        TextBox t = new TextBox { Multiline = true, ReadOnly = true, WordWrap = false, Dock = DockStyle.Fill, Font = U.Mono, BorderStyle = BorderStyle.None, BackColor = T.Panel, ForeColor = T.Text, Text = text };
        f.Controls.Add(t); t.Enter += delegate { t.BeginInvoke((Action)delegate { t.Select(0, 0); }); };
        f.HandleCreated += delegate { int v = T.Light ? 0 : 1; try { DwmSetWindowAttribute(f.Handle, 20, ref v, 4); } catch { } };
        return f;
    }
    void ShowText(string title, string text) { using (Form f = TextForm(title, text)) f.ShowDialog(this); }

    // ---- keyboard
    protected override bool ProcessCmdKey(ref Message m, Keys k)
    {
        Keys code = k & Keys.KeyCode; bool ctrl = (k & Keys.Control) != 0, alt = (k & Keys.Alt) != 0, shift = (k & Keys.Shift) != 0;
        if (ctrl && code == Keys.G) { gotoT.Focus(); gotoT.SelectAll(); return true; }
        if (code == Keys.F8) { NextDiff(); return true; }
        if (code == Keys.F7) { PrevDiff(); return true; }
        if (code == Keys.F2) { SetEdit(!D.Edit); return true; }
        if (code == Keys.F5) { Reload(); return true; }

        if (ActiveControl is TextBox)
        {
            if (code == Keys.Escape) { hex.Focus(); return true; }
            return base.ProcessCmdKey(ref m, k);
        }
        if (ctrl && code == Keys.Z) { UndoRedo(false); return true; }
        if (ctrl && code == Keys.Y) { UndoRedo(true); return true; }
        if (ctrl && code == Keys.C) { CopyHex(); return true; }
        if (ctrl && code == Keys.V) { PasteHex(); return true; }
        if (ctrl && code == Keys.A) { if (D.Total > 0) { D.Cursor = 0; D.SelLen = D.Total; D.Nib = 0; RefreshView(); } return true; }
        if (alt && code == Keys.Right) { CopyBlock(0, 1); return true; }
        if (alt && code == Keys.Left) { CopyBlock(1, 0); return true; }
        if (ctrl || alt) return base.ProcessCmdKey(ref m, k);
        if (D.Edit)
        {
            int v = -1;
            if (code >= Keys.D0 && code <= Keys.D9 && !shift) v = code - Keys.D0;
            else if (code >= Keys.NumPad0 && code <= Keys.NumPad9) v = code - Keys.NumPad0;
            else if (code >= Keys.A && code <= Keys.F) v = 10 + (code - Keys.A);
            if (v >= 0) { TypeHex(v); return true; }
            if (D.Cursor >= 0 && (code == Keys.Left || code == Keys.Right || code == Keys.Up || code == Keys.Down))
            {
                int o = D.Cursor + (code == Keys.Left ? -1 : code == Keys.Right ? 1 : code == Keys.Up ? -D.Bpr : D.Bpr);
                if (o >= 0 && o < D.Total) { D.Cursor = o; D.SelLen = 1; D.Nib = 0; ScrollTo(o); RefreshView(); }
                return true;
            }
        }
        switch (code)
        {
            case Keys.N: NextDiff(); return true;
            case Keys.P: PrevDiff(); return true;
            case Keys.Down: D.Top++; break;
            case Keys.Up: D.Top--; break;
            case Keys.PageDown: D.Top += hex.Vis - 1; break;
            case Keys.PageUp: D.Top -= hex.Vis - 1; break;
            case Keys.Home: D.Top = 0; break;
            case Keys.End: D.Top = D.TotalRows; break;
            default: return base.ProcessCmdKey(ref m, k);
        }
        RefreshView(); return true;
    }
}
