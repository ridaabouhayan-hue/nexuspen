using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace NexusPen
{
    // ------------------------------------------------------------------ Glas, door NexusPen zelf gemaakt
    // Het waas van Windows is zwak en kan alleen in hele pixels afgeknipt worden (hoekige randen). Daarom maakt NexusPen
    // het glas zelf: wat er achter een venster staat (of bij Mica: je bureaubladachtergrond) wordt wazig gemaakt en in het
    // venster getekend. Dan zijn de hoeken gewoon rond en zacht, en kun je het effect echt sterk zetten.
    // Alleen voor de draad van het scherm.
    static class Glas
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SystemParametersInfo(uint action, uint param, System.Text.StringBuilder value, uint ini);
        [DllImport("user32.dll")] static extern int GetSysColor(int index);

        // Een schermfoto neemt de werkbalk zelf mee (Windows 10 en 11 doen dat ook met zwevende vensters). Dan zou het glas
        // een spiegel van zichzelf worden. Daarom:
        //  - staat de balk buiten schermfoto's (Instellingen > Schermdelen, of tijdens een opname), dan zien we echt wat erachter staat;
        //  - anders kijken we naar een randje rondom het venster en vullen het venster daarmee op (sterk wazig: je ziet het verschil nauwelijks).
        // Zien we onszelf toch terug, dan voortaan altijd het randje.
        public static bool UseRing;
        static int ownSeen;

        static readonly int[] MatBlur = { 8, 12, 18, 26 }, ClearBlur = { 2, 3, 4, 5 };
        static readonly float[] MatColor = { 1.3f, 1.45f, 1.6f, 1.8f }, MicaColor = { 1.2f, 1.35f, 1.5f, 1.7f };

        // Hoe licht of donker het glas mag worden: wat erachter staat wordt naar het thema toe getrokken
        // (donker thema: donkerder, licht thema: lichter). Dan blijven de knoppen goed te zien, ook als het glas sterk staat.
        static readonly float[] MatTone = { 0.40f, 0.46f, 0.52f, 0.58f }, ClearTone = { 0.48f, 0.54f, 0.60f, 0.66f }, MicaTone = { 0.40f, 0.45f, 0.50f, 0.55f };
        public static ColorMatrix Tone(int mode, int strength, bool light)
        {
            int i = Math.Max(0, Math.Min(3, strength));
            float k = mode == 1 ? MatTone[i] : mode == 2 ? ClearTone[i] : MicaTone[i];
            float o = light ? 1 - k : 0;
            return new ColorMatrix(new float[][] {
                new float[] { k, 0, 0, 0, 0 },
                new float[] { 0, k, 0, 0, 0 },
                new float[] { 0, 0, k, 0, 0 },
                new float[] { 0, 0, 0, 1, 0 },
                new float[] { o, o, o, 0, 1 } });
        }

        // Hoe wazig en hoe kleurig (ook voor het voorbeeld in Instellingen)
        public static int BlurFactor(int mode, int strength, float scale)
        {
            int i = Math.Max(0, Math.Min(3, strength));
            return Math.Max(1, (int)Math.Round((mode == 1 ? MatBlur[i] : mode == 2 ? ClearBlur[i] : 30) * Math.Max(1f, scale)));
        }
        public static float ColorBoost(int mode, int strength)
        {
            int i = Math.Max(0, Math.Min(3, strength));
            return mode == 1 ? MatColor[i] : mode == 3 ? MicaColor[i] : 1.15f;
        }

        // Het plaatje achter het glas, precies zo groot als het venster (win in schermpixels).
        // ink: de tekenlaag als die zelf buiten schermfoto's valt (tijdens een opname), anders null.
        // direct: het venster valt buiten schermfoto's. shown: een paar pixels van wat het venster liet zien, mag null.
        public static Bitmap Backdrop(int mode, int strength, Rectangle win, float scale, Overlay ink, bool direct, int[] shown)
        {
            int i = Math.Max(0, Math.Min(3, strength));
            if (mode == 3) return Mica(win, MicaColor[i]);
            float k = Math.Max(1f, scale);
            int factor = BlurFactor(mode, i, scale);
            float sat = ColorBoost(mode, i);
            int ringFactor = Math.Max(factor, (int)((mode == 2 ? 6 : 12) * k));
            if (UseRing || !direct) return Frosted(win, ringFactor, sat, ink);
            int pad = Math.Max(4, factor * 2);
            Rectangle big = Rectangle.Intersect(Rectangle.Inflate(win, pad, pad), Screens);
            Bitmap result = new Bitmap(Math.Max(1, win.Width), Math.Max(1, win.Height), PixelFormat.Format32bppArgb);
            if (big.Width <= 0 || big.Height <= 0) { using (Graphics g = Graphics.FromImage(result)) g.Clear(DesktopColor()); return result; }
            using (Bitmap shot = Capture(big))
            {
                if (shown != null && SeesItself(shot, win.X - big.X, win.Y - big.Y, win.Size, shown))
                {
                    result.Dispose();
                    return Frosted(win, ringFactor, sat, ink);
                }
                if (ink != null) ink.InkOver(shot, big);   // je tekening en het bord horen er ook bij
                using (Bitmap soft = Blur(shot, factor, sat))
                using (Graphics g = Graphics.FromImage(result))
                {
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.DrawImageUnscaled(soft, big.X - win.X, big.Y - win.Y);
                }
            }
            return result;
        }

        public static Func<Rectangle, Bitmap> CaptureForTest = null;   // voor de tests: een nep-scherm
        static Rectangle Screens { get { return CaptureForTest != null ? new Rectangle(-10000, -10000, 20000, 20000) : System.Windows.Forms.SystemInformation.VirtualScreen; } }

        // Een stukje scherm
        static Bitmap Capture(Rectangle r)
        {
            if (CaptureForTest != null) return CaptureForTest(r);
            Bitmap b = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                IntPtr hd = g.GetHdc(); IntPtr src = W.GetDC(IntPtr.Zero);
                try { W.BitBlt(hd, 0, 0, r.Width, r.Height, src, r.X, r.Y, 0x00CC0020u); }   // SRCCOPY, bewust zonder CAPTUREBLT
                finally { W.ReleaseDC(IntPtr.Zero, src); g.ReleaseHdc(hd); }
            }
            return b;
        }

        // De plekken waar het venster een vaste kleur had: staat precies dat ook op de foto, dan zien we onszelf
        public static int[] SamplePoints(Size s)
        {
            List<int> pts = new List<int>();
            for (int a = 1; a <= 3; a++)
                for (int c = 1; c <= 3; c++) { pts.Add(s.Width * a / 4); pts.Add(s.Height * c / 4); }
            return pts.ToArray();
        }

        static bool SeesItself(Bitmap shot, int ox, int oy, Size s, int[] shown)
        {
            int[] pts = SamplePoints(s);
            if (shown.Length != pts.Length / 2) return false;
            // een effen balk (bijvoorbeeld licht glas voor een witte dia) lijkt vanzelf op wat erachter staat: dan niets besluiten
            int lo = 255, hi = 0;
            foreach (int d in shown) { int l = (((d >> 16) & 255) + ((d >> 8) & 255) + (d & 255)) / 3; lo = Math.Min(lo, l); hi = Math.Max(hi, l); }
            if (hi - lo < 40) return false;
            int same = 0;
            for (int n = 0; n < shown.Length; n++)
            {
                int x = ox + pts[n * 2], y = oy + pts[n * 2 + 1];
                if (x < 0 || y < 0 || x >= shot.Width || y >= shot.Height) continue;
                int c = shot.GetPixel(x, y).ToArgb(), d = shown[n];
                if (Math.Abs(((c >> 16) & 255) - ((d >> 16) & 255)) <= 3 && Math.Abs(((c >> 8) & 255) - ((d >> 8) & 255)) <= 3 && Math.Abs((c & 255) - (d & 255)) <= 3) same++;
            }
            if (same < shown.Length - 1) { ownSeen = 0; return false; }
            if (++ownSeen < 2) return false;
            UseRing = true;
            Log.Info("Glas: Windows neemt de werkbalk mee in een schermfoto; glas kijkt nu naar de rand eromheen");
            return true;
        }

        // Mat glas als we onszelf terugzien: de kleuren rondom het venster, heel wazig, ook over het venster heen.
        // We kijken alleen naar een randje rondom het venster en vullen het venster daarmee op
        // (bij zo'n sterk waas zie je het verschil niet). Je tekening staat dan gewoon op die foto.
        public static Bitmap Frosted(Rectangle win, int factor, float saturation, Overlay ink)
        {
            factor = Math.Max(4, factor);
            int pad = Math.Max(16, factor * 3);
            Rectangle big = Rectangle.Inflate(win, pad, pad);
            Rectangle got = Rectangle.Intersect(big, Screens);
            int sw = Math.Max(2, big.Width / factor), sh = Math.Max(2, big.Height / factor);
            float[] r = new float[sw * sh], g = new float[sw * sh], b = new float[sw * sh], a = new float[sw * sh];
            using (Bitmap shot = new Bitmap(big.Width, big.Height, PixelFormat.Format32bppArgb))
            {
                using (Graphics gg = Graphics.FromImage(shot))
                {
                    gg.Clear(Color.Transparent);
                    if (got.Width > 0 && got.Height > 0)
                        using (Bitmap part = Capture(got))
                        {
                            if (ink != null) ink.InkOver(part, got);
                            gg.DrawImageUnscaled(part, got.X - big.X, got.Y - big.Y);
                        }
                    gg.CompositingMode = CompositingMode.SourceCopy;
                    using (SolidBrush clear = new SolidBrush(Color.Transparent)) gg.FillRectangle(clear, pad, pad, win.Width, win.Height);
                }
                // per blokje het gemiddelde van wat er wel te zien is
                BitmapData bd = shot.LockBits(new Rectangle(0, 0, big.Width, big.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    int[] row = new int[big.Width];
                    for (int y = 0; y < big.Height; y++)
                    {
                        Marshal.Copy(new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride), row, 0, big.Width);
                        int cy = Math.Min(sh - 1, y * sh / big.Height);
                        for (int x = 0; x < big.Width; x++)
                        {
                            int v = row[x];
                            if (((v >> 24) & 255) == 0) continue;
                            int k = cy * sw + Math.Min(sw - 1, x * sw / big.Width);
                            r[k] += (v >> 16) & 255; g[k] += (v >> 8) & 255; b[k] += v & 255; a[k] += 1;
                        }
                    }
                }
                finally { shot.UnlockBits(bd); }
            }
            // welke blokjes horen bij het venster zelf (die rekenen we uit, de rest blijft zoals gezien)
            bool[] inside = new bool[sw * sh];
            for (int k = 0; k < a.Length; k++) inside[k] = a[k] <= 0;
            Fill(r, g, b, a, sw, sh);
            Smooth(r, g, b, inside, sw, sh);
            Bitmap result = new Bitmap(win.Width, win.Height, PixelFormat.Format32bppArgb);
            using (Bitmap small = new Bitmap(sw, sh, PixelFormat.Format32bppArgb))
            {
                for (int y = 0; y < sh; y++)
                    for (int x = 0; x < sw; x++)
                    {
                        int k = y * sw + x;
                        small.SetPixel(x, y, Color.FromArgb(255, Clamp(r[k]), Clamp(g[k]), Clamp(b[k])));
                    }
                using (Graphics gr = Graphics.FromImage(result))
                using (ImageAttributes ia = new ImageAttributes())
                {
                    ia.SetWrapMode(WrapMode.TileFlipXY);
                    if (Math.Abs(saturation - 1f) > 0.01f) ia.SetColorMatrix(Saturation(saturation));
                    gr.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    gr.PixelOffsetMode = PixelOffsetMode.Half;
                    float kx = sw / (float)big.Width, ky = sh / (float)big.Height;
                    gr.DrawImage(small, new Rectangle(0, 0, win.Width, win.Height), pad * kx, pad * ky, win.Width * kx, win.Height * ky, GraphicsUnit.Pixel, ia);
                }
            }
            return result;
        }

        // Het venster vloeiend opvullen: elk blokje wordt het gemiddelde van zijn buren, tot het rustig is.
        // Zo lopen de kleuren van boven en onder (of links en rechts) zacht in elkaar over, zonder blokken.
        static void Smooth(float[] r, float[] g, float[] b, bool[] inside, int w, int h)
        {
            for (int it = 0; it < 80; it++)
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int k = y * w + x;
                        if (!inside[k]) continue;
                        int n = 0; float sr = 0, sg = 0, sb = 0;
                        if (x > 0) { sr += r[k - 1]; sg += g[k - 1]; sb += b[k - 1]; n++; }
                        if (x < w - 1) { sr += r[k + 1]; sg += g[k + 1]; sb += b[k + 1]; n++; }
                        if (y > 0) { sr += r[k - w]; sg += g[k - w]; sb += b[k - w]; n++; }
                        if (y < h - 1) { sr += r[k + w]; sg += g[k + w]; sb += b[k + w]; n++; }
                        if (n > 0) { r[k] = sr / n; g[k] = sg / n; b[k] = sb / n; }
                    }
        }

        static int Clamp(float v) { return v < 0 ? 0 : v > 255 ? 255 : (int)v; }

        // Lege blokjes (onder het venster) opvullen met hun buren: steeds grover kijken en dan weer terug naar fijn
        static void Fill(float[] r, float[] g, float[] b, float[] a, int w, int h)
        {
            bool empty = false;
            for (int k = 0; k < a.Length; k++)
            {
                if (a[k] > 0) { r[k] /= a[k]; g[k] /= a[k]; b[k] /= a[k]; a[k] = 1; }
                else empty = true;
            }
            if (!empty || (w <= 1 && h <= 1)) return;
            int cw = Math.Max(1, (w + 1) / 2), ch = Math.Max(1, (h + 1) / 2);
            float[] cr = new float[cw * ch], cg = new float[cw * ch], cb = new float[cw * ch], ca = new float[cw * ch];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int k = y * w + x; if (a[k] <= 0) continue;
                    int c = (y / 2) * cw + x / 2;
                    cr[c] += r[k]; cg[c] += g[k]; cb[c] += b[k]; ca[c] += 1;
                }
            Fill(cr, cg, cb, ca, cw, ch);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int k = y * w + x; if (a[k] > 0) continue;
                    int c = Math.Min(ch - 1, y / 2) * cw + Math.Min(cw - 1, x / 2);
                    r[k] = cr[c]; g[k] = cg[c]; b[k] = cb[c]; a[k] = 1;
                }
        }

        // Wazig maken: klein maken (elk stukje wordt het gemiddelde) en zacht weer groot, met wat meer kleur
        public static Bitmap Blur(Bitmap src, int factor, float saturation)
        {
            int w = src.Width, h = src.Height;
            int sw = Math.Max(1, w / Math.Max(1, factor)), sh = Math.Max(1, h / Math.Max(1, factor));
            Bitmap result = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (Bitmap small = new Bitmap(sw, sh, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(small))
                using (ImageAttributes edge = new ImageAttributes())
                {
                    edge.SetWrapMode(WrapMode.TileFlipXY);   // anders mengt Windows aan de rand doorzichtig erin (dan schijnt alles erdoor)
                    g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(src, new Rectangle(0, 0, sw, sh), 0, 0, w, h, GraphicsUnit.Pixel, edge);
                }
                using (Graphics g = Graphics.FromImage(result))
                using (ImageAttributes ia = new ImageAttributes())
                {
                    ia.SetWrapMode(WrapMode.TileFlipXY);   // geen donkere rand
                    if (Math.Abs(saturation - 1f) > 0.01f) ia.SetColorMatrix(Saturation(saturation));
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(small, new Rectangle(0, 0, w, h), 0, 0, sw, sh, GraphicsUnit.Pixel, ia);
                }
            }
            return result;
        }

        static ColorMatrix Saturation(float s)
        {
            float lr = 0.3086f, lg = 0.6094f, lb = 0.0820f;
            float a = (1 - s) * lr, b = (1 - s) * lg, c = (1 - s) * lb;
            return new ColorMatrix(new float[][] {
                new float[] { a + s, a, a, 0, 0 },
                new float[] { b, b + s, b, 0, 0 },
                new float[] { c, c, c + s, 0, 0 },
                new float[] { 0, 0, 0, 1, 0 },
                new float[] { 0, 0, 0, 0, 1 } });
        }

        // ---- Mica: de kleuren van je bureaubladachtergrond, heel zacht (verandert niet als er een venster achter schuift)
        // per scherm een heel klein plaatje van de achtergrond (dat is al wazig genoeg)
        static readonly Dictionary<Rectangle, KeyValuePair<string, Bitmap>> walls = new Dictionary<Rectangle, KeyValuePair<string, Bitmap>>();

        public static Bitmap Mica(Rectangle r, float saturation)
        {
            Rectangle mon = System.Windows.Forms.Screen.FromRectangle(r).Bounds;
            Bitmap wallSmall = Wallpaper(mon);
            Bitmap b = new Bitmap(Math.Max(1, r.Width), Math.Max(1, r.Height), PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                if (wallSmall == null) { g.Clear(DesktopColor()); return b; }
                float kx = wallSmall.Width / (float)mon.Width, ky = wallSmall.Height / (float)mon.Height;
                RectangleF src = new RectangleF((r.X - mon.X) * kx, (r.Y - mon.Y) * ky, r.Width * kx, r.Height * ky);
                using (ImageAttributes ia = new ImageAttributes())
                {
                    ia.SetWrapMode(WrapMode.TileFlipXY);
                    ia.SetColorMatrix(Saturation(saturation));
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(wallSmall, new Rectangle(0, 0, r.Width, r.Height), src.X, src.Y, Math.Max(0.5f, src.Width), Math.Max(0.5f, src.Height), GraphicsUnit.Pixel, ia);
                }
            }
            return b;
        }

        static Color DesktopColor() { int c = GetSysColor(1); return Color.FromArgb(c & 255, (c >> 8) & 255, (c >> 16) & 255); }

        static Bitmap Wallpaper(Rectangle mon)
        {
            string path = "";
            try
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder(520);
                if (SystemParametersInfo(0x73, 520, sb, 0)) path = sb.ToString();   // SPI_GETDESKWALLPAPER
            }
            catch { }
            string key = path + "|" + (File.Exists(path) ? File.GetLastWriteTimeUtc(path).Ticks : 0);
            KeyValuePair<string, Bitmap> had;
            if (walls.TryGetValue(mon, out had) && had.Key == key) return had.Value;
            if (had.Value != null) had.Value.Dispose();
            Bitmap small = null;
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
                try
                {
                    using (Image img = Image.FromFile(path))
                    using (ImageAttributes edge = new ImageAttributes())
                    {
                        // zoals Windows hem meestal toont: het scherm helemaal vullen (midden van het plaatje)
                        float k = Math.Max(mon.Width / (float)img.Width, mon.Height / (float)img.Height);
                        float vw = mon.Width / k, vh = mon.Height / k;
                        RectangleF view = new RectangleF((img.Width - vw) / 2, (img.Height - vh) / 2, vw, vh);
                        int sw = 48, sh = Math.Max(8, (int)Math.Round(48f * mon.Height / mon.Width));
                        small = new Bitmap(sw, sh, PixelFormat.Format32bppArgb);
                        edge.SetWrapMode(WrapMode.TileFlipXY);   // geen doorzichtige rand
                        using (Graphics g = Graphics.FromImage(small))
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                            g.PixelOffsetMode = PixelOffsetMode.Half;
                            g.DrawImage(img, new Rectangle(0, 0, sw, sh), view.X, view.Y, view.Width, view.Height, GraphicsUnit.Pixel, edge);
                        }
                    }
                }
                catch (Exception ex) { Log.Error("Mica: achtergrond lezen", ex); if (small != null) { small.Dispose(); small = null; } }
            walls[mon] = new KeyValuePair<string, Bitmap>(key, small);
            return small;
        }
    }
}
