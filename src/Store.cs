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
    // ------------------------------------------------------------------ Veilig wegschrijven
    // Eerst een kopie helemaal op de schijf (ook na stroomuitval), dan pas wisselen. De vorige versie blijft als .bak:
    // is het bestand toch leeg of kapot, dan lezen we die.
    static class SafeFile
    {
        // Een bestand weghalen, met zijn reservekopie en een halve tijdelijke kopie
        public static void Delete(string path)
        {
            foreach (string p in new[] { path, path + ".bak", path + ".tmp" }) if (File.Exists(p)) File.Delete(p);
        }

        public static void Write(string path, string text, bool backup)
        {
            string tmp = path + ".tmp";
            byte[] pre = Encoding.UTF8.GetPreamble(), data = Encoding.UTF8.GetBytes(text);
            using (FileStream fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(pre, 0, pre.Length);
                fs.Write(data, 0, data.Length);
                fs.Flush();   // (niet wachten tot het op de schijf staat: dat kan op een schoolnetwerk lang duren; de .bak vangt een stroomuitval op)
            }
            if (File.Exists(path))
            {
                try { File.Replace(tmp, path, backup ? path + ".bak" : null, true); return; }
                catch
                {
                    // lukt vervangen niet (bijv. op een netwerkschijf): overschrijven, dan is er nooit een moment zonder bestand
                    if (backup) { try { File.Copy(path, path + ".bak", true); } catch { } }
                    File.Copy(tmp, path, true);
                    try { File.Delete(tmp); } catch { }
                    return;
                }
            }
            File.Move(tmp, path);
        }

        // De regels van een bestand; is het leeg of vol nullen (stroomuitval), dan die van de vorige versie (.bak).
        // Is het bestand er niet (bewust weggehaald), dan ook geen .bak: dan was het echt weg.
        public static string[] ReadLines(string path)
        {
            if (!File.Exists(path)) return new string[0];
            string[] lines = null;
            for (int i = 0; lines == null; i++)
            {
                // even op slot (een virusscanner of OneDrive): een paar keer opnieuw proberen
                try { lines = File.ReadAllLines(path, Encoding.UTF8); }
                catch (IOException) { if (i >= 5) throw; Thread.Sleep(100); }
            }
            if (!Broken(lines)) return lines;
            string bak = path + ".bak";
            if (File.Exists(bak))
            {
                string[] old = File.ReadAllLines(bak, Encoding.UTF8);
                if (!Broken(old)) { Log.Info("Kapot bestand, de vorige versie gebruikt: " + Path.GetFileName(path)); return old; }
            }
            return lines;
        }

        static bool Broken(string[] lines)
        {
            if (lines.Length == 0 || lines[0].Trim().Length == 0) return true;
            foreach (string l in lines) if (l.IndexOf('\0') >= 0) return true;
            return false;
        }
    }

    // ------------------------------------------------------------------ Tekening bewaren
    static class StrokeStore
    {
        static readonly CultureInfo C = CultureInfo.InvariantCulture;
        public static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NexusPen"); } }
        public static string CurrentPath { get { return Path.Combine(Dir, "tekening.dat"); } }
        public static string PreviousPath { get { return Path.Combine(Dir, "vorige-tekening.dat"); } }
        public static string LockPath { get { return Path.Combine(Dir, "sessie.lock"); } }
        // Bestaat dit bestand, dan heb je op Opslaan gedrukt: de tekening komt bij de volgende start terug
        public static string BoardPath(int page) { return Path.Combine(Dir, "bord-" + (page + 1) + ".dat"); }

        static readonly Dictionary<string, string> savedKeys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // Alle bordpagina's bewaren (bord-1.dat, bord-2.dat, ...). Oude pagina's die er niet meer zijn worden opgeruimd.
        public static void SaveBoard(List<List<Stroke>> pages)
        {
            for (int i = 0; i < pages.Count; i++) Save(pages[i], BoardPath(i));
            for (int i = pages.Count; i < 200; i++)
            {
                string p = BoardPath(i);
                if (!File.Exists(p)) break;
                SafeFile.Delete(p);
            }
        }

        // "Tekening bewaren: Nooit": bij netjes afsluiten alles van de tekening van de schijf halen (ook de vorige en de
        // reservekopieen), zodat op een gedeelde computer niemand de les van gisteren terug kan halen.
        // (Bij een crash blijft hij wel staan: dan komt hij bij de volgende start terug.)
        public static void WipeDrawings()
        {
            if (!Directory.Exists(Dir)) return;
            foreach (string pattern in new[] { "tekening.dat*", "vorige-tekening.dat*", "bord-*.dat*", "vorige-bord-*.dat*", "bewaren.vlag" })
                foreach (string f in Directory.GetFiles(Dir, pattern))
                    try { File.Delete(f); } catch (Exception ex) { Log.Error("Tekening wissen", ex); }
            ImageStore.WipeAll();
        }

        // De bordpagina's van de vorige keer: vorige-bord-1.dat, vorige-bord-2.dat, ...
        public static string PreviousBoardPath(int page) { return Path.Combine(Dir, "vorige-bord-" + (page + 1) + ".dat"); }

        // Bij een nieuwe start: de bordpagina's bewaren als 'vorige', zodat Vorige tekening terughalen ook het bord terugzet
        public static void ArchiveBoard()
        {
            if (!File.Exists(BoardPath(0))) return;
            int i = 0;
            for (; i < 200 && File.Exists(BoardPath(i)); i++) File.Copy(BoardPath(i), PreviousBoardPath(i), true);
            for (; i < 200; i++)
            {
                string p = PreviousBoardPath(i);
                if (!File.Exists(p)) break;
                SafeFile.Delete(p);
            }
        }

        // Alleen de pagina's waar iets op staat
        public static List<List<Stroke>> LoadPreviousBoard()
        {
            List<List<Stroke>> pages = new List<List<Stroke>>();
            for (int i = 0; i < 200 && File.Exists(PreviousBoardPath(i)); i++)
            {
                List<Stroke> pg = Load(PreviousBoardPath(i));
                if (pg.Count > 0) pages.Add(pg);
            }
            return pages;
        }

        public static List<List<Stroke>> LoadBoard()
        {
            List<List<Stroke>> pages = new List<List<Stroke>>();
            for (int i = 0; i < 200 && File.Exists(BoardPath(i)); i++) pages.Add(Load(BoardPath(i)));
            if (pages.Count == 0) pages.Add(new List<Stroke>());
            return pages;
        }

        public static string KeepPath { get { return Path.Combine(Dir, "bewaren.vlag"); } }

        static string B64(string t) { return string.IsNullOrEmpty(t) ? "" : Convert.ToBase64String(Encoding.UTF8.GetBytes(t)); }
        static string UnB64(string t) { return t.Length == 0 ? null : Encoding.UTF8.GetString(Convert.FromBase64String(t)); }

        public static void Save(List<Stroke> list, string path)
        {
            Directory.CreateDirectory(Dir);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("NEXUSPEN2");
            foreach (Stroke st in list)
            {
                sb.Append(st.Tool).Append('|').Append(st.Color.ToArgb().ToString(C)).Append('|')
                  .Append(st.Width.ToString(C)).Append('|').Append(st.FontSize.ToString(C)).Append('|')
                  .Append(B64(st.Text)).Append('|');
                for (int i = 0; i < st.Pts.Count; i++)
                {
                    if (i > 0) sb.Append(' ');
                    sb.Append(st.Pts[i].X.ToString("0.#", C)).Append(',').Append(st.Pts[i].Y.ToString("0.#", C));
                }
                sb.Append('|').Append(st.Outline ? "1" : "0").Append('|').Append(B64(st.FontName))
                  .Append('|').Append(st.OutlineWidth).Append('|').Append(st.OutlineColor).Append('|').Append(st.Style);
                // drukgevoeligheid: een getal per punt (oudere versies lezen dit veld gewoon niet)
                sb.Append('|');
                if (st.Press != null && st.Press.Count == st.Pts.Count)
                    for (int i = 0; i < st.Press.Count; i++) { if (i > 0) sb.Append(' '); sb.Append(st.Press[i].ToString("0.##", C)); }
                // weggegumde stukjes (rondjes): x,y,breedte,hoogte;...
                sb.Append('|');
                if (st.Holes != null)
                    for (int i = 0; i < st.Holes.Count && i < 5000; i++)
                    {
                        RectangleF h = st.Holes[i];
                        if (i > 0) sb.Append(';');
                        sb.Append(h.X.ToString("0.#", C)).Append(',').Append(h.Y.ToString("0.#", C)).Append(',').Append(h.Width.ToString("0.#", C)).Append(',').Append(h.Height.ToString("0.#", C));
                    }
                sb.AppendLine();
            }
            // precies hetzelfde als de vorige keer (een bordpagina waar je niet aan kwam): niet opnieuw naar de schijf
            string text = sb.ToString();
            string key = text.Length + ":" + text.GetHashCode();
            string had;
            lock (savedKeys) { if (savedKeys.TryGetValue(path, out had) && had == key && File.Exists(path)) return; }
            SafeFile.Write(path, text, true);
            lock (savedKeys) savedKeys[path] = key;
        }

        static bool Ok(float v) { return !float.IsNaN(v) && !float.IsInfinity(v) && Math.Abs(v) < 100000; }

        public static List<Stroke> Load(string path)
        {
            List<Stroke> list = new List<Stroke>();
            if (!File.Exists(path) && File.Exists(path + ".tmp")) path += ".tmp";   // halverwege bewaren gestopt: dan de nieuwe kopie
            if (!File.Exists(path)) return list;
            if (new FileInfo(path).Length > 64L * 1024 * 1024) { Log.Info("Tekening te groot, niet geladen: " + Path.GetFileName(path)); return list; }
            string[] lines = SafeFile.ReadLines(path);
            for (int n = 1; n < lines.Length; n++)
            {
                try
                {
                    string[] f = lines[n].Split('|');
                    if (f.Length < 6) continue;
                    Stroke st = new Stroke();
                    st.Tool = (Tool)Enum.Parse(typeof(Tool), f[0]);
                    if (!Enum.IsDefined(typeof(Tool), st.Tool)) continue;
                    st.Color = Color.FromArgb(int.Parse(f[1], C));
                    st.Width = float.Parse(f[2], C);
                    st.FontSize = float.Parse(f[3], C);
                    st.Text = UnB64(f[4]);
                    foreach (string pt in f[5].Split(' '))
                    {
                        int k = pt.IndexOf(',');
                        if (k <= 0) continue;
                        float px = float.Parse(pt.Substring(0, k), C), py = float.Parse(pt.Substring(k + 1), C);
                        if (Ok(px) && Ok(py) && st.Pts.Count < 200000) st.Pts.Add(new PointF(px, py));
                    }
                    // kapotte getallen (bijv. na stroomuitval) mogen het tekenen niet laten vastlopen
                    if (!(st.Width > 0) || float.IsInfinity(st.Width)) st.Width = 4;
                    st.Width = Math.Min(400, st.Width);
                    if (!(st.FontSize > 0) || float.IsInfinity(st.FontSize)) st.FontSize = 36;
                    st.FontSize = Math.Min(300, st.FontSize);
                    if (st.Text != null && st.Text.Length > 20000) st.Text = st.Text.Substring(0, 20000);
                    if (f.Length > 6) st.Outline = f[6] == "1";
                    if (f.Length > 7) st.FontName = UnB64(f[7]);
                    if (f.Length > 10) { st.OutlineWidth = int.Parse(f[8], C); st.OutlineColor = int.Parse(f[9], C); st.Style = int.Parse(f[10], C); }
                    if (f.Length > 11 && f[11].Length > 0)
                    {
                        List<float> pr = new List<float>();
                        foreach (string v in f[11].Split(' ')) { float pv; if (float.TryParse(v, System.Globalization.NumberStyles.Float, C, out pv) && Ok(pv)) pr.Add(Math.Max(0, Math.Min(1, pv))); }
                        if (pr.Count == st.Pts.Count) st.Press = pr;
                    }
                    if (f.Length > 12 && f[12].Length > 0)
                    {
                        List<RectangleF> hs = new List<RectangleF>();
                        foreach (string hv in f[12].Split(';'))
                        {
                            string[] q = hv.Split(',');
                            float hx, hy, hw, hh;
                            if (q.Length == 4 && float.TryParse(q[0], System.Globalization.NumberStyles.Float, C, out hx) && float.TryParse(q[1], System.Globalization.NumberStyles.Float, C, out hy)
                                && float.TryParse(q[2], System.Globalization.NumberStyles.Float, C, out hw) && float.TryParse(q[3], System.Globalization.NumberStyles.Float, C, out hh)
                                && Ok(hx) && Ok(hy) && hw > 0 && hh > 0 && hw < 5000 && hh < 5000 && hs.Count < 5000)
                                hs.Add(new RectangleF(hx, hy, hw, hh));
                        }
                        if (hs.Count > 0) st.Holes = hs;
                    }
                    if (st.Pts.Count > 0) list.Add(st);
                }
                catch { }
            }
            return list;
        }
    }

    // ------------------------------------------------------------------ Afbeeldingen die je op het scherm of bord plakt
    // Elke afbeelding staat een keer als PNG in %APPDATA%\NexusPen\afbeeldingen (de naam is een vingerafdruk van de inhoud),
    // de tekening onthoudt alleen die naam. Alles blijft op je eigen computer.
    static class ImageStore
    {
        public static string Dir { get { return Path.Combine(StrokeStore.Dir, "afbeeldingen"); } }
        // een paar afbeeldingen klaar in het geheugen (in de snelste vorm om te tekenen); de rest wordt zo nodig weer van schijf gelezen
        static readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>();
        static readonly List<string> order = new List<string>();
        // zoveel afbeeldingen als er passen in ongeveer 40 miljoen pixels (zo'n 160 MB), minstens 4 en hoogstens 64
        const int MinCached = 4, MaxCached = 64;
        const long CacheBudget = 40000000L;
        static readonly System.Text.RegularExpressions.Regex IdOk = new System.Text.RegularExpressions.Regex("^[0-9a-f]{24}$");

        public static string Save(Bitmap bmp)
        {
            Directory.CreateDirectory(Dir);
            byte[] png;
            using (MemoryStream ms = new MemoryStream()) { bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png); png = ms.ToArray(); }
            string id;
            using (System.Security.Cryptography.SHA1 sha = System.Security.Cryptography.SHA1.Create())
                id = BitConverter.ToString(sha.ComputeHash(png)).Replace("-", "").Substring(0, 24).ToLowerInvariant();
            string path = Path.Combine(Dir, id + ".png");
            // eerst als .tmp, dan op zijn plek: stopt NexusPen halverwege, dan blijft er nooit een half bestand staan
            if (!File.Exists(path) || new FileInfo(path).Length != png.Length)
            {
                string tmp = path + ".tmp";
                File.WriteAllBytes(tmp, png);
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            lock (cache) Put(id, Fast(bmp));
            return id;
        }

        // null als het bestand weg is of kapot (dan tekenen we een leeg vlakje)
        public static Bitmap Get(string id)
        {
            if (string.IsNullOrEmpty(id) || !IdOk.IsMatch(id)) return null;   // alleen onze eigen namen: nooit een ander bestand
            lock (cache)
            {
                Bitmap b;
                if (cache.TryGetValue(id, out b)) { order.Remove(id); order.Add(id); return b; }
                string path = Path.Combine(Dir, id + ".png");
                if (!File.Exists(path)) return null;
                try
                {
                    // eerst in het geheugen lezen: dan blijft het bestand niet vast zitten
                    using (MemoryStream ms = new MemoryStream(File.ReadAllBytes(path)))
                    using (Image img = Image.FromStream(ms)) b = Fast(img);
                }
                catch (Exception ex) { Log.Error("Afbeelding laden", ex); return null; }   // niet onthouden: de volgende keer opnieuw proberen
                Put(id, b);
                return b;
            }
        }

        // in de vorm die Windows het snelst tekent (vooraf vermenigvuldigde doorzichtigheid)
        static Bitmap Fast(Image src)
        {
            Bitmap b = new Bitmap(src.Width, src.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b)) { g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy; g.DrawImage(src, 0, 0, src.Width, src.Height); }
            return b;
        }

        static void Put(string id, Bitmap b)
        {
            Bitmap old;
            if (cache.TryGetValue(id, out old) && old != b && old != null) old.Dispose();
            cache[id] = b; order.Remove(id); order.Add(id);
            long px = 0;
            foreach (Bitmap c in cache.Values) if (c != null) px += (long)c.Width * c.Height;
            while (order.Count > MinCached && (px > CacheBudget || order.Count > MaxCached))
            {
                string drop = order[0]; order.RemoveAt(0);
                Bitmap dd; if (cache.TryGetValue(drop, out dd) && dd != null) px -= (long)dd.Width * dd.Height;
                Bitmap d; if (cache.TryGetValue(drop, out d)) { cache.Remove(drop); if (d != null) d.Dispose(); }
            }
        }

        // Alle afbeeldingen van tekeningen weg (bij "Tekening bewaren: Nooit")
        public static void WipeAll()
        {
            try { if (Directory.Exists(Dir)) foreach (string f in Directory.GetFiles(Dir)) try { File.Delete(f); } catch { } }
            catch (Exception ex) { Log.Error("Afbeeldingen wissen", ex); }
        }

        // Afbeeldingen die in geen enkele tekening (scherm, bord, vorige) meer voorkomen en ouder zijn dan een dag: weg.
        // Zo blijven geplakte schermknipsels (met misschien namen van cursisten) niet voor altijd op je computer staan.
        public static void CleanUp(IEnumerable<string> inUse)
        {
            try
            {
                if (!Directory.Exists(Dir)) return;
                HashSet<string> keep = new HashSet<string>(inUse);
                foreach (string f in Directory.GetFiles(Dir))
                {
                    string name = Path.GetFileNameWithoutExtension(f);
                    if (f.EndsWith(".tmp") || (!keep.Contains(name) && (DateTime.Now - File.GetLastWriteTime(f)).TotalHours > 24))
                        try { File.Delete(f); } catch { }
                }
            }
            catch (Exception ex) { Log.Error("Oude afbeeldingen opruimen", ex); }
        }
    }
}
