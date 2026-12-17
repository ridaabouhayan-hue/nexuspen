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
        }

        public void Deselect()
        {
            quietMove = false;   // stil verplaatsen van een tekst is hiermee ook klaar
            if (selected == null) return;
            selected = null;
            dragging = false;
            if (lifted) { lifted = false; Rebuild(); }
            dirty = true;
            if (toolbar != null) toolbar.HideMiniBar();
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
            if (selected == null) return;
            Checkpoint();
            strokes.Remove(selected);
            Deselect();
            Rebuild();
        }

        public void DuplicateSelected()
        {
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

        static PointF Center(RectangleF r) { return new PointF(r.X + r.Width / 2, r.Y + r.Height / 2); }

        // Groter of kleiner maken rond een vast punt
        static void ScaleStroke(Stroke s, float f, PointF about)
        {
            if (s.Tool == Tool.Text)
            {
                s.FontSize = Math.Max(8, Math.Min(400, s.FontSize * f));
                PointF p = s.Pts[0];
                s.Pts[0] = new PointF(about.X + (p.X - about.X) * f, about.Y + (p.Y - about.Y) * f);
                return;
            }
            if (s.Tool == Tool.Stamp)
            {
                float z = s.FontSize > 0 ? s.FontSize : Render.StampSize(s.Width);
                s.FontSize = Math.Max(10, Math.Min(400, z * f));
                return;
            }
            for (int i = 0; i < s.Pts.Count; i++)
            {
                PointF p = s.Pts[i];
                s.Pts[i] = new PointF(about.X + (p.X - about.X) * f, about.Y + (p.Y - about.Y) * f);
            }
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
            if (selected == null || strokes.IndexOf(selected) == 0) return;
            Checkpoint();
            strokes.Remove(selected);
            strokes.Insert(0, selected);
            Deselect();   // dan pak je met de volgende klik wat er nu bovenop ligt
            Rebuild();
        }

        public void BringSelectedToFront()
        {
            if (selected == null || strokes.IndexOf(selected) == strokes.Count - 1) return;
            Checkpoint();
            strokes.Remove(selected);
            strokes.Add(selected);
            Rebuild();
        }

        // Klik je in de buurt van een hoekje van de selectie? Dan maak je hem groter of kleiner.
        int CornerAt(PointF p)
        {
            if (selected == null) return -1;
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
            try
            {
                Bitmap bmp = null;
                if (Clipboard.ContainsImage()) using (Image im = Clipboard.GetImage()) if (im != null) bmp = new Bitmap(im);
                if (bmp == null && Clipboard.ContainsFileDropList())
                    foreach (string f in Clipboard.GetFileDropList())
                        if (Array.IndexOf(ImageExts, Path.GetExtension(f).ToLowerInvariant()) >= 0) { bmp = LoadImageFile(f); if (bmp != null) break; }
                if (bmp == null) { if (toolbar != null) toolbar.ShowToast(L.T("Er staat geen afbeelding op het klembord"), "", null, "info"); return; }
                using (bmp) AddImage(bmp, "plakken");
            }
            catch (Exception ex) { Log.Error("Afbeelding plakken", ex); if (toolbar != null) toolbar.ShowToast(L.T("Plakken lukte niet"), "", null, "info"); }
        }

        // De knop Afbeelding: de verkenner, altijd bovenop (ook boven het bord), om een plaatje te kiezen
        public bool ChoosingImage;
        public void ChooseImage()
        {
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

        static Bitmap LoadImageFile(string path)
        {
            try
            {
                if (new FileInfo(path).Length > 60L * 1024 * 1024) return null;   // te groot
                using (MemoryStream ms = new MemoryStream(File.ReadAllBytes(path)))
                using (Image im = Image.FromStream(ms)) return new Bitmap(im);
            }
            catch (Exception ex) { Log.Error("Afbeelding openen", ex); return null; }
        }

        // Op het scherm (of bord) zetten: onder je inkt, in het midden van waar je muis is, nooit groter dan ruim 2/3 van het scherm.
        // Een heel grote foto wordt eerst kleiner gemaakt (tot schermformaat), dan blijft NexusPen soepel.
        public void AddImage(Bitmap src, string how)
        {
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
                st.Pts.Add(new PointF(cx - w / 2, cy - h / 2)); st.Pts.Add(new PointF(cx + w / 2, cy + h / 2));
                CloseTextInput(true);
                if (!StrokesVisible) StrokesVisible = true;
                Checkpoint();
                // onder alle inkt, boven eerdere afbeeldingen: zo schrijf je er meteen overheen
                int at = 0; while (at < strokes.Count && strokes[at].Tool == Tool.Image) at++;
                strokes.Insert(at, st);
                MarkChanged();
                SetTool(Tool.Select); SelectStroke(st);   // meteen vastpakken: verplaatsen of aan een hoekje groter of kleiner maken
                Rebuild(); RenderFrame();
                if (toolbar != null) toolbar.ShowMiniBar(SelectionScreenRect());
                Usage.Log("afbeelding", how, bmp.Width + "x" + bmp.Height + (scaled ? " (kleiner gemaakt)" : ""));   // alleen de maat, nooit de inhoud
            }
            finally { if (scaled) bmp.Dispose(); }
        }
    }
}
