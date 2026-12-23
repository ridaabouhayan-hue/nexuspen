using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace NexusPen
{
    // ------------------------------------------------------------------ Vergrootglas
    // Gebruikt de vergrootfunctie van Windows zelf (Magnification), dezelfde als het Windows-vergrootglas.
    // Meegaand: het glas volgt de muis en je klikt er gewoon doorheen. Vastgezet: het blijft op zijn plek,
    // je kunt het verslepen, en met het kruisje gaat het weg. Cursisten zien het ook bij schermdelen.
    class Loupe : Form
    {
        [StructLayout(LayoutKind.Sequential)]
        struct MAGTRANSFORM { [MarshalAs(UnmanagedType.ByValArray, SizeConst = 9)] public float[] v; }

        [DllImport("Magnification.dll")] static extern bool MagInitialize();
        [DllImport("Magnification.dll")] static extern bool MagSetWindowSource(IntPtr hwnd, W.RECT rect);
        [DllImport("Magnification.dll")] static extern bool MagSetWindowTransform(IntPtr hwnd, ref MAGTRANSFORM t);
        [DllImport("Magnification.dll")] static extern bool MagSetWindowFilterList(IntPtr hwnd, int mode, int count, IntPtr[] list);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr CreateWindowEx(int ex, string cls, string name, int style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
        [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr hwnd, int key, byte alpha, int flags);
        [DllImport("user32.dll")] static extern bool InvalidateRect(IntPtr hwnd, IntPtr rect, bool erase);
        [DllImport("user32.dll")] static extern bool UpdateWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
        [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr hwnd, IntPtr rgn, bool redraw);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int x1, int y1, int x2, int y2, int w, int h);
        [DllImport("gdi32.dll")] static extern IntPtr CreateEllipticRgn(int x1, int y1, int x2, int y2);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);

        const int WS_CHILD = 0x40000000, WS_VISIBLE = 0x10000000, MS_SHOWMAGNIFIEDCURSOR = 0x1, LWA_ALPHA = 0x2, MW_FILTERMODE_EXCLUDE = 0;

        static bool inited, initOk;
        public static bool Available
        {
            get
            {
                if (!inited) { inited = true; try { initOk = MagInitialize(); } catch (Exception ex) { initOk = false; Log.Error("Vergrootglas starten", ex); } }
                return initOk;
            }
        }

        readonly Overlay ov;
        readonly bool follow;
        IntPtr mag = IntPtr.Zero;
        readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer();
        Point source;              // midden van wat je vergroot (vast bij een vastgezet glas)
        float zoom;
        public static int Border = 3;   // dikker alleen voor de beelden van de website
        public static bool ManualForAd;     // alleen voor de website: het glas beweegt pas als de opname het vraagt
        float sc = 1;
        W.RECT lastSrc;

        // Alle glazen en hun balkjes: elk glas laat die weg bij het vergroten (anders zie je een tunnel)
        static readonly System.Collections.Generic.List<IntPtr> skip = new System.Collections.Generic.List<IntPtr>();
        static readonly System.Collections.Generic.List<Loupe> all = new System.Collections.Generic.List<Loupe>();

        static void RefreshFilters()
        {
            IntPtr[] list = skip.ToArray();
            foreach (Loupe l in all)
                if (l.mag != IntPtr.Zero && list.Length > 0)
                    try { if (!MagSetWindowFilterList(l.mag, MW_FILTERMODE_EXCLUDE, list.Length, list)) Log.Info("Vergrootglas: uitsluiten mislukt"); } catch { }
        }

        public static void Skip(IntPtr h, bool add) { if (add) { if (!skip.Contains(h)) skip.Add(h); } else skip.Remove(h); RefreshFilters(); }

        public Loupe(Overlay o, bool following, Point at)
        {
            ov = o; follow = following; source = at;
            zoom = Math.Max(1.5f, Math.Min(10f, o.Cfg.LoupeZoom));
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            Text = "NexusPen vergrootglas";
            BackColor = o.Theme.Accent;   // de rand in de accentkleur
            Owner = o;                    // altijd boven de tekenlaag
            sc = Math.Max(1f, W.UiScaleAt(at));
            Size sz = o.Cfg.LoupeShape == 1 ? new Size((int)(260 * sc), (int)(260 * sc)) : new Size((int)(440 * sc), (int)(200 * sc));
            Size = sz;
            int x0 = at.X - sz.Width / 2, y0 = at.Y - sz.Height / 2;
            if (!following)
            {
                // vastgezet: het glas staat boven de plek die het vergroot (of eronder als het boven niet past),
                // zodat je op de echte plek kunt schrijven en het vergroot ziet; glas plus balkje passen op het scherm
                Rectangle wa = Screen.FromPoint(at).WorkingArea;
                int stripH = (int)(40 * sc), gap = (int)(60 * sc);
                y0 = at.Y - gap - stripH - sz.Height;
                if (y0 < wa.Top) y0 = at.Y + gap;
                x0 = Math.Max(wa.Left, Math.Min(wa.Right - sz.Width, x0));
                y0 = Math.Max(wa.Top, Math.Min(wa.Bottom - sz.Height - stripH, y0));
            }
            Location = new Point(x0, y0);
            tick.Interval = following ? 16 : 40;   // vastgezet hoeft minder vaak: alleen nieuwe inkt eronder
            tick.Tick += delegate { if (!ManualForAd) Step(); };
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= W.WS_EX_LAYERED | W.WS_EX_TOOLWINDOW | W.WS_EX_TOPMOST | W.WS_EX_NOACTIVATE;
                cp.ExStyle |= W.WS_EX_TRANSPARENT;   // je klikt en tekent er gewoon doorheen (verplaatsen gaat met het balkje)
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                SetLayeredWindowAttributes(Handle, 0, 255, LWA_ALPHA);
                ApplyShape();
                // zonder vergrote muis: anders zie je je muis twee keer
                mag = CreateWindowEx(0, "Magnifier", "NexusPenMagnifier", WS_CHILD | WS_VISIBLE,
                    Border, Border, Width - Border * 2, Height - Border * 2, Handle, IntPtr.Zero, GetModuleHandle(null), IntPtr.Zero);
                if (mag == IntPtr.Zero) { Log.Info("Vergrootglas: geen Magnifier-venster"); return; }
                // ook het beeld zelf afgerond, zodat de rand overal even dik is en de hoeken echt rond zijn
                int iw = Width - Border * 2, ih = Height - Border * 2;
                int d = (int)(32 * sc) - 2 * Border;   // binnenhoek = buitenhoek min twee keer de rand: overal even dik
                IntPtr inner = ov.Cfg.LoupeShape == 1 ? CreateEllipticRgn(0, 0, iw + 1, ih + 1) : CreateRoundRectRgn(0, 0, iw + 1, ih + 1, d, d);
                if (SetWindowRgn(mag, inner, true) == 0) W.DeleteObject(inner);
                all.Add(this);
                Skip(Handle, true);   // het glas zelf (en de andere glazen) niet vergroten
                ApplyZoom();
                tick.Start();
            }
            catch (Exception ex) { Log.Error("Vergrootglas", ex); }
        }

        // de vorm van het glas: met Windows zelf afgerond (een Region uit een GraphicsPath valt bij dit soort vensters weg)
        void ApplyShape()
        {
            IntPtr rgn = ov.Cfg.LoupeShape == 1 ? CreateEllipticRgn(0, 0, Width + 1, Height + 1) : CreateRoundRectRgn(0, 0, Width + 1, Height + 1, (int)(32 * sc), (int)(32 * sc));
            if (SetWindowRgn(Handle, rgn, true) == 0) W.DeleteObject(rgn);   // bij succes wordt Windows eigenaar van rgn
        }

        void ApplyZoom()
        {
            if (mag == IntPtr.Zero) return;
            MAGTRANSFORM t = new MAGTRANSFORM();
            t.v = new float[] { zoom, 0, 0, 0, zoom, 0, 0, 0, 1 };
            MagSetWindowTransform(mag, ref t);
        }

        public void ChangeZoom(int dir)
        {
            float step = (dir > 0 ? zoom >= 4f : zoom > 4f) ? 1f : 0.5f;   // boven de 4 keer met hele stappen (tot 10 keer)
            zoom = Math.Max(1.5f, Math.Min(10f, zoom + (dir > 0 ? step : -step)));
            ov.Cfg.LoupeZoom = zoom;
            ApplyZoom();
        }

        public float Zoom { get { return zoom; } }

        // Tekenen in het vastgezette glas: een punt in het glas hoort bij deze plek op het scherm (wat het glas vergroot)
        public bool Inside(Point screen)
        {
            if (follow || mag == IntPtr.Zero || !Visible || lastSrc.Right <= lastSrc.Left) return false;
            Rectangle inner = new Rectangle(Left + Border, Top + Border, Width - 2 * Border, Height - 2 * Border);
            if (!inner.Contains(screen)) return false;
            if (ov.Cfg.LoupeShape == 1)
            {
                float rx = inner.Width / 2f, ry = inner.Height / 2f;
                float dx = (screen.X - inner.X - rx) / rx, dy = (screen.Y - inner.Y - ry) / ry;
                return dx * dx + dy * dy <= 1f;
            }
            return true;
        }

        public W.RECT SourceRect { get { return lastSrc; } }

        // buiten het glas gekomen tijdens het tekenen: de lijn blijft op de rand van het glas (niet verder dan wat het glas laat zien)
        public PointF ToSource(PointF screen)
        {
            float iw = Math.Max(1, Width - 2 * Border), ih = Math.Max(1, Height - 2 * Border);
            screen = new PointF(Math.Max(Left + Border, Math.Min(Left + Border + iw - 1, screen.X)), Math.Max(Top + Border, Math.Min(Top + Border + ih - 1, screen.Y)));
            float kx = (lastSrc.Right - lastSrc.Left) / iw, ky = (lastSrc.Bottom - lastSrc.Top) / ih;
            return new PointF(lastSrc.Left + (screen.X - Left - Border) * kx, lastSrc.Top + (screen.Y - Top - Border) * ky);
        }

        // Met je muis mee, meteen (vanuit de tekenlaag bij elke muisbeweging, niet pas bij de volgende tik van de klok)
        public void FollowNow() { if (follow) Step(); }

        void Step()
        {
            if (mag == IntPtr.Zero || !Visible) return;
            bool moved = false;
            if (follow)
            {
                Point m = Control.MousePosition;
                if (m != source)
                {
                    source = m; moved = true;
                    // het glas verplaatsen zonder dat Windows het eerst los tekent: glas en inhoud gaan samen
                    SetWindowPos(Handle, IntPtr.Zero, m.X - Width / 2, m.Y - Height / 2, 0, 0, 0x0001 | 0x0004 | 0x0010 | 0x0008);   // NOSIZE, NOZORDER, NOACTIVATE, NOREDRAW
                }
            }
            int iw = Width - Border * 2, ih = Height - Border * 2;
            int sw = (int)(iw / zoom), sh = (int)(ih / zoom);
            Rectangle vs = Screen.FromPoint(source).Bounds;   // binnen het scherm waar je bent (geen zwarte stukken tussen schermen)
            int x = Math.Max(vs.Left, Math.Min(vs.Right - sw, source.X - sw / 2));
            int y = Math.Max(vs.Top, Math.Min(vs.Bottom - sh, source.Y - sh / 2));
            W.RECT r = new W.RECT(); r.Left = x; r.Top = y; r.Right = x + sw; r.Bottom = y + sh;
            try
            {
                if (r.Left != lastSrc.Left || r.Top != lastSrc.Top || r.Right != lastSrc.Right || r.Bottom != lastSrc.Bottom) { MagSetWindowSource(mag, r); lastSrc = r; }
                InvalidateRect(mag, IntPtr.Zero, false);   // ook als er niets verschuift: nieuwe inkt eronder laten zien
                if (moved) UpdateWindow(mag);              // verschoven: meteen tekenen, in hetzelfde beeldje als het glas
            }
            catch { }
        }

        // ---- vastgezet glas: een klein balkje eronder om te verslepen, in of uit te zoomen en te sluiten
        LoupeBar strip;
        public LoupeBar Strip { get { return strip; } }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (follow) return;
            strip = new LoupeBar(ov, this);
            strip.Place();
            strip.Show();
        }

        // het balkje is versleept: het glas gaat mee
        public void FollowStrip(Point stripLoc, Size stripSize)
        {
            // boven het balkje, en altijd binnen het scherm (past het erboven niet, dan eronder)
            Rectangle wa = Screen.FromPoint(new Point(stripLoc.X + stripSize.Width / 2, stripLoc.Y + stripSize.Height / 2)).WorkingArea;
            int x = stripLoc.X + stripSize.Width / 2 - Width / 2, y = stripLoc.Y - Height - 4;
            if (y < wa.Top) y = stripLoc.Y + stripSize.Height + 4;
            x = Math.Max(wa.Left, Math.Min(wa.Right - Width, x));
            y = Math.Max(wa.Top, Math.Min(wa.Bottom - Height, y));
            Location = new Point(x, y);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == W.WM_DPICHANGED) { m.Result = IntPtr.Zero; return; }   // maat zelf houden (vorm en beeld blijven kloppen)
            base.WndProc(ref m);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            tick.Stop(); tick.Dispose();
            all.Remove(this);
            if (IsHandleCreated) Skip(Handle, false);
            if (strip != null && !strip.IsDisposed) strip.Close();
            ov.LoupeClosed(this);
            base.OnFormClosed(e);
        }
    }

    // Balkje onder een vastgezet vergrootglas: slepen = verplaatsen, min en plus = zoom, kruisje = weg
    class LoupeBar : BarForm
    {
        readonly Loupe glass;
        bool placing;

        public LoupeBar(Overlay o, Loupe g) : base(o)
        {
            glass = g; draggable = true; Text = "NexusPen vergrootglas balk";
            Owner = g;
            S = Math.Max(1f, W.UiScaleAt(g.Location));
            LocationChanged += delegate { if (!placing && Visible) glass.FollowStrip(Location, Size); };
        }

        protected override bool AlwaysShared { get { return true; } }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Loupe.Skip(Handle, true); }
        protected override void OnFormClosed(FormClosedEventArgs e) { Loupe.Skip(Handle, false); base.OnFormClosed(e); }

        public void Place()
        {
            Rebuild();
            placing = true;
            Location = new Point(glass.Left + glass.Width / 2 - Width / 2, glass.Bottom + 4);
            placing = false;
        }

        protected override void Build()
        {
            float pad = 4 * S, b = 28 * S;
            float x = pad;
            Item grip = Add(new RectangleF(x, pad, b, b), L.T("Sleep om het vergrootglas te verplaatsen"), null);
            grip.Paint = delegate(Graphics g, Item it, bool h) { Icons.Draw(g, "verplaats", it.R, 15 * S, T.Muted, 2f); };
            x += b;
            Item minus = Add(new RectangleF(x, pad, b, b), L.T("Minder groot"), delegate { glass.ChangeZoom(-1); Invalidate(); });
            minus.Icon = "min";
            x += b;
            Item zoomLabel = Add(new RectangleF(x, pad, b + 8 * S, b), null, null);
            zoomLabel.Paint = delegate(Graphics g, Item it, bool h) { Label(g, glass.Zoom.ToString("0.#") + "x", it.R, T.Text, 12, true, StringAlignment.Center); };
            x += b + 8 * S;
            Item plus = Add(new RectangleF(x, pad, b, b), L.T("Groter"), delegate { glass.ChangeZoom(1); Invalidate(); });
            plus.Icon = "plus";
            x += b;
            Item close = Add(new RectangleF(x, pad, b, b), L.T("Vergrootglas weghalen"), delegate { glass.Close(); });
            close.Icon = "kruis";
            x += b + pad;
            ClientSize = new Size((int)Math.Ceiling(x), (int)Math.Ceiling(b + pad * 2));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            // het sleepicoontje is geen knop: daar begint het slepen
            Item it = ItemAt(e.Location);
            if (it != null && it.Click == null && e.Button == MouseButtons.Left)
            {
                W.ReleaseCapture();
                W.SendMessage(Handle, W.WM_NCLBUTTONDOWN, new IntPtr(W.HTCAPTION), IntPtr.Zero);
                return;
            }
            base.OnMouseDown(e);
        }
    }
}
