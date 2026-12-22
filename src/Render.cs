using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace NexusPen
{
    // ------------------------------------------------------------------ Lettertypes: Windows-fonts plus Andika en Nunito die in NexusPen zelf zitten
    static class Fonts
    {
        static readonly PrivateFontCollection own = new PrivateFontCollection();
        static readonly Dictionary<string, FontFamily> cache = new Dictionary<string, FontFamily>(StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<string> missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static bool loaded;

        [DllImport("gdi32.dll")] static extern IntPtr AddFontMemResourceEx(IntPtr pbFont, uint cbFont, IntPtr pdv, ref uint pcFonts);

        // Ingebouwde lettertypes laden (geheugen blijft bewust bestaan zolang NexusPen draait)
        public static void Load()
        {
            if (loaded) return;
            loaded = true;
            try
            {
                System.Reflection.Assembly asm = typeof(Fonts).Assembly;
                foreach (string res in asm.GetManifestResourceNames())
                {
                    if (!res.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase)) continue;
                    byte[] data = null;
                    int before = own.Families.Length;
                    try
                    {
                        using (Stream st = asm.GetManifestResourceStream(res))
                        using (MemoryStream ms = new MemoryStream())
                        {
                            st.CopyTo(ms);
                            data = ms.ToArray();
                            IntPtr mem = Marshal.AllocCoTaskMem(data.Length);
                            Marshal.Copy(data, 0, mem, data.Length);
                            own.AddMemoryFont(mem, data.Length);
                            try { uint n = 0; AddFontMemResourceEx(mem, (uint)data.Length, IntPtr.Zero, ref n); } catch { }
                        }
                    }
                    catch (Exception ex) { Log.Error("Lettertype " + res + " uit het geheugen laden", ex); }
                    // Lukt het niet uit het geheugen, dan via een tijdelijk bestand (Windows is daar soms soepeler)
                    if (data != null && own.Families.Length == before && !res.Contains("-Bold"))
                    {
                        try
                        {
                            string dir = Path.Combine(Path.GetTempPath(), "NexusPen-lettertypes");
                            Directory.CreateDirectory(dir);
                            string file = Path.Combine(dir, Path.GetFileName(res));
                            if (!File.Exists(file) || new FileInfo(file).Length != data.Length) File.WriteAllBytes(file, data);
                            own.AddFontFile(file);
                        }
                        catch (Exception ex) { Log.Error("Lettertype " + res + " uit een bestand laden", ex); }
                    }
                }
                foreach (FontFamily f in own.Families) cache[f.Name] = f;
            }
            catch (Exception ex) { Log.Error("Ingebouwde lettertypes laden", ex); }
        }

        // Ingebouwde lettertypes zonder vette versie. Windows maakt die anders zelf na en dan klopt de letter niet meer.
        static readonly string[] RegularOnly = { "Patrick Hand" };

        // Voor de zelftest: welke lettertypes zijn er echt geladen?
        public static List<string> Report()
        {
            Load();
            List<string> r = new List<string>();
            foreach (string res in typeof(Fonts).Assembly.GetManifestResourceNames()) if (res.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase)) r.Add("bron: " + res);
            foreach (FontFamily f in own.Families) r.Add("geladen: " + f.Name + "  vet=" + f.IsStyleAvailable(FontStyle.Bold) + " gewoon=" + f.IsStyleAvailable(FontStyle.Regular));
            foreach (string n in new string[] { "Andika", "Atkinson Hyperlegible", "Lexend", "Nunito", "Patrick Hand" })
            {
                FontFamily f = Family(n);
                r.Add("zoek " + n + " -> " + f.Name);
            }
            return r;
        }

        public static bool HasBold(FontFamily f)
        {
            if (Array.IndexOf(RegularOnly, f.Name) >= 0) return false;
            try { return f.IsStyleAvailable(FontStyle.Bold); } catch { return false; }
        }

        public static bool Has(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return Family(name, false) != null;
        }

        static FontFamily Family(string name, bool fallback)
        {
            Load();
            FontFamily f;
            if (!string.IsNullOrEmpty(name))
            {
                if (cache.TryGetValue(name, out f)) return f;
                if (!missing.Contains(name))
                {
                    try
                    {
                        f = new FontFamily(name);
                        if (f.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) { cache[name] = f; return f; }
                        f.Dispose();
                    }
                    catch { }
                    missing.Add(name);
                }
            }
            if (!fallback) return null;
            if (name != "Segoe UI" && Has("Segoe UI")) return Family("Segoe UI", true);
            return FontFamily.GenericSansSerif;
        }

        // Nooit weggooien: deze families worden gedeeld
        public static FontFamily Family(string name) { return Family(name, true); }

        public static Font Make(string name, float px, FontStyle style)
        {
            FontFamily f = Family(name);
            try
            {
                if ((style & FontStyle.Bold) != 0 && !HasBold(f)) style &= ~FontStyle.Bold;
                if (!f.IsStyleAvailable(style)) style = HasBold(f) ? FontStyle.Bold : FontStyle.Regular;
                return new Font(f, px, style, GraphicsUnit.Pixel);
            }
            catch { return new Font(FontFamily.GenericSansSerif, px, style, GraphicsUnit.Pixel); }
        }
    }

    // ------------------------------------------------------------------ Tekenen van lijnen, vormen, tekst en stempels
    static class Render
    {

        public static float MarkerWidth(float w) { return w * 3 + 8; }
        public static float StampSize(float w) { return 22 + w * 4; }

        // Markeerstift met een platte, schuine punt (zoals een echte): breed als je opzij gaat, dun als je op en neer gaat,
        // met rechte uiteinden. De punt is zo breed als de markeerstift hoog is gedeeld door ongeveer vier.
        public static float MarkerNib(float h) { return Math.Max(3f, h * 0.24f); }

        // De platte punt is een smal, staand ovaaltje: rechte lange kanten, maar zachte ronde eindjes (geen harde hoeken)
        public static Pen MarkerPen(Color c, float h)
        {
            Pen p = new Pen(c, h);
            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
            p.ScaleTransform(MarkerNib(h) / h, 1f);   // de punt: smal in de breedte, vol in de hoogte
            return p;
        }

        static Pen MarkerPenFor(Stroke s, Color c, float h) { return (s.Style & Stroke.FlatMarker) != 0 ? MarkerPen(c, h) : MakePen(c, h); }

        public static Pen MakePen(Color c, float w)
        {
            Pen p = new Pen(c, w);
            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
            return p;
        }

        public static bool IsInstalled(string name) { return Fonts.Has(name); }

        public static string FontOrDefault(string name) { return Fonts.Has(name) ? name : "Segoe UI"; }

        public static Font MakeFont(float px) { return MakeFont(px, null); }
        public static Font MakeFont(float px, string name) { return Fonts.Make(name, px, FontStyle.Bold); }

        public static RectangleF Norm(PointF a, PointF b)
        {
            return new RectangleF(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(1, Math.Abs(a.X - b.X)), Math.Max(1, Math.Abs(a.Y - b.Y)));
        }

        public static void Setup(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        }

        // Markeerstift: zelfde vloeiende lijn, maar met de platte punt
        static void FreeMarker(Graphics g, List<PointF> pts, Color c, float h)
        {
            if (pts.Count == 0) return;
            float nw = MarkerNib(h);
            if (pts.Count == 1) { using (SolidBrush b = new SolidBrush(c)) g.FillEllipse(b, pts[0].X - nw / 2, pts[0].Y - h / 2, nw, h); return; }
            using (Pen p = MarkerPen(c, h))
            using (GraphicsPath gp = CurvePath(pts, 0, pts.Count - 2))
                g.DrawPath(p, gp);
        }

        static void Free(Graphics g, List<PointF> pts, Color c, float w)
        {
            if (pts.Count == 0) return;
            if (pts.Count == 1)
            {
                using (SolidBrush b = new SolidBrush(c)) g.FillEllipse(b, pts[0].X - w / 2, pts[0].Y - w / 2, w, w);
                return;
            }
            using (Pen p = MakePen(c, w))
            using (GraphicsPath gp = CurvePath(pts, 0, pts.Count - 2))
                g.DrawPath(p, gp);
        }

        // ---- vloeiende lijn door de punten (zoals DrawCurve met spanning 0,5), maar per stukje uit te rekenen.
        // Daardoor kunnen we tijdens het schrijven alleen het nieuwste stukje tekenen, precies gelijk aan de hele lijn.
        public const float CurveK = 0.15f;

        // Stuurpunten van stukje i (van punt i naar punt i+1)
        public static void Segment(List<PointF> p, int i, out PointF c1, out PointF c2)
        {
            int n = p.Count;
            PointF a = p[i], b = p[i + 1];
            PointF prev = i > 0 ? p[i - 1] : a, next = i + 2 < n ? p[i + 2] : b;
            if (n == 2) { c1 = a; c2 = b; return; }
            float k = CurveK;
            if (i == 0) c1 = new PointF(a.X + k * (b.X - a.X), a.Y + k * (b.Y - a.Y));
            else c1 = new PointF(a.X + k * (b.X - prev.X), a.Y + k * (b.Y - prev.Y));
            if (i + 2 >= n) c2 = new PointF(b.X + k * (a.X - b.X), b.Y + k * (a.Y - b.Y));
            else c2 = new PointF(b.X - k * (next.X - a.X), b.Y - k * (next.Y - a.Y));
        }

        // Omtrek van stukje i, inclusief de stuurpunten (de bocht blijft daar altijd binnen)
        public static RectangleF SegmentBox(List<PointF> p, int i)
        {
            PointF c1, c2;
            Segment(p, i, out c1, out c2);
            PointF a = p[i], b = p[i + 1];
            float x0 = Math.Min(Math.Min(a.X, b.X), Math.Min(c1.X, c2.X)), x1 = Math.Max(Math.Max(a.X, b.X), Math.Max(c1.X, c2.X));
            float y0 = Math.Min(Math.Min(a.Y, b.Y), Math.Min(c1.Y, c2.Y)), y1 = Math.Max(Math.Max(a.Y, b.Y), Math.Max(c1.Y, c2.Y));
            return RectangleF.FromLTRB(x0, y0, x1, y1);
        }

        // Pad met de stukjes van 'from' tot en met 'to' als een doorlopende lijn
        public static GraphicsPath CurvePath(List<PointF> p, int from, int to)
        {
            GraphicsPath gp = new GraphicsPath();
            if (p.Count < 2 || to < from) return gp;
            PointF[] pts = new PointF[(to - from + 1) * 3 + 1];
            pts[0] = p[from];
            int k = 1;
            for (int i = from; i <= to; i++)
            {
                PointF c1, c2;
                Segment(p, i, out c1, out c2);
                pts[k++] = c1; pts[k++] = c2; pts[k++] = p[i + 1];
            }
            gp.AddBeziers(pts);
            gp.FillMode = FillMode.Winding;   // een lijn die zichzelf kruist blijft overal dicht
            return gp;
        }

        // Alleen de stukjes die het gebied raken (voor natte inkt). Aaneengesloten stukjes blijven een lijn.
        static GraphicsPath PartialPath(List<PointF> p, RectangleF area, float pad)
        {
            GraphicsPath gp = new GraphicsPath(FillMode.Winding);
            RectangleF a = RectangleF.Inflate(area, pad, pad);
            int runStart = -1;
            for (int i = 0; i <= p.Count - 2; i++)
            {
                bool hit = SegmentBox(p, i).IntersectsWith(a) || PointIn(p[i], a) || PointIn(p[i + 1], a);
                if (hit) { if (runStart < 0) runStart = i; continue; }
                if (runStart >= 0) { AddRun(gp, p, runStart, i - 1); runStart = -1; }
            }
            if (runStart >= 0) AddRun(gp, p, runStart, p.Count - 2);
            return gp;
        }

        static bool PointIn(PointF q, RectangleF r) { return q.X >= r.Left && q.X <= r.Right && q.Y >= r.Top && q.Y <= r.Bottom; }

        static void AddRun(GraphicsPath gp, List<PointF> p, int from, int to)
        {
            using (GraphicsPath run = CurvePath(p, from, to)) { gp.StartFigure(); gp.AddPath(run, false); }
        }

        // Natte inkt: teken van een lijn die je nog aan het schrijven bent alleen wat in 'area' valt.
        // Het resultaat in 'area' is pixel voor pixel gelijk aan de hele lijn tekenen.
        public static void DrawWet(Graphics g, Stroke s, Rectangle area)
        {
            if (s.Tool == Tool.Pen && IsVarWidth(s)) { DrawVar(g, s, s.Color, area); return; }   // alleen de stukken die hier vallen
            if (s.Pts.Count < 2 || (s.Tool != Tool.Pen && s.Tool != Tool.Marker && s.Tool != Tool.Laser)) { Draw(g, s, 1f); return; }
            float ow = OutlineWidth(s);
            float widest = (s.Tool == Tool.Marker ? MarkerWidth(s.Width) : s.Tool == Tool.Laser ? LaserWidest(s.Width) : PenWidest(s)) + 2 * ow;
            // stukjes ruim meenemen: het begin en eind van een stuk liggen dan altijd buiten 'area',
            // zodat binnen 'area' de lijn precies zo getekend wordt als de hele lijn
            using (GraphicsPath gp = PartialPath(s.Pts, area, widest + 8))
            {
                if (gp.PointCount == 0) return;
                switch (s.Tool)
                {
                    case Tool.Pen:
                        // met rand: eerst de rand van alle stukjes, dan de lijn (net als bij de hele lijn)
                        if (ow > 0) using (Pen p = MakePen(OutlineColorOf(s), s.Width + 2 * ow)) g.DrawPath(p, gp);
                        if ((s.Style & Stroke.Chalk) != 0) ChalkPath(g, gp, s.Color, s.Width);
                        else using (Pen p = MakePen(s.Color, s.Width)) g.DrawPath(p, gp);
                        break;
                    case Tool.Marker: using (Pen p = MarkerPenFor(s, Color.FromArgb(110, s.Color), MarkerWidth(s.Width))) g.DrawPath(p, gp); break;
                    case Tool.Laser:
                        foreach (KeyValuePair<Color, float> pass in LaserPasses(s.Color, s.Width, 1f))
                            using (Pen p = MakePen(pass.Key, pass.Value)) g.DrawPath(p, gp);
                        break;
                }
            }
        }

        // ---- laser als een neonlicht: brede zachte gloed, felle kleur en een wit-hete kern
        public static float LaserWidest(float w) { return w * 4 + 14; }

        public static Color Neon(Color c)
        {
            // feller en verzadigder: de helderste versie van dezelfde kleur
            int max = Math.Max(c.R, Math.Max(c.G, c.B)), min = Math.Min(c.R, Math.Min(c.G, c.B));
            if (max < 40) return Color.FromArgb(255, 255, 40, 70);   // zwart wordt neonrood
            if (max - min < 25) return Color.FromArgb(255, 235, 245, 255);   // grijs en wit: koel wit licht
            float k = 255f / max;
            return Color.FromArgb(255, Math.Min(255, (int)(c.R * k)), Math.Min(255, (int)(c.G * k)), Math.Min(255, (int)(c.B * k)));
        }

        static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb(255, (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        public static List<KeyValuePair<Color, float>> LaserPasses(Color color, float w, float fade)
        {
            Color n = Neon(color);
            Func<int, Color, Color> A = delegate(int a, Color c) { return Color.FromArgb(Math.Max(0, Math.Min(255, (int)(a * fade))), c); };
            List<KeyValuePair<Color, float>> l = new List<KeyValuePair<Color, float>>();
            // zachte gloed in veel kleine stapjes (van breed en heel licht naar smal), dan zie je geen ringen of vakjes
            const int steps = 9;
            float glowOut = LaserWidest(w), glowIn = w + 3;
            for (int i = 0; i < steps; i++)
            {
                float f = (float)i / (steps - 1);
                l.Add(new KeyValuePair<Color, float>(A(8 + (int)(10 * f), n), glowOut + (glowIn - glowOut) * f));
            }
            // de felle lijn zelf, en een wit-hete kern
            l.Add(new KeyValuePair<Color, float>(A(255, n), w + 1.5f));
            l.Add(new KeyValuePair<Color, float>(A(235, Mix(n, Color.White, 0.75f)), Math.Max(1.2f, w * 0.45f)));
            return l;
        }

        static Pen ChalkPen(Color c, float w)
        {
            Pen p = new Pen(ChalkBrush(c), w);
            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
            return p;
        }

        // Hoe breed een lijn op het scherm komt (krijt heeft een stoffig randje)
        public static float PenWidest(Stroke s)
        {
            if (s.Tool == Tool.Pen && IsVarWidth(s)) return s.Width * ((s.Style & Stroke.Callig) != 0 ? CalligK : 1f) * (HasPress(s) ? 1.5f : 1f) + 1;
            return (s.Style & Stroke.Chalk) != 0 ? s.Width * 1.35f + 1.5f : s.Width;
        }

        // ---- Lijnen met wisselende dikte: kalligrafiepen (dik of dun, net als een schuine penpunt) en drukgevoeligheid
        const float CalligK = 1.8f;          // penpunt van de kalligrafiepen: zo veel keer de gekozen dikte
        static readonly float NibX = 0.7071f, NibY = -0.7071f;   // de penpunt staat schuin (45 graden), zoals bij een echte kalligrafiepen
        public static bool HasPress(Stroke s) { return s.Press != null && s.Press.Count == s.Pts.Count; }
        public static bool IsVarWidth(Stroke s) { return (s.Style & Stroke.Callig) != 0 || HasPress(s); }

        static float WidthAt(Stroke s, int i)
        {
            float w = s.Width;
            if (HasPress(s)) w *= 0.3f + 1.2f * Math.Max(0, Math.Min(1, s.Press[i]));   // licht drukken = dun, stevig drukken = dik
            if ((s.Style & Stroke.Callig) != 0) w *= CalligK;
            return Math.Max(1f, w);
        }

        static PointF CatmullRom(PointF a, PointF b, PointF c, PointF d, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return new PointF(0.5f * (2 * b.X + (-a.X + c.X) * t + (2 * a.X - 5 * b.X + 4 * c.X - d.X) * t2 + (-a.X + 3 * b.X - 3 * c.X + d.X) * t3),
                              0.5f * (2 * b.Y + (-a.Y + c.Y) * t + (2 * a.Y - 5 * b.Y + 4 * c.Y - d.Y) * t2 + (-a.Y + 3 * b.Y - 3 * c.Y + d.Y) * t3));
        }

        // De vorm van de hele lijn (of alleen de stukken die 'area' raken: binnen 'area' precies hetzelfde).
        // Alles is opgebouwd uit vlakjes die dezelfde kant op draaien (ook de ronde verbindingen, die maken we zelf):
        // zo vullen overlappende stukjes elkaar aan en heffen ze elkaar nooit op, op elke computer hetzelfde.
        static GraphicsPath VarPath(Stroke s, RectangleF area)
        {
            GraphicsPath gp = new GraphicsPath(FillMode.Winding);
            List<PointF> pts = s.Pts;
            int n = pts.Count;
            bool callig = (s.Style & Stroke.Callig) != 0;
            float reach = PenWidest(s) / 2 + 2;
            bool all = area.IsEmpty;
            if (n == 1) { AddPiece(gp, pts[0], pts[0], WidthAt(s, 0), WidthAt(s, 0), callig, true); return gp; }
            for (int i = 0; i < n - 1; i++)
            {
                PointF p0 = pts[i], p1 = pts[i + 1];
                if (!all)
                {
                    RectangleF sb = SegmentBox(pts, i);   // dezelfde box als de natte inkt (de bocht zelf telt mee)
                    sb.Inflate(reach, reach);
                    if (!sb.IntersectsWith(area)) continue;
                }
                PointF pm = i > 0 ? pts[i - 1] : p0, pn = i + 2 < n ? pts[i + 2] : p1;
                float w0 = WidthAt(s, i), w1 = WidthAt(s, i + 1);
                float dx = p1.X - p0.X, dy = p1.Y - p0.Y;
                int k = Math.Max(1, Math.Min(Math.Max(w0, w1) < 3 ? 2 : 4, (int)(Math.Sqrt(dx * dx + dy * dy) / 8)));   // tussenpuntjes: een vloeiende bocht
                PointF prev = p0; float wp = w0;
                for (int j = 1; j <= k; j++)
                {
                    float t = j / (float)k;
                    PointF q = j == k ? p1 : CatmullRom(pm, p0, p1, pn, t);
                    float wq = w0 + (w1 - w0) * t;
                    AddPiece(gp, prev, q, wp, wq, callig, i == 0 && j == 1);
                    prev = q; wp = wq;
                }
            }
            return gp;
        }

        // vlakje met de draairichting die we overal gebruiken (negatieve oppervlakte bij y naar beneden)
        static void AddOriented(GraphicsPath gp, PointF[] poly)
        {
            float area2 = 0;
            for (int i = 0; i < poly.Length; i++) { PointF u = poly[i], v = poly[(i + 1) % poly.Length]; area2 += u.X * v.Y - v.X * u.Y; }
            if (area2 > 0) Array.Reverse(poly);
            gp.AddPolygon(poly);
        }

        static readonly float[] Cos12 = new float[12], Sin12 = new float[12];
        static Render() { for (int i = 0; i < 12; i++) { Cos12[i] = (float)Math.Cos(i * Math.PI / 6); Sin12[i] = (float)Math.Sin(i * Math.PI / 6); } }

        static void AddDot(GraphicsPath gp, PointF c, float w)
        {
            float r = w / 2;
            int step = w < 4 ? 2 : 1;   // klein rondje: 6 hoekjes is genoeg, groter: 12
            PointF[] poly = new PointF[12 / step];
            for (int i = 0, j = 0; i < 12; i += step, j++) poly[j] = new PointF(c.X + Cos12[i] * r, c.Y + Sin12[i] * r);
            AddOriented(gp, poly);
        }

        static void AddPiece(GraphicsPath gp, PointF a, PointF b, float wa, float wb, bool callig, bool first)
        {
            if (callig)
            {
                // schuine penpunt: het stuk dat de punt "veegt", plus een dun lijntje zodat de dunne kant nooit verdwijnt
                float ha = wa / 2, hb = wb / 2;
                AddOriented(gp, new PointF[] { new PointF(a.X + NibX * ha, a.Y + NibY * ha), new PointF(b.X + NibX * hb, b.Y + NibY * hb), new PointF(b.X - NibX * hb, b.Y - NibY * hb), new PointF(a.X - NibX * ha, a.Y - NibY * ha) });
                wa = Math.Max(1f, wa * 0.14f); wb = Math.Max(1f, wb * 0.14f);
            }
            float dx = b.X - a.X, dy = b.Y - a.Y, len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (first) AddDot(gp, a, wa);
            if (len > 0.01f)
            {
                float nx = -dy / len, ny = dx / len;
                AddOriented(gp, new PointF[] { new PointF(a.X + nx * wa / 2, a.Y + ny * wa / 2), new PointF(b.X + nx * wb / 2, b.Y + ny * wb / 2), new PointF(b.X - nx * wb / 2, b.Y - ny * wb / 2), new PointF(a.X - nx * wa / 2, a.Y - ny * wa / 2) });
            }
            AddDot(gp, b, wb);   // ronde overgang naar het volgende stuk
        }

        // De hele vorm onthouden zolang de lijn niet verandert (opnieuw tekenen bij ongedaan maken, selecteren of vervagen gaat dan snel)
        // Hooguit zoveel vormen tegelijk onthouden; de oudste wordt opgeruimd (ook van lijnen die al weg zijn)
        static readonly LinkedList<Stroke> varCached = new LinkedList<Stroke>();
        const int MaxVarCached = 600;   // ruim meer dan er meestal op een pagina staat (anders wordt alles steeds opnieuw opgebouwd)

        static GraphicsPath FullVarPath(Stroke s)
        {
            int n = s.Pts.Count;
            if (s.VCache != null && s.vCount == n && s.vFirst == s.Pts[0] && s.vLast == s.Pts[n - 1] && s.vWidth == s.Width && s.vStyle == s.Style)
            {
                // net gebruikt: achteraan (de lijn die het langst niet gebruikt is, gaat er als eerste uit)
                if (s.vNode != null && s.vNode.List == varCached && s.vNode != varCached.Last) { varCached.Remove(s.vNode); varCached.AddLast(s.vNode); }
                return s.VCache;
            }
            if (s.VCache != null) { s.VCache.Dispose(); s.VCache = null; }
            if (s.vNode != null && s.vNode.List == varCached) varCached.Remove(s.vNode);
            while (varCached.Count >= MaxVarCached)
            {
                Stroke old = varCached.First.Value; varCached.RemoveFirst();
                if (old.VCache != null) { old.VCache.Dispose(); old.VCache = null; }
                old.vNode = null;
            }
            s.vNode = varCached.AddLast(s);
            s.VCache = VarPath(s, RectangleF.Empty);
            s.vCount = n; s.vFirst = s.Pts[0]; s.vLast = s.Pts[n - 1]; s.vWidth = s.Width; s.vStyle = s.Style;
            return s.VCache;
        }

        static void DrawVar(Graphics g, Stroke s, Color c, RectangleF area)
        {
            bool whole = area.IsEmpty;
            GraphicsPath gp = whole ? FullVarPath(s) : VarPath(s, area);
            try
            {
                if (gp.PointCount == 0) return;
                if ((s.Style & Stroke.Chalk) != 0) g.FillPath(ChalkBrush(c), gp);
                else using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, gp);
            }
            finally { if (!whole) gp.Dispose(); }
        }

        // Krijt: eerst een heel zacht stoffig randje (net iets breder), dan de korrelige streep zelf.
        // De korrel ligt vast op het scherm (net als de structuur van een echt bord), dus natte en droge inkt zijn gelijk.
        static void ChalkPath(Graphics g, GraphicsPath gp, Color c, float w)
        {
            Color dust = Color.FromArgb(c.A * 34 / 255, c);
            using (Pen p = new Pen(ChalkBrush(dust, 1), w * 1.35f + 1.5f)) { p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round; g.DrawPath(p, gp); }
            using (Pen p = ChalkPen(c, w)) g.DrawPath(p, gp);
        }

        static void Arrow(Graphics g, PointF a, PointF b, Color c, float w)
        {
            float dx = b.X - a.X, dy = b.Y - a.Y;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 2) return;
            float ux = dx / len, uy = dy / len;
            float head = Math.Min(len, Math.Max(14f, w * 4f)), hw = head * 0.6f;
            PointF bp = new PointF(b.X - ux * head, b.Y - uy * head);
            using (Pen p = MakePen(c, w)) g.DrawLine(p, a, new PointF(b.X - ux * head * 0.6f, b.Y - uy * head * 0.6f));
            PointF[] tri = { b, new PointF(bp.X - uy * hw, bp.Y + ux * hw), new PointF(bp.X + uy * hw, bp.Y - ux * hw) };
            using (SolidBrush br = new SolidBrush(c)) g.FillPolygon(br, tri);
        }

        // Welke dingen een rand kunnen krijgen (naast tekst): pen, krijt, lijn, pijl, rechthoek en cirkel.
        // Niet de markeerstift en de laser: doorzichtig of lichtgevend met een rand ziet er rommelig uit.
        public static bool CanOutline(Tool t) { return t == Tool.Pen || t == Tool.Line || t == Tool.Arrow || t == Tool.Rect || t == Tool.Ellipse; }

        public static float OutlineWidth(Stroke s)
        {
            if (!s.Outline) return 0;
            if (s.Tool != Tool.Text)
            {
                if (!CanOutline(s.Tool)) return 0;
                // een rand om een lijn: met de lijn mee dikker, net als bij tekst in drie standen
                float k = s.OutlineWidth == 0 ? 0.22f : s.OutlineWidth == 2 ? 0.55f : 0.35f;
                return Math.Max(1.5f, s.Width * k + 1f);
            }
            // dunner dan in 1.2.0: met een dikke rand liepen de letters in elkaar over
            float div = s.OutlineWidth == 0 ? 22f : s.OutlineWidth == 2 ? 10f : 15f;
            return Math.Max(1.2f, s.FontSize / div);
        }

        public static Color OutlineColorOf(Stroke s)
        {
            bool dark = Theme.Luma(s.Color) < 0.35;
            if (s.OutlineColor == 2) return dark ? Color.White : Color.Black;
            Color edge = s.OutlineColor == 1 ? Color.White : Color.Black;
            // zwarte tekst met een zwarte rand (of wit op wit) is niet te lezen: dan de andere kleur
            if (Math.Abs(Theme.Luma(edge) - Theme.Luma(s.Color)) < 0.4) edge = dark ? Color.White : Color.Black;
            return edge;
        }

        // Krijtstreep: dezelfde lijn, maar met een korrelige structuur zoals krijt op een bord
        static readonly Dictionary<int, TextureBrush> chalkCache = new Dictionary<int, TextureBrush>();

        static TextureBrush ChalkBrush(Color c) { return ChalkBrush(c, 0); }

        // Korrel van krijt: kleine klontjes (waar het krijt over de bobbels van het bord gaat), fijne korrels,
        // gaatjes waar het bord doorschemert en een heel lichte schuine streep. Iets lichter dan de kleur zelf, zoals echt krijt.
        // kind 1 = het stoffige randje: zachter en gelijkmatiger
        static TextureBrush ChalkBrush(Color c, int kind)
        {
            TextureBrush tb;
            // bij vervagen verandert de doorzichtigheid elk beeldje: afronden, dan blijft het bij een paar plaatjes
            c = Color.FromArgb(Math.Min(255, (c.A + 8) / 16 * 16), c);
            int key = c.ToArgb() ^ (kind * 0x5bd1e995);
            if (chalkCache.TryGetValue(key, out tb)) return tb;
            const int N = 96, G = 12;   // plaatje van 96 pixels, klontjes op een raster van 12
            Random rnd = new Random((c.ToArgb() & 0xFFFFFF) ^ 0x2468);   // zelfde korrel bij elke doorzichtigheid (geen flikkeren bij vervagen)
            float[,] coarse = new float[G, G];
            for (int y = 0; y < G; y++) for (int x = 0; x < G; x++) coarse[x, y] = (float)rnd.NextDouble();
            Color tint = kind == 1 ? c : Color.FromArgb(c.A, Mix(c, Color.White, 0.10f));
            Bitmap b = new Bitmap(N, N, PixelFormat.Format32bppArgb);
            BitmapData bd = b.LockBits(new Rectangle(0, 0, N, N), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try
            {
                int[] row = new int[N];
                for (int y = 0; y < N; y++)
                {
                    for (int x = 0; x < N; x++)
                    {
                        // klontjes: zacht verlopend (rondom doorlopend, dan zie je geen naden tussen de tegels)
                        float gx = x * G / (float)N, gy = y * G / (float)N;
                        int x0 = (int)gx, y0 = (int)gy, x1 = (x0 + 1) % G, y1 = (y0 + 1) % G;
                        float fx = gx - x0, fy = gy - y0;
                        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
                        float clump = (coarse[x0, y0] * (1 - fx) + coarse[x1, y0] * fx) * (1 - fy) + (coarse[x0, y1] * (1 - fx) + coarse[x1, y1] * fx) * fy;
                        float grain = (float)rnd.NextDouble();
                        float streak = 0.5f + 0.5f * (float)Math.Sin((x + y * 0.35) * (2 * Math.PI * 8 / N));   // 8 keer rond: naadloos
                        float v = 0.45f * clump + 0.45f * grain + 0.10f * streak;
                        int a;
                        if (kind == 1) a = (int)(120 + 135 * v);
                        else a = v < 0.30f ? (int)(25 * v / 0.30f) : v < 0.42f ? (int)(60 + 600 * (v - 0.30f)) : (int)(190 + 65 * Math.Min(1, (v - 0.42f) / 0.5f));
                        a = Math.Max(0, Math.Min(255, a)) * c.A / 255;
                        row[x] = Color.FromArgb(a, tint).ToArgb();
                    }
                    System.Runtime.InteropServices.Marshal.Copy(row, 0, new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride), N);
                }
            }
            finally { b.UnlockBits(bd); }
            tb = new TextureBrush(b, WrapMode.Tile);   // de brush maakt een eigen kopie
            b.Dispose();
            if (chalkCache.Count > 160) { foreach (TextureBrush old in chalkCache.Values) old.Dispose(); chalkCache.Clear(); }
            chalkCache[key] = tb;
            return tb;
        }

        static void FreeChalk(Graphics g, List<PointF> pts, Color c, float w)
        {
            if (pts.Count < 2) { Free(g, pts, c, w); return; }
            using (GraphicsPath gp = CurvePath(pts, 0, pts.Count - 2))
                ChalkPath(g, gp, c, w);
        }

        // Tekst altijd als vorm tekenen (met of zonder rand): dan staan de letters precies waar TextLayout ze verwacht
        static void DrawText(Graphics g, Stroke s)
        {
            using (TextLayout lay = new TextLayout(s))
            using (GraphicsPath gp = lay.Path())
            {
                if (gp.PointCount == 0) return;
                if (s.Outline)
                    using (Pen p = new Pen(OutlineColorOf(s), OutlineWidth(s) * 2)) { p.LineJoin = LineJoin.Round; g.DrawPath(p, gp); }
                using (SolidBrush br = new SolidBrush(s.Color)) g.FillPath(br, gp);
            }
        }

        // Stempels: vinkje, kruis, ster, vraagteken of een nummer. Het soort staat in Text ("vink", "kruis", "ster", "vraag" of "#3").
        // "zozo" (een gele golf ~): net niet helemaal goed, maar oké. Achteraan, dan blijven oude keuzes kloppen.
        public static readonly string[] StampKinds = { "vink", "kruis", "ster", "vraag", "nummer", "zozo" };
        // volgorde op het scherm: goed, zo-zo, fout, dan de rest
        public static readonly int[] StampOrder = { 0, 5, 1, 2, 3, 4 };

        static readonly string[] StampNames = { "Vinkje", "Kruis", "Ster", "Vraagteken", "Nummer", "Zo-zo" }; // vertaal
        public static string StampName(string kind) { int i = Array.IndexOf(StampKinds, kind); return StampNames[i < 0 ? 0 : i]; }

        // het icoon in de knopjes (null = zelf tekenen)
        public static string StampIcon(string kind) { return kind == "zozo" || kind == "nummer" ? null : kind; }

        // Klein voorbeeld van een stempel in een knopje
        public static void DrawStampPreview(Graphics g, string kind, RectangleF r, float size)
        {
            Stroke s = new Stroke(); s.Tool = Tool.Stamp; s.FontSize = size; s.Text = kind; s.Color = StampColor(kind);
            s.Pts.Add(new PointF(r.X + r.Width / 2, r.Y + r.Height / 2));
            DrawStamp(g, s);
        }

        // de golf van het zo-zo-stempel, in een vlak van 24 bij 24
        static GraphicsPath TildePath()
        {
            GraphicsPath gp = new GraphicsPath();
            gp.AddBezier(3f, 14f, 6f, 8f, 9.5f, 8f, 12f, 12f);
            gp.AddBezier(12f, 12f, 14.5f, 16f, 18f, 16f, 21f, 10f);
            return gp;
        }
        public static readonly float[] StampSizes = { 28, 40, 56 };

        public static Color StampColor(string kind)
        {
            switch (kind)
            {
                case "kruis": return ColorTranslator.FromHtml("#FF1F3D");
                case "ster": return ColorTranslator.FromHtml("#FFD400");
                case "vraag": return ColorTranslator.FromHtml("#2962FF");
                case "zozo": return ColorTranslator.FromHtml("#FFC400");
                case "nummer": return ColorTranslator.FromHtml("#1F1F23");
                default: return ColorTranslator.FromHtml("#00C853");
            }
        }

        static void DrawStamp(Graphics g, Stroke s)
        {
            float size = s.FontSize > 0 ? s.FontSize : StampSize(s.Width);
            string kind = string.IsNullOrEmpty(s.Text) ? "vink" : s.Text;
            RectangleF r = new RectangleF(s.Pts[0].X - size / 2, s.Pts[0].Y - size / 2, size, size);
            if (kind.StartsWith("#"))
            {
                using (SolidBrush b = new SolidBrush(s.Color)) g.FillEllipse(b, r);
                using (Pen p = new Pen(Color.FromArgb(200, 255, 255, 255), Math.Max(1.5f, size / 22f))) g.DrawEllipse(p, r);
                using (Font f = Fonts.Make("Nunito", size * 0.5f, FontStyle.Bold))
                using (SolidBrush b = new SolidBrush(Theme.Luma(s.Color) > 0.6 ? Color.Black : Color.White))
                using (StringFormat sf = new StringFormat())
                {
                    sf.Alignment = StringAlignment.Center; sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(kind.Substring(1), f, b, new RectangleF(r.X, r.Y + size * 0.02f, r.Width, r.Height), sf);
                }
                return;
            }
            if (kind == "ster")
            {
                Icons.Fill(g, "ster", r, s.Color);
                GraphicsState st2 = g.Save();
                g.TranslateTransform(r.X, r.Y); g.ScaleTransform(size / 24f, size / 24f);
                using (Pen p = new Pen(Color.FromArgb(160, 90, 60, 0), 1.4f)) { p.LineJoin = LineJoin.Round; foreach (GraphicsPath gp in Icons.Paths("ster")) g.DrawPath(p, gp); }
                g.Restore(st2);
                return;
            }
            if (kind == "zozo")
            {
                GraphicsState st3 = g.Save();
                g.TranslateTransform(r.X, r.Y); g.ScaleTransform(size / 24f, size / 24f);
                using (GraphicsPath gp = TildePath())
                {
                    using (Pen p = new Pen(Color.FromArgb(110, 0, 0, 0), 4.4f)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawPath(p, gp); }
                    using (Pen p = new Pen(s.Color, 3f)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawPath(p, gp); }
                }
                g.Restore(st3);
                return;
            }
            string icon = kind == "kruis" ? "kruis" : kind == "vraag" ? "vraag" : "vink";
            // donkere rand eronder, dan zie je hem op elke achtergrond
            Icons.Draw(g, icon, r, size, Color.FromArgb(110, 0, 0, 0), 4.4f);
            Icons.Draw(g, icon, r, size, s.Color, 3f);
        }

        public static void Draw(Graphics g, Stroke s, float fade) { Draw(g, s, fade, 1f); }

        // Een geplakte afbeelding, precies in zijn vlak (zacht vergroot of verkleind). Is het bestand weg: een leeg vlakje met een stippelrand.
        static void DrawImage(Graphics g, Stroke s, float alpha)
        {
            RectangleF r = Bounds(s);
            if (r.Width < 1 || r.Height < 1) return;
            Bitmap b = ImageStore.Get(s.Text);
            if (b == null)
            {
                using (Pen p = new Pen(Color.FromArgb(140, 128, 128, 128), 1.5f) { DashPattern = new float[] { 4, 3 } }) g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height);
                return;
            }
            InterpolationMode keep = g.InterpolationMode; PixelOffsetMode pk = g.PixelOffsetMode;
            bool trueSize = Math.Abs(r.Width - b.Width) < 0.5f && Math.Abs(r.Height - b.Height) < 0.5f && g.Transform.IsIdentity;
            if (!trueSize && g.Transform.IsIdentity)
            {
                if (QuickImages)
                {
                    // tijdens groter of kleiner maken: snel en net iets minder scherp (bij loslaten weer haarscherp)
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;   // het snelst; bij loslaten weer haarscherp
                    g.PixelOffsetMode = PixelOffsetMode.HighSpeed;
                    r = new RectangleF((float)Math.Round(r.X), (float)Math.Round(r.Y), r.Width, r.Height);
                    if (alpha >= 1f) g.DrawImage(b, r);
                    else DrawImageAlpha(g, b, r, alpha);
                    g.InterpolationMode = keep; g.PixelOffsetMode = pk;
                    return;
                }
                // een keer mooi op deze grootte zetten en die kopie bewaren: verplaatsen is dan bijna gratis
                lock (scaled)   // de kopie kan anders net weggegooid worden door een andere draad (bijv. bij opslaan)
                {
                    Bitmap sc = ScaledCopy(s.Text, b, (int)Math.Round(r.Width), (int)Math.Round(r.Height));
                    if (sc != null)
                    {
                        g.InterpolationMode = InterpolationMode.NearestNeighbor;
                        g.PixelOffsetMode = PixelOffsetMode.Half;
                        RectangleF rr = new RectangleF((float)Math.Round(r.X), (float)Math.Round(r.Y), sc.Width, sc.Height);
                        if (alpha >= 1f) g.DrawImage(sc, rr);
                        else DrawImageAlpha(g, sc, rr, alpha);
                        g.InterpolationMode = keep; g.PixelOffsetMode = pk;
                        return;
                    }
                }
            }
            // op ware grootte: pixel voor pixel (een schermknipsel blijft haarscherp); anders zacht vergroot of verkleind
            g.InterpolationMode = trueSize ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            r = new RectangleF((float)Math.Round(r.X), (float)Math.Round(r.Y), trueSize ? b.Width : r.Width, trueSize ? b.Height : r.Height);
            if (alpha >= 1f) g.DrawImage(b, r);
            else DrawImageAlpha(g, b, r, alpha);
            g.InterpolationMode = keep; g.PixelOffsetMode = pk;
        }

        static void DrawImageAlpha(Graphics g, Bitmap b, RectangleF r, float alpha)
        {
            using (ImageAttributes ia = new ImageAttributes())
            {
                ColorMatrix cm = new ColorMatrix(); cm.Matrix33 = Math.Max(0, Math.Min(1, alpha));
                ia.SetColorMatrix(cm);
                g.DrawImage(b, new PointF[] { r.Location, new PointF(r.Right, r.Top), new PointF(r.Left, r.Bottom) }, new RectangleF(0, 0, b.Width, b.Height), GraphicsUnit.Pixel, ia);
            }
        }

        // Dekkende afbeelding (zonder doorzichtige stukjes) rij voor rij rechtstreeks in het beeldgeheugen zetten.
        // false = kan niet (doorzichtig, andere grootte zonder kopie, of bezet): dan gewoon tekenen.
        static readonly Dictionary<string, bool> opaqueKnown = new Dictionary<string, bool>();
        public static bool BlitOpaqueImage(Stroke s, IntPtr dst, int dstStride, int dstW, int dstH, Rectangle clip)
        {
            if (QuickImages || dst == IntPtr.Zero) return false;
            try
            {
                RectangleF r = Bounds(s);
                int w = (int)Math.Round(r.Width), h = (int)Math.Round(r.Height);
                if (w < 1 || h < 1) return false;
                Bitmap b = ImageStore.Get(s.Text);
                if (b == null) return false;
                lock (scaled)
                {
                    bool trueSize = Math.Abs(r.Width - b.Width) < 0.5f && Math.Abs(r.Height - b.Height) < 0.5f;
                    Bitmap src = trueSize ? b : ScaledCopy(s.Text, b, w, h);
                    if (src == null || src.Width != w || src.Height != h) return false;
                    string key = s.Text + "|" + w + "x" + h;
                    bool opaque;
                    if (!opaqueKnown.TryGetValue(key, out opaque))
                    {
                        opaque = IsOpaque(src);
                        if (opaqueKnown.Count > 64) opaqueKnown.Clear();
                        opaqueKnown[key] = opaque;
                    }
                    if (!opaque) return false;
                    Rectangle dest = new Rectangle((int)Math.Round(r.X), (int)Math.Round(r.Y), w, h);
                    Rectangle part = dest; part.Intersect(clip); part.Intersect(new Rectangle(0, 0, dstW, dstH));
                    if (part.Width <= 0 || part.Height <= 0) return true;   // niets te zien hier: klaar
                    BitmapData bd = src.LockBits(new Rectangle(part.X - dest.X, part.Y - dest.Y, part.Width, part.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                    try
                    {
                        long rowBytes = (long)part.Width * 4;
                        for (int y = 0; y < part.Height; y++)
                            W.CopyMemory(new IntPtr(dst.ToInt64() + (long)(part.Y + y) * dstStride + part.X * 4L),
                                new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride), new UIntPtr((ulong)rowBytes));
                    }
                    finally { src.UnlockBits(bd); }
                    return true;
                }
            }
            catch { return false; }   // bijv. de afbeelding is net elders in gebruik: dan gewoon tekenen
        }

        public static bool IsOpaque(Bitmap b)
        {
            BitmapData bd = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                int[] row = new int[b.Width];
                for (int y = 0; y < b.Height; y++)
                {
                    Marshal.Copy(new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride), row, 0, row.Length);
                    for (int x = 0; x < row.Length; x++) if ((row[x] >> 24 & 0xFF) != 0xFF) return false;
                }
                return true;
            }
            finally { b.UnlockBits(bd); }
        }

        // Snel vergroten of verkleinen met Windows zelf (StretchBlt): voor een dekkende afbeelding terwijl je aan een hoekje sleept.
        // Een eigen kopie in het geheugen van Windows; bij loslaten weer weg (dan tekent NexusPen hem haarscherp).
        public sealed class QuickStretch : IDisposable
        {
            IntPtr dc, hbmp, old;
            int w, h;
            bool alpha;   // met doorzichtige stukken (een groep lijnen): dan mengen met wat eronder ligt

            public static QuickStretch From(Bitmap src) { return From(src, false); }
            public static QuickStretch From(Bitmap src, bool withAlpha)
            {
                if (src == null || src.Width < 1 || src.Height < 1 || (long)src.Width * src.Height > (withAlpha ? 40000000L : 16000000L)) return null;
                QuickStretch q = new QuickStretch();
                q.alpha = withAlpha;
                try
                {
                    q.w = src.Width; q.h = src.Height;
                    q.dc = W.CreateCompatibleDC(IntPtr.Zero);
                    W.BITMAPINFOHEADER bi = new W.BITMAPINFOHEADER();
                    bi.biSize = (uint)Marshal.SizeOf(typeof(W.BITMAPINFOHEADER));
                    bi.biWidth = q.w; bi.biHeight = -q.h; bi.biPlanes = 1; bi.biBitCount = 32;
                    IntPtr px;
                    q.hbmp = W.CreateDIBSection(q.dc, ref bi, 0, out px, IntPtr.Zero, 0);
                    if (q.dc == IntPtr.Zero || q.hbmp == IntPtr.Zero || px == IntPtr.Zero) { q.Dispose(); return null; }
                    q.old = W.SelectObject(q.dc, q.hbmp);
                    BitmapData bd = src.LockBits(new Rectangle(0, 0, q.w, q.h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                    try
                    {
                        for (int y = 0; y < q.h; y++)
                            W.CopyMemory(new IntPtr(px.ToInt64() + (long)y * q.w * 4), new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride), new UIntPtr((ulong)q.w * 4));
                    }
                    finally { src.UnlockBits(bd); }
                    return q;
                }
                catch { q.Dispose(); return null; }
            }

            // In 'dst' tekenen op plek 'dest', alleen binnen 'clip'
            public bool Draw(IntPtr dst, Rectangle dest, Rectangle clip)
            {
                if (dc == IntPtr.Zero || dst == IntPtr.Zero || dest.Width < 1 || dest.Height < 1) return false;
                clip.Intersect(dest);
                if (clip.Width <= 0 || clip.Height <= 0) return true;
                IntPtr rgn = W.CreateRectRgn(clip.Left, clip.Top, clip.Right, clip.Bottom);
                try
                {
                    W.SelectClipRgn(dst, rgn);
                    W.SetStretchBltMode(dst, 3);   // COLORONCOLOR: snel, bij loslaten wordt het weer haarscherp
                    bool ok;
                    if (alpha)
                    {
                        W.BLENDFUNCTION bf = new W.BLENDFUNCTION(); bf.BlendOp = 0; bf.BlendFlags = 0; bf.SourceConstantAlpha = 255; bf.AlphaFormat = 1;
                        ok = W.AlphaBlend(dst, dest.X, dest.Y, dest.Width, dest.Height, dc, 0, 0, w, h, bf);
                    }
                    else ok = W.StretchBlt(dst, dest.X, dest.Y, dest.Width, dest.Height, dc, 0, 0, w, h, 0x00CC0020u);
                    W.SelectClipRgn(dst, IntPtr.Zero);
                    W.GdiFlush();   // klaar voordat er weer met .NET op hetzelfde beeld getekend wordt
                    return ok;
                }
                finally { W.DeleteObject(rgn); }
            }

            public void Dispose()
            {
                if (dc != IntPtr.Zero && old != IntPtr.Zero) W.SelectObject(dc, old);
                if (hbmp != IntPtr.Zero) W.DeleteObject(hbmp);
                if (dc != IntPtr.Zero) W.DeleteDC(dc);
                dc = hbmp = old = IntPtr.Zero;
            }
        }

        // Aan tijdens het groter of kleiner maken van een afbeelding: dan snel tekenen in plaats van mooi
        public static bool QuickImages;

        // Afbeeldingen die op een andere grootte staan: een kant-en-klare kopie op die grootte (de laatste paar, alleen op de tekendraad gebruikt)
        static readonly List<KeyValuePair<string, Bitmap>> scaled = new List<KeyValuePair<string, Bitmap>>();
        // zoveel kopieen als er passen in ongeveer 24 miljoen pixels (zo'n 100 MB), en altijd minstens de laatste 3:
        // dan hoeven een stuk of tien foto's op een pagina niet bij elke wijziging opnieuw verkleind te worden
        const int ScaledKeep = 3, ScaledMaxCount = 40;
        const long ScaledBudget = 24000000L;
        static Bitmap ScaledCopy(string id, Bitmap src, int w, int h)
        {
            if (w < 1 || h < 1 || (long)w * h > 16000000L) return null;   // heel groot: gewoon zoals vroeger (anders te veel geheugen)
            string key = id + "|" + w + "x" + h;
            for (int i = 0; i < scaled.Count; i++)
                if (scaled[i].Key == key)
                {
                    KeyValuePair<string, Bitmap> hit = scaled[i];
                    scaled.RemoveAt(i); scaled.Add(hit);   // laatst gebruikt achteraan
                    return hit.Value;
                }
            Bitmap copy = null;
            try
            {
                copy = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                using (Graphics cg = Graphics.FromImage(copy))
                {
                    cg.CompositingMode = CompositingMode.SourceCopy;
                    cg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    cg.PixelOffsetMode = PixelOffsetMode.Half;
                    using (ImageAttributes ia = new ImageAttributes())
                    {
                        ia.SetWrapMode(WrapMode.TileFlipXY);   // geen lichte rand langs de kanten
                        cg.DrawImage(src, new Rectangle(0, 0, w, h), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, ia);
                    }
                }
            }
            catch { if (copy != null) copy.Dispose(); return null; }
            scaled.Add(new KeyValuePair<string, Bitmap>(key, copy));
            long px = 0;
            foreach (KeyValuePair<string, Bitmap> kv in scaled) px += (long)kv.Value.Width * kv.Value.Height;
            while (scaled.Count > ScaledKeep && (px > ScaledBudget || scaled.Count > ScaledMaxCount))
            {
                px -= (long)scaled[0].Value.Width * scaled[0].Value.Height;
                scaled[0].Value.Dispose(); scaled.RemoveAt(0);
            }
            return copy;
        }

        // 'alpha' maakt pen en markeerstift doorzichtiger (voor lijnen die vervagen), zonder de lijn te kopieren
        public static void Draw(Graphics g, Stroke s, float fade, float alpha)
        {
            if (s.Holes == null || s.Holes.Count == 0) { DrawCore(g, s, fade, alpha); return; }
            // weggegumde stukjes: daar niet tekenen
            GraphicsState st = g.Save();
            try
            {
                using (GraphicsPath gp = new GraphicsPath())
                {
                    foreach (RectangleF h in s.Holes) gp.AddEllipse(h);
                    using (Region rg = new Region(gp)) g.ExcludeClip(rg);
                }
                DrawCore(g, s, fade, alpha);
            }
            finally { g.Restore(st); }
        }

        static void DrawCore(Graphics g, Stroke s, float fade, float alpha)
        {
            if (s.Pts.Count == 0) return;
            PointF a = s.Pts[0], b = s.Pts[s.Pts.Count - 1];
            if (s.Outline && CanOutline(s.Tool)) DrawLineOutline(g, s, alpha);
            switch (s.Tool)
            {
                case Tool.Pen:
                {
                    Color pc = alpha >= 1f ? s.Color : Color.FromArgb(Math.Max(0, Math.Min(255, (int)(s.Color.A * alpha))), s.Color);
                    if (IsVarWidth(s))
                    {
                        // maar een stukje van het scherm opnieuw (bijv. tijdens het gummen): alleen dat stukje van de lijn opbouwen
                        RectangleF clip = g.ClipBounds;
                        RectangleF sb = Bounds(s);
                        // alleen als het stukje echt veel kleiner is dan de lijn (anders de onthouden vorm: die is sneller)
                        bool part = clip.Width > 0 && clip.Width < 30000 && clip.Height < 30000 && !clip.Contains(sb) && clip.Width * clip.Height * 4 < sb.Width * sb.Height;
                        DrawVar(g, s, pc, part ? clip : RectangleF.Empty);
                    }
                    else if ((s.Style & Stroke.Chalk) != 0) FreeChalk(g, s.Pts, pc, s.Width); else Free(g, s.Pts, pc, s.Width);
                    break;
                }
                case Tool.Marker:
                    if ((s.Style & Stroke.FlatMarker) != 0) FreeMarker(g, s.Pts, Color.FromArgb(Math.Max(0, Math.Min(255, (int)(110 * alpha))), s.Color), MarkerWidth(s.Width));
                    else Free(g, s.Pts, Color.FromArgb(Math.Max(0, Math.Min(255, (int)(110 * alpha))), s.Color), MarkerWidth(s.Width));
                    break;
                case Tool.Laser:
                    foreach (KeyValuePair<Color, float> pass in LaserPasses(s.Color, s.Width, fade)) Free(g, s.Pts, pass.Key, pass.Value);
                    break;
                case Tool.Line: using (Pen p = MakePen(s.Color, s.Width)) g.DrawLine(p, a, b); break;
                case Tool.Arrow: Arrow(g, a, b, s.Color, s.Width); break;
                case Tool.Rect: using (Pen p = MakePen(s.Color, s.Width)) { RectangleF r = Norm(a, b); g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height); } break;
                case Tool.Ellipse: using (Pen p = MakePen(s.Color, s.Width)) g.DrawEllipse(p, Norm(a, b)); break;
                case Tool.Stamp: DrawStamp(g, s); break;
                case Tool.Image: DrawImage(g, s, alpha); break;
                case Tool.Pixel:
                {
                    // tijdens het slepen: een licht vlak met een stippelrand (bij loslaten wordt het een blok)
                    RectangleF r = Norm(a, b);
                    using (SolidBrush br = new SolidBrush(Color.FromArgb(60, 128, 128, 128))) g.FillRectangle(br, r);
                    using (Pen p = new Pen(Color.FromArgb(220, 255, 255, 255), 2f) { DashPattern = new float[] { 4, 3 } }) g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height);
                    using (Pen p = new Pen(Color.FromArgb(150, 0, 0, 0), 1f)) g.DrawRectangle(p, r.X - 1.5f, r.Y - 1.5f, r.Width + 3, r.Height + 3);
                    break;
                }
                case Tool.Text:
                    if (string.IsNullOrEmpty(s.Text)) break;
                    DrawText(g, s);
                    break;
            }
        }

        // De rand onder een lijn of vorm: dezelfde vorm, iets breder, in de randkleur
        static void DrawLineOutline(Graphics g, Stroke s, float alpha)
        {
            Color edge = OutlineColorOf(s);
            if (alpha < 1f) edge = Color.FromArgb(Math.Max(0, Math.Min(255, (int)(255 * alpha))), edge);
            float w = s.Width + 2 * OutlineWidth(s);
            PointF a = s.Pts[0], b = s.Pts[s.Pts.Count - 1];
            switch (s.Tool)
            {
                case Tool.Pen: Free(g, s.Pts, edge, w); break;
                case Tool.Line: using (Pen p = MakePen(edge, w)) g.DrawLine(p, a, b); break;
                case Tool.Arrow: ArrowOutline(g, a, b, edge, s.Width, OutlineWidth(s)); break;
                case Tool.Rect: using (Pen p = MakePen(edge, w)) { RectangleF r = Norm(a, b); g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height); } break;
                case Tool.Ellipse: using (Pen p = MakePen(edge, w)) g.DrawEllipse(p, Norm(a, b)); break;
            }
        }

        // Rand om een pijl: om de steel en rondom de punt (dezelfde maten als Arrow)
        static void ArrowOutline(Graphics g, PointF a, PointF b, Color c, float w, float ow)
        {
            float dx = b.X - a.X, dy = b.Y - a.Y;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 2) return;
            float ux = dx / len, uy = dy / len;
            float head = Math.Min(len, Math.Max(14f, w * 4f)), hw = head * 0.6f;
            PointF bp = new PointF(b.X - ux * head, b.Y - uy * head);
            using (Pen p = MakePen(c, w + 2 * ow)) g.DrawLine(p, a, new PointF(b.X - ux * head * 0.6f, b.Y - uy * head * 0.6f));
            PointF[] tri = { b, new PointF(bp.X - uy * hw, bp.Y + ux * hw), new PointF(bp.X + uy * hw, bp.Y - ux * hw) };
            using (SolidBrush br = new SolidBrush(c)) g.FillPolygon(br, tri);
            using (Pen p = MakePen(c, 2 * ow)) g.DrawPolygon(p, tri);
        }

        // Hoogte van een regel tekst
        public static float LineHeight(Stroke s)
        {
            using (TextLayout lay = new TextLayout(s)) return lay.LineH;
        }

        public static RectangleF TextBounds(Stroke s)
        {
            using (TextLayout lay = new TextLayout(s))
            {
                RectangleF ink = lay.InkBounds();
                float o = OutlineWidth(s);
                // vanaf het beginpunt tot voorbij de laatste letter, met de rand en een beetje ruimte
                return RectangleF.FromLTRB(s.Pts[0].X, s.Pts[0].Y, ink.Right + o + lay.Size * 0.08f, ink.Bottom + o + lay.Size * 0.05f);
            }
        }

        // Omtrek van een item: voor selecteren, verplaatsen en het bijwerken van het scherm
        public static RectangleF Bounds(Stroke s)
        {
            if (s.Pts.Count == 0) return RectangleF.Empty;
            // onthouden zolang de lijn niet verandert (tekst opmeten is vrij traag)
            if (s.CacheValid()) return s.BCache;
            RectangleF r = ComputeBounds(s);
            s.SetCache(r);
            return r;
        }

        static RectangleF ComputeBounds(Stroke s)
        {
            if (s.Tool == Tool.Text) return TextBounds(s);
            if (s.Tool == Tool.Image) return s.Pts.Count >= 2 ? Norm(s.Pts[0], s.Pts[s.Pts.Count - 1]) : new RectangleF(s.Pts[0], SizeF.Empty);
            if (s.Tool == Tool.Stamp)
            {
                float z = s.FontSize > 0 ? s.FontSize : StampSize(s.Width);
                return new RectangleF(s.Pts[0].X - z / 2, s.Pts[0].Y - z / 2, z, z);
            }
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (PointF p in s.Pts)
            {
                if (p.X < minX) minX = p.X; if (p.Y < minY) minY = p.Y;
                if (p.X > maxX) maxX = p.X; if (p.Y > maxY) maxY = p.Y;
            }
            // een vloeiende lijn kan in een scherpe bocht iets buiten de punten lopen: de stuurpunten meetellen
            if ((s.Tool == Tool.Pen || s.Tool == Tool.Marker || s.Tool == Tool.Laser) && s.Pts.Count >= 3)
                for (int i = 0; i < s.Pts.Count - 1; i++)
                {
                    RectangleF sb = SegmentBox(s.Pts, i);
                    if (sb.Left < minX) minX = sb.Left; if (sb.Top < minY) minY = sb.Top;
                    if (sb.Right > maxX) maxX = sb.Right; if (sb.Bottom > maxY) maxY = sb.Bottom;
                }
            float pad = (s.Tool == Tool.Marker ? MarkerWidth(s.Width) / 2 : PenWidest(s) / 2) + OutlineWidth(s) * 1.6f;   // met de rand (een pijlpunt wordt met rand ook groter)
            return RectangleF.FromLTRB(minX - pad, minY - pad, maxX + pad, maxY + pad);
        }

        public static bool Hit(Stroke s, PointF p, float r)
        {
            if (s.Pts.Count == 0) return false;
            if (s.Holes != null) foreach (RectangleF h in s.Holes) if (InEllipse(h, p)) return false;   // daar is het weggegumd
            if (s.Tool == Tool.Text || s.Tool == Tool.Stamp || s.Tool == Tool.Image) { RectangleF tb = Bounds(s); tb.Inflate(r, r); return tb.Contains(p); }
            float w = (s.Tool == Tool.Marker ? MarkerWidth(s.Width) : s.Tool == Tool.Pen && IsVarWidth(s) ? PenWidest(s) : s.Width) + r * 2;   // krijt: alleen de zichtbare streep (niet het stofrandje)
            if (s.Pts.Count == 1)
            {
                float dx = p.X - s.Pts[0].X, dy = p.Y - s.Pts[0].Y;
                return Math.Sqrt(dx * dx + dy * dy) <= w / 2;
            }
            // snel vooraf: ligt het punt wel in de buurt van deze lijn?
            RectangleF bb = Bounds(s);
            float m = w + (s.Tool == Tool.Arrow ? s.Width * 4 + 12 : 0);
            if (p.X < bb.Left - m || p.X > bb.Right + m || p.Y < bb.Top - m || p.Y > bb.Bottom + m) return false;
            if (s.Tool != Tool.Rect && s.Tool != Tool.Ellipse)
            {
                // pen, markeerstift, lijn en pijl: afstand tot elk stukje lijn, zonder iets aan te maken
                int last = s.Tool == Tool.Line || s.Tool == Tool.Arrow ? 1 : s.Pts.Count - 1;
                PointF first = s.Pts[0], end = s.Pts[s.Pts.Count - 1];
                float half = w / 2, h2 = half * half;
                for (int i = 0; i < last; i++)
                {
                    PointF a0 = last == 1 ? first : s.Pts[i], b0 = last == 1 ? end : s.Pts[i + 1];
                    float vx = b0.X - a0.X, vy = b0.Y - a0.Y, len = vx * vx + vy * vy;
                    float tt = len > 0 ? Math.Max(0, Math.Min(1, ((p.X - a0.X) * vx + (p.Y - a0.Y) * vy) / len)) : 0;
                    float ex = a0.X + tt * vx - p.X, ey = a0.Y + tt * vy - p.Y;
                    if (ex * ex + ey * ey <= h2) return true;
                }
                return false;
            }
            using (GraphicsPath gp = new GraphicsPath())
            {
                PointF a = s.Pts[0], b = s.Pts[s.Pts.Count - 1];
                switch (s.Tool)
                {
                    case Tool.Line: case Tool.Arrow: gp.AddLine(a, b); break;
                    case Tool.Rect: gp.AddRectangle(Norm(a, b)); break;
                    case Tool.Ellipse: gp.AddEllipse(Norm(a, b)); break;
                    default: gp.AddLines(s.Pts.ToArray()); break;
                }
                using (Pen pen = new Pen(Color.Black, w)) return gp.IsOutlineVisible(p, pen);
            }
        }

        public static void Move(Stroke s, float dx, float dy)
        {
            for (int i = 0; i < s.Pts.Count; i++) s.Pts[i] = new PointF(s.Pts[i].X + dx, s.Pts[i].Y + dy);
            if (s.Holes != null) for (int i = 0; i < s.Holes.Count; i++) { RectangleF h = s.Holes[i]; h.Offset(dx, dy); s.Holes[i] = h; }
        }

        // Weggegumde stukjes mee naar een ander scherm: p' = (p + add) * k + off, net als de punten
        public static void MapHoles(Stroke s, float addX, float addY, float k, float offX, float offY)
        {
            if (s.Holes == null) return;
            for (int i = 0; i < s.Holes.Count; i++)
            {
                RectangleF h = s.Holes[i];
                s.Holes[i] = new RectangleF(offX + (h.X + addX) * k, offY + (h.Y + addY) * k, h.Width * k, h.Height * k);
            }
        }

        // Weggegumde stukjes mee groter of kleiner maken (rond hetzelfde punt als het ding zelf)
        public static void ScaleHoles(Stroke s, float f, PointF about)
        {
            if (s.Holes == null) return;
            for (int i = 0; i < s.Holes.Count; i++)
            {
                RectangleF h = s.Holes[i];
                s.Holes[i] = new RectangleF(about.X + (h.X - about.X) * f, about.Y + (h.Y - about.Y) * f, h.Width * f, h.Height * f);
            }
        }

        static bool InEllipse(RectangleF e, PointF p)
        {
            float rx = e.Width / 2, ry = e.Height / 2;
            if (rx <= 0 || ry <= 0) return false;
            float dx = (p.X - (e.X + rx)) / rx, dy = (p.Y - (e.Y + ry)) / ry;
            return dx * dx + dy * dy <= 1;
        }

        // Hoe breed is de inkt van een pen- of markeerlijn op het scherm (de helft)
        public static float InkHalfWidth(Stroke s)
        {
            return (s.Tool == Tool.Marker ? MarkerWidth(s.Width) : s.Tool == Tool.Pen ? PenWidest(s) : s.Width) / 2;
        }

        // ---- gum die alleen wegveegt wat hij raakt: een pen- of markeerlijn doorknippen.
        // Geeft de stukken die overblijven (leeg = alles weg). Lange stukjes tussen twee punten bij de gum worden eerst fijner gemaakt.
        // Kan de gum "Stukje" hier echt een stukje uit halen? Lijnen wel, tekst, pijlen en stempels niet.
        public static bool CanCut(Stroke s)
        {
            if (s.Holes != null && s.Holes.Count > 0) return false;   // een oude vorm met gaatjes: in een keer weg
            return s.Tool == Tool.Pen || s.Tool == Tool.Marker || ((s.Tool == Tool.Line || s.Tool == Tool.Rect || s.Tool == Tool.Ellipse) && s.Pts.Count >= 2);
        }

        // Een lijn, rechthoek of cirkel als gewone penlijn (punten om de paar pixels, dan blijven de hoeken scherp genoeg).
        // Pen en markeerstift blijven wat ze zijn.
        public static Stroke AsPenLine(Stroke s)
        {
            if (s.Tool == Tool.Pen || s.Tool == Tool.Marker) return s;
            Stroke p = s.Clone();
            p.Tool = Tool.Pen; p.Style = 0; p.Press = null; p.Holes = null; p.Text = null;
            PointF a = s.Pts[0], b = s.Pts[s.Pts.Count - 1];
            List<PointF> pts = new List<PointF>();
            if (s.Tool == Tool.Line) { pts.Add(a); pts.Add(b); }
            else if (s.Tool == Tool.Rect)
            {
                RectangleF r = Norm(a, b);
                PointF[] c = { new PointF(r.Left, r.Top), new PointF(r.Right, r.Top), new PointF(r.Right, r.Bottom), new PointF(r.Left, r.Bottom), new PointF(r.Left, r.Top) };
                for (int i = 1; i < c.Length; i++) AddDense(pts, c[i - 1], c[i], 3f, i == 1);
            }
            else
            {
                RectangleF r = Norm(a, b);
                float rx = r.Width / 2, ry = r.Height / 2, cx = r.X + rx, cy = r.Y + ry;
                int n = Math.Max(24, Math.Min(2000, (int)(Math.PI * (rx + ry) / 3)));
                for (int i = 0; i <= n; i++) { double t = i * 2 * Math.PI / n; pts.Add(new PointF(cx + rx * (float)Math.Cos(t), cy + ry * (float)Math.Sin(t))); }
            }
            p.Pts = pts;
            return p;
        }

        static void AddDense(List<PointF> pts, PointF a, PointF b, float step, bool first)
        {
            int n = Math.Max(1, (int)Math.Ceiling(Dist(a, b) / step));
            for (int k = first ? 0 : 1; k <= n; k++) { float t = k / (float)n; pts.Add(new PointF(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t)); }
        }

        public static List<Stroke> CutStroke(Stroke s, PointF c, float r)
        {
            float rr = r + InkHalfWidth(s);
            bool press = HasPress(s);
            List<PointF> pts = new List<PointF>(); List<float> pr = press ? new List<float>() : null;
            float step = Math.Max(1.5f, rr / 3);
            for (int i = 0; i < s.Pts.Count; i++)
            {
                if (i > 0)
                {
                    PointF a = s.Pts[i - 1], b = s.Pts[i];
                    float len = Dist(a, b);
                    if (len > step && SegDist(c, a, b) < rr + step)
                    {
                        int n = (int)Math.Ceiling(len / step);
                        for (int k = 1; k < n; k++)
                        {
                            float t = k / (float)n;
                            pts.Add(new PointF(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t));
                            if (press) pr.Add(s.Press[i - 1] + (s.Press[i] - s.Press[i - 1]) * t);
                        }
                    }
                }
                pts.Add(s.Pts[i]);
                if (press) pr.Add(s.Press[i]);
            }
            List<Stroke> parts = new List<Stroke>();
            int start = -1;
            for (int i = 0; i <= pts.Count; i++)
            {
                bool keep = i < pts.Count && Dist(pts[i], c) > rr;
                if (keep && start < 0) start = i;
                if (!keep && start >= 0)
                {
                    int count = i - start;
                    if (count >= 2 || s.Pts.Count == 1)
                    {
                        Stroke p = s.Clone();
                        p.Pts = pts.GetRange(start, count);
                        p.Press = press ? pr.GetRange(start, count) : null;
                        p.Holes = null;
                        parts.Add(p);
                    }
                    start = -1;
                }
            }
            return parts;
        }

        static float Dist(PointF a, PointF b) { float dx = a.X - b.X, dy = a.Y - b.Y; return (float)Math.Sqrt(dx * dx + dy * dy); }

        static float SegDist(PointF p, PointF a, PointF b)
        {
            float dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
            float t = l2 <= 0 ? 0 : Math.Max(0, Math.Min(1, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / l2));
            return Dist(p, new PointF(a.X + dx * t, a.Y + dy * t));
        }
    }
}
