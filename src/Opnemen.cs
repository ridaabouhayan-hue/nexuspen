using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace NexusPen
{
    // ------------------------------------------------------------------ Opnemen: het venstertje onder de knop
    // Laten zien in plaats van uitleggen: drie keuzes met een icoon, twee schakelaars, een grote knop.
    class RecordPopup : BarForm
    {
        public RecordPopup(Overlay o) : base(o) { Text = "NexusPen opnemen"; }

        protected override void Build()
        {
            Overlay o = ov; Settings c = o.Cfg;
            float pad = 12 * S, w = 288 * S, x = pad, y = pad;
            // kop: rood stipje, Opnemen, en de sneltoets
            Item head = Add(new RectangleF(pad, y, w - 2 * pad, 24 * S), null, null);
            head.Inert = true;
            head.Paint = delegate(Graphics g, Item it, bool h)
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(239, 68, 68))) g.FillEllipse(b, it.R.X + 2 * S, it.R.Y + it.R.Height / 2 - 5 * S, 10 * S, 10 * S);
                Label(g, L.T("Opnemen"), new RectangleF(it.R.X + 20 * S, it.R.Y, it.R.Width - 20 * S, it.R.Height), T.Text, 14, true, StringAlignment.Near);
                Label(g, Shortcuts.Show(c.HotkeyRecord), it.R, T.Muted, 11, false, StringAlignment.Far);
            };
            y += 32 * S;
            // wat: dit scherm, een venster, een stuk
            string[] icons = { "scherm", "venster", "stuk" };
            string[] names = { L.T("Dit scherm"), L.T("Een venster"), L.T("Een stuk") };
            float tw = (w - 2 * pad - 2 * 6 * S) / 3, th = 64 * S;
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                Item t = Add(new RectangleF(pad + i * (tw + 6 * S), y, tw, th), null, delegate { c.RecordArea = idx; c.Save(); Invalidate(); });
                t.Paint = delegate(Graphics g, Item it, bool h)
                {
                    bool on = c.RecordArea == idx;
                    PaintChip(g, it.R, on, h, null, null, Color.Empty);
                    Icons.Draw(g, icons[idx], new RectangleF(it.R.X, it.R.Y + 8 * S, it.R.Width, 24 * S), 20 * S, on ? T.Accent : T.Icon, 2f);
                    Label(g, names[idx], new RectangleF(it.R.X + 2 * S, it.R.Y + 36 * S, it.R.Width - 4 * S, 20 * S), on ? T.Text : T.Muted, 12, on, StringAlignment.Center);
                };
            }
            y += th + 8 * S;
            // microfoon, klikken laten zien en de werkbalk in beeld: aan of uit (rechtermuisknop op de microfoon: welke)
            float cw = (w - 2 * pad - 6 * S) / 2, ch = 34 * S;
            Item mic = Add(new RectangleF(pad, y, cw, ch), L.T("Microfoon aan of uit. Rechtermuisknop: welke microfoon"), delegate { c.RecordMic = !c.RecordMic; c.Save(); Invalidate(); });
            mic.Paint = delegate(Graphics g, Item it, bool h) { PaintChip(g, it.R, c.RecordMic, h, L.T("Microfoon"), c.RecordMic ? "microfoon" : "microfoonuit", c.RecordMic ? Color.Empty : T.Muted); };
            mic.RightClick = delegate { ShowMicMenu(PointToScreen(new Point((int)mic.R.X, (int)mic.R.Bottom))); };
            Item clicks = Add(new RectangleF(pad + cw + 6 * S, y, cw, ch), L.T("Klikken laten zien (rode kring)"), delegate { if (!c.ClickRings && o.NeedPro(L.T("Klikken laten zien (rode kring)"))) return; c.ClickRings = !c.ClickRings; c.Save(); o.ApplyKeyHook(); Invalidate(); });
            clicks.Paint = delegate(Graphics g, Item it, bool h) { PaintChip(g, it.R, c.ClickRings, h, L.T("Klikken"), "klik", Color.Empty); };
            y += ch + 6 * S;
            Item bar = Add(new RectangleF(pad, y, w - 2 * pad, ch), null, delegate { c.RecordShowBar = !c.RecordShowBar; c.Save(); o.RefreshSettingsWindow(); Invalidate(); });
            bar.Paint = delegate(Graphics g, Item it, bool h) { PaintChip(g, it.R, c.RecordShowBar, h, L.T("Werkbalk in de opname"), "weergave", c.RecordShowBar ? Color.Empty : T.Muted); };
            y += ch + 10 * S;
            // de grote knop, en een tandwieltje voor de rest
            float gw = 40 * S;
            Item start = Add(new RectangleF(pad, y, w - 2 * pad - gw - 6 * S, 40 * S), null, delegate { if (o.Bar != null) o.Bar.ClosePopups(); o.BeginRecording(c.RecordArea); });
            start.Paint = delegate(Graphics g, Item it, bool h)
            {
                // nog niet opnemen: eerst kies je wat er in beeld komt (daarna pas Start)
                using (GraphicsPath gp = Svg.RoundRect(it.R, 10 * S)) using (SolidBrush b = new SolidBrush(T.Accent)) g.FillPath(b, gp);
                if (h) using (GraphicsPath gp = Svg.RoundRect(it.R, 10 * S)) using (SolidBrush b = new SolidBrush(Color.FromArgb(30, 255, 255, 255))) g.FillPath(b, gp);
                string label = c.RecordArea == 1 ? L.T("Venster kiezen") : c.RecordArea == 2 ? L.T("Stuk kiezen") : L.T("Scherm kiezen");
                float tx = TextWidth(label, 14);
                float cx = it.R.X + (it.R.Width - tx - 20 * S) / 2;
                Label(g, label, new RectangleF(cx, it.R.Y, tx + 8 * S, it.R.Height), T.OnAccent, 14, true, StringAlignment.Near);
                Icons.Draw(g, "rechts", new RectangleF(cx + tx + 2 * S, it.R.Y, 18 * S, it.R.Height), 16 * S, T.OnAccent, 2.2f);
            };
            Item gear = Add(new RectangleF(w - pad - gw, y, gw, 40 * S), L.T("Instellingen voor opnemen"), delegate { if (o.Bar != null) o.Bar.ClosePopups(); o.ShowSettings("Opnemen"); });
            gear.Paint = delegate(Graphics g, Item it, bool h) { PaintChip(g, it.R, false, h, null, "instellingen", Color.Empty); };
            y += 40 * S + pad;
            ClientSize = new Size((int)Math.Ceiling(w), (int)Math.Ceiling(y));
        }

        void ShowMicMenu(Point at)
        {
            Settings c = ov.Cfg;
            MenuPopup m = new MenuPopup(ov);
            m.Title = L.T("Microfoon");
            m.AddCheck(L.T("Standaard van Windows"), string.IsNullOrEmpty(c.RecordMicName), delegate { c.RecordMicName = ""; c.RecordMic = true; c.Save(); Invalidate(); });
            foreach (string n0 in Mic.Names())
            {
                string n = n0;
                m.AddCheck(n, c.RecordMicName == n, delegate { c.RecordMicName = n; c.RecordMic = true; c.Save(); Invalidate(); });
            }
            m.AddSeparator();
            m.AddCheck(L.T("Geen geluid"), !c.RecordMic, delegate { c.RecordMic = false; c.Save(); Invalidate(); });
            m.ShowAt(at);
        }
    }

    // ------------------------------------------------------------------ Kiezen wat je opneemt: dit scherm, een venster of een stuk
    // Een donkere laag over alle schermen; wat je kiest is helder (maar vangt de muis nog, zo kun je overal klikken).
    // Bovenaan, op de plek waar straks de opnamebalk komt, staan de maat, Annuleren en Start opname.
    class RecordShade : Form
    {
        readonly Overlay ov;
        readonly int mode;                    // 0 dit scherm, 1 een venster, 2 een stuk
        readonly Action<Rectangle> picked;
        readonly Action cancelled;
        Rectangle vs;                         // alle schermen (schermpixels)
        Rectangle sel;                        // gekozen (schermpixels), leeg = nog niets
        bool locked;                          // scherm of venster vastgezet met een klik
        Point dragFrom; bool dragging;
        int handle = -1; Rectangle handleStart;
        Rectangle startBtn, cancelBtn, drawn;  // knoppen en wat er nu getekend staat (vensterpunten)
        float S = 1;
        IntPtr memDC, hBmp, oldBmp, bits;
        Bitmap frame;
        static readonly Color Dim = Color.FromArgb(178, 0, 0, 0), Clear = Color.FromArgb(1, 0, 0, 0);
        static readonly Color Orange = Color.FromArgb(255, 128, 0);

        public RecordShade(Overlay o, int mode, Action<Rectangle> onPicked, Action onCancel)
        {
            ov = o; this.mode = mode; picked = onPicked; cancelled = onCancel;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            vs = SystemInformation.VirtualScreen;
            Bounds = vs;
            S = W.UiScaleAt(Control.MousePosition);
            Cursor = mode == 2 ? Cursors.Cross : Cursors.Hand;
        }

        protected override CreateParams CreateParams
        {
            get { CreateParams cp = base.CreateParams; cp.ExStyle |= W.WS_EX_LAYERED | W.WS_EX_TOOLWINDOW | W.WS_EX_TOPMOST; return cp; }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            IntPtr screen = W.GetDC(IntPtr.Zero);
            memDC = W.CreateCompatibleDC(screen);
            W.ReleaseDC(IntPtr.Zero, screen);
            W.BITMAPINFOHEADER bi = new W.BITMAPINFOHEADER();
            bi.biSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(W.BITMAPINFOHEADER));
            bi.biWidth = vs.Width; bi.biHeight = -vs.Height; bi.biPlanes = 1; bi.biBitCount = 32;
            hBmp = W.CreateDIBSection(memDC, ref bi, 0, out bits, IntPtr.Zero, 0);
            oldBmp = W.SelectObject(memDC, hBmp);
            frame = new Bitmap(vs.Width, vs.Height, vs.Width * 4, System.Drawing.Imaging.PixelFormat.Format32bppPArgb, bits);
            if (mode == 0) sel = Screen.FromPoint(Control.MousePosition).Bounds;
            if (mode == 1) sel = WindowUnderMouse();
            Redraw(true);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
            keys.Interval = 30; keys.Tick += delegate { if (!done && !IsDisposed) WatchKeys(); }; keys.Start();
        }

        Rectangle Local(Rectangle r) { r.Offset(-vs.X, -vs.Y); return r; }

        bool ShowBar { get { return sel.Width > 0 && !dragging && (mode == 0 || locked || mode == 2); } }

        // Tekenen: alleen het stuk dat veranderde (zo blijft slepen soepel, ook over twee grote schermen)
        void Redraw(bool all)
        {
            if (frame == null) return;
            Rectangle now = Decorations();
            Rectangle dirty = all ? new Rectangle(0, 0, vs.Width, vs.Height) : Rectangle.Union(drawn, now);
            dirty.Intersect(new Rectangle(0, 0, vs.Width, vs.Height));
            if (dirty.Width <= 0 || dirty.Height <= 0) return;
            using (Graphics g = Graphics.FromImage(frame))
            {
                g.SetClip(dirty);
                g.CompositingMode = CompositingMode.SourceCopy;
                using (SolidBrush b = new SolidBrush(Dim)) g.FillRectangle(b, dirty);
                if (sel.Width > 0) using (SolidBrush b = new SolidBrush(Clear)) g.FillRectangle(b, Local(sel));   // helder, maar de muis telt nog
                g.CompositingMode = CompositingMode.SourceOver;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                PaintDecorations(g);
            }
            drawn = now;
            W.GdiFlush();
            W.POINT dst = new W.POINT(vs.X, vs.Y), src = new W.POINT(0, 0);
            W.SIZE size = new W.SIZE(vs.Width, vs.Height);
            W.BLENDFUNCTION bf = new W.BLENDFUNCTION(); bf.SourceConstantAlpha = 255; bf.AlphaFormat = 1;
            bool ok = !all && W.UpdateLayeredDirty(Handle, dst, size, memDC, bf, dirty);
            if (!ok)
            {
                ok = W.UpdateLayeredWindow(Handle, IntPtr.Zero, ref dst, ref size, memDC, ref src, 0, ref bf, W.ULW_ALPHA);
                if (!ok) { LastError = System.Runtime.InteropServices.Marshal.GetLastWin32Error(); Log.Info("Opnemen kiezen: tekenen lukt niet (" + LastError + ")"); }
            }
            Updates++;
        }

        // Waar het kader, de hoekjes en de balk komen (vensterpunten), ruim genomen
        Rectangle Decorations()
        {
            if (sel.Width <= 0) return Rectangle.Empty;
            Rectangle r = Local(sel); r.Inflate((int)(12 * S), (int)(12 * S));
            Rectangle bar = BarRect();
            if (!bar.IsEmpty) r = Rectangle.Union(r, Rectangle.Inflate(bar, (int)(4 * S), (int)(4 * S)));
            return r;
        }

        Size BarSize()
        {
            using (Font f = UiFont.Make(13 * S, true))
            {
                Size st = TextRenderer.MeasureText(L.T("Start opname"), f), ca = TextRenderer.MeasureText(L.T("Annuleren"), f), sz = TextRenderer.MeasureText(sel.Width + " × " + sel.Height, f);
                return new Size(sz.Width + ca.Width + st.Width + (int)(100 * S), (int)(52 * S));
            }
        }

        // De balk met Start: daar waar straks de opnamebalk komt (boven het stuk, nooit over de werkbalk)
        Rectangle BarRect()
        {
            if (!ShowBar) return Rectangle.Empty;
            Size s = BarSize();
            Point p = ov.PillPlace(sel, s);
            return Local(new Rectangle(p, s));
        }

        void PaintDecorations(Graphics g)
        {
            if (sel.Width <= 0) return;
            Rectangle r = Local(sel);
            float bw = 3 * S;
            using (Pen p = new Pen(Orange, bw)) g.DrawRectangle(p, r.X + bw / 2, r.Y + bw / 2, r.Width - bw, r.Height - bw);
            if (mode == 2 && !dragging)
                foreach (RectangleF h in Handles(r))
                {
                    g.FillRectangle(Brushes.White, h);
                    using (Pen p = new Pen(Orange, 2 * S)) g.DrawRectangle(p, h.X, h.Y, h.Width, h.Height);
                }
            Rectangle bar = BarRect();
            startBtn = cancelBtn = Rectangle.Empty;
            if (bar.IsEmpty) return;
            RoundFill(g, bar, Color.FromArgb(28, 28, 28), 14 * S);
            using (Pen p = new Pen(Color.FromArgb(48, 48, 48), 1)) using (GraphicsPath gp = Svg.RoundRect(new RectangleF(bar.X + 0.5f, bar.Y + 0.5f, bar.Width - 1, bar.Height - 1), 14 * S)) g.DrawPath(p, gp);
            using (Font f = UiFont.Make(13 * S, true))
            {
                float pad = 8 * S, h = bar.Height - 2 * pad, x = bar.X + 14 * S;
                string size = sel.Width + " × " + sel.Height;
                Size sz = TextRenderer.MeasureText(size, f);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(212, 212, 216))) g.DrawString(size, f, b, x, bar.Y + (bar.Height - f.Height) / 2f);
                x += sz.Width + 14 * S;
                string ca = L.T("Annuleren"), st = L.T("Start opname");
                Size cs = TextRenderer.MeasureText(ca, f), ss = TextRenderer.MeasureText(st, f);
                cancelBtn = new Rectangle((int)x, (int)(bar.Y + pad), (int)(cs.Width + 22 * S), (int)h);
                RoundFill(g, cancelBtn, Color.FromArgb(48, 48, 52), 9 * S);
                g.DrawString(ca, f, Brushes.White, cancelBtn.X + 11 * S, cancelBtn.Y + (cancelBtn.Height - f.Height) / 2f);
                x += cancelBtn.Width + 6 * S;
                startBtn = new Rectangle((int)x, (int)(bar.Y + pad), (int)(ss.Width + 42 * S), (int)h);
                RoundFill(g, startBtn, Orange, 9 * S);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(185, 28, 28))) g.FillEllipse(b, startBtn.X + 13 * S, startBtn.Y + startBtn.Height / 2f - 5 * S, 10 * S, 10 * S);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(26, 15, 0))) g.DrawString(st, f, b, startBtn.X + 29 * S, startBtn.Y + (startBtn.Height - f.Height) / 2f);
            }
        }

        static void RoundFill(Graphics g, RectangleF r, Color c, float rad) { using (GraphicsPath gp = Svg.RoundRect(r, rad)) using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, gp); }

        RectangleF[] Handles(Rectangle r)
        {
            float d = 12 * S;
            PointF[] c = { new PointF(r.Left, r.Top), new PointF(r.Right, r.Top), new PointF(r.Left, r.Bottom), new PointF(r.Right, r.Bottom) };
            RectangleF[] h = new RectangleF[4];
            for (int i = 0; i < 4; i++) h[i] = new RectangleF(c[i].X - d / 2, c[i].Y - d / 2, d, d);
            return h;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Right) { Cancel(); return; }
            if (startBtn.Contains(e.Location)) { Pick(); return; }
            if (cancelBtn.Contains(e.Location)) { Cancel(); return; }
            Point p = PointToScreen(e.Location);
            if (mode == 0) { sel = Screen.FromPoint(p).Bounds; Redraw(false); return; }   // een ander scherm aanklikken
            if (mode == 1) { Rectangle w = WindowAt(p); if (w.Width > 0) { sel = w; locked = true; PickedWindow = hoverWindow; Redraw(false); } return; }
            if (sel.Width > 0)
            {
                RectangleF[] hs = Handles(Local(sel));
                for (int i = 0; i < 4; i++) if (RectangleF.Inflate(hs[i], 6 * S, 6 * S).Contains(e.Location)) { handle = i; handleStart = sel; Capture = true; return; }
            }
            dragging = true; dragFrom = p; sel = Rectangle.Empty; Capture = true; Redraw(false);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Point p = PointToScreen(e.Location);
            if (mode == 0) { if (!sel.Contains(p)) { sel = Screen.FromPoint(p).Bounds; Redraw(false); } return; }
            if (mode == 1) { if (!locked) { Rectangle w = WindowAt(p); if (w != sel) { sel = w; Redraw(false); } } return; }
            if (handle >= 0)
            {
                Rectangle s = handleStart;
                int l = s.Left, t = s.Top, r = s.Right, b = s.Bottom;
                if (handle == 0 || handle == 2) l = p.X; else r = p.X;
                if (handle == 0 || handle == 1) t = p.Y; else b = p.Y;
                sel = Rectangle.FromLTRB(Math.Min(l, r), Math.Min(t, b), Math.Max(l, r), Math.Max(t, b));
                Redraw(false); return;
            }
            if (!dragging) return;
            sel = Rectangle.FromLTRB(Math.Min(dragFrom.X, p.X), Math.Min(dragFrom.Y, p.Y), Math.Max(dragFrom.X, p.X), Math.Max(dragFrom.Y, p.Y));
            Redraw(false);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            Capture = false;
            if (handle >= 0) { handle = -1; Redraw(false); return; }
            if (!dragging) return;
            dragging = false;
            if (sel.Width < 40 || sel.Height < 40) sel = Rectangle.Empty;   // een klikje is geen stuk
            Redraw(false);
        }

        public int LastError, Updates;   // voor de zelftest

        // voor de zelftest: alvast een stuk gekozen
        public void PresetForTest(Rectangle r) { sel = r; Redraw(true); }
        // voor de filmpjes op GitHub (--reclame): waar Start staat (scherm), en Start indrukken
        public Point StartButtonForTest { get { return startBtn.Width > 0 ? PointToScreen(new Point(startBtn.X + startBtn.Width / 2, startBtn.Y + startBtn.Height / 2)) : Point.Empty; } }
        public void PickForTest() { Pick(); }

        Rectangle WindowUnderMouse() { return WindowAt(Control.MousePosition); }

        IntPtr hoverWindow;
        public IntPtr PickedWindow;            // het gekozen venster (bij Een venster): dan neemt NexusPen alleen dat venster op

        Rectangle WindowAt(Point p)
        {
            Rectangle w = W.VisibleWindowAt(p, (uint)Process.GetCurrentProcess().Id, out hoverWindow);
            // nooit de taakbalk erbij: alleen het stuk van het venster boven de taakbalk
            if (w.Width > 0) w.Intersect(Screen.FromPoint(p).WorkingArea);
            w.Intersect(vs);
            if (w.Width < 40 || w.Height < 40) { hoverWindow = IntPtr.Zero; return Rectangle.Empty; }
            return w;
        }

        bool done;
        void Pick()
        {
            if (done || sel.Width <= 0) return;
            if (mode == 1 && PickedWindow == IntPtr.Zero) PickedWindow = hoverWindow;   // Enter zonder klikken: het oplichtende venster
            if (mode == 1 && PickedWindow != IntPtr.Zero)
            {
                Rectangle wf = W.WindowFrame(PickedWindow);
                if (!wf.IsEmpty) PickedOffset = new Point(sel.X - wf.X, sel.Y - wf.Y);   // waar het stuk binnen het venster begint
            }
            done = true; Rectangle r = sel; Close(); picked(r);
        }
        public Point PickedOffset;
        void Cancel() { if (done) return; done = true; Close(); if (cancelled != null) cancelled(); }

        // Esc en Enter werken altijd, ook als Windows dit venster niet vooraan zette (dan krijgt het geen toetsen)
        readonly Timer keys = new Timer();
        bool escDown = true, enterDown = true;   // al ingedrukt bij het openen: telt pas na loslaten
        void WatchKeys()
        {
            bool esc = (W.GetAsyncKeyState(W.VK_ESCAPE) & 0x8000) != 0, enter = (W.GetAsyncKeyState(0x0D) & 0x8000) != 0;
            if (esc && !escDown) Cancel();
            else if (enter && !enterDown && sel.Width > 0) Pick();
            escDown = esc; enterDown = enter;
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            keys.Stop(); keys.Dispose();
            if (frame != null) { frame.Dispose(); frame = null; }
            if (memDC != IntPtr.Zero) { W.SelectObject(memDC, oldBmp); W.DeleteObject(hBmp); W.DeleteDC(memDC); memDC = IntPtr.Zero; }
        }
    }

    // ------------------------------------------------------------------ Het kader om wat er wordt opgenomen
    // Zodat je ziet wat er in beeld is. Muis gaat er dwars doorheen, en het komt zelf nooit in de opname.
    class RecordFrame : Form
    {
        public static int ThickForTest = 1;   // alleen voor de beelden van de website: een dikkere rand
        Rectangle area;
        // het venster is verschoven: de rode rand gaat mee
        public void MoveTo(Rectangle r)
        {
            if (IsDisposed || r == area || r.Size != area.Size) return;
            Rectangle b = Rectangle.Inflate(r, 4, 4); b.Intersect(SystemInformation.VirtualScreen);
            if (b.Size == Size) { Location = b.Location; area = r; }
        }

        public RecordFrame(Rectangle r)
        {
            area = r;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
            Rectangle b = Rectangle.Inflate(r, 4, 4); b.Intersect(SystemInformation.VirtualScreen);
            Bounds = b;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get { CreateParams cp = base.CreateParams; cp.ExStyle |= W.WS_EX_LAYERED | W.WS_EX_TRANSPARENT | W.WS_EX_TOOLWINDOW | W.WS_EX_TOPMOST | W.WS_EX_NOACTIVATE; return cp; }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (!BarForm.ShowEverything) W.HideFromCapture(Handle, true);
            Paint2(Color.FromArgb(239, 68, 68));
        }

        // Een rode rand (net buiten het stuk; bij het hele scherm net erbinnen), met dikkere hoekjes
        void Paint2(Color c)
        {
            int w = Width, h = Height;
            if (w <= 0 || h <= 0) return;
            using (Bitmap bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    using (Pen p = new Pen(Color.FromArgb(200, c), 2 * ThickForTest)) g.DrawRectangle(p, 1, 1, w - 3, h - 3);
                    int k = Math.Min(28 * ThickForTest, Math.Min(w, h) / 4);
                    using (Pen p = new Pen(c, 4 * ThickForTest))
                    {
                        g.DrawLines(p, new Point[] { new Point(2, k), new Point(2, 2), new Point(k, 2) });
                        g.DrawLines(p, new Point[] { new Point(w - k, 2), new Point(w - 3, 2), new Point(w - 3, k) });
                        g.DrawLines(p, new Point[] { new Point(2, h - k), new Point(2, h - 3), new Point(k, h - 3) });
                        g.DrawLines(p, new Point[] { new Point(w - k, h - 3), new Point(w - 3, h - 3), new Point(w - 3, h - k) });
                    }
                }
                IntPtr screen = W.GetDC(IntPtr.Zero), mem = W.CreateCompatibleDC(screen), hb = bmp.GetHbitmap(Color.FromArgb(0)), old = W.SelectObject(mem, hb);
                try
                {
                    W.POINT dst = new W.POINT(Left, Top), src = new W.POINT(0, 0);
                    W.SIZE size = new W.SIZE(w, h);
                    W.BLENDFUNCTION bf = new W.BLENDFUNCTION(); bf.SourceConstantAlpha = 255; bf.AlphaFormat = 1;
                    W.UpdateLayeredWindow(Handle, screen, ref dst, ref size, mem, ref src, 0, ref bf, W.ULW_ALPHA);
                }
                finally { W.SelectObject(mem, old); W.DeleteObject(hb); W.DeleteDC(mem); W.ReleaseDC(IntPtr.Zero, screen); }
            }
        }
    }

    // ------------------------------------------------------------------ Aftellen: 3, 2, 1 in een oranje ring
    class RecordCountdown : BarForm
    {
        readonly Action done, cancelled;
        readonly double total;
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Timer timer = new Timer();
        bool finished;

        public RecordCountdown(Overlay o, int seconds, Action onDone, Action onCancel) : base(o)
        {
            Text = "NexusPen aftellen"; total = seconds; done = onDone; cancelled = onCancel;
            timer.Interval = 30;
            timer.Tick += delegate { Step(); };
        }

        protected override bool Glassy { get { return false; } }
        protected override GraphicsPath ShapePath(float w, float h) { GraphicsPath gp = new GraphicsPath(); gp.AddEllipse(0, 0, w, h); return gp; }
        protected override int ShapeKind { get { return 9; } }

        public void ShowAt(Point center)
        {
            S = W.UiScaleAt(center);
            Rebuild();
            Location = new Point(center.X - Width / 2, center.Y - Height / 2);
            Show();
            timer.Start();
        }

        protected override void Build() { ClientSize = new Size((int)(176 * S), (int)(176 * S)); }

        void Step()
        {
            if (finished) return;
            if ((W.GetAsyncKeyState(W.VK_ESCAPE) & 0x8000) != 0) { Finish(false); return; }
            if (clock.Elapsed.TotalSeconds >= total) { Finish(true); return; }
            Invalidate();
        }

        void Finish(bool ok)
        {
            finished = true; timer.Stop(); Hide();
            if (ok) done(); else if (cancelled != null) cancelled();
            Close();
        }

        protected override void PaintExtra(Graphics g)
        {
            float w = ClientSize.Width, pad = 10 * S;
            double left = Math.Max(0, total - clock.Elapsed.TotalSeconds);
            int n = (int)Math.Ceiling(left);
            float part = (float)(left - Math.Floor(left));   // elke seconde een keer rond
            if (part <= 0 && left > 0) part = 1;
            RectangleF ring = new RectangleF(pad, pad, w - 2 * pad, w - 2 * pad);
            using (Pen p = new Pen(Color.FromArgb(48, 48, 48), 8 * S)) g.DrawEllipse(p, ring);
            using (Pen p = new Pen(T.Accent, 8 * S)) { p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; if (part > 0.01f) g.DrawArc(p, ring, -90, 360 * part); }
            using (Font f = new Font("Segoe UI", 64 * S, FontStyle.Bold, GraphicsUnit.Pixel))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (SolidBrush b = new SolidBrush(T.Text))
                g.DrawString(Math.Max(1, n).ToString(), f, b, new RectangleF(0, 0, w, w), sf);
        }

        protected override void Dispose(bool disposing) { if (disposing) timer.Dispose(); base.Dispose(disposing); }
    }

    // ------------------------------------------------------------------ Tijdens de opname: rode stip, tijd, Pauze, Stop, weggooien
    // Komt zelf nooit in de opname. Is verplaatsbaar (slepen), en gaat nooit over de werkbalk heen.
    class RecordPill : BarForm
    {
        readonly ScreenRecorder rec;
        readonly Timer timer = new Timer();
        public RecordPill(Overlay o, ScreenRecorder r) : base(o)
        {
            rec = r; Text = "NexusPen opname"; draggable = true;
            timer.Interval = 250; timer.Tick += delegate { if (!IsDisposed && Visible) { Invalidate(); ov.CheckRecording(); } };
            timer.Start();
        }

        protected override bool NeverShared { get { return true; } }

        protected override void Build()
        {
            Overlay o = ov;
            float pad = 6 * S, h = 34 * S, x = 12 * S;
            // stip en tijd (ook om aan te slepen)
            Item time = Add(new RectangleF(x, pad, 76 * S, h), null, null);
            time.Inert = true;
            time.Paint = delegate(Graphics g, Item it, bool hv)
            {
                bool blink = rec.Paused || (DateTime.Now.Millisecond < 600);
                using (SolidBrush b = new SolidBrush(rec.Paused ? T.Muted : Color.FromArgb(blink ? 255 : 110, 239, 68, 68))) g.FillEllipse(b, it.R.X, it.R.Y + it.R.Height / 2 - 5 * S, 10 * S, 10 * S);
                TimeSpan t = rec.Elapsed;
                string s = t.TotalHours >= 1 ? string.Format("{0}:{1:00}:{2:00}", (int)t.TotalHours, t.Minutes, t.Seconds) : string.Format("{0:00}:{1:00}", (int)t.TotalMinutes, t.Seconds);
                Label(g, s, new RectangleF(it.R.X + 16 * S, it.R.Y, it.R.Width - 16 * S, it.R.Height), T.Text, 14, true, StringAlignment.Near);
            };
            x += 76 * S;
            if (o.Cfg.RecordMic)
            {
                Item lvl = Add(new RectangleF(x, pad, 34 * S, h), null, null);
                lvl.Inert = true;
                lvl.Paint = delegate(Graphics g, Item it, bool hv)
                {
                    if (!rec.MicWorks) { Icons.Draw(g, "microfoonuit", it.R, 16 * S, T.Muted, 2f); return; }
                    float lv = rec.MicLevel;
                    for (int i = 0; i < 4; i++)
                    {
                        float bh = (5 + i * 3) * S;
                        bool on = lv > (i + 0.5f) / 5f;
                        using (SolidBrush b = new SolidBrush(on ? Color.FromArgb(34, 197, 94) : Color.FromArgb(70, 128, 128, 128)))
                            g.FillRectangle(b, it.R.X + 6 * S + i * 6 * S, it.R.Y + it.R.Height / 2 + 7 * S - bh, 3.5f * S, bh);
                    }
                };
                x += 34 * S;
            }
            x += 6 * S;
            Item pause = Add(new RectangleF(x, pad, h, h), L.T("Pauze"), delegate { o.PauseRecording(); });
            pause.Paint = delegate(Graphics g, Item it, bool hv) { PaintChip(g, it.R, rec.Paused, hv, null, rec.Paused ? "afspelen" : "pauze", Color.Empty); };
            x += h + 6 * S;
            float sw = TextWidth(L.T("Stop"), 13) + 40 * S;
            Item stop = Add(new RectangleF(x, pad, sw, h), L.T("Stoppen en bewaren") + "  (" + Shortcuts.Show(o.Cfg.HotkeyRecord) + ")", delegate { o.StopRecording(true); });
            stop.Paint = delegate(Graphics g, Item it, bool hv)
            {
                using (GraphicsPath gp = Svg.RoundRect(it.R, 9 * S)) using (SolidBrush b = new SolidBrush(hv ? Color.FromArgb(220, 38, 38) : Color.FromArgb(239, 68, 68))) g.FillPath(b, gp);
                g.FillRectangle(Brushes.White, it.R.X + 13 * S, it.R.Y + it.R.Height / 2 - 5 * S, 10 * S, 10 * S);
                Label(g, L.T("Stop"), new RectangleF(it.R.X + 30 * S, it.R.Y, it.R.Width - 32 * S, it.R.Height), Color.White, 13, true, StringAlignment.Near);
            };
            x += sw + 4 * S;
            Item discard = Add(new RectangleF(x, pad, h, h), L.T("Weggooien"), delegate { o.StopRecording(false); });
            discard.Paint = delegate(Graphics g, Item it, bool hv) { if (hv) using (GraphicsPath gp = Svg.RoundRect(it.R, 8 * S)) using (SolidBrush b = new SolidBrush(T.Hover)) g.FillPath(b, gp); Icons.Draw(g, "kruis", it.R, 16 * S, T.Muted, 2f); };
            x += h + pad;
            ClientSize = new Size((int)Math.Ceiling(x), (int)Math.Ceiling(h + 2 * pad));
        }

        protected override void Dispose(bool disposing) { if (disposing) timer.Dispose(); base.Dispose(disposing); }
    }

    // ------------------------------------------------------------------ Klaar: een kaartje met een plaatje, Afspelen en Toon in map
    class RecordDone : BarForm
    {
        string file; Bitmap thumb; TimeSpan length;
        readonly Timer timer = new Timer();
        DateTime shownAt;
        public RecordDone(Overlay o) : base(o)
        {
            Text = "NexusPen opname opgeslagen";
            timer.Interval = 500;
            timer.Tick += delegate
            {
                // na 12 seconden vanzelf weg (niet als je muis erop staat)
                if (Bounds.Contains(Control.MousePosition)) shownAt = DateTime.Now;
                else if ((DateTime.Now - shownAt).TotalSeconds > 12) { timer.Stop(); Hide(); }
            };
        }

        public void ShowFor(string path, Bitmap picture, TimeSpan len, Rectangle screen)
        {
            file = path; length = len;
            if (thumb != null) thumb.Dispose();
            thumb = picture;
            S = W.UiScaleAt(screen.Location);
            Rebuild();
            Rectangle wa = Screen.FromRectangle(screen).WorkingArea;
            Location = new Point(wa.Right - Width - (int)(20 * S), wa.Bottom - Height - (int)(20 * S));
            shownAt = DateTime.Now; timer.Start();
            Show();
        }

        protected override void Build()
        {
            float pad = 14 * S, w = 400 * S, tw = 132 * S, th = 74 * S;
            if (thumb != null) th = Math.Min(100 * S, tw * thumb.Height / Math.Max(1, thumb.Width));
            Item pic = Add(new RectangleF(pad, pad, tw, th), L.T("Afspelen"), delegate { Play(); });
            pic.Paint = delegate(Graphics g, Item it, bool h)
            {
                GraphicsState st = g.Save();
                using (GraphicsPath gp = Svg.RoundRect(it.R, 8 * S)) g.SetClip(gp);
                if (thumb != null) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(thumb, it.R); }
                else using (SolidBrush b = new SolidBrush(Color.FromArgb(38, 38, 38))) g.FillRectangle(b, it.R);
                g.Restore(st);
                RectangleF c = new RectangleF(it.R.X + it.R.Width / 2 - 15 * S, it.R.Y + it.R.Height / 2 - 15 * S, 30 * S, 30 * S);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(h ? 235 : 200, 20, 20, 20))) g.FillEllipse(b, c);
                Icons.Draw(g, "afspelen", c, 14 * S, Color.White, 2f);
                string len = length.TotalHours >= 1 ? string.Format("{0}:{1:00}:{2:00}", (int)length.TotalHours, length.Minutes, length.Seconds) : string.Format("{0}:{1:00}", (int)length.TotalMinutes, length.Seconds);
                using (Font f = UiFont.Make(10 * S, true))
                {
                    SizeF ts = g.MeasureString(len, f);
                    RectangleF lb = new RectangleF(it.R.Right - ts.Width - 8 * S, it.R.Bottom - ts.Height - 6 * S, ts.Width + 4 * S, ts.Height + 2 * S);
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(190, 0, 0, 0))) g.FillRectangle(b, lb);
                    g.DrawString(len, f, Brushes.White, lb.X + 2 * S, lb.Y + 1 * S);
                }
            };
            float tx = pad + tw + 12 * S, txw = w - tx - pad - 30 * S;
            Item title = Add(new RectangleF(tx, pad, txw, 22 * S), null, null);
            title.Inert = true;
            title.Paint = delegate(Graphics g, Item it, bool h)
            {
                Icons.Draw(g, "vink", new RectangleF(it.R.X, it.R.Y, 18 * S, it.R.Height), 16 * S, Color.FromArgb(34, 197, 94), 2.4f);
                Label(g, L.T("Opname opgeslagen"), new RectangleF(it.R.X + 24 * S, it.R.Y, it.R.Width - 24 * S, it.R.Height), T.Text, 14, true, StringAlignment.Near);
            };
            Item close = Add(new RectangleF(w - pad - 26 * S, pad - 2 * S, 26 * S, 26 * S), null, delegate { timer.Stop(); Hide(); });
            close.Paint = delegate(Graphics g, Item it, bool h) { if (h) using (GraphicsPath gp = Svg.RoundRect(it.R, 7 * S)) using (SolidBrush b = new SolidBrush(T.Hover)) g.FillPath(b, gp); Icons.Draw(g, "kruis", it.R, 14 * S, T.Muted, 2f); };
            Item name = Add(new RectangleF(tx, pad + 26 * S, w - tx - pad, 18 * S), null, null);
            name.Inert = true;
            string size = "";
            try { long b = new FileInfo(file).Length; size = b > 1024L * 1024 ? (b / (1024 * 1024)) + " MB" : Math.Max(1, b / 1024) + " kB"; } catch { }
            string fname = Path.GetFileName(file);
            name.Paint = delegate(Graphics g, Item it, bool h)
            {
                Label(g, fname, it.R, T.Text, 12, false, StringAlignment.Near);
                Label(g, size, new RectangleF(it.R.X, it.R.Y + 18 * S, it.R.Width, it.R.Height), T.Muted, 12, false, StringAlignment.Near);
            };
            float by = Math.Max(pad + th, pad + 66 * S) + 12 * S, bx = pad;
            float pw = TextWidth(L.T("Afspelen"), 13) + 44 * S;
            Item play = Add(new RectangleF(bx, by, pw, 36 * S), null, delegate { Play(); });
            play.Paint = delegate(Graphics g, Item it, bool h)
            {
                using (GraphicsPath gp = Svg.RoundRect(it.R, 9 * S)) using (SolidBrush b = new SolidBrush(T.Accent)) g.FillPath(b, gp);
                if (h) using (GraphicsPath gp = Svg.RoundRect(it.R, 9 * S)) using (SolidBrush b = new SolidBrush(Color.FromArgb(30, 255, 255, 255))) g.FillPath(b, gp);
                Icons.Draw(g, "afspelen", new RectangleF(it.R.X + 10 * S, it.R.Y, 18 * S, it.R.Height), 14 * S, T.OnAccent, 2.2f);
                Label(g, L.T("Afspelen"), new RectangleF(it.R.X + 32 * S, it.R.Y, it.R.Width - 34 * S, it.R.Height), T.OnAccent, 13, true, StringAlignment.Near);
            };
            bx += pw + 8 * S;
            float mw = TextWidth(L.T("Toon in map"), 13) + 44 * S;
            Item map = Add(new RectangleF(bx, by, mw, 36 * S), null, delegate { ShowInFolder(); });
            map.Paint = delegate(Graphics g, Item it, bool h) { PaintChip(g, it.R, false, h, L.T("Toon in map"), "mapopen", Color.Empty); };
            ClientSize = new Size((int)Math.Ceiling(w), (int)Math.Ceiling(by + 36 * S + pad));
        }

        void Play()
        {
            timer.Stop(); Hide();
            try { Process.Start(new ProcessStartInfo(file) { UseShellExecute = true }); } catch (Exception ex) { Log.Error("Opname afspelen", ex); ShowInFolder(); }
        }

        void ShowInFolder()
        {
            timer.Stop(); Hide();
            try { Process.Start(SettingsForm.Explorer, "/select,\"" + file + "\""); } catch (Exception ex) { Log.Error("Opname in map tonen", ex); }
        }

        protected override void Dispose(bool disposing) { if (disposing) { timer.Dispose(); if (thumb != null) thumb.Dispose(); } base.Dispose(disposing); }
    }
}
