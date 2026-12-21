using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace NexusPen
{
    // Deel van de tekenlaag (Overlay): meerdere dingen tegelijk selecteren.
    // Een gebied slepen (alles wat er helemaal in valt), Shift + klik (eentje erbij of eraf) of Ctrl+A (alles).
    // Tijdens verplaatsen en groter of kleiner maken wordt de groep een keer als plaatje getekend en daarna alleen nog
    // door Windows verschoven of opgerekt (soepel); bij loslaten worden de echte lijnen, teksten en afbeeldingen aangepast.
    partial class Overlay
    {
        List<Stroke> group;                                   // null = geen groep (dan geldt 'selected' zoals altijd)
        readonly HashSet<Stroke> groupSet = new HashSet<Stroke>();

        // een gebied trekken
        bool banding, bandAdd;
        PointF bandFrom, bandTo;

        // verplaatsen, groter of kleiner maken van de groep
        bool groupMoving, groupResizing, groupWheeling, groupMoved;
        PointF groupDragLast, gAnchor;
        float gdx, gdy, gf = 1f, gResizeStartDist;
        DateTime gWheelAt, lastGroupNudge = DateTime.MinValue;
        Rectangle gSpriteRect;
        Render.QuickStretch groupSprite;

        public int GroupCount { get { return group == null ? 0 : group.Count; } }
        bool GroupLifting { get { return groupMoving || groupResizing || groupWheeling; } }

        // Ligt dit ding nu 'opgetild' (dan staat het niet in de vaste laag, maar wordt het los getekend)?
        bool IsLifted(Stroke s) { return lifted && (s == selected || (group != null && groupSet.Contains(s))); }

        RectangleF GroupBounds()
        {
            RectangleF r = RectangleF.Empty;
            if (group == null) return r;
            foreach (Stroke s in group)
            {
                RectangleF b = Render.Bounds(s);
                r = r.IsEmpty ? b : RectangleF.Union(r, b);
            }
            return r;
        }

        // de groep zoals hij er nu uitziet (tijdens het slepen of vergroten al verschoven of opgerekt)
        RectangleF Tf(RectangleF r)
        {
            float x0 = gAnchor.X + (r.Left - gAnchor.X) * gf + gdx, y0 = gAnchor.Y + (r.Top - gAnchor.Y) * gf + gdy;
            float x1 = gAnchor.X + (r.Right - gAnchor.X) * gf + gdx, y1 = gAnchor.Y + (r.Bottom - gAnchor.Y) * gf + gdy;
            return RectangleF.FromLTRB(Math.Min(x0, x1), Math.Min(y0, y1), Math.Max(x0, x1), Math.Max(y0, y1));
        }

        RectangleF GroupBox()
        {
            RectangleF r = GroupBounds();
            if (GroupLifting) r = Tf(r);
            r.Inflate(7, 7);
            return r;
        }

        // ---- kiezen
        void SelectGroup(List<Stroke> list)
        {
            // in de volgorde waarin ze op het scherm liggen (onderste eerst)
            List<Stroke> sorted = new List<Stroke>();
            foreach (Stroke s in strokes) if (list.Contains(s) && !sorted.Contains(s)) sorted.Add(s);
            Deselect();
            if (sorted.Count == 0) return;
            if (sorted.Count == 1) { SelectStroke(sorted[0]); return; }
            group = sorted;
            groupSet.Clear(); foreach (Stroke s in group) groupSet.Add(s);
            wheelAcc = 0;
            dirty = true;
            if (toolbar != null) toolbar.ShowMiniBar(SelectionScreenRect());
            if (Cfg.ShortcutMode == 2) PokeHooks();
        }

        // de groep loslaten (zonder iets te veranderen)
        void ClearGroup()
        {
            if (group == null) return;
            bool wasLifted = lifted;
            StopGroupLift();
            group = null; groupSet.Clear();
            if (wasLifted) Rebuild();
            dirty = true;
            if (toolbar != null) toolbar.HideMiniBar();
            if (Cfg.ShortcutMode == 2) PokeHooks();
        }

        // alleen wat nog echt op deze pagina ligt (na wisselen van pagina of bord kan het iets anders zijn)
        bool PruneGroup()
        {
            if (group == null) return false;
            group.RemoveAll(delegate(Stroke s) { return !strokes.Contains(s); });
            groupSet.Clear(); foreach (Stroke s in group) groupSet.Add(s);
            if (group.Count == 0) { ClearGroup(); return false; }
            return true;
        }

        // gum: hele lijn (0) of alleen wat je raakt (1); kiest meteen de gum
        public void SetEraserMode(int m)
        {
            Cfg.EraserMode = m == 1 ? 1 : 0; Cfg.Save();
            SetTool(Tool.Eraser);
            if (toolbar != null) toolbar.Refresh2();
            Usage.Log("instelling", "gum", m == 1 ? "stukje" : "hele lijn");
        }

        public void SelectAll()
        {
            if (!DrawMode || !StrokesVisible) return;
            CloseTextInput(true);
            if (CurrentTool != Tool.Select) SetTool(Tool.Select);
            SelectGroup(new List<Stroke>(strokes));
            if (group != null) Usage.Log("selecteren", "alles", group.Count.ToString());
        }

        // ---- een wijziging aan de groep: eerst een kopie van alles, zodat Ongedaan maken de oude toestand terugzet
        void EditGroup()
        {
            Checkpoint();
            for (int i = 0; i < group.Count; i++)
            {
                int at = strokes.IndexOf(group[i]);
                Stroke c = group[i].Clone();
                if (at >= 0) strokes[at] = c;
                group[i] = c;
            }
            groupSet.Clear(); foreach (Stroke s in group) groupSet.Add(s);
        }

        // Groter of kleiner maken in een groep: alles samen, ook de dikte van lijnen en de grootte van tekst (zoals een plaatje)
        static void GroupScaleStroke(Stroke s, float f, PointF about)
        {
            for (int i = 0; i < s.Pts.Count; i++)
            {
                PointF p = s.Pts[i];
                s.Pts[i] = new PointF(about.X + (p.X - about.X) * f, about.Y + (p.Y - about.Y) * f);
            }
            Render.ScaleHoles(s, f, about);
            if (s.Tool == Tool.Text) s.FontSize = Math.Max(4, Math.Min(800, s.FontSize * f));
            else if (s.Tool == Tool.Stamp) { float z = s.FontSize > 0 ? s.FontSize : Render.StampSize(s.Width); s.FontSize = Math.Max(6, Math.Min(800, z * f)); }
            else if (s.Tool != Tool.Image) s.Width = Math.Max(1, Math.Min(Settings.MaxWidth * 4, s.Width * f));
        }

        // hoe ver mag het: nooit kleiner dan 16 pixels, nooit groter dan 3 keer alle schermen
        float ClampGroupScale(float f, RectangleF box)
        {
            Rectangle all = SystemInformation.VirtualScreen;
            float minF = 16f / Math.Max(1f, Math.Min(box.Width, box.Height));
            float maxF = 3f * Math.Max(all.Width, all.Height) / Math.Max(1f, Math.Max(box.Width, box.Height));
            return Math.Max(minF, Math.Min(maxF, f));
        }

        // ---- optillen: de groep een keer als plaatje tekenen, dan kan Windows hem snel verschuiven en oprekken
        void StartGroupLift()
        {
            StopGroupLift();
            gdx = gdy = 0; gf = 1;
            Rectangle r = Rectangle.Empty;
            foreach (Stroke s in group) { Rectangle b = StrokeBounds(s); r = r.IsEmpty ? b : Rectangle.Union(r, b); }
            r.Intersect(new Rectangle(0, 0, committed.Width, committed.Height));
            if (r.Width > 0 && r.Height > 0)
            {
                try
                {
                    using (Bitmap bmp = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppPArgb))
                    {
                        using (Graphics g = Graphics.FromImage(bmp))
                        {
                            Render.Setup(g);
                            foreach (Stroke s in group)
                            {
                                Stroke c = s.Clone();
                                Render.Move(c, -r.X, -r.Y);
                                SafeDraw(g, c, 1f);
                            }
                        }
                        groupSprite = Render.QuickStretch.From(bmp, true);
                    }
                }
                catch (Exception ex) { Quiet("Groep optillen", ex); groupSprite = null; }
            }
            gSpriteRect = r;
            if (groupSprite == null) return;   // lukt niet (heel groot): dan gewoon de lijnen zelf aanpassen, iets minder soepel
            lifted = true;
            Rebuild();   // een keer: de vaste laag zonder de groep
            if (toolbar != null) toolbar.HideMiniBar();
        }

        void StopGroupLift()
        {
            if (groupSprite != null) { groupSprite.Dispose(); groupSprite = null; }
            groupMoving = groupResizing = groupWheeling = false;
            gdx = gdy = 0; gf = 1;
            lifted = false;
        }

        // klaar met slepen of vergroten: de echte lijnen, teksten en afbeeldingen op hun nieuwe plek zetten
        void EndGroupLift()
        {
            if (group == null) { StopGroupLift(); return; }
            bool changed = Math.Abs(gdx) > 0.01f || Math.Abs(gdy) > 0.01f || Math.Abs(gf - 1) > 0.0001f;
            float f = gf, dx = gdx, dy = gdy; PointF a = gAnchor;
            StopGroupLift();
            if (changed && PruneGroup())
            {
                EditGroup();
                foreach (Stroke s in group)
                {
                    if (Math.Abs(f - 1) > 0.0001f) GroupScaleStroke(s, f, a);
                    if (Math.Abs(dx) > 0.01f || Math.Abs(dy) > 0.01f) Render.Move(s, dx, dy);
                }
                MarkChanged();
            }
            Rebuild();
            dirty = true;
            if (group != null && toolbar != null) toolbar.ShowMiniBar(SelectionScreenRect());
        }

        // ---- muis
        // true = de groep (of het gebied trekken) heeft de klik afgehandeld
        bool GroupMouseDown(PointF p, bool shift)
        {
            if (groupWheeling) EndGroupLift();
            if (shift)
            {
                Stroke hit = TopHit(p);
                if (hit != null)
                {
                    // eentje erbij of eraf
                    List<Stroke> list = group != null ? new List<Stroke>(group) : new List<Stroke>();
                    if (group == null && selected != null) list.Add(selected);
                    if (list.Contains(hit)) list.Remove(hit); else list.Add(hit);
                    SelectGroup(list);
                    return true;
                }
                StartBand(p, true);
                return true;
            }
            if (group == null) return false;
            if (!PruneGroup()) return false;
            int corner = CornerAt(p);
            RectangleF box = GroupBox();
            if (corner >= 0)
            {
                PointF[] c = { box.Location, new PointF(box.Right, box.Top), new PointF(box.Left, box.Bottom), new PointF(box.Right, box.Bottom) };
                PointF anchorBox = c[3 - corner];
                StartGroupLift();
                gAnchor = anchorBox;
                gResizeStartDist = Math.Max(4, Dist(p, gAnchor));
                groupResizing = true;
                if (groupSprite == null) groupResizing = false;   // kon niet optillen: niets doen (min en plus in het balkje werken wel)
                return true;
            }
            if (box.Contains(p))
            {
                groupMoving = true; groupMoved = false; groupDragLast = p;
                if (toolbar != null) toolbar.HideMiniBar();
                return true;
            }
            ClearGroup();   // ergens anders geklikt: de groep los, en verder zoals altijd (iets anders pakken of een gebied trekken)
            return false;
        }

        bool GroupMouseMove(PointF p)
        {
            if (banding) { bandTo = p; RenderSoon(); return true; }
            if (group == null) return false;
            if (groupMoving)
            {
                float dx = p.X - groupDragLast.X, dy = p.Y - groupDragLast.Y;
                if (!groupMoved)
                {
                    if (dx * dx + dy * dy < 9) return true;
                    groupMoved = true;
                    gAnchor = PointF.Empty;
                    StartGroupLift();
                    groupMoving = true;   // StartGroupLift zet alles eerst op nul
                    if (groupSprite == null)
                    {
                        // te groot om op te tillen: gewoon de dingen zelf verschuiven
                        groupMoving = false;
                        NudgeGroup(dx, dy);
                        groupDragLast = p;
                        groupMoving = true; groupMoved = true;
                        return true;
                    }
                }
                if (groupSprite == null) { NudgeGroup(dx, dy); groupDragLast = p; return true; }
                gdx += dx; gdy += dy;
                groupDragLast = p;
                RenderSoon();
                return true;
            }
            if (groupResizing)
            {
                float f = Dist(p, gAnchor) / gResizeStartDist;
                gf = ClampGroupScale(Math.Max(0.05f, f), GroupBounds());
                RenderSoon();
                return true;
            }
            return false;
        }

        bool GroupMouseUp(PointF p)
        {
            if (banding) { FinishBand(); return true; }
            if (group == null) return false;
            if (groupMoving || groupResizing)
            {
                bool liftedNow = groupSprite != null;
                if (liftedNow) EndGroupLift();
                else { groupMoving = groupResizing = false; Rebuild(); if (toolbar != null) toolbar.ShowMiniBar(SelectionScreenRect()); }
                return true;
            }
            return false;
        }

        // ---- een gebied trekken
        void StartBand(PointF p, bool add)
        {
            if (!add) Deselect();
            banding = true; bandAdd = add;
            bandFrom = bandTo = p;
            dirty = true;
        }

        RectangleF BandRect()
        {
            return RectangleF.FromLTRB(Math.Min(bandFrom.X, bandTo.X), Math.Min(bandFrom.Y, bandTo.Y), Math.Max(bandFrom.X, bandTo.X), Math.Max(bandFrom.Y, bandTo.Y));
        }

        void FinishBand()
        {
            RectangleF r = BandRect();
            banding = false;
            dirty = true;
            pendingDirty = U(pendingDirty, Clip(RectangleF.Inflate(r, 4, 4)));
            if (r.Width < 4 && r.Height < 4) return;   // gewoon een klik op een lege plek
            List<Stroke> list = new List<Stroke>();
            if (bandAdd) { if (group != null) list.AddRange(group); else if (selected != null) list.Add(selected); }
            foreach (Stroke s in strokes)
                if (!list.Contains(s) && BandTouches(s, r)) list.Add(s);   // alles wat het gebied raakt
            if (list.Count == 0) return;
            SelectGroup(list);
            if (group != null) Usage.Log("selecteren", "gebied", group.Count.ToString());
        }

        // Raakt het gebied dit ding? Een lijn of pijl alleen als het gebied de lijn zelf raakt (niet de lege ruimte eromheen).
        static bool BandTouches(Stroke s, RectangleF r)
        {
            if (s.Pts.Count == 0) return false;
            RectangleF b = Render.Bounds(s);
            if (!r.IntersectsWith(RectangleF.Inflate(b, 1, 1))) return false;
            if (s.Tool == Tool.Pen || s.Tool == Tool.Marker || s.Tool == Tool.Line || s.Tool == Tool.Arrow)
            {
                RectangleF rr = RectangleF.Inflate(r, s.Width / 2, s.Width / 2);   // de dikte van de lijn telt mee
                if (s.Pts.Count == 1) return rr.Contains(s.Pts[0]);
                PointF a = s.Pts[0], z = s.Pts[s.Pts.Count - 1];
                if (s.Tool == Tool.Line || s.Tool == Tool.Arrow) return SegmentTouches(a, z, rr);
                for (int i = 1; i < s.Pts.Count; i++) if (SegmentTouches(s.Pts[i - 1], s.Pts[i], rr)) return true;
                return false;
            }
            return true;   // tekst, stempel, afbeelding, rechthoek, cirkel: het vlak raakt
        }

        // Raakt het lijnstuk a-b de rechthoek? Het lijnstuk wordt bijgeknipt tot de rechthoek (Liang-Barsky):
        // blijft er iets over, dan raakt het. Werkt ook als de lijn precies door een hoek gaat.
        static bool SegmentTouches(PointF a, PointF b, RectangleF r)
        {
            float dx = b.X - a.X, dy = b.Y - a.Y, t0 = 0, t1 = 1;
            float[] p = { -dx, dx, -dy, dy };
            float[] q = { a.X - r.Left, r.Right - a.X, a.Y - r.Top, r.Bottom - a.Y };
            for (int i = 0; i < 4; i++)
            {
                if (Math.Abs(p[i]) < 1e-6f) { if (q[i] < 0) return false; continue; }
                float t = q[i] / p[i];
                if (p[i] < 0) { if (t > t1) return false; if (t > t0) t0 = t; }
                else { if (t < t0) return false; if (t < t1) t1 = t; }
            }
            return t0 <= t1;
        }

        void DrawBand(Graphics g)
        {
            RectangleF r = BandRect();
            if (r.Width < 1 && r.Height < 1) return;
            Color acc = Theme.Accent;
            using (SolidBrush b = new SolidBrush(Color.FromArgb(28, acc))) g.FillRectangle(b, r);
            using (Pen p = new Pen(Color.FromArgb(150, 0, 0, 0), 3)) g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height);
            using (Pen p = new Pen(acc, 1.6f)) { p.DashPattern = new float[] { 4, 3 }; g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height); }
        }

        // ---- muiswiel op een groep: zoals een hoekje slepen, even na de laatste klik op de echte plek
        void WheelScaleGroup(float f)
        {
            if (!PruneGroup()) return;
            if (!groupWheeling)
            {
                StartGroupLift();
                if (groupSprite == null) { ScaleGroupStep(f); return; }
                RectangleF b = GroupBounds();
                gAnchor = new PointF(b.X + b.Width / 2, b.Y + b.Height / 2);
                groupWheeling = true;
            }
            gf = ClampGroupScale(gf * f, GroupBounds());
            gWheelAt = DateTime.Now;
            RenderSoon();
        }

        // ---- knoppen en toetsen
        public void ScaleGroupStep(float f)
        {
            if (!PruneGroup()) return;
            RectangleF b = GroupBounds();
            f = ClampGroupScale(f, b);
            PointF c = new PointF(b.X + b.Width / 2, b.Y + b.Height / 2);
            EditGroup();
            foreach (Stroke s in group) GroupScaleStroke(s, f, c);
            MarkChanged();
            Rebuild();
            if (toolbar != null) toolbar.ShowMiniBar(SelectionScreenRect(), toolbar.MouseOverMiniBar);
        }

        // met de pijltjes schuiven (snel achter elkaar = een stap bij Ongedaan maken)
        void NudgeGroup(float dx, float dy)
        {
            if (!PruneGroup()) return;
            if ((DateTime.Now - lastGroupNudge).TotalMilliseconds > 600) EditGroup(); else MarkChanged();
            lastGroupNudge = DateTime.Now;
            foreach (Stroke s in group) Render.Move(s, dx, dy);
            MarkChanged();
            Rebuild();
            if (toolbar != null && !groupMoving) toolbar.ShowMiniBar(SelectionScreenRect());
        }

        void DeleteGroup()
        {
            if (!PruneGroup()) return;
            Checkpoint();
            foreach (Stroke s in group) strokes.Remove(s);
            ClearGroup();
            MarkChanged();
            Rebuild();
        }

        void DuplicateGroup()
        {
            if (!PruneGroup()) return;
            Checkpoint();
            List<Stroke> copies = new List<Stroke>();
            foreach (Stroke s in group) { Stroke c = s.Clone(); Render.Move(c, 24, 24); strokes.Add(c); copies.Add(c); }
            MarkChanged();
            Rebuild();
            SelectGroup(copies);
        }

        void GroupToFront()
        {
            if (!PruneGroup()) return;
            Checkpoint();
            foreach (Stroke s in group) strokes.Remove(s);
            strokes.AddRange(group);
            MarkChanged();
            Rebuild();
        }

        void GroupToBack()
        {
            if (!PruneGroup()) return;
            Checkpoint();
            foreach (Stroke s in group) strokes.Remove(s);
            strokes.InsertRange(0, group);
            MarkChanged();
            ClearGroup();   // net als bij een ding: met de volgende klik pak je wat er nu bovenop ligt
            Rebuild();
        }
    }
}
