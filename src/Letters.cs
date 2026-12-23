using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace NexusPen
{
    // ------------------------------------------------------------------ Scherpe letters op de werkbalk, in menu's en venstertjes
    // Windows zet bij zijn eigen manier van tekst tekenen elke letter precies op de pixels (zoals in Verkenner en in
    // Instellingen). De gewone manier van .NET doet dat niet: dan worden kleine letters wazig en kartelig, vooral op glas.
    // Maar de tekst van Windows kan niet zelf doorzichtig zijn. Daarom tekenen we hem eerst wit op zwart, gebruiken
    // dat als "hoeveel inkt" per pixel, en leggen hem dan in de goede kleur over de (glazen) achtergrond.
    // Alleen voor de draad van het scherm (alles hier wordt hergebruikt).
    static class Letters
    {
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateFont(int h, int w, int esc, int orient, int weight, uint italic, uint underline, uint strike, uint charset, uint outPrec, uint clipPrec, uint quality, uint pitch, string face);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] static extern int SetTextColor(IntPtr dc, int color);
        [DllImport("gdi32.dll")] static extern int SetBkMode(IntPtr dc, int mode);
        [DllImport("gdi32.dll")] static extern bool GdiFlush();
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern bool GetTextExtentPoint32(IntPtr dc, string text, int len, out SIZE size);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int DrawText(IntPtr dc, string text, int len, ref RECT r, uint format);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref W.BITMAPINFOHEADER bi, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern bool GetTextMetrics(IntPtr dc, out TEXTMETRIC tm);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct TEXTMETRIC { public int Height, Ascent, Descent, InternalLeading, ExternalLeading, AveCharWidth, MaxCharWidth, Weight, Overhang, AspectX, AspectY; public char First, Last, Default, Break; public byte Italic, Underlined, StruckOut, Pitch, Script; }
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }

        const uint DT_LEFT = 0, DT_CENTER = 1, DT_RIGHT = 2, DT_VCENTER = 4, DT_SINGLELINE = 0x20, DT_NOPREFIX = 0x800, DT_END_ELLIPSIS = 0x8000, DT_RTLREADING = 0x20000;
        // Elke letter helemaal op de pixels zetten maakt ze ongelijk van breedte en dikte (vet werd dun, en gewoon juist dik). Daarom:
        // - gewone maten: de natuurlijke manier van Windows (hoogte op de pixels, breedte vrij), van gekleurde randjes grijs gemaakt
        // - vanaf deze grootte (de meeste tekst op een scherm van 150% of meer): vier keer zo groot tekenen en dan verkleinen, dan klopt alles
        const float SmoothFrom = 18; const int Big = 4;
        public static int WayForTest = -1;   // voor de zelftest: 0 op de pixels (zoals het was), 1 vier keer zo groot, 2 natuurlijk
        static bool Smooth(float px) { return WayForTest < 0 ? px >= SmoothFrom : WayForTest == 1; }
        static bool Natural { get { return WayForTest < 0 || WayForTest == 2; } }

        const uint ANTIALIASED_QUALITY = 4, NATURAL_QUALITY = 6;   // 6 geeft gekleurde randjes (ClearType); die maken we grijs, want ze passen niet bij glas

        static readonly Dictionary<string, IntPtr> fonts = new Dictionary<string, IntPtr>();
        static IntPtr dc, dib, oldBmp, bits;
        static int cap = 0, capW, capH;

        static IntPtr Font(string face, float px, int weight, bool big)
        {
            int h = Math.Max(6, (int)Math.Round(px));
            string key = face + "|" + h + "|" + weight + (Natural && !big ? "n" : "");
            IntPtr f;
            if (fonts.TryGetValue(key, out f)) return f;
            f = CreateFont(-h, 0, 0, 0, weight, 0, 0, 0, 1, 0, 0, Natural && !big ? NATURAL_QUALITY : ANTIALIASED_QUALITY, 0, face);
            if (fonts.Count > 200) { foreach (IntPtr old in fonts.Values) DeleteObject(old); fonts.Clear(); }
            fonts[key] = f;
            return f;
        }

        // het kladvlak (wordt alleen groter, nooit opnieuw voor elke regel)
        static bool Scratch(int w, int h)
        {
            if (dc == IntPtr.Zero) dc = CreateCompatibleDC(IntPtr.Zero);
            if (dc == IntPtr.Zero) return false;
            if (w <= capW && h <= capH && dib != IntPtr.Zero) return true;
            int nw = Math.Max(w, capW), nh = Math.Max(h, capH);
            W.BITMAPINFOHEADER bi = new W.BITMAPINFOHEADER();
            bi.biSize = (uint)Marshal.SizeOf(typeof(W.BITMAPINFOHEADER));
            bi.biWidth = nw; bi.biHeight = -nh; bi.biPlanes = 1; bi.biBitCount = 32;
            IntPtr nb; IntPtr nd = CreateDIBSection(dc, ref bi, 0, out nb, IntPtr.Zero, 0);
            if (nd == IntPtr.Zero) return false;
            if (dib != IntPtr.Zero) { SelectObject(dc, oldBmp); DeleteObject(dib); }
            oldBmp = SelectObject(dc, nd);
            dib = nd; bits = nb; capW = nw; capH = nh; cap = nw * 4;
            return true;
        }

        // Het lettertype van NexusPen voor de balk: Segoe UI (vet = Semibold), of voor Chinees het lettertype van Windows
        public static string Face { get { return UiFont.Name; } }
        public static int Weight(bool bold) { return bold ? (Face == "Segoe UI" ? 600 : 700) : 400; }

        // vet = Semibold (rustiger), net als in Instellingen: dat is voor Windows een eigen lettertype
        static string FaceFor(bool bold) { return bold && Face == "Segoe UI" && Fonts.Has("Segoe UI Semibold") ? "Segoe UI Semibold" : Face; }
        static int WeightFor(bool bold) { return bold && Face == "Segoe UI" && Fonts.Has("Segoe UI Semibold") ? 400 : Weight(bold); }

        public static float Width(string text, float px, bool bold) { return Width(text, FaceFor(bold), px, WeightFor(bold)); }

        public static float Width(string text, string face, float px, int weight)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            try
            {
                if (!Scratch(1, 1)) return text.Length * px * 0.55f;
                bool smooth = Smooth(px);
                IntPtr old = SelectObject(dc, Font(face, smooth ? px * Big : px, weight, smooth));
                SIZE s; GetTextExtentPoint32(dc, text, text.Length, out s);
                SelectObject(dc, old);
                return smooth ? (float)Math.Ceiling(s.cx / (float)Big) : s.cx;
            }
            catch { return text.Length * px * 0.55f; }
        }

        public static void Draw(Graphics g, string text, RectangleF r, Color c, float px, bool bold, StringAlignment align)
        {
            Draw(g, text, r, c, FaceFor(bold), px, WeightFor(bold), align);
        }

        public static void Draw(Graphics g, string text, RectangleF r, Color c, string face, float px, int weight, StringAlignment align)
        {
            if (string.IsNullOrEmpty(text) || c.A == 0) return;
            int x0 = (int)Math.Floor(r.X), y0 = (int)Math.Floor(r.Y);
            int w = (int)Math.Ceiling(r.Right) - x0, h = (int)Math.Ceiling(r.Bottom) - y0;
            if (w <= 0 || h <= 0 || w > 4096 || h > 1024) return;
            try
            {
                if (Smooth(px) && w <= 2000 && h <= 400 && DrawSmooth(g, text, x0, y0, w, h, c, face, px, weight, align)) return;
                if (!Scratch(w, h)) { Fallback(g, text, r, c, face, px, weight, align); return; }
                GdiFlush();
                for (int y = 0; y < h; y++) W.ZeroMemory(new IntPtr(bits.ToInt64() + (long)y * cap), new UIntPtr((uint)(w * 4)));
                IntPtr old = SelectObject(dc, Font(face, px, weight, false));
                SetTextColor(dc, 0xFFFFFF);
                SetBkMode(dc, 1);   // doorzichtig
                RECT rc; rc.Left = 0; rc.Top = 0; rc.Right = w; rc.Bottom = h;
                uint fl = DT_SINGLELINE | DT_VCENTER | DT_NOPREFIX | DT_END_ELLIPSIS | (align == StringAlignment.Center ? DT_CENTER : align == StringAlignment.Far ? DT_RIGHT : DT_LEFT);
                if (L.RightToLeft) fl |= DT_RTLREADING;
                DrawText(dc, text, text.Length, ref rc, fl);
                SelectObject(dc, old);
                GdiFlush();
                // wit op zwart wordt "zoveel inkt", in de kleur van de tekst (al vermenigvuldigd met de doorzichtigheid)
                int[] row = new int[w];
                for (int y = 0; y < h; y++)
                {
                    IntPtr p = new IntPtr(bits.ToInt64() + (long)y * cap);
                    Marshal.Copy(p, row, 0, w);
                    for (int x = 0; x < w; x++)
                    {
                        int v = row[x];
                        int cov = Natural ? (((v >> 16) & 255) + ((v >> 8) & 255) + (v & 255)) / 3 : Math.Max((v >> 16) & 255, Math.Max((v >> 8) & 255, v & 255));
                        if (cov == 0) { row[x] = 0; continue; }
                        int a = cov * c.A / 255;
                        row[x] = (a << 24) | ((c.R * a / 255) << 16) | ((c.G * a / 255) << 8) | (c.B * a / 255);
                    }
                    Marshal.Copy(row, 0, p, w);
                }
                Put(g, x0, y0, w, h);
            }
            catch (Exception ex) { Log.Error("Letters tekenen", ex); Fallback(g, text, r, c, face, px, weight, align); }
        }

        // Vier keer zo groot tekenen, en van elk vakje van vier bij vier een pixel maken
        static bool DrawSmooth(Graphics g, string text, int x0, int y0, int w, int h, Color c, string face, float px, int weight, StringAlignment align)
        {
            if (!Scratch(1, 1)) return false;
            // alleen het stukje waar echt letters komen (een menuregel is vaak veel breder dan zijn tekst)
            IntPtr old = SelectObject(dc, Font(face, px * Big, weight, true));
            TEXTMETRIC tm; SIZE size;
            GetTextMetrics(dc, out tm); GetTextExtentPoint32(dc, text, text.Length, out size);
            int bw = w * Big, left = 0;
            if (size.cx < bw)
            {
                int at = align == StringAlignment.Center ? (bw - size.cx) / 2 : align == StringAlignment.Far ? bw - size.cx : 0;
                int skip = Math.Max(0, at / Big - 1);   // een pixel ruimte: sommige letters steken een beetje uit
                left = at - skip * Big; x0 += skip; w = Math.Min(w - skip, (left + size.cx + Big - 1) / Big + 1);
                bw = w * Big; align = StringAlignment.Near;
            }
            // de lijn waar de letters op staan precies op een pixel: dan is de onderkant scherp
            int top = (h * Big - tm.Height) / 2, foot = top + tm.Ascent;
            top += (int)Math.Round(foot / (float)Big) * Big - foot;
            if (top >= Big) { int skip = top / Big; y0 += skip; h -= skip; top -= skip * Big; }
            h = Math.Max(1, Math.Min(h, (top + tm.Height + Big - 1) / Big));
            int bh = h * Big;
            if (!Scratch(bw, bh)) { SelectObject(dc, old); return false; }
            GdiFlush();
            for (int y = 0; y < bh; y++) W.ZeroMemory(new IntPtr(bits.ToInt64() + (long)y * cap), new UIntPtr((uint)(bw * 4)));
            SetTextColor(dc, 0xFFFFFF);
            SetBkMode(dc, 1);
            RECT rc; rc.Left = left; rc.Top = top; rc.Right = bw; rc.Bottom = Math.Max(bh, top + tm.Height);
            uint fl = DT_SINGLELINE | DT_NOPREFIX | DT_END_ELLIPSIS | (align == StringAlignment.Center ? DT_CENTER : align == StringAlignment.Far ? DT_RIGHT : DT_LEFT);
            if (L.RightToLeft) fl |= DT_RTLREADING;
            DrawText(dc, text, text.Length, ref rc, fl);
            SelectObject(dc, old);
            GdiFlush();
            int[] line = new int[bw], sum = new int[w], row = new int[w];
            for (int y = 0; y < h; y++)
            {
                Array.Clear(sum, 0, w);
                for (int k = 0; k < Big; k++)
                {
                    Marshal.Copy(new IntPtr(bits.ToInt64() + (long)(y * Big + k) * cap), line, 0, bw);
                    for (int x = 0; x < bw; x++) if (line[x] != 0) sum[x / Big] += line[x] & 255;
                }
                for (int x = 0; x < w; x++)
                {
                    if (sum[x] == 0) { row[x] = 0; continue; }
                    int a = sum[x] / (Big * Big) * c.A / 255;
                    row[x] = (a << 24) | ((c.R * a / 255) << 16) | ((c.G * a / 255) << 8) | (c.B * a / 255);
                }
                Marshal.Copy(row, 0, new IntPtr(bits.ToInt64() + (long)y * cap), w);   // regel y is dan al gelezen
            }
            Put(g, x0, y0, w, h);
            return true;
        }

        static void Put(Graphics g, int x0, int y0, int w, int h)
        {
            using (Bitmap b = new Bitmap(w, h, cap, PixelFormat.Format32bppPArgb, bits))
            {
                InterpolationMode im = g.InterpolationMode; PixelOffsetMode pm = g.PixelOffsetMode; CompositingMode cm = g.CompositingMode;
                g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half; g.CompositingMode = CompositingMode.SourceOver;
                g.DrawImage(b, new Rectangle(x0, y0, w, h), 0, 0, w, h, GraphicsUnit.Pixel);
                g.InterpolationMode = im; g.PixelOffsetMode = pm; g.CompositingMode = cm;
            }
        }

        // voor de zelftest: dezelfde regels op alle manieren onder elkaar
        public static Bitmap SheetForTest()
        {
            float[] sizes = { 11, 12, 13, 14, 16.25f, 19.5f, 26 };
            Bitmap b = new Bitmap(1500, 7 * 4 * 36 + 60, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.Clear(ColorTranslator.FromHtml("#1C1C1C"));
                int y = 8;
                foreach (float px in sizes)
                {
                    for (int way = 0; way < 4; way++)
                    {
                        WayForTest = way == 3 ? 0 : way;
                        string s = "Included in Pro: Magnifier  € 19,99 per month  Privacyverklaring";
                        Draw(g, px + " " + "hgnb"[way], new RectangleF(6, y, 60, 34), Color.Orange, "Segoe UI", 12, 400, StringAlignment.Near);
                        if (way == 3) Draw(g, s, new RectangleF(70, y, 700, 34), Color.White, "Segoe UI", px, 700, StringAlignment.Near);   // vet in plaats van Semibold
                        else Draw(g, s, new RectangleF(70, y, 700, 34), Color.White, px, true, StringAlignment.Near);
                        Draw(g, s, new RectangleF(790, y, 700, 34), Color.White, px, false, StringAlignment.Near);
                        y += 36;
                    }
                    y += 6;
                }
            }
            WayForTest = -1;
            return b;
        }

        // lukt het niet (bijvoorbeeld te weinig geheugen): dan de gewone manier van .NET
        static void Fallback(Graphics g, string text, RectangleF r, Color c, string face, float px, int weight, StringAlignment align)
        {
            try
            {
                using (Font f = Fonts.Make(face, px, weight >= 600 ? FontStyle.Bold : FontStyle.Regular))
                using (SolidBrush b = new SolidBrush(c))
                using (StringFormat sf = new StringFormat(StringFormatFlags.NoWrap))
                {
                    sf.Alignment = align; sf.LineAlignment = StringAlignment.Center; sf.Trimming = StringTrimming.EllipsisCharacter;
                    g.DrawString(text, f, b, r, sf);
                }
            }
            catch { }
        }
    }
}
