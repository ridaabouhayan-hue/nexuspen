using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace NexusPen
{
    // Korte filmpjes voor de website, gemaakt op GitHub met het echte programma (NexusPen.exe --reclame <map met dia's>).
    // Over een Engelse dia wordt elk gereedschap een paar seconden echt gebruikt, en NexusPen neemt dat zelf op (60 beelden per seconde).
    // Draait als een zelftest: niets wordt bewaard, de echte muis telt niet mee. Komt nooit in de gewone app.
    static class Reclame
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public int dmFields;
            public int dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
            public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string dev, int mode, ref DEVMODE dm);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettings(ref DEVMODE dm, int flags);
        [DllImport("user32.dll")] static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);
        public static void MouseDown() { mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero); }
        public static void MouseUp() { mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero); }

        // Het scherm van de testcomputer zo groot mogelijk zetten (tot 1920 x 1080), dan worden de filmpjes scherper
        public static void BiggerScreen()
        {
            try
            {
                List<Size> modes = new List<Size>();
                DEVMODE dm = new DEVMODE(); dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
                for (int i = 0; EnumDisplaySettings(null, i, ref dm); i++) modes.Add(new Size(dm.dmPelsWidth, dm.dmPelsHeight));
                foreach (Size want in new Size[] { new Size(1920, 1080), new Size(1600, 900), new Size(1366, 768), new Size(1280, 720) })
                {
                    if (!modes.Contains(want)) continue;
                    DEVMODE cur = new DEVMODE(); cur.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
                    if (!EnumDisplaySettings(null, -1, ref cur)) break;
                    cur.dmPelsWidth = want.Width; cur.dmPelsHeight = want.Height; cur.dmFields = 0x80000 | 0x100000;
                    int r = ChangeDisplaySettings(ref cur, 0);
                    Console.WriteLine("Reclame: scherm " + want.Width + "x" + want.Height + " (" + (r == 0 ? "gelukt" : "fout " + r) + ")");
                    if (r == 0) return;
                }
                Console.WriteLine("Reclame: scherm blijft " + Screen.PrimaryScreen.Bounds.Size + " (" + modes.Count + " standen)");
            }
            catch (Exception ex) { Console.WriteLine("Reclame: scherm groter lukt niet: " + ex.Message); }
        }
    }

    partial class Overlay
    {
        Form adBackdrop;
        Bitmap adSlide;
        RectangleF adMap;
        string adOut, adSlides, adRecPath;
        ScreenRecorder adRec;

        public void RunMarketing(string slidesDir)
        {
            Cfg.Language = "en"; L.Set("en");
            Cfg.SizeIndex = 2;            // werkbalk Groot: beter te zien in de filmpjes
            Cfg.RecordMic = false;        // de testcomputer heeft geen microfoon
            BarForm.ShowEverything = true;   // ook de opnamebalk en het rode kader in beeld
            adSlides = slidesDir;
            adOut = Path.Combine(Environment.CurrentDirectory, Path.Combine("out", "marketing"));
            try { Directory.CreateDirectory(adOut); } catch { }
            Shown += delegate
            {
                System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
                t.Interval = 1500;
                t.Tick += delegate
                {
                    t.Stop();
                    try { AdAll(); }
                    catch (Exception ex) { Program.SelfTestErrors++; Console.Error.WriteLine("Reclame: " + ex); }
                    if (adBackdrop != null) adBackdrop.Close();
                    Close();
                };
                t.Start();
            };
        }

        void AdAll()
        {
            Console.WriteLine("Reclame: scherm " + Screen.PrimaryScreen.Bounds + ", opnemen " + ScreenRecorder.Available);
            Cfg.LaserSeconds = 1.2f; Cfg.LoupeZoom = 2.5f; Cfg.TextSize = 40;
            Cfg.RecordShowBar = true;   // werkbalk in het filmpje (zoals de keuze in het opnamevenster)
            Cfg.OutlineColor = 2;       // rand om tekst: automatisch
            AdClip("00-bars", "0-wallpaper", AdBarsPrep, AdBars);
            AdClip("12-themes", "0-wallpaper", AdThemesPrep, AdThemes);
            AdClip("11-record", "c-chart", AdRecordPrep, AdRecord);
            AdClip("01-pen", "c-chart", AdPenPrep, AdPen);
            AdClip("02-highlighter", "c-sentence", AdMarkerPrep, AdMarker);
            AdClip("03-text", "c-diagram", AdTextPrep, AdText);
            AdClip("04-laser", "c-chart", AdLaserPrep, AdLaser);
            AdClip("05-spotlight", "c-reading", AdSpotlightPrep, AdSpotlight);
            AdClip("07-board", "c-chart", AdBoardPrep, AdBoard);
            AdClip("08-timer", "c-reading", AdTimerPrep, AdTimer);
            AdClip("09-stamps", "c-steps", AdStampsPrep, AdStamps);
            AdClip("10-hide", "c-chart", AdHidePrep, AdHide);
            try { AdStills(); } catch (Exception ex) { Console.Error.WriteLine("Reclame beelden: " + ex); }
            try { AdScenes(); } catch (Exception ex) { Console.Error.WriteLine("Reclame scenes: " + ex); }
            try { AdSharp(); } catch (Exception ex) { Console.Error.WriteLine("Reclame scherp: " + ex); }
            finally { W.ScaleForTest = 0; Loupe.Border = 3; RecordFrame.ThickForTest = 1; if (toolbar != null && !toolbar.Visible) toolbar.Show(); }
            // het vergrootglas als laatste: dat duurt het langst
            AdClip("06-magnifier", "c-smallprint", AdMagnifierPrep, AdMagnifier);
        }

        // een filmpje: dia klaarzetten, opnemen, de handeling, stoppen, en alles weer leeg
        void AdClip(string name, string slide, Action act) { AdClip(name, slide, null, act); }
        void AdClip(string name, string slide, Action prep, Action act)
        {
            try
            {
                SetTool(Tool.Mouse); SetBoard(Board.None); ClearNow();
                AdSlide(slide);
                System.Windows.Forms.Cursor.Position = AdScreen(AdPt(1500, 980));
                if (prep != null) prep();
                AdWait(600);
                AdRecStart();
                act();
                if (adRec != null || !ScreenRecorder.Available) AdRecStop(name);
            }
            catch (Exception ex) { Console.Error.WriteLine("Reclame " + name + ": " + ex); try { if (adRec != null) AdRecStop(name); } catch { } }
            finally
            {
                try { SetTool(Tool.Mouse); SetBoard(Board.None); ClearNow(); if (TimerVisible) lesTimer.Hide(); } catch { }
                try { AdCloseUpEnd(); AdBarReset(); } catch { }
            }
        }

        void ClearNow() { strokes.Clear(); lasers.Clear(); undo.Clear(); redo.Clear(); Rebuild(); fullDirty = true; RenderFrame(); }

        // ---------- de dia achter de tekenlaag
        void AdSlide(string name)
        {
            Rectangle sb = Screen.PrimaryScreen.Bounds;
            Bitmap old = adSlide;
            adSlide = new Bitmap(Path.Combine(adSlides, name + ".png"));
            if (old != null) old.Dispose();
            float s = Math.Max(sb.Width / (float)adSlide.Width, sb.Height / (float)adSlide.Height);
            float w = adSlide.Width * s, h = adSlide.Height * s;
            adMap = new RectangleF((sb.Width - w) / 2, (sb.Height - h) / 2, w, h);
            if (adBackdrop == null || adBackdrop.IsDisposed)
            {
                adBackdrop = new Form();
                adBackdrop.FormBorderStyle = FormBorderStyle.None;
                adBackdrop.ShowInTaskbar = false;
                adBackdrop.StartPosition = FormStartPosition.Manual;
                adBackdrop.Bounds = sb;
                adBackdrop.BackColor = Color.FromArgb(251, 249, 246);
                adBackdrop.Paint += delegate(object o, PaintEventArgs e)
                {
                    if (adSlide == null) return;
                    e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    e.Graphics.DrawImage(adSlide, adMap);
                };
                adBackdrop.Show();
            }
            adBackdrop.Bounds = sb;
            adBackdrop.Invalidate(); adBackdrop.Update();
            if (toolbar != null) W.KeepOnTop(toolbar.Handle);
            AdWait(300);
        }

        // een punt op de dia (1920 x 1080) naar een punt op de tekenlaag
        PointF AdPt(float x, float y)
        {
            Rectangle sb = Screen.PrimaryScreen.Bounds;
            float s = adSlide != null ? adMap.Width / adSlide.Width : 1f;
            return new PointF(sb.X - vs.X + adMap.X + x * s, sb.Y - vs.Y + adMap.Y + y * s);
        }
        float AdScale { get { return adSlide != null ? adMap.Width / adSlide.Width : 1f; } }
        Point AdScreen(PointF p) { return new Point((int)Math.Round(p.X + vs.X), (int)Math.Round(p.Y + vs.Y)); }

        static void AdWait(int ms)
        {
            Stopwatch sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(4); }
        }

        // ---------- opnemen met de opname van NexusPen zelf (de tekening legt NexusPen over elk beeld, zoals echt)
        void AdRecStart()
        {
            if (!ScreenRecorder.Available) return;
            Rectangle full = Screen.PrimaryScreen.Bounds;
            adRecPath = Path.Combine(Path.GetTempPath(), "nexuspen-reclame.mp4");
            try { if (File.Exists(adRecPath)) File.Delete(adRecPath); } catch { }
            ScreenRecorder rec = new ScreenRecorder(full, adRecPath, 0, -1, 60);
            if (W.ExcludeFromCapture(Handle, true))
            {
                inkExcluded = true; inkHwnd = Handle;
                rec.InkSource = CopyInk; rec.InkExcluded = true;
                recorderForInk = rec;
                UpdateInkCovers();
            }
            BarForm.RecordingHides = !Cfg.RecordShowBar; ApplyCaptureAll();   // de werkbalk hoort in deze filmpjes
            rec.Start();
            adRec = rec;
            AdWait(400);
        }

        void AdRecStop(string name)
        {
            if (adRec == null) { AdShot(name); return; }
            AdWait(300);
            ScreenRecorder rec = adRec; adRec = null;
            bool ok = rec.Stop();
            RestoreInkCapture();
            long size = File.Exists(adRecPath) ? new FileInfo(adRecPath).Length : 0;
            Console.WriteLine("Reclame " + name + ": " + (ok ? "gelukt" : "MISLUKT") + ", " + size + " bytes, " + rec.FramesWritten + " beelden, " + rec.FramesSkipped + " overgeslagen, " + rec.Width + "x" + rec.Height + " via " + rec.Method + (rec.Error != null ? ", fout: " + rec.Error : ""));
            try { if (File.Exists(adRecPath)) { File.Copy(adRecPath, Path.Combine(adOut, name + ".mp4"), true); File.Delete(adRecPath); } } catch (Exception ex) { Console.WriteLine("Reclame bewaren: " + ex.Message); }
        }

        // een stilstaand beeld (als poster bij het filmpje)
        void AdShot(string name)
        {
            try
            {
                Rectangle r = Screen.PrimaryScreen.Bounds;
                WithInkCapturable(delegate
                {
                    using (Bitmap b = new Bitmap(r.Width, r.Height))
                    {
                        using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(r.Location, Point.Empty, r.Size);
                        b.Save(Path.Combine(adOut, name + ".png"), ImageFormat.Png);
                    }
                });
            }
            catch (Exception ex) { Console.WriteLine("Reclame poster " + name + ": " + ex.Message); }
        }

        // ---------- de muis: rustig naar een plek glijden (de echte wijzer, zodat hij in het filmpje staat)
        void AdGlide(PointF to, int ms)
        {
            Point a = System.Windows.Forms.Cursor.Position; Point b = AdScreen(to);
            Stopwatch sw = Stopwatch.StartNew();
            int frames = Math.Max(1, ms / 16);
            for (int f = 1; f <= frames; f++)
            {
                double due = f * (double)ms / frames;
                while (sw.Elapsed.TotalMilliseconds < due) { Application.DoEvents(); Thread.Sleep(1); }
                double t = Ease(f / (double)frames);
                System.Windows.Forms.Cursor.Position = new Point((int)Math.Round(a.X + (b.X - a.X) * t), (int)Math.Round(a.Y + (b.Y - a.Y) * t));
            }
        }
        static double Ease(double t) { return t < 0.5 ? 2 * t * t : 1 - Math.Pow(-2 * t + 2, 2) / 2; }

        // naar een knop in de balk en erop klikken (zoals echt: eerst erheen, even blijven, dan de knop)
        void AdButton(string key, Action fallback)
        {
            Point c = toolbar != null ? toolbar.ButtonCenterForTest(key) : Point.Empty;
            if (c != Point.Empty)
            {
                AdGlide(new PointF(c.X - vs.X, c.Y - vs.Y), 450);
                AdWait(180);
                toolbar.OpenForTest(key);
                AdWait(150);
            }
            else if (fallback != null) fallback();
            if (c == Point.Empty) Console.WriteLine("Reclame: knop " + key + " niet gevonden");
        }

        // een lijn tekenen in echte tijd langs punten (op de tekenlaag), de wijzer loopt mee
        void AdDraw(List<PointF> pts, int ms)
        {
            if (pts.Count < 2) return;
            double[] len = new double[pts.Count];
            for (int i = 1; i < pts.Count; i++) len[i] = len[i - 1] + AdDist(pts[i - 1], pts[i]);
            double total = Math.Max(1, len[pts.Count - 1]);
            AdGlide(pts[0], 250);
            SimDown(Mouse(MouseButtons.Left, pts[0]));
            Stopwatch sw = Stopwatch.StartNew();
            int frames = Math.Max(2, ms / 16), idx = 1;
            for (int f = 1; f <= frames; f++)
            {
                double due = f * (double)ms / frames;
                while (sw.Elapsed.TotalMilliseconds < due) { Application.DoEvents(); Thread.Sleep(1); }
                double want = total * (0.15 * (f / (double)frames) + 0.85 * Ease(f / (double)frames));
                PointF last = pts[0];
                while (idx < pts.Count && len[idx] <= want) { SimMove(Mouse(MouseButtons.Left, pts[idx])); last = pts[idx]; idx++; }
                if (idx < pts.Count)
                {
                    double seg = len[idx] - len[idx - 1], k = seg > 0 ? (want - len[idx - 1]) / seg : 0;
                    last = new PointF((float)(pts[idx - 1].X + (pts[idx].X - pts[idx - 1].X) * k), (float)(pts[idx - 1].Y + (pts[idx].Y - pts[idx - 1].Y) * k));
                    SimMove(Mouse(MouseButtons.Left, last));
                }
                System.Windows.Forms.Cursor.Position = AdScreen(last);
            }
            SimUp(Mouse(MouseButtons.Left, pts[pts.Count - 1]));
            AdWait(60);
        }
        static double AdDist(PointF a, PointF b) { double dx = a.X - b.X, dy = a.Y - b.Y; return Math.Sqrt(dx * dx + dy * dy); }

        // vormen zoals een hand ze tekent (in dia-punten)
        List<PointF> AdEllipse(float cx, float cy, float rx, float ry)
        {
            List<PointF> l = new List<PointF>();
            for (int i = 0; i <= 70; i++)
            {
                double t = -2.3 + i / 70.0 * (Math.PI * 2 + 0.5);
                double w = 1 + 0.035 * Math.Sin(t * 3 + 1);
                l.Add(AdPt((float)(cx + rx * w * Math.Cos(t)), (float)(cy + ry * w * Math.Sin(t) + i / 70.0 * 6)));
            }
            return l;
        }
        List<PointF> AdCurve(PointF a, PointF c, PointF b, int n)
        {
            List<PointF> l = new List<PointF>();
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n, u = 1 - t;
                l.Add(AdPt(u * u * a.X + 2 * u * t * c.X + t * t * b.X, u * u * a.Y + 2 * u * t * c.Y + t * t * b.Y));
            }
            return l;
        }
        List<PointF> AdLine(float x1, float y1, float x2, float y2, float wobble)
        {
            List<PointF> l = new List<PointF>();
            int n = 40;
            for (int i = 0; i <= n; i++) { float t = i / (float)n; l.Add(AdPt(x1 + (x2 - x1) * t, y1 + (y2 - y1) * t + (float)Math.Sin(i * 0.8) * wobble)); }
            return l;
        }
        void AdTap(float x, float y)
        {
            PointF p = AdPt(x, y);
            AdGlide(p, 380);
            SimDown(Mouse(MouseButtons.Left, p)); AdWait(40); SimUp(Mouse(MouseButtons.Left, p));
        }
        void AdType(string s, int msPerChar)
        {
            foreach (char ch in s) { OnKeyPress(new KeyPressEventArgs(ch)); AdWait(msPerChar); }
        }
        void AdClear() { AdButton("wis", ClearAll); AdWait(350); }

        // ---------- de filmpjes
        // ---------- van dichtbij: een grote werkbalk met weinig knoppen, en een muis die je goed ziet
        Point adBarWas; string adLayoutWas;
        void AdCloseUp(string layout, float size) { AdCloseUp(layout, size, 30); }
        void AdCloseUp(string layout, float size, int top)
        {
            adBarWas = toolbar.Location; adLayoutWas = Cfg.BarLayout;
            Cfg.BarLayout = layout; ApplySettings();
            W.ScaleForTest = size / Cfg.BarZoom;
            toolbar.FitBarToScreen(); AdWait(100);
            Rectangle sb = Screen.PrimaryScreen.Bounds;
            toolbar.Location = new Point(sb.X + (sb.Width - toolbar.Width) / 2, sb.Y + top);
            toolbar.Refresh2(); AdWait(150);
            Console.WriteLine("Reclame dichtbij: balk " + toolbar.Bounds + ", schaal " + toolbar.S);
            using (Bitmap b = AdArrow(4.2f))
            {
                ScreenRecorder.ArrowSize = b.Width; ScreenRecorder.ArrowTip = 8;
                ScreenRecorder.ArrowArea = toolbar.Bounds;
                ScreenRecorder.ArrowForTest = ToolCursor.Make(b);
            }
        }
        // de balk zelf blijft vrij van de tekening, met ronde hoeken (bij een grote balk zie je anders lichte hoekjes)
        void AdBarCovers(List<Rectangle> l)
        {
            Rectangle b = toolbar.Bounds; int rad = (int)Math.Round(14 * toolbar.S);
            l.Add(new Rectangle(b.X, b.Y + rad, b.Width, b.Height - 2 * rad));
            for (int y = 0; y < rad; y++)
            {
                double d = rad - y - 0.5; int inset = (int)Math.Ceiling(rad - Math.Sqrt(Math.Max(0, rad * (double)rad - d * d)));
                l.Add(new Rectangle(b.X + inset, b.Y + y, b.Width - 2 * inset, 1));
                l.Add(new Rectangle(b.X + inset, b.Bottom - 1 - y, b.Width - 2 * inset, 1));
            }
        }
        // bij het typen verbergt Windows de muis
        void AdNoCursor()
        {
            Bitmap b = new Bitmap(32, 32, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b)) g.Clear(Color.FromArgb(1, 128, 128, 128));   // helemaal leeg wordt een zwart blokje
            AdToolCursor(b);
        }
        // de cursor die NexusPen zelf laat zien bij dit gereedschap
        void AdToolCursor(Bitmap b)
        {
            using (b) { ScreenRecorder.ToolSize = b.Width; ScreenRecorder.ToolForTest = ToolCursor.Make(b); }
        }
        void AdCloseUpEnd()
        {
            if (ScreenRecorder.ArrowForTest == IntPtr.Zero) return;
            ScreenRecorder.ArrowForTest = IntPtr.Zero; ScreenRecorder.ToolForTest = IntPtr.Zero;
            W.ScaleForTest = 0; Cfg.BarLayout = adLayoutWas; ApplySettings();
            toolbar.FitBarToScreen(); toolbar.Location = adBarWas; AdWait(200);
        }
        // de pijl van Windows, groot
        static Bitmap AdArrow(float k)
        {
            Bitmap b = new Bitmap(96, 96, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b))
            using (GraphicsPath p = new GraphicsPath())
            using (Pen line = new Pen(Color.Black, 1.3f * k))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                line.LineJoin = LineJoin.Round;
                float[] v = { 0, 0, 0, 16.6f, 3.9f, 13f, 6.6f, 19.2f, 9.2f, 18.1f, 6.6f, 12f, 11.9f, 11.9f };
                PointF[] q = new PointF[7];
                for (int i = 0; i < 7; i++) q[i] = new PointF(8 + v[i * 2] * k, 8 + v[i * 2 + 1] * k);
                p.AddPolygon(q);
                g.FillPath(Brushes.White, p); g.DrawPath(line, p);
            }
            return b;
        }

        void AdPenPrep()
        {
            SetColor(2); SetTool(Tool.Pen); SetWidth(13); SetTool(Tool.Mouse);
            AdCloseUp("muis|pen,markeer|vormen,tekst,gum|kleur|undo", 2.6f);
            System.Windows.Forms.Cursor.Position = AdScreen(AdPt(1180, 470));
        }

        // rustig naar een knop en klikken; daarna hoort bij het gereedschap de cursor die NexusPen zelf laat zien
        void AdPick(string key, Bitmap cursor)
        {
            Point knop = toolbar.ButtonCenterForTest(key);
            if (knop == Point.Empty) { Console.WriteLine("Reclame: knop " + key + " niet gevonden"); return; }
            AdWait(250);
            AdGlide(new PointF(knop.X - vs.X, knop.Y - vs.Y), 800);
            AdWait(200);
            toolbar.OpenForTest(key);
            if (cursor != null) AdToolCursor(cursor);
            AdWait(450);
        }
        void AdPrep(string layout)
        {
            SetTool(Tool.Mouse);
            AdCloseUp(layout, 2.6f);
            System.Windows.Forms.Cursor.Position = AdScreen(AdPt(1180, 470));
        }

        void AdPen()
        {
            AdPick("pen", ToolCursor.Circle(PenWidth, CurrentColor));
            List<PointF> lus = AdLoop(916, 389, 200, 82);
            AdGlide(lus[0], 550);
            AdDraw(lus, 1000);
            AdDraw(AdCurve(new PointF(985, 490), new PointF(1040, 720), new PointF(1395, 735), 40), 750);
            AdDraw(AdPath(1346, 686, 1396, 735, 1344, 780), 300);
            AdWait(1500);
        }

        void AdMarkerPrep() { SetColor(4); SetTool(Tool.Marker); SetWidth(50); AdPrep("muis|pen,markeer|vormen,tekst,gum|kleur|undo"); }
        void AdMarker()
        {
            float w = Render.MarkerWidth(PenWidth); Color c = Color.FromArgb(110, CurrentColor);
            AdPick("markeer", Cfg.MarkerFlat ? ToolCursor.Nib(Render.MarkerNib(w), w, c) : ToolCursor.Circle(w, c));
            List<PointF> l = AdLine(165, 768, 1615, 768, 0);
            AdGlide(l[0], 600);
            AdDraw(l, 1500);
            AdGlide(AdPt(1790, 960), 500);
            AdWait(1300);
        }

        void AdTextPrep() { SetColor(1); Cfg.OutlineColor = 1; Cfg.TextSize = 72; AdPrep("muis|pen,markeer|vormen,tekst,gum|kleur|undo"); }
        void AdText()
        {
            AdPick("tekst", AdBeam());
            AdGlide(AdPt(215, 560), 600); AdTap(215, 560); AdNoCursor(); AdType("evaporation", 85);
            AdWait(200); AdToolCursor(AdBeam());
            AdGlide(AdPt(1225, 330), 600); AdTap(1225, 330); AdNoCursor(); AdType("condensation", 85);
            TypingKey(new KeyEventArgs(Keys.Escape));
            AdWait(1500);
            Cfg.OutlineColor = 2; Cfg.TextSize = 40;
        }
        // de tekstcursor van Windows, groot
        static Bitmap AdBeam()
        {
            Bitmap b = new Bitmap(96, 96, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b))
            using (Pen p = new Pen(Color.Black, 5))
            {
                g.DrawLine(p, 48, 12, 48, 84); g.DrawLine(p, 36, 12, 60, 12); g.DrawLine(p, 36, 84, 60, 84);
            }
            return b;
        }

        void AdLaserPrep() { SetColor(2); SetTool(Tool.Laser); SetWidth(9); AdPrep("muis|pen,markeer|laser,tekst,gum|kleur|undo"); }
        void AdLaser()
        {
            AdPick("laser", ToolCursor.Circle(18, CurrentColor));
            float[] xs = { 170, 313, 457, 600, 744, 887, 1031, 1174, 1318, 1461, 1605, 1750 };
            float[] ys = { 940, 916, 926, 880, 890, 840, 846, 800, 776, 744, 722, 680 };
            List<PointF> l = new List<PointF>();
            for (int i = 0; i < xs.Length - 1; i++)
                for (int k = 0; k < 8; k++) { float t = k / 8f; l.Add(AdPt(xs[i] + (xs[i + 1] - xs[i]) * t, ys[i] + (ys[i + 1] - ys[i]) * t - 45)); }
            l.Add(AdPt(xs[xs.Length - 1], ys[ys.Length - 1] - 45));
            AdGlide(l[0], 600);
            AdDraw(l, 1700);
            AdWait(1900);
        }

        void AdSpotlightPrep() { AdPrep("muis|pen,markeer|focus,tekst,gum|kleur|undo"); Cfg.FocusShape = 1; Cfg.FocusRadius = 450; }
        void AdSpotlight()
        {
            AdPick("focus", null);
            for (int i = 0; i < 3; i++) { AdSweep(AdPt(960, 375 + i * 270), 700); AdWait(1000); }
            SetTool(Tool.Mouse);
            Cfg.FocusShape = 0; Cfg.FocusRadius = 160;
        }
        // de muis verplaatsen terwijl NexusPen hem volgt
        void AdSweep(PointF b, int ms)
        {
            Point s0 = System.Windows.Forms.Cursor.Position; PointF a = new PointF(s0.X - vs.X, s0.Y - vs.Y);
            int n = Math.Max(1, ms / 16); Stopwatch sw = Stopwatch.StartNew();
            for (int f = 1; f <= n; f++)
            {
                while (sw.Elapsed.TotalMilliseconds < f * (double)ms / n) { Application.DoEvents(); Thread.Sleep(1); }
                double t = Ease(f / (double)n);
                PointF p = new PointF((float)(a.X + (b.X - a.X) * t), (float)(a.Y + (b.Y - a.Y) * t));
                System.Windows.Forms.Cursor.Position = AdScreen(p); SimMove(Mouse(MouseButtons.None, p));
            }
        }

        void AdMagnifierPrep() { AdPrep("muis|pen,markeer|loep,tekst,gum|kleur|undo"); Loupe.Border = 6; Cfg.LoupeZoom = 2.5f; }
        void AdMagnifier()
        {
            Point knop = toolbar.ButtonCenterForTest("loep");
            AdWait(250);
            AdGlide(new PointF(knop.X - vs.X, knop.Y - vs.Y), 800);
            AdWait(200);
            // het glas iets kleiner dan de balk, anders is de tekst eromheen niet meer te zien
            float was = W.ScaleForTest; W.ScaleForTest = 1.9f;
            toolbar.OpenForTest("loep");
            AdNoCursor();   // bij het vergrootglas laat NexusPen geen muis zien
            W.ScaleForTest = was;
            AdWait(300);
            AdRecStop("06-magnifier");
            // De opnamecomputer op GitHub haalt met het glas maar 3 beelden per seconde. Daarom elke stap een echte
            // foto (mag-000.png en verder); docs/marketing/vergrootglas-afwerken.sh speelt ze op normale snelheid af.
            adStep = 0; Loupe.ManualForAd = true;
            try
            {
                Stopwatch tijd = Stopwatch.StartNew();
                AdShotGlide(AdPt(475, 610), 24, tijd);
                AdShotGlide(AdPt(1310, 610), 66, tijd);
                Console.WriteLine("Reclame vergrootglas: " + adStep + " foto's in " + tijd.ElapsedMilliseconds + " ms");
            }
            finally { Loupe.ManualForAd = false; }
            SetTool(Tool.Mouse); Loupe.Border = 3;
        }

        int adStep;
        void AdShotGlide(PointF to, int n, Stopwatch tijd)
        {
            Point a = System.Windows.Forms.Cursor.Position; Point b = AdScreen(to);
            for (int i = 1; i <= n; i++)
            {
                if (tijd.ElapsedMilliseconds > 100000) return;   // nooit de rest van de opnames in de weg zitten
                double t = Ease(i / (double)n);
                System.Windows.Forms.Cursor.Position = new Point((int)Math.Round(a.X + (b.X - a.X) * t), (int)Math.Round(a.Y + (b.Y - a.Y) * t));
                if (followLoupe != null && !followLoupe.IsDisposed) followLoupe.FollowNow();
                try { W.DwmFlush(); W.DwmFlush(); } catch { }
                Thread.Sleep(50);
                AdShot("mag-" + (adStep++).ToString("000"));
            }
        }

        void AdBoardPrep() { Cfg.BoardBg = 2; Cfg.BoardZoom = 2.6f; Cfg.TextSize = 92; SetColor(1); AdPrep("muis|pen,markeer|bord,vormen,tekst|kleur|undo"); }
        void AdBoard()
        {
            AdPick("bord", null);
            toolbar.ClosePopups();
            if (BoardMode == Board.None) SetBoard(Board.White);
            AdWait(500);
            const float v = 83.2f;   // een vakje van het ruitjesbord
            SetColor(1); SetTool(Tool.Rect); SetWidth(9); AdToolCursor(ToolCursor.Circle(PenWidth, CurrentColor));
            AdDraw(AdLine(3 * v, 5 * v, 9 * v, 9 * v, 0), 600);
            AdDraw(AdLine(14 * v, 5 * v, 20 * v, 9 * v, 0), 600);
            SetColor(2); SetTool(Tool.Arrow); SetWidth(9); AdToolCursor(ToolCursor.Circle(PenWidth, CurrentColor));
            AdDraw(AdLine(9.5f * v, 7 * v, 13.5f * v, 7 * v, 0), 500);
            SetColor(0); SetTool(Tool.Text); AdToolCursor(AdBeam());
            AdTap(4.75f * v, 7 * v); AdNoCursor(); AdType("Idea", 90); AdWait(150); AdToolCursor(AdBeam());
            AdTap(15.85f * v, 7 * v); AdNoCursor(); AdType("Test", 90);
            TypingKey(new KeyEventArgs(Keys.Escape));
            AdWait(1500);
            Cfg.TextSize = 40; Cfg.BoardZoom = 1f;
        }

        void AdTimerPrep() { Cfg.TimerZoom = 1f; AdPrep("muis|pen,markeer|timer,tekst,gum|kleur|undo"); }
        void AdTimer()
        {
            AdPick("timer", null);
            if (!TimerVisible) ToggleTimer();
            lesTimer.StartForMarketing(5 * 60); UpdateInkCovers();
            AdWait(500);
            Point vol = lesTimer.FullButtonForTest;
            if (vol != Point.Empty) AdGlide(new PointF(vol.X - vs.X, vol.Y - vs.Y), 700);
            AdWait(700);
            W.ScaleForTest = 1.2f;
            lesTimer.FullForTest(); UpdateInkCovers();
            AdWait(250); AdGlide(AdPt(1640, 900), 600);
            AdWait(2400);
        }

        void AdStampsPrep() { Cfg.StampKind = 4; Cfg.StampNext = 1; Cfg.StampPx = 130; AdPrep("muis|pen,markeer|stempel,tekst,gum|kleur|undo"); }
        void AdStamps()
        {
            AdPick("stempel", null);
            toolbar.ClosePopups(); SetTool(Tool.Stamp);
            for (int i = 0; i < 3; i++)
            {
                Stroke st = new Stroke(); st.Tool = Tool.Stamp; st.FontSize = StampPx * ScreenScale; st.Color = Render.StampColor("nummer");
                st.Text = "#" + Cfg.StampNext; st.Pts.Add(PointF.Empty);
                AdToolCursor(ToolCursor.Stamp(st));
                AdGlide(AdPt(270, 340 + i * 265), 500); AdTap(270, 340 + i * 265); AdWait(250);
            }
            AdNoCursor();
            AdWait(1500);
            Cfg.StampPx = 0;
        }

        // eerst iets op het scherm (voor de opname begint), dan inklappen met het logo en weer terug
        void AdHidePrep()
        {
            SetColor(2); SetTool(Tool.Pen); SetWidth(13);
            AdDraw(AdLoop(916, 389, 200, 82), 300);
            SetColor(4); SetTool(Tool.Marker); SetWidth(26);
            AdDraw(AdLine(1170, 800, 1750, 690, 0), 300);
            AdPrep("muis|pen,markeer|vormen,tekst,gum|kleur|undo");
        }

        void AdHide()
        {
            Point logo = toolbar.ButtonCenterForTest("logo");
            AdWait(900);
            AdGlide(new PointF(logo.X - vs.X, logo.Y - vs.Y), 800);
            AdWait(300);
            CollapseAll();
            AdWait(1700);
            ExpandAll();
            AdWait(1300);
        }

        // ---------- de werkbalk zelf: liggend en staand, kleuren, glas en lengte (alles echte instellingen)
        Point adBarHome = Point.Empty;   // waar het logo staat als de balk gewoon bovenaan ligt

        void AdBarReset()
        {
            bool change = Cfg.Vertical || Cfg.ThemeIndex != 0 || Cfg.GlassMode != 0 || Cfg.ShortenAt != 0 || Cfg.ActiveStyle != 0;
            Cfg.ThemeIndex = 0; Cfg.GlassMode = 0; Cfg.ShortenAt = 0; Cfg.ActiveStyle = 0;
            Point now = toolbar != null ? toolbar.ButtonCenterForTest("logo") : Point.Empty;
            if (adBarHome != Point.Empty && now != Point.Empty && (Math.Abs(now.X - adBarHome.X) > 4 || Math.Abs(now.Y - adBarHome.Y) > 4)) AdDragLogo(adBarHome, 300);
            Cfg.Vertical = false;
            if (change) { ApplySettings(); AdWait(300); }
        }

        // het logo echt vastpakken en slepen (zoals met de muis): tegen de zijkant wordt de balk vanzelf staand
        void AdDragLogo(Point to, int ms)
        {
            Point from = toolbar != null ? toolbar.ButtonCenterForTest("logo") : Point.Empty;
            if (from == Point.Empty) { Console.WriteLine("Reclame: logo niet gevonden"); return; }
            System.Windows.Forms.Cursor.Position = from; AdWait(120);
            Reclame.MouseDown(); AdWait(120);
            Stopwatch sw = Stopwatch.StartNew();
            int frames = Math.Max(2, ms / 16);
            for (int f = 1; f <= frames; f++)
            {
                double due = f * (double)ms / frames;
                while (sw.Elapsed.TotalMilliseconds < due) { Application.DoEvents(); Thread.Sleep(1); }
                double t = Ease(f / (double)frames);
                System.Windows.Forms.Cursor.Position = new Point((int)Math.Round(from.X + (to.X - from.X) * t), (int)Math.Round(from.Y + (to.Y - from.Y) * t));
            }
            AdWait(80);
            Reclame.MouseUp();
            AdWait(250);
        }

        void AdBarsPrep()
        {
            // Groot en helemaal lang past staand niet op 1080 pixels hoog: dan ingekort (de rest zit achter de drie puntjes)
            if (toolbar != null && adBarHome == Point.Empty) adBarHome = toolbar.ButtonCenterForTest("logo");
            Cfg.ShortenAt = 16; ApplySettings(); AdWait(300);
        }

        void AdBars()
        {
            Rectangle sb = Screen.PrimaryScreen.Bounds;
            if (toolbar != null) adBarHome = toolbar.ButtonCenterForTest("logo");
            AdWait(700);
            AdDragLogo(new Point(sb.X + 14, sb.Y + sb.Height / 2 - 120), 900);   // links: staand
            Console.WriteLine("Reclame: links staand " + Cfg.Vertical + ", balk " + (toolbar != null ? toolbar.Bounds.ToString() : ""));
            AdWait(1000);
            AdBackToTop(900);                                                     // terug bovenaan: liggend
            AdWait(700);
            AdDragLogo(new Point(sb.Right - 14, sb.Y + sb.Height / 2 - 120), 900); // rechts: staand
            Console.WriteLine("Reclame: rechts staand " + Cfg.Vertical);
            AdWait(1000);
            AdBackToTop(900);
            AdWait(800);
            Console.WriteLine("Reclame: balk staand " + Cfg.Vertical + ", plek " + (toolbar != null ? toolbar.Bounds.ToString() : ""));
        }

        // tegen de bovenrand slepen (dan wordt hij liggend), en daarna precies terug op zijn gewone plek
        void AdBackToTop(int ms)
        {
            if (adBarHome == Point.Empty) return;
            Rectangle sb = Screen.PrimaryScreen.Bounds;
            AdDragLogo(new Point(adBarHome.X, sb.Y + 4), ms);
            AdDragLogo(adBarHome, 200);
        }

        void AdThemesPrep()
        {
            // de hele balk zo breed als het scherm, midden boven de kleuren van de achtergrond, zonder muis in beeld
            AdCloseUp("", 1.75f, Screen.PrimaryScreen.Bounds.Height / 2 - 60);
            Rectangle sb = Screen.PrimaryScreen.Bounds;
            System.Windows.Forms.Cursor.Position = new Point(sb.Right - 1, sb.Bottom - 1);
        }

        void AdThemes()
        {
            AdWait(500);
            // gekozen knop in de accentkleur (een echte keuze), dan zie je elk thema aan zijn kleur
            Cfg.ActiveStyle = 1; SetTool(Tool.Pen); ApplySettings(); AdWait(400);
            foreach (int th in new int[] { 3, 5, 2, 6, 7, 1, 8, 4, 0 }) { Cfg.ThemeIndex = th; ApplySettings(); AdWait(560); }
            foreach (int g in new int[] { 1, 2, 3, 0 }) { Cfg.GlassMode = g; ApplySettings(); AdWait(700); }
            foreach (int n in new int[] { 12, 8, 5, 8, 12, 0 }) { Cfg.ShortenAt = n; ApplySettings(); AdWait(420); }
            AdWait(500);
        }

        // opnemen zoals echt: de knop, Dit scherm, Start, aftellen, tekenen terwijl de opname loopt, stoppen, bewaard
        void AdRecordPrep()
        {
            SetColor(2); SetTool(Tool.Pen); SetWidth(13); RecordFrame.ThickForTest = 5;
            AdPrep("muis|pen,markeer|vormen,tekst,gum|kleur|opnemen");
        }
        void AdRecord()
        {
            AdPick("opnemen", null);
            AdWait(500);
            W.ScaleForTest = 2f;
            BeginRecording(0);
            AdWait(500);
            RecordShade sh = recordShade;
            if (sh != null)
            {
                Point st = sh.StartButtonForTest;
                if (st != Point.Empty) { AdGlide(new PointF(st.X - vs.X, st.Y - vs.Y), 600); AdWait(250); }
                sh.PickForTest();
            }
            AdWait(3500);   // aftellen 3, 2, 1
            AdPick("pen", ToolCursor.Circle(PenWidth, CurrentColor));
            List<PointF> lus = AdLoop(916, 389, 200, 82);
            AdGlide(lus[0], 450);
            AdDraw(lus, 900);
            AdWait(700);
            Point knop = toolbar.ButtonCenterForTest("opnemen");
            AdGlide(new PointF(knop.X - vs.X, knop.Y - vs.Y), 700); AdWait(200);
            toolbar.OpenForTest("opnemen");
            if (Recording) StopRecording(true);
            // de opname van de filmpjes legt de tekening weer zelf over elk beeld
            if (adRec != null && W.ExcludeFromCapture(Handle, true)) { inkExcluded = true; inkHwnd = Handle; recorderForInk = adRec; }
            AdWait(2200);
            Console.WriteLine("Reclame: opname in de app " + (recordDone != null && recordDone.Visible ? "bewaard" : "geen kaartje"));
            if (recordDone != null && !recordDone.IsDisposed) recordDone.Hide();
            RecordFrame.ThickForTest = 1;
        }

        // ---------- losse, scherpe beelden van de echte werkbalk (voor de grote plaat bovenaan en "Make it yours")
        void AdStills()
        {
            AdSlide("0-wallpaper");
            SetTool(Tool.Pen);
            // de timer (eerst, in de huisstijl)
            try
            {
                Cfg.TimerZoom = 1.6f;
                if (!TimerVisible) ToggleTimer();
                if (lesTimer != null)
                {
                    lesTimer.StartForMarketing(5 * 60); AdWait(1300);
                    using (Bitmap b = lesTimer.RenderBitmap()) b.Save(Path.Combine(adOut, "still-timer.png"), ImageFormat.Png);
                    lesTimer.StopForMarketing(); lesTimer.Hide();
                }
                Cfg.TimerZoom = 1f;
            }
            catch (Exception ex) { Console.WriteLine("Reclame timer-beeld: " + ex.Message); }
            // de gewone balk, liggend en staand (staand ingekort, zoals in het filmpje)
            AdStill("still-bar-horizontal", 0, false, "", 0, 0, 2f);
            AdStill("still-bar-vertical", 0, true, "", 14, 0, 2f);
            AdStill("still-bar-horizontal-short", 0, false, "", 14, 0, 2f);
            // voorbeelden: elk een eigen thema, lengte, stand en knoppen (alles echte instellingen)
            AdStill("still-maths", 5, true, "muis|pen,markeer,vormen,tekst,gum|kleur,stempel|bord,timer|undo,wis", 0, 1, 2f);
            AdStill("still-sales", 7, false, "muis,selecteer|pen,markeer,laser|vormen,tekst|kleur,focus,loep|undo,opnemen|opslaan,instellingen", 0, 1, 2f);
            AdStill("still-language", 6, false, "pen,markeer|tekst,gum|kleur,stempel|bord,timer|weg", 0, 1, 2f);
            AdStill("still-presenter", 8, false, "laser,focus,loep|undo|weg", 0, 1, 2f);
            AdStill("still-coach", 3, true, "laser,focus,loep|kleur|undo,timer|weg", 0, 1, 2f);
            // met glas: dat kun je alleen zien op het scherm zelf (het glas laat zien wat erachter staat)
            AdGlassStill("still-designer", 0, 1, "pen,vormen,tekst|kleur|undo");
            AdGlassStill("still-streamer", 2, 2, "pen,markeer,gum|kleur|undo,opnemen,foto");
            Cfg.BarLayout = ""; Cfg.ThemeIndex = 0; Cfg.Vertical = false; Cfg.ShortenAt = 0; Cfg.ActiveStyle = 0; Cfg.GlassMode = 0; Cfg.BarZoom = 1f;
            ApplySettings();
        }

        // ---------- stilstaande beelden voor het eerste scherm van de website: vormen, het groene ruitjesbord, en de staande balk
        void AdScenes()
        {
            AdBarReset();
            // het groene bord met ruitjes: een balk op twee steunpunten (12 kN in het midden, dus 6 kN per kant)
            AdSharpSlide("g-lesson");   // zet ook de maten van het scherm goed
            Cfg.BoardBg = 2; Cfg.BoardZoom = 1.5f; Cfg.TextSize = 56;
            SetBoard(Board.Black); AdWait(300);
            SetColor(10); AdCell(Tool.Rect, 11, 10, 29, 11);
            foreach (float x in new float[] { 11, 29 })
            {
                AdCell(Tool.Line, x, 11, x - 1, 12.5f); AdCell(Tool.Line, x - 1, 12.5f, x + 1, 12.5f); AdCell(Tool.Line, x + 1, 12.5f, x, 11);
            }
            AdCell(Tool.Arrow, 20, 16, 11, 16); AdCell(Tool.Arrow, 20, 16, 29, 16);
            SetColor(4); AdCell(Tool.Arrow, 20, 6.3f, 20, 9.8f);
            SetColor(11); AdCell(Tool.Arrow, 11, 15.4f, 11, 12.9f); AdCell(Tool.Arrow, 29, 15.4f, 29, 12.9f);
            SetColor(4); AdCellText(20.6f, 6.6f, "12 kN");
            SetColor(11); AdCellText(12, 13.4f, "6 kN"); AdCellText(25, 13.4f, "6 kN");
            SetColor(10); AdCellText(19.1f, 14.2f, "4 m");
            TypingKey(new KeyEventArgs(Keys.Escape));
            AdScene("scene-board");
            ClearNow(); SetBoard(Board.None); Cfg.BoardZoom = 1f; Cfg.TextSize = 40; SetColor(2);

            // de staande balk met alleen de knoppen van het eerste scherm, met steeds een ander gereedschap gekozen
            AdSlide("0-wallpaper");
            const string side = "pen,markeer,vormen|opnemen,pixel,bord|loep,focus,timer|kleur";
            Tool[] tools = { Tool.Pen, Tool.Marker, Tool.Rect, Tool.Pixel, Tool.Loupe, Tool.Focus };
            string[] names = { "pen", "highlighter", "shapes", "pixelate", "magnifier", "spotlight" };
            for (int i = 0; i < tools.Length; i++) { SetTool(tools[i]); AdStill("side-" + names[i], 0, true, side, 0, 0, 3f); }
            SetTool(Tool.Mouse); SetBoard(Board.Black); AdStill("side-board", 0, true, side, 0, 0, 3f); SetBoard(Board.None); SetTool(Tool.Mouse);
            if (!TimerVisible) ToggleTimer();
            AdStill("side-timer", 0, true, side, 0, 0, 3f);
            if (TimerVisible) lesTimer.Hide();
            toolbar.ShowRecordingForTest = true; AdStill("side-record", 0, true, side, 0, 0, 3f); toolbar.ShowRecordingForTest = false;
            // de grote balk bovenaan: met alle knoppen die eronder worden uitgelegd
            SetTool(Tool.Pen);
            AdStill("still-bar-hero", 0, false, "muis|pen,markeer,laser|vormen,tekst,gum,kleur|focus,loep,pixel|bord,timer,opnemen|undo|instellingen", 0, 0, 4f);
            SetTool(Tool.Mouse);
            Cfg.BarLayout = ""; Cfg.Vertical = false; ApplySettings();
        }

        // ---------- de voorbeelden van het eerste scherm, groot getekend: op de website worden ze kleiner, dus haarscherp
        void AdSharp()
        {
            AdBarReset();
            toolbar.Hide();
            // de pen, op de computer (hele grafiek) en op de telefoon (dichtbij)
            AdSharpSlide("g-chart");
            SetColor(2); SetTool(Tool.Pen); SetWidth(10);
            AdDraw(AdLoop(916, 294, 198, 80), 500);
            AdDraw(AdCurve(new PointF(985, 392), new PointF(1040, 640), new PointF(1395, 655), 40), 350);
            AdDraw(AdPath(1348, 608, 1396, 655, 1346, 698), 200);
            AdScene("hi-pen");
            AdSharpSlide("g-growth");
            SetTool(Tool.Pen); SetWidth(22);
            AdDraw(AdLoop(642, 565, 500, 195), 500);
            AdDraw(AdCurve(new PointF(1700, 290), new PointF(1590, 565), new PointF(1205, 565), 36), 350);
            AdDraw(AdPath(1290, 490, 1203, 565, 1294, 640), 200);
            AdScene("hi-pen-close");
            // de markeerstift: een hele zin
            AdSharpSlide("g-sentence");
            SetColor(4); SetTool(Tool.Marker); SetWidth(50);
            AdDraw(AdLine(165, 668, 1615, 668, 0), 500);
            AdScene("hi-highlighter");
            // vormen: rechthoek, pijl en cirkel samen op een dia, elk in een andere kleur
            AdSharpSlide("g-shapes");
            SetColor(1); SetTool(Tool.Rect); SetWidth(16);
            AdDraw(AdLine(140, 420, 780, 680, 0), 250);
            SetColor(2); SetTool(Tool.Arrow); SetWidth(16);
            AdDraw(AdLine(830, 550, 1165, 550, 0), 250);
            SetColor(5); SetTool(Tool.Ellipse); SetWidth(16);
            AdDraw(AdLine(1215, 370, 1765, 730, 0), 250);
            AdScene("hi-shapes");
            // verpixelen: het kaartnummer (een verzonnen gast en nummer)
            AdSharpSlide("g-booking");
            Cfg.PixelStyle = 0; SetTool(Tool.Pixel);
            AdDraw(AdLine(140, 645, 1340, 845, 0), 400);
            AdScene("hi-pixelate");
            // het spotlicht op een zin
            AdSharpSlide("g-reading");
            Cfg.FocusShape = 1; Cfg.FocusRadius = 450; SetTool(Tool.Focus);
            PointF mid = AdPt(960, 540);
            System.Windows.Forms.Cursor.Position = AdScreen(mid); SimMove(Mouse(MouseButtons.None, mid)); AdWait(900);
            AdShot("hi-spotlight");
            SetTool(Tool.Mouse); Cfg.FocusShape = 0; Cfg.FocusRadius = 160;
            // het vergrootglas op kleine letters: een foto, en ook een kort filmpje (voor als Windows het glas niet op de foto zet)
            AdSharpSlide("g-smallprint");
            W.ScaleForTest = 2.8f; Loupe.Border = 9; Cfg.LoupeZoom = 2.5f;
            System.Windows.Forms.Cursor.Position = AdScreen(mid);
            SetTool(Tool.Loupe); AdWait(900);
            AdShot("hi-magnifier");
            AdRecStart(); AdWait(700); AdRecStop("hi-magnifier-clip");
            SetTool(Tool.Mouse); W.ScaleForTest = 0; Loupe.Border = 3;
            // een stuk opnemen: het rode kader en de opnamebalk, met een echte opname erachter
            AdSharpSlide("g-lesson");
            string tmp = Path.Combine(Path.GetTempPath(), "nexuspen-reclame-balk.mp4");
            ScreenRecorder rec = new ScreenRecorder(Screen.PrimaryScreen.Bounds, tmp, 720, -1, 30);
            RecordFrame.ThickForTest = 6;
            rec.Start();
            PointF ra = AdPt(76, 176), rb = AdPt(1844, 904);
            ShowRecordFrame(Rectangle.FromLTRB((int)ra.X, (int)ra.Y, (int)rb.X, (int)rb.Y));
            RecordPill pill = new RecordPill(this, rec);
            pill.S = 5; pill.Rebuild();
            pill.Location = new Point(Screen.PrimaryScreen.Bounds.X + (Screen.PrimaryScreen.Bounds.Width - pill.Width) / 2, Screen.PrimaryScreen.Bounds.Y + 590);
            pill.Owner = this; pill.Show();
            System.Windows.Forms.Cursor.Position = AdScreen(AdPt(1880, 1040));
            AdWait(7300);
            while (DateTime.Now.Millisecond > 150) AdWait(10);   // het rode stipje knippert: wachten tot het aan is
            pill.Invalidate(); AdWait(120);
            AdShot("hi-record");
            pill.Close(); CloseRecordFrame(); rec.Stop();
            try { File.Delete(tmp); } catch { }
            ClearNow();
            // de timer en de losse knoppen, groot
            Cfg.TimerZoom = 4f;
            if (!TimerVisible) ToggleTimer();
            lesTimer.StartForMarketing(5 * 60); AdWait(1300);
            using (Bitmap b = lesTimer.RenderBitmap()) { b.Save(Path.Combine(adOut, "hi-timer.png"), ImageFormat.Png); Console.WriteLine("Reclame timer groot: " + b.Size); }
            lesTimer.StopForMarketing(); lesTimer.Hide(); Cfg.TimerZoom = 1f;
            SetTool(Tool.Mouse);
            AdStill("hi-buttons", 0, false, "pen,markeer,vormen,opnemen,pixel,bord,loep,focus,timer", 0, 0, 6f);
            SetTool(Tool.Pen);
            AdStill("hi-buttons-pen", 0, false, "pen,markeer,vormen,opnemen,pixel,bord,loep,focus,timer", 0, 0, 6f);
            SetTool(Tool.Mouse); Cfg.BarLayout = ""; ApplySettings();
        }
        void AdSharpSlide(string name) { SetTool(Tool.Mouse); SetBoard(Board.None); ClearNow(); AdSlide(name); }
        List<PointF> AdPath(float x1, float y1, float x2, float y2, float x3, float y3) { return new List<PointF> { AdPt(x1, y1), AdPt((x1 + x2) / 2, (y1 + y2) / 2), AdPt(x2, y2), AdPt((x2 + x3) / 2, (y2 + y3) / 2), AdPt(x3, y3) }; }
        // een vlotte cirkel met de hand: iets schuin en aan het eind net over het begin heen
        List<PointF> AdLoop(float cx, float cy, float rx, float ry)
        {
            List<PointF> l = new List<PointF>();
            int n = Math.Max(48, (int)((rx + ry) * 3.4f / 18));
            for (int i = 0; i <= n; i++)
            {
                double u = i / (double)n, t = -2.2 + u * (Math.PI * 2 + 0.45), k = 0.97 + 0.07 * u;
                double x = rx * k * Math.Cos(t), y = ry * k * Math.Sin(t);
                l.Add(AdPt((float)(cx + x), (float)(cy + y - x * 0.03)));
            }
            return l;
        }

        // tekenen op de lijnen van het ruitjesbord (een vakje is 48 pixels bij BoardZoom 1,5)
        void AdCell(Tool t, float x1, float y1, float x2, float y2)
        {
            SetTool(t); SetWidth(7);
            AdDraw(new List<PointF> { AdPt(x1 * 48, y1 * 48), AdPt((x1 + x2) * 24, (y1 + y2) * 24), AdPt(x2 * 48, y2 * 48) }, 120);
        }
        void AdCellText(float x, float y, string text) { SetTool(Tool.Text); AdTap(x * 48, y * 48); AdType(text, 20); }

        void AdScene(string name)
        {
            System.Windows.Forms.Cursor.Position = AdScreen(AdPt(1880, 1040)); AdWait(500);
            AdShot(name);
            Console.WriteLine("Reclame beeld " + name + " gemaakt");
        }

        void AdStill(string name, int theme, bool vertical, string layout, int shorten, int activeStyle, float scale)
        {
            try
            {
                Cfg.ThemeIndex = theme; Cfg.Vertical = vertical; Cfg.BarLayout = layout; Cfg.ShortenAt = shorten; Cfg.ActiveStyle = activeStyle; Cfg.GlassMode = 0;
                ApplySettings(); AdWait(250);
                using (Bitmap b = toolbar.RenderAtForTest(scale)) b.Save(Path.Combine(adOut, name + ".png"), ImageFormat.Png);
                Console.WriteLine("Reclame beeld " + name + " gemaakt");
            }
            catch (Exception ex) { Console.WriteLine("Reclame beeld " + name + ": " + ex.Message); }
        }

        void AdGlassStill(string name, int theme, int glass, string layout)
        {
            try
            {
                Cfg.ThemeIndex = theme; Cfg.Vertical = false; Cfg.BarLayout = layout; Cfg.ShortenAt = 0; Cfg.ActiveStyle = 1; Cfg.GlassMode = glass; Cfg.GlassStrength = 2;
                Cfg.BarZoom = 2f;
                ApplySettings(); AdWait(300);
                Rectangle sb = Screen.PrimaryScreen.Bounds;
                // midden boven de kleuren van de achtergrond, en even wachten tot het glas klaar is
                toolbar.Location = new Point(sb.X + (int)(sb.Width * 0.30), sb.Y + (int)(sb.Height * 0.42));
                AdWait(900);
                Rectangle r = toolbar.Bounds;
                using (Bitmap b = new Bitmap(r.Width, r.Height))
                {
                    using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(r.Location, Point.Empty, r.Size);
                    b.Save(Path.Combine(adOut, name + ".png"), ImageFormat.Png);
                }
                // en dezelfde plek van de achtergrond zonder balk, zodat de hoekjes straks precies kloppen
                toolbar.Visible = false; AdWait(300);
                using (Bitmap b = new Bitmap(r.Width, r.Height))
                {
                    using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(r.Location, Point.Empty, r.Size);
                    b.Save(Path.Combine(adOut, name + "-bg.png"), ImageFormat.Png);
                }
                toolbar.Visible = true; AdWait(200);
                Cfg.BarZoom = 1f;
                Console.WriteLine("Reclame beeld " + name + " gemaakt (" + r.Size + ")");
            }
            catch (Exception ex) { Console.WriteLine("Reclame beeld " + name + ": " + ex.Message); }
        }
    }
}
