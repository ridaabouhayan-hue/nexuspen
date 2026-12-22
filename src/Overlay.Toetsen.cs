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
        // ---------- toetsenbord (alleen als de tekenlaag actief is, nooit in een tekstvak)
        // Letters die je typt (met accenten en hoofdletters, zoals Windows ze geeft)
        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            if (typing == null) return;
            e.Handled = true;
            if (e.KeyChar < ' ' || e.KeyChar == (char)127) return;
            if ((Control.ModifierKeys & Keys.Alt) != 0 && (Control.ModifierKeys & Keys.Control) == 0) return;   // Alt+letter is geen letter
            ed.Insert(e.KeyChar.ToString());   // vervangt wat geselecteerd is
            TypingChanged();
        }

        // Tijdens het typen doen sneltoetsen niets; alleen deze toetsen
        bool TypingKey(KeyEventArgs e)
        {
            if (typing == null || ed == null) return false;
            bool ctrl = e.Control && !e.Alt, shift = e.Shift;
            bool handled = true;
            switch (e.KeyCode)
            {
                case Keys.Escape:
                    lastEsc = true;
                    // eerst alleen het menu dicht, je typt gewoon verder (het menu kan door dezelfde Esc net al dicht zijn)
                    if (MenuPopup.IsOpen || (DateTime.Now - MenuPopup.ClosedAt).TotalMilliseconds < 400) { MenuPopup.CloseOpen(); return true; }
                    CloseTextInput(true); return true;
                case Keys.Enter:
                    if (ctrl) { CloseTextInput(true); return true; }
                    ed.Insert("\n"); break;
                case Keys.Back: ed.Backspace(ctrl); break;
                case Keys.Delete:
                    // Delete aan het eind van de tekst (er staat niets meer achter het streepje): het hele tekstvak weg
                    // (alleen bij een nieuwe druk: wie Delete vasthoudt om letters te wissen, verliest niet ineens het hele vak)
                    if (!ctrl && !shift && !ed.HasSelection && ed.Caret >= ed.Text.Length) { if (!DeleteStillHeld) DeleteTypingBox(); HoldDelete(); return true; }
                    HoldDelete();
                    ed.Delete(ctrl); break;
                case Keys.Left: ed.Left(ctrl, shift); break;
                case Keys.Right: ed.Right(ctrl, shift); break;
                case Keys.Up: using (TextLayout lay = new TextLayout(typing)) ed.Vertical(-1, shift, lay); break;
                case Keys.Down: using (TextLayout lay = new TextLayout(typing)) ed.Vertical(1, shift, lay); break;
                case Keys.Home: ed.Home(ctrl, shift); break;
                case Keys.End: ed.End(ctrl, shift); break;
                case Keys.A: if (ctrl) ed.SelectAll(); else handled = false; break;
                case Keys.C: if (ctrl) CopyText(false); else handled = false; break;
                case Keys.X: if (ctrl) CopyText(true); else handled = false; break;
                case Keys.V: if (ctrl) PasteText(); else handled = false; break;
                case Keys.Z:
                    if (!ctrl) { handled = false; break; }
                    if (shift) { RedoInTyping(); break; }
                    if (ed.Undo()) { zHeld = true; break; }
                    // niets meer terug te zetten in deze tekst: dan verder terug, zoals in Word.
                    // (bijv. net ergens anders geklikt met Tekst: dan staat er een leeg nieuw vakje, en dat telt niet mee)
                    // Alleen bij een nieuwe druk: Ctrl+Z vasthouden schiet niet door naar eerdere tekeningen.
                    if (zHeld) break;
                    zHeld = true;
                    e.Handled = true; e.SuppressKeyPress = true;
                    UndoPastTyping();
                    return true;
                case Keys.Y: if (ctrl) RedoInTyping(); else handled = false; break;
                case Keys.Oemplus: case Keys.Add: if (ctrl) WheelText(120); else handled = false; break;
                case Keys.OemMinus: case Keys.Subtract: if (ctrl) WheelText(-120); else handled = false; break;
                default: handled = false; break;
            }
            if (handled) { e.Handled = true; e.SuppressKeyPress = true; TypingChanged(); }
            return true;   // tijdens het typen doen sneltoetsen niets; letters komen via OnKeyPress
        }

        void PasteText()
        {
            try
            {
                if (Clipboard.ContainsText())
                {
                    string add = Clipboard.GetText().Replace("\r\n", "\n").Replace('\r', '\n').Replace('\t', ' ');
                    if (add.Length > 2000) add = add.Substring(0, 2000);
                    ed.Insert(add);
                }
            }
            catch (Exception ex) { Log.Error("Plakken", ex); }
        }

        // Rechtermuisknop in de tekst: het gewone menu van Windows (knippen, kopiëren, plakken, alles selecteren)
        void ShowTextMenu(Point screen)
        {
            bool sel = ed.HasSelection, any = ed.Text.Length > 0, paste = false;
            try { paste = Clipboard.ContainsText(); } catch (Exception ex) { Quiet("Klembord lezen", ex); }
            MenuPopup m = new MenuPopup(this);
            Action<Action> run = delegate(Action a) { if (typing == null) return; a(); TypingChanged(); };
            m.Add(L.T("Knippen"), "Ctrl+X", sel ? (Action)delegate { run(delegate { CopyText(true); }); } : null);
            m.Add(L.T("Kopiëren"), "Ctrl+C", sel ? (Action)delegate { run(delegate { CopyText(false); }); } : null);
            m.Add(L.T("Plakken"), "Ctrl+V", paste ? (Action)delegate { run(PasteText); } : null);
            m.AddSeparator();
            m.Add(L.T("Alles selecteren"), "Ctrl+A", any ? (Action)delegate { run(delegate { ed.SelectAll(); }); } : null);
            m.ShowAt(screen);
        }

        void CopyText(bool cut)
        {
            string t = ed.HasSelection ? ed.Selected : ed.Text;
            try { if (t.Length > 0) Clipboard.SetText(t.Replace("\n", "\r\n")); } catch (Exception ex) { Quiet("Klembord schrijven", ex); }
            if (cut && ed.HasSelection) ed.DeleteSelection();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Delete && DeleteStillHeld && typing == null) { HoldDelete(); e.Handled = true; return; }   // herhaling van dezelfde Delete na het weghalen van een tekstvak
            if (TypingKey(e)) return;
            if (!DrawMode) return;   // de tekenlaag kreeg per ongeluk het toetsenbord (bijv. na Instellingen sluiten): toetsen zijn dan voor je eigen programma
            Action a = ShortcutAction(e, false);
            if (a != null) { e.Handled = true; e.SuppressKeyPress = true; a(); }
        }

        // Welke actie hoort bij deze toets? null = geen (dan is de toets voor je eigen programma).
        // toolsOnly: alleen gereedschap en kleuren (als je in een ander programma werkt en nog niet tekent).
        Action ShortcutAction(KeyEventArgs e, bool toolsOnly)
        {
            if (!toolsOnly)
            {
                // op een bord: Ctrl+plus en Ctrl+min zoomen in en uit, Ctrl+0 terug naar 100%
                if (BoardMode != Board.None && e.Control && !e.Alt)
                {
                    Keys k = e.KeyCode;
                    // de + zit op veel toetsenborden onder Shift: Ctrl+Shift+= telt ook
                    int dir = (k == Keys.Oemplus || k == Keys.Add) ? 1 : (!e.Shift && (k == Keys.OemMinus || k == Keys.Subtract)) ? -1 : (!e.Shift && (k == Keys.D0 || k == Keys.NumPad0)) ? 0 : 99;
                    if (dir != 99)
                        return delegate
                        {
                            if (dir == 0) Cfg.BoardZoom = 1;
                            ZoomBoard(dir);
                            if (toolbar != null) toolbar.RefreshBoardPopup();
                            if ((DateTime.Now - lastZoomLog).TotalSeconds > 2) { lastZoomLog = DateTime.Now; Usage.Log("bord", "zoom", "sneltoets"); }
                        };
                }
                // Ctrl+A: alles selecteren (alleen als je muis boven NexusPen staat: anders is het van je eigen programma)
                if (e.Control && !e.Shift && !e.Alt && e.KeyCode == Keys.A && typing == null && DrawMode && StrokesVisible && strokes.Count > 0)
                {
                    Point amp = Control.MousePosition;
                    IntPtr aUnder = W.WindowFromPoint(new W.POINT(amp.X, amp.Y));
                    if (aUnder == overlayHwnd || IsOurs(aUnder)) return delegate { SelectAll(); };
                }
                // een groep: schuiven met de pijltjes, Delete = alles weg
                if (group != null && !GroupLifting && !e.Control && !e.Alt)
                {
                    float gstep = e.Shift ? 10 : 1;
                    float gx = e.KeyCode == Keys.Left ? -gstep : e.KeyCode == Keys.Right ? gstep : 0;
                    float gy = e.KeyCode == Keys.Up ? -gstep : e.KeyCode == Keys.Down ? gstep : 0;
                    if (gx != 0 || gy != 0) return delegate { if (group != null) NudgeGroup(gx, gy); };
                    if (e.KeyCode == Keys.Delete || e.KeyCode == Keys.Back) return delegate { if (group != null) DeleteGroup(); };
                }
                if (selected != null && !dragging && !e.Control && !e.Alt)
                {
                    float step = e.Shift ? 10 : 1;
                    float dx = e.KeyCode == Keys.Left ? -step : e.KeyCode == Keys.Right ? step : 0;
                    float dy = e.KeyCode == Keys.Up ? -step : e.KeyCode == Keys.Down ? step : 0;
                    if (dx != 0 || dy != 0)
                        return delegate
                        {
                            if (selected == null) return;
                            // ingedrukt houden: alleen schuiven; opnieuw tekenen doet de volgende klok-tik (een keer, ook na veel herhalingen)
                            EditGrouped(); Render.Move(selected, dx, dy); nudgeRebuild = true;
                        };
                    if (e.KeyCode == Keys.Delete || e.KeyCode == Keys.Back) return delegate { if (selected != null) DeleteSelected(); };
                }
            }
            // Ctrl+V met een afbeelding op het klembord: op je scherm of bord zetten (alleen als je muis boven NexusPen staat)
            if (!toolsOnly && e.Control && !e.Shift && !e.Alt && e.KeyCode == Keys.V && typing == null && W.ClipboardHasImage())
            {
                Point mp = Control.MousePosition;
                IntPtr under = W.WindowFromPoint(new W.POINT(mp.X, mp.Y));
                if (under == overlayHwnd || IsOurs(under)) return delegate { PasteImage(); };
            }
            string act = Shortcuts.ActionFor(e);
            if (act == null && e.KeyCode == Keys.Z && e.Control && e.Shift && !e.Alt && Shortcuts.Combo("redo").Length > 0) act = "redo";   // Ctrl+Shift+Z werkt ook als Opnieuw
            if (act != null && toolsOnly && (act == "undo" || act == "redo" || act == "opslaan" || act == "kopie")) act = null;   // die horen bij je eigen programma
            if (act != null)
            {
                string a2 = act;
                return delegate
                {
                    Usage.Log("sneltoets", a2, Shortcuts.Combo(a2));
                    switch (a2)
                    {
                        case "pen": SetTool(Tool.Pen); break;
                        case "markeer": SetTool(Tool.Marker); break;
                        case "laser": SetTool(Tool.Laser); break;
                        case "tekst": SetTool(Tool.Text); break;
                        case "gum": SetTool(Tool.Eraser); break;
                        case "selecteer": SetTool(Tool.Select); break;
                        case "lijn": SetTool(Tool.Line); break;
                        case "pijl": SetTool(Tool.Arrow); break;
                        case "rechthoek": SetTool(Tool.Rect); break;
                        case "cirkel": SetTool(Tool.Ellipse); break;
                        case "stempel": SetTool(Tool.Stamp); break;
                        case "focus": ToggleFocus(); break;
                        case "loep": ToggleLoupe(); break;
                        case "bord": ToggleBoard(); break;
                        case "foto": Screenshot(); break;
                        case "undo": Undo(); break;
                        case "redo": Redo(); break;
                        case "opslaan": if (SaveExplicit() && toolbar != null) toolbar.SavedFeedback(); break;
                        case "kopie": DuplicateSelected(); break;
                    }
                };
            }
            int n = Shortcuts.ColorFor(e);
            if (n >= 0) return delegate { if (n < ColorCount) SetColor(n); };
            if (toolsOnly || e.Control || e.Alt) return null;
            // Delete zonder selectie doet niets: alles in een keer weghalen kan alleen met de prullenbak
            if (e.KeyCode == Keys.Oemplus || e.KeyCode == Keys.Add) return delegate { SetWidth(PenWidth + (PenWidth < 6 ? 1 : 2)); };
            if (e.KeyCode == Keys.OemMinus || e.KeyCode == Keys.Subtract) return delegate { SetWidth(PenWidth - (PenWidth <= 6 ? 1 : 2)); };
            return null;
        }

        // ---------- Sneltoetsen overal
        // De tekenlaag krijgt het toetsenbord niet (dan zou je eigen programma stoppen met werken). Daarom kijkt NexusPen
        // met een toetsenbord-haak van Windows mee naar alleen de toetsen die een NexusPen-sneltoets zijn:
        // - tijdens het tekenen: alle sneltoetsen (ook Ctrl+Z, kleuren, dikte), welk programma ook vooraan staat;
        // - als je in een ander programma werkt: alleen Ctrl+Shift + letter of cijfer (gereedschap en kleur), als dat aanstaat.
        // Elke andere toets gaat ongemoeid door. Er wordt niets onthouden of bewaard van wat je typt.
        // De haak draait op een eigen, rustige draad: dan wacht typen in andere programma's nooit op NexusPen
        // (ook niet als die even druk is met tekenen of bewaren), en haalt Windows de haak niet weg.
        W.LowLevelKeyboardProc keyProc;
        volatile IntPtr keyHook = IntPtr.Zero;
        System.Threading.Thread keyThread;
        // toetsen die NexusPen nu vasthoudt, met het moment dat we ze het laatst zagen (alleen op de draad van de haak).
        // Een ingeslikte toets telt Windows niet als ingedrukt, dus herhalingen herkennen we zelf aan de tijd.
        readonly Dictionary<int, int> keysHeld = new Dictionary<int, int>();
        static readonly Action NoOp = delegate { };

        // Een eigen, rustige draad met twee haken van Windows, elk alleen als hij nodig is:
        // - toetsenbord: alleen als sneltoetsen aan staan;
        // - muiswiel: alleen tijdens het tekenen (dan wacht je muis daarbuiten nooit op NexusPen).
        // NexusPen vraagt de draad met een berichtje om een haak aan of uit te zetten.
        const uint MsgHooks = 0x8001;   // WM_APP + 1: haken opnieuw bekijken
        volatile bool wantKeyHook, wantMouseHook;

        public void ApplyKeyHook()
        {
            overlayHwnd = Handle;
            wantKeyHook = WantKeys;
            wantMouseHook = DrawMode || Cfg.ClickRings;
            if (Program.SelfTest) return;
            try
            {
                if (keyThread == null)
                {
                    KeyThreadState st = new KeyThreadState();
                    keyThread = new System.Threading.Thread(KeyThreadRun);
                    keyThread.IsBackground = true;
                    keyThread.Priority = System.Threading.ThreadPriority.Highest;   // toetsen en wiel nooit laten wachten
                    keyThread.Name = "NexusPen toetsen en muiswiel";
                    keyState = st;
                    keyThread.Start(st);
                    st.Ready.WaitOne(2000);   // wachten tot de draad klaar is: dan kan hij ook altijd weer netjes stoppen
                }
                else PokeHooks();
            }
            catch (Exception ex) { Log.Error("Toetsen en muiswiel", ex); }
        }

        // de draad laten weten dat er iets veranderd is (tekenen aan of uit, sneltoetsen aan of uit)
        // Sneltoetsen uit: dan kijkt NexusPen niet naar je toetsenbord, behalve als er iets geselecteerd is (voor Delete en de pijltjes)
        bool WantKeys { get { return Cfg.ShortcutMode != 2 || selected != null || group != null; } }

        void PokeHooks()
        {
            wantKeyHook = WantKeys;
            wantMouseHook = DrawMode || Cfg.ClickRings;
            KeyThreadState st = keyState;
            try { if (st != null && st.ThreadId != 0) W.PostThreadMessage(st.ThreadId, MsgHooks, IntPtr.Zero, IntPtr.Zero); } catch { }
        }

        // Alles van een draad bij elkaar: zo kan een oude draad nooit de spullen van een nieuwe aanraken
        class KeyThreadState
        {
            public readonly System.Threading.ManualResetEvent Ready = new System.Threading.ManualResetEvent(false);
            public volatile bool Stop;
            public volatile uint ThreadId;
        }
        KeyThreadState keyState;

        void KeyThreadRun(object arg)
        {
            KeyThreadState st = (KeyThreadState)arg;
            IntPtr kHook = IntPtr.Zero, mHook = IntPtr.Zero;   // van deze draad zelf (nooit die van een andere)
            bool kFailLogged = false, mFailLogged = false;
            Action sync = delegate
            {
                if (wantKeyHook && kHook == IntPtr.Zero)
                {
                    keyProc = KeyHookProc;   // vasthouden, anders ruimt .NET hem op terwijl Windows hem nog gebruikt
                    kHook = W.SetWindowsHookEx(13, keyProc, W.GetModuleHandle(null), 0);
                    if (kHook == IntPtr.Zero && !kFailLogged) { kFailLogged = true; Log.Info("Sneltoetsen overal: kon niet worden aangezet (" + Marshal.GetLastWin32Error() + ")"); }
                }
                else if (!wantKeyHook && kHook != IntPtr.Zero) { W.UnhookWindowsHookEx(kHook); kHook = IntPtr.Zero; lock (keysHeld) keysHeld.Clear(); }
                if (wantMouseHook && mHook == IntPtr.Zero)
                {
                    mouseProc = MouseHookProc;
                    mHook = W.SetWindowsHookEx(14, mouseProc, W.GetModuleHandle(null), 0);
                    if (mHook == IntPtr.Zero && !mFailLogged) { mFailLogged = true; Log.Info("Muiswiel opvangen: kon niet worden aangezet (" + Marshal.GetLastWin32Error() + ")"); }
                }
                else if (!wantMouseHook && mHook != IntPtr.Zero) { W.UnhookWindowsHookEx(mHook); mHook = IntPtr.Zero; }
                keyHook = kHook; mouseHook = mHook;
            };
            try
            {
                W.MSG m;
                W.PeekMessage(out m, IntPtr.Zero, 0, 0, 0);   // zo heeft deze draad een berichtenrij (anders komt het stopbericht niet aan)
                st.ThreadId = W.GetCurrentThreadId();
                if (st.Stop) return;   // intussen al uitgezet
                sync();
                st.Ready.Set();
                if (st.Stop) return;
                while (W.GetMessage(out m, IntPtr.Zero, 0, 0) > 0)
                    if (m.message == MsgHooks) sync();   // tekenen of sneltoetsen aan of uit: haken bijwerken
            }
            catch (Exception ex) { Log.Error("Toetsen en muiswiel", ex); }
            finally
            {
                try { st.Ready.Set(); } catch { }
                try { if (kHook != IntPtr.Zero) W.UnhookWindowsHookEx(kHook); } catch { }
                try { if (mHook != IntPtr.Zero) W.UnhookWindowsHookEx(mHook); } catch { }
                if (keyHook == kHook) keyHook = IntPtr.Zero;
                if (mouseHook == mHook) mouseHook = IntPtr.Zero;
                lock (keysHeld) keysHeld.Clear();
                try { st.Ready.Close(); } catch { }
            }
        }

        void RemoveKeyHook()
        {
            System.Threading.Thread t = keyThread;
            KeyThreadState st = keyState;
            if (st != null)
            {
                st.Stop = true;   // ook als de draad nog niet zover was: dan stopt hij zelf zodra hij kan
                try { if (st.ThreadId != 0) W.PostThreadMessage(st.ThreadId, 0x0012, IntPtr.Zero, IntPtr.Zero); } catch { }   // WM_QUIT: de draad stopt en haalt de haken weg
            }
            try { if (t != null) t.Join(1000); } catch { }   // echt weg voordat er eventueel een nieuwe komt (anders twee haken: alles dubbel)
            keyThread = null; keyState = null;
        }

        IntPtr KeyHookProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (nCode >= 0 && !Program.UiStuck)   // hangt NexusPen even? dan gaan alle toetsen gewoon naar je programma
                {
                    int msg = wParam.ToInt32();
                    int vk = Marshal.ReadInt32(lParam);
                    int flags = Marshal.ReadInt32(lParam, 8);
                    if ((flags & 0x10) != 0) return W.CallNextHookEx(keyHook, nCode, wParam, lParam);   // nagemaakte toetsen (ook die van onszelf): niet aankomen
                    bool down = msg == 0x100 || msg == 0x104, up = msg == 0x101 || msg == 0x105;
                    lock (keysHeld)
                    {
                        if (up && keysHeld.Remove(vk)) return new IntPtr(1);   // ook het loslaten van een toets die NexusPen gebruikte
                        if (down)
                        {
                            int now = Environment.TickCount, seen;
                            // nog vast (herhaling komt elke 30 ms tot 1 s); na meer dan twee seconden stilte is het loslaten gemist: een nieuwe druk
                            if (keysHeld.TryGetValue(vk, out seen) && now - seen > 2000) keysHeld.Remove(vk);   // ruim boven de langste herhaalvertraging van Windows (1 s)
                            if (keysHeld.ContainsKey(vk))
                            {
                                keysHeld[vk] = now;
                                // ingedrukt gehouden: blijft van NexusPen tot je loslaat (anders krijgt je programma een halve toets)
                                Action again = GlobalShortcut(vk, true);
                                if (again != null && again != NoOp) BeginInvoke(again);
                                return new IntPtr(1);
                            }
                            Action a = GlobalShortcut(vk, false);
                            if (a != null)
                            {
                                keysHeld[vk] = now;
                                // Ctrl, Shift of Alt ingedrukt: een lege toets erachteraan, anders denkt Windows dat je alleen Ctrl+Shift
                                // drukte (dat wisselt de toetsenbordtaal) of alleen Alt (dat opent het menu van je programma)
                                if (KeyDown(0x11) || KeyDown(0x10) || KeyDown(0x12)) W.TapMaskKey();
                                BeginInvoke(a);   // meteen terug naar Windows; het werk zelf gebeurt in NexusPen
                                return new IntPtr(1);
                            }
                        }
                    }
                }
            }
            catch { }
            return W.CallNextHookEx(keyHook, nCode, wParam, lParam);
        }

        static bool KeyDown(int vk) { return (W.GetAsyncKeyState(vk) & 0x8000) != 0; }

        W.LowLevelKeyboardProc mouseProc;   // zelfde vorm als de toetsenbord-haak
        volatile IntPtr mouseHook = IntPtr.Zero;
        volatile IntPtr overlayHwnd = IntPtr.Zero;

        // Muiswiel tijdens het tekenen, boven de tekenlaag (niet boven de balk of een ander venster van NexusPen): dat is voor de dikte.
        // Ook nagemaakte wielbewegingen (software van Logitech en dergelijke, of een touchpad) tellen mee.
        IntPtr MouseHookProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                // klikken laten zien: een kringetje waar je klikt (links rood, rechts blauw), overal op je scherm. De klik zelf gaat gewoon door.
                if (nCode >= 0 && Cfg.ClickRings && !Program.UiStuck)
                {
                    int cm = wParam.ToInt32();
                    if (cm == 0x0201 || cm == 0x0204)
                    {
                        int cx = Marshal.ReadInt32(lParam), cy = Marshal.ReadInt32(lParam, 4);
                        bool right = cm == 0x0204;
                        BeginInvoke((MethodInvoker)delegate { if (!IsDisposed) AddClickRing(cx, cy, right); });
                    }
                }
                if (nCode >= 0 && wParam.ToInt32() == 0x020A && DrawMode && !allHidden && overlayHwnd != IntPtr.Zero && !Program.UiStuck)
                {
                    int x = Marshal.ReadInt32(lParam), y = Marshal.ReadInt32(lParam, 4);
                    int data = Marshal.ReadInt32(lParam, 8);
                    if (W.WindowFromPoint(new W.POINT(x, y)) == overlayHwnd)
                    {
                        int delta = (short)((data >> 16) & 0xFFFF);
                        bool ctrl = KeyDown(0x11), shift = KeyDown(0x10);   // nu, niet later (dan weet NexusPen het misschien niet)
                        BeginInvoke((MethodInvoker)delegate { if (!IsDisposed) HandleWheel(delta, ctrl, shift); });
                        return new IntPtr(1);   // niet ook nog naar het programma eronder
                    }
                }
            }
            catch { }
            return W.CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
        }

        // Leest alleen (vanaf de draad van de haak); het werk zelf gaat via BeginInvoke naar NexusPen
        Action GlobalShortcut(int vk, bool repeat)
        {
            if (IsDisposed || !IsHandleCreated || typing != null || allHidden) return null;
            if (Cfg.ShortcutMode == 2)
            {
                // sneltoetsen uit: alleen Delete, Backspace en de pijltjes voor wat je geselecteerd hebt
                bool selKey = vk == 0x2E || vk == 0x08 || (vk >= 0x25 && vk <= 0x28);
                if (!selKey || (selected == null && group == null) || !DrawMode) return null;
            }
            if ((vk >= 0x10 && vk <= 0x12) || (vk >= 0xA0 && vk <= 0xA5) || vk == 0x5B || vk == 0x5C || vk == 0x1B) return null;   // Ctrl, Shift, Alt, Windows, Esc
            if (KeyDown(0x5B) || KeyDown(0x5C)) return null;   // Windows-toets erbij: altijd van Windows
            // een venster van NexusPen zelf vooraan (Instellingen, typen): dan gaat het zoals altijd
            IntPtr fg = W.GetForegroundWindow();
            if (fg != IntPtr.Zero && IsOurs(fg)) return null;
            Keys k = (Keys)vk;
            if (KeyDown(0x11)) k |= Keys.Control;
            if (KeyDown(0x10)) k |= Keys.Shift;
            if (KeyDown(0x12)) k |= Keys.Alt;
            KeyEventArgs e = new KeyEventArgs(k);
            Action a;
            if (DrawMode)
            {
                // je tekent: de sneltoetsen zijn van NexusPen. Maar een losse letter of cijfer (zonder Ctrl of Alt) alleen als je muis
                // boven je tekening staat: typ je in een ander programma (bijv. Teams op je andere scherm), dan zijn die letters van jou
                if (!e.Control && !e.Alt)
                {
                    Point mp = Control.MousePosition;
                    IntPtr under = W.WindowFromPoint(new W.POINT(mp.X, mp.Y));
                    if (under != overlayHwnd && !IsOurs(under)) return null;   // de werkbalk en andere vensters van NexusPen tellen ook mee
                }
                a = ShortcutAction(e, false);
            }
            else
            {
                // je werkt in een ander programma: alleen als je dat aanzette, en alleen Ctrl+Shift + letter of cijfer
                if (!Cfg.ShortcutsEverywhere || Cfg.ShortcutMode != 0 || !e.Control || !e.Shift || e.Alt) return null;
                string act = Shortcuts.ActionFor(e);
                if (act == "foto" || act == "bord") return null;   // nooit ongevraagd een schermafbeelding of het bord over je les
                a = ShortcutAction(e, true);
            }
            if (a == null) return null;
            // ingedrukt houden: alleen schuiven, dikte, zoom en ongedaan maken herhalen (geen tien schermafbeeldingen)
            if (repeat)
            {
                Keys c = e.KeyCode;
                bool again = c == Keys.Left || c == Keys.Right || c == Keys.Up || c == Keys.Down || c == Keys.Oemplus || c == Keys.Add || c == Keys.OemMinus || c == Keys.Subtract
                    || (e.Control && (c == Keys.Z || c == Keys.Y));
                if (!again) return NoOp;
            }
            return a;
        }
    }
}
