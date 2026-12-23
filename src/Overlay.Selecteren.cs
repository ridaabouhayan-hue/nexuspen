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
    // Deel van de tekenlaag (Overlay). Zelfde klasse, opgesplitst per onderwerp zodat elk bestand overzichtelijk blijft.
    partial class Overlay
    {
        // ---------- selecteren
        void SelectStroke(Stroke s)
        {
            wheelAcc = 0;
            selected = s;
            dirty = true;
            if (toolbar != null) toolbar.ShowMiniBar(SelectionScreenRect());
            if (Cfg.ShortcutMode == 2) PokeHooks();   // sneltoetsen uit: Delete en de pijltjes toch opvangen zolang er iets geselecteerd is
        }

        public void Deselect()
        {
            quietMove = false;   // stil verplaatsen van een tekst is hiermee ook klaar
            if (banding) { banding = false; dirty = true; pendingDirty = U(pendingDirty, Clip(RectangleF.Inflate(BandRect(), 4, 4))); }
            ClearGroup();
            if (selected == null) return;
            selected = null;
            wheelScaling = false; dragging = false; resizing = false; Render.QuickImages = false; StopQuickStretch();
            if (lifted) { lifted = false; Rebuild(); }
            dirty = true;
            if (toolbar != null) toolbar.HideMiniBar();
            if (Cfg.ShortcutMode == 2) PokeHooks();
        }

        Rectangle SelectionScreenRect()
        {
            RectangleF r = SelectionBox();
            return new Rectangle((int)r.X + vs.X, (int)r.Y + vs.Y, (int)r.Width, (int)r.Height);
        }

        // Een wijziging aan het geselecteerde item: eerst een kopie, zodat Ongedaan maken de oude toestand terugzet
        void EditSelected()
        {
            Checkpoint();
            int i = strokes.IndexOf(selected);
            Stroke c = selected.Clone();
            if (i >= 0) strokes[i] = c;
            selected = c;
        }

        public void RecolorSelected(Color c)
        {
            if (selected == null) return;
            EditSelected();
            selected.Color = c;
            Rebuild();
            RefreshUi();
        }

        public void DeleteSelected()
        {
            if (group != null) { DeleteGroup(); return; }
            if (selected == null) return;
            Checkpoint();
            strokes.Remove(selected);
            Deselect();
            Rebuild();
        }

        public void DuplicateSelected()
        {
            if (group != null) { DuplicateGroup(); return; }
            if (selected == null) return;
            Checkpoint();
            Stroke c = selected.Clone();
            Render.Move(c, 24, 24);
            strokes.Add(c);
            Rebuild();
            SelectStroke(c);
        }

        public Color SelectedColor { get { return selected == null ? Color.Empty : selected.Color; } }
        public bool SelectionIsText { get { return selected != null && selected.Tool == Tool.Text; } }
        public bool SelectionIsImage { get { return selected != null && selected.Tool == Tool.Image; } }
        public bool SelectionCanOutline { get { return selected != null && (selected.Tool == Tool.Text || (Render.CanOutline(selected.Tool) && !Render.IsVarWidth(selected))); } }
        public bool SelectionHasOutline { get { return selected != null && selected.Outline; } }

        // Getal in het selectiebalkje: lettergrootte, stempelgrootte of lijndikte
        public int SelectedSize
        {
            get
            {
                if (selected == null) return 0;
                if (selected.Tool == Tool.Text || selected.Tool == Tool.Stamp) return (int)Math.Round(selected.FontSize);
                if (selected.Tool == Tool.Image) { RectangleF b = Render.Bounds(selected); return (int)Math.Round(b.Width); }   // breedte in pixels
                return (int)Math.Round(selected.Width);
            }
        }

        // Lijnen en vormen hebben twee dingen: de dikte van de lijn, en hoe groot de vorm is. Tekst en stempels alleen een grootte.
        public bool SelectionHasWidth { get { return selected != null && selected.Tool != Tool.Text && selected.Tool != Tool.Stamp && selected.Tool != Tool.Image; } }
        public int SelectedWidth { get { return selected == null ? 0 : (int)Math.Round(selected.Width); } }

        // Dikte van de geselecteerde lijn of vorm een stapje dikker of dunner (snel achter elkaar = een stap ongedaan maken)
        public void ChangeSelectedWidth(int dir)
        {
            if (!SelectionHasWidth) return;
            float w = selected.Width, step = (dir > 0 ? w < 6 : w <= 6) ? 1 : 2;
            float nw = Math.Max(1, Math.Min(Settings.MaxWidth, w + dir * step));
            if (Math.Abs(nw - w) < 0.01f) return;
            EditGrouped();
            selected.Width = nw;
            Rebuild();
            ShowSelectionFeedback();
        }

        // Snel achter elkaar hetzelfde ding aanpassen (dikte, grootte, schuiven met pijltjes) = een stap bij ongedaan maken.
        // Alleen als het echt hetzelfde ding is: kies je iets anders, dan begint een nieuwe stap.
        Stroke lastNudged;
        void EditGrouped()
        {
            if ((DateTime.Now - lastNudge).TotalMilliseconds > 600 || lastNudged == null || selected != lastNudged) { EditSelected(); lastNudged = selected; }
            else MarkChanged();
            lastNudge = DateTime.Now;
        }

        // Balkje bijwerken. Staat je muis op het balkje, dan blijft het staan (je knop blijft onder je muis); anders gaat het mee.
        // Is het balkje er niet (ingeklapt), dan het tipje met de dikte naast de muis.
        void ShowSelectionFeedback()
        {
            if (toolbar == null || selected == null) return;
            toolbar.ShowMiniBar(SelectionScreenRect(), toolbar.MouseOverMiniBar);
            if (!toolbar.MiniBarVisible && SelectionHasWidth) toolbar.ShowWidthTip(Control.MousePosition, selected.Width, 1, Settings.MaxWidth, L.T("Dikte"));
        }

        public void ScaleSelected(float f) { ScaleSelected(f, false); }
        public void ScaleSelected(float f, bool group)
        {
            if (selected == null) return;
            if (group) EditGrouped(); else EditSelected();
            ScaleStroke(selected, f, Center(Render.Bounds(selected)));
            Rebuild();
            ShowSelectionFeedback();
        }

        void StartQuickStretch()
        {
            StopQuickStretch();
            if (selected == null || selected.Tool != Tool.Image) return;
            try
            {
                Bitmap b = ImageStore.Get(selected.Text);
                if (b != null && Render.IsOpaque(b)) resizeStretch = Render.QuickStretch.From(b);
            }
            catch (Exception ex) { Quiet("Snel vergroten", ex); }
        }

        // ---- afbeelding groter of kleiner met het muiswiel: zoals aan een hoekje slepen (snel opgerekt), even na de laatste klik weer haarscherp
        bool wheelScaling;
        DateTime wheelScaleAt;

        void WheelScaleImage(float f)
        {
            if (selected == null) return;
            if (!wheelScaling)
            {
                wheelScaling = true;
                lifted = true;
                Render.QuickImages = true;
                StartQuickStretch();
                Rebuild();   // een keer: de vaste laag zonder de afbeelding
                if (toolbar != null) toolbar.HideMiniBar();   // niet bij elke klik meespringen
            }
            EditGrouped();   // al het scrollen achter elkaar is een stap bij Ongedaan maken
            ScaleStroke(selected, f, Center(Render.Bounds(selected)));
            wheelScaleAt = DateTime.Now;
            RenderSoon();
        }

        // klaar met scrollen (of je doet iets anders): weer haarscherp, en het balkje terug
        void EndWheelScaling(bool showBar)
        {
            if (!wheelScaling) return;
            wheelScaling = false;
            if (!resizing) { Render.QuickImages = false; StopQuickStretch(); }
            if (lifted && !dragging && !resizing) { lifted = false; Rebuild(); }
            if (showBar && selected != null) ShowSelectionFeedback();
        }

        void StopQuickStretch() { if (resizeStretch != null) { resizeStretch.Dispose(); resizeStretch = null; } }

        // ---- afbeelding: grootte in procenten (100% = de echte grootte, dan het scherpst)
        static readonly int[] ImageSteps = { 10, 25, 33, 50, 67, 75, 90, 100, 110, 125, 150, 175, 200, 250, 300, 400 };

        public int SelectedImagePercent
        {
            get
            {
                if (selected == null || selected.Tool != Tool.Image) return 0;
                Bitmap b = ImageStore.Get(selected.Text);
                if (b == null || b.Width < 1) return 100;
                return (int)Math.Round(Render.Bounds(selected).Width * 100.0 / b.Width);
            }
        }

        // een stap kleiner (-1) of groter (+1), of 0 = terug naar 100%
        public void StepImagePercent(int dir)
        {
            if (selected == null || selected.Tool != Tool.Image) return;
            Bitmap b = ImageStore.Get(selected.Text);
            float w = Render.Bounds(selected).Width;
            if (b == null || b.Width < 1 || w < 1) return;
            int bw = b.Width;   // b kan tijdens het opnieuw tekenen uit het geheugen gaan (veel afbeeldingen): de maat nu onthouden
            float now = w * 100f / bw;
            int target = 100;
            if (dir > 0) { target = ImageSteps[ImageSteps.Length - 1]; foreach (int st in ImageSteps) if (st > now + 0.5f) { target = st; break; } }
            else if (dir < 0) { target = ImageSteps[0]; for (int i = ImageSteps.Length - 1; i >= 0; i--) if (ImageSteps[i] < now - 0.5f) { target = ImageSteps[i]; break; } }
            if (Math.Abs(target - now) < 0.5f) return;
            ScaleSelected(target / now);
            // precies op het getal uitkomen (de grootte heeft een onder- en bovengrens, en hoekpunten worden afgerond)
            if (selected == null) return;
            float want = bw * target / 100f, got = Render.Bounds(selected).Width;
            if (got >= 1 && Math.Abs(got - want) >= 0.5f && Math.Abs(got - want) < want * 0.05f) ScaleSelected(want / got, true);
        }

        static PointF Center(RectangleF r) { return new PointF(r.X + r.Width / 2, r.Y + r.Height / 2); }

        // Groter of kleiner maken rond een vast punt
        static void ScaleStroke(Stroke s, float f, PointF about)
        {
            if (s.Tool == Tool.Text)
            {
                float f0 = f;
                s.FontSize = Math.Max(8, Math.Min(400, s.FontSize * f));
                Render.ScaleHoles(s, f0, about);
                PointF p = s.Pts[0];
                s.Pts[0] = new PointF(about.X + (p.X - about.X) * f, about.Y + (p.Y - about.Y) * f);
                return;
            }
            if (s.Tool == Tool.Stamp)
            {
                float z = s.FontSize > 0 ? s.FontSize : Render.StampSize(s.Width);
                s.FontSize = Math.Max(10, Math.Min(400, z * f));
                if (s.Pts.Count > 0) Render.ScaleHoles(s, f, s.Pts[0]);   // een stempel wordt groter rond zijn eigen plek
                return;
            }
            if (s.Tool == Tool.Image && s.Pts.Count >= 2)
            {
                // een afbeelding nooit kleiner dan 16 pixels en nooit groter dan 3 keer alle schermen samen
                RectangleF b = Render.Bounds(s);
                Rectangle all = SystemInformation.VirtualScreen;
                float minF = 16f / Math.Max(1f, Math.Min(b.Width, b.Height)), maxF = 3f * Math.Max(all.Width, all.Height) / Math.Max(1f, Math.Max(b.Width, b.Height));
                f = Math.Max(minF, Math.Min(maxF, f));
            }
            for (int i = 0; i < s.Pts.Count; i++)
            {
                PointF p = s.Pts[i];
                s.Pts[i] = new PointF(about.X + (p.X - about.X) * f, about.Y + (p.Y - about.Y) * f);
            }
            Render.ScaleHoles(s, f, about);
        }

        public void ToggleOutlineSelected()
        {
            if (!SelectionCanOutline) return;   // kalligrafie en lijnen met druk krijgen geen rand (die past niet om een wisselende dikte)
            EditSelected();
            selected.Outline = !selected.Outline;
            if (selected.Outline) { selected.OutlineWidth = Cfg.OutlineWidth; selected.OutlineColor = Cfg.OutlineColor; }
            Rebuild();
            if (toolbar != null) toolbar.ShowMiniBar(SelectionScreenRect(), true);
        }

        public void SendSelectedToBack()
        {
            if (group != null) { GroupToBack(); return; }
            if (selected == null || strokes.IndexOf(selected) == 0) return;
            Checkpoint();
            strokes.Remove(selected);
            strokes.Insert(0, selected);
            Deselect();   // dan pak je met de volgende klik wat er nu bovenop ligt
            Rebuild();
        }

        public void BringSelectedToFront()
        {
            if (group != null) { GroupToFront(); return; }
            if (selected == null || strokes.IndexOf(selected) == strokes.Count - 1) return;
            Checkpoint();
            strokes.Remove(selected);
            strokes.Add(selected);
            Rebuild();
        }

        // Klik je in de buurt van een hoekje van de selectie? Dan maak je hem groter of kleiner.
        int CornerAt(PointF p)
        {
            if (selected == null && group == null) return -1;
            RectangleF r = SelectionBox();
            PointF[] c = { r.Location, new PointF(r.Right, r.Top), new PointF(r.Left, r.Bottom), new PointF(r.Right, r.Bottom) };
            for (int i = 0; i < 4; i++) if (Math.Abs(p.X - c[i].X) <= 9 && Math.Abs(p.Y - c[i].Y) <= 9) return i;
            return -1;
        }

        Stroke lastDot;
        DateTime lastDotAt = DateTime.MinValue;
        bool skipDoubleClick;

        // Het puntje van de eerste klik van een dubbelklik (of null)
        Stroke FirstClickDot()
        {
            if (lastDot == null || (DateTime.Now - lastDotAt).TotalMilliseconds > 800) return null;
            if (!strokes.Contains(lastDot) && !fading.Contains(lastDot)) return null;
            RectangleF b = Render.Bounds(lastDot);
            float w = lastDot.Tool == Tool.Marker ? Render.MarkerWidth(lastDot.Width) : lastDot.Width;
            return b.Width <= w + 8 && b.Height <= w + 8 ? lastDot : null;
        }

        void RemoveDot(Stroke dot)
        {
            if (dot == null) return;
            Rectangle area = StrokeBounds(dot);
            if (fading.Remove(dot)) { pendingDirty = U(pendingDirty, area); }
            else if (strokes.Remove(dot))
            {
                if (undo.Count > 0) undo.RemoveAt(undo.Count - 1);
                rebuildArea = U(rebuildArea, area);
                MarkChanged();
            }
            lastDot = null;
        }

        Stroke TopHit(PointF p, Stroke skip)
        {
            for (int i = strokes.Count - 1; i >= 0; i--)
                if (strokes[i] != skip && Render.Hit(strokes[i], p, 6)) return strokes[i];
            return null;
        }

        Stroke TopHit(PointF p)
        {
            for (int i = strokes.Count - 1; i >= 0; i--)
                if (Render.Hit(strokes[i], p, 6)) return strokes[i];
            return null;
        }

        // ---------- afbeeldingen: plakken (Ctrl+V) of kiezen in de verkenner (de knop Afbeelding)
        static readonly string[] ImageExts = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff" };

        // Ctrl+V tijdens het tekenen: een gekopieerde afbeelding, een schermknipsel of een gekopieerd plaatjesbestand
        public void PasteImage()
        {
            if (NeedPro(Toolbar.NameOf("afbeelding"))) return;
            try
            {
                Bitmap bmp = null;
                // eerst als PNG (dan blijft een doorzichtige achtergrond doorzichtig), anders als gewone afbeelding
                try
                {
                    MemoryStream pngData = Clipboard.GetData("PNG") as MemoryStream;
                    if (pngData != null) using (Image im = Image.FromStream(pngData)) if ((long)im.Width * im.Height <= 40000000L) bmp = new Bitmap(im);
                }
                catch { bmp = null; }
                if (bmp == null && Clipboard.ContainsImage()) using (Image im = Clipboard.GetImage()) if (im != null && (long)im.Width * im.Height <= 40000000L) bmp = new Bitmap(im);
                if (bmp == null && Clipboard.ContainsFileDropList())
                    foreach (string f in Clipboard.GetFileDropList())
                        if (Array.IndexOf(ImageExts, Path.GetExtension(f).ToLowerInvariant()) >= 0) { bmp = LoadImageFile(f); if (bmp != null) break; }
                if (bmp == null) { if (toolbar != null) toolbar.ShowToast(L.T("Er staat geen afbeelding op het klembord"), "", null, "info"); return; }
                using (bmp) AddImage(bmp, "plakken");
            }
            catch (Exception ex) { Log.Error("Afbeelding plakken", ex); if (toolbar != null) toolbar.ShowToast(L.T("Plakken lukte niet"), "", null, "info"); }
        }

        // Kleur kiezen met het venster van Windows, altijd bovenop (ook boven het bord). false = niet gekozen.
        public bool PickColor(Color start, out Color picked)
        {
            picked = start;
            if (ChoosingImage) return false;
            ChoosingImage = true;   // de Esc in het venster is niet voor de tekenlaag, en de tekenlaag duwt het venster niet weg
            Form owner = null;
            try
            {
                owner = new Form();
                owner.FormBorderStyle = FormBorderStyle.None; owner.ShowInTaskbar = false; owner.TopMost = true;
                owner.StartPosition = FormStartPosition.Manual; owner.Size = new Size(1, 1); owner.Opacity = 0;
                Point m = Control.MousePosition; owner.Location = new Point(m.X, m.Y);
                owner.Show();
                using (ColorDialog cd = new ColorDialog())
                {
                    cd.FullOpen = true; cd.Color = start;
                    if (cd.ShowDialog(owner) != DialogResult.OK) return false;
                    picked = cd.Color;
                    return true;
                }
            }
            catch (Exception ex) { Log.Error("Kleur kiezen", ex); return false; }
            finally
            {
                ChoosingImage = false;
                if (owner != null) { try { owner.Close(); owner.Dispose(); } catch { } }
            }
        }

        // De knop Afbeelding: de verkenner, altijd bovenop (ook boven het bord), om een plaatje te kiezen
        public bool ChoosingImage;
        public void ChooseImage()
        {
            if (NeedPro(Toolbar.NameOf("afbeelding"))) return;
            if (ChoosingImage) return;
            ChoosingImage = true;
            Form owner = null;
            try
            {
                // een onzichtbaar venster dat bovenop staat: dan staat de verkenner er ook bovenop
                owner = new Form();
                owner.FormBorderStyle = FormBorderStyle.None; owner.ShowInTaskbar = false; owner.TopMost = true;
                owner.StartPosition = FormStartPosition.Manual; owner.Size = new Size(1, 1); owner.Opacity = 0;
                Point m = Control.MousePosition; owner.Location = new Point(m.X, m.Y);
                owner.Show();
                using (OpenFileDialog dlg = new OpenFileDialog())
                {
                    dlg.Title = L.T("Afbeelding toevoegen");
                    dlg.Filter = L.T("Afbeeldingen") + "|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff|" + L.T("Alle bestanden") + "|*.*";
                    try { dlg.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures); } catch { }
                    if (dlg.ShowDialog(owner) != DialogResult.OK) return;
                    Bitmap bmp = LoadImageFile(dlg.FileName);
                    if (bmp == null) { if (toolbar != null) toolbar.ShowToast(L.T("Deze afbeelding kan NexusPen niet openen"), "", null, "info"); return; }
                    using (bmp) AddImage(bmp, "verkenner");
                }
            }
            catch (Exception ex) { Log.Error("Afbeelding kiezen", ex); }
            finally
            {
                ChoosingImage = false;
                if (owner != null) { try { owner.Close(); owner.Dispose(); } catch { } }
            }
        }

        // Foto van een telefoon: de stand (staand of liggend) staat in de foto zelf. Die toepassen, dan staat hij rechtop.
        static void Upright(Image src, Bitmap b)
        {
            try
            {
                if (Array.IndexOf(src.PropertyIdList, 0x0112) < 0) return;
                int o = src.GetPropertyItem(0x0112).Value[0];
                RotateFlipType t = o == 3 ? RotateFlipType.Rotate180FlipNone : o == 6 ? RotateFlipType.Rotate90FlipNone : o == 8 ? RotateFlipType.Rotate270FlipNone
                    : o == 2 ? RotateFlipType.RotateNoneFlipX : o == 4 ? RotateFlipType.RotateNoneFlipY : o == 5 ? RotateFlipType.Rotate90FlipX : o == 7 ? RotateFlipType.Rotate270FlipX : RotateFlipType.RotateNoneFlipNone;
                if (t != RotateFlipType.RotateNoneFlipNone) b.RotateFlip(t);
            }
            catch { }
        }

        static Bitmap LoadImageFile(string path)
        {
            try
            {
                if (new FileInfo(path).Length > 60L * 1024 * 1024) return null;   // te groot
                using (MemoryStream ms = new MemoryStream(File.ReadAllBytes(path)))
                using (Image im = Image.FromStream(ms, false, false))   // eerst alleen de maat lezen
                {
                    if ((long)im.Width * im.Height > 40000000L) return null;   // meer dan 40 megapixels: te zwaar
                    Bitmap b = new Bitmap(im);
                    Upright(im, b);
                    return b;
                }
            }
            catch (Exception ex) { Log.Error("Afbeelding openen", ex); return null; }
        }

        // Op het scherm (of bord) zetten: onder je inkt, in het midden van waar je muis is, nooit groter dan ruim 2/3 van het scherm.
        // Een heel grote foto wordt eerst kleiner gemaakt (tot schermformaat), dan blijft NexusPen soepel.
        public Stroke AddImage(Bitmap src, string how)
        {
            Program.Busy(10);   // een grote foto verkleinen en bewaren mag even duren
            Point mouse = Control.MousePosition;
            Rectangle wa = Screen.FromPoint(mouse).WorkingArea;
            Rectangle act = ActiveArea();
            if (act.Width > 0) { wa = act; wa.Offset(vs.X, vs.Y); if (!wa.Contains(mouse)) mouse = new Point(wa.X + wa.Width / 2, wa.Y + wa.Height / 2); }
            int maxSide = Math.Max(wa.Width, wa.Height);
            Bitmap bmp = src;
            bool scaled = false;
            if (src.Width > maxSide || src.Height > maxSide)
            {
                float k = Math.Min((float)maxSide / src.Width, (float)maxSide / src.Height);
                bmp = new Bitmap(Math.Max(1, (int)(src.Width * k)), Math.Max(1, (int)(src.Height * k)));
                using (Graphics g = Graphics.FromImage(bmp)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.Half; g.DrawImage(src, 0, 0, bmp.Width, bmp.Height); }
                scaled = true;
            }
            try
            {
                string id = ImageStore.Save(bmp);
                // grootte op het scherm: echte grootte, maar hooguit 70% van het scherm
                float fit = Math.Min(1f, Math.Min(wa.Width * 0.7f / bmp.Width, wa.Height * 0.7f / bmp.Height));
                float w = bmp.Width * fit, h = bmp.Height * fit;
                float cx = Math.Max(wa.Left + w / 2, Math.Min(wa.Right - w / 2, mouse.X)) - vs.X, cy = Math.Max(wa.Top + h / 2, Math.Min(wa.Bottom - h / 2, mouse.Y)) - vs.Y;
                Stroke st = new Stroke();
                st.Tool = Tool.Image; st.Text = id; st.Width = 1; st.Color = Color.Black;
                float x0 = (float)Math.Round(cx - w / 2), y0 = (float)Math.Round(cy - h / 2);   // op hele pixels: scherp
                st.Pts.Add(new PointF(x0, y0)); st.Pts.Add(new PointF(x0 + (float)Math.Round(w), y0 + (float)Math.Round(h)));
                CloseTextInput(true);
                // eerst naar Selecteren (zet tekenen aan, en daarmee de goede lijst: scherm of bordpagina), dan pas de afbeelding erin
                SetTool(Tool.Select);
                if (!StrokesVisible) StrokesVisible = true;
                Checkpoint();
                // onder alle inkt, boven eerdere afbeeldingen: zo schrijf je er meteen overheen
                int at = 0; while (at < strokes.Count && strokes[at].Tool == Tool.Image) at++;
                strokes.Insert(at, st);
                MarkChanged();
                SelectStroke(st);   // meteen vastpakken: verplaatsen of aan een hoekje groter of kleiner maken
                Rebuild(); RenderFrame();
                if (toolbar != null) toolbar.ShowMiniBar(SelectionScreenRect());
                Usage.Log("afbeelding", how, bmp.Width + "x" + bmp.Height + (scaled ? " (kleiner gemaakt)" : ""));   // alleen de maat, nooit de inhoud
                return st;
            }
            finally { if (scaled) bmp.Dispose(); }
        }
    }
}
