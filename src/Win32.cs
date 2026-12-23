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
    // ------------------------------------------------------------------ Win32
    static class W
    {
        public const int WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_TOPMOST = 0x8,
            WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x08000000, GWL_EXSTYLE = -20,
            WM_HOTKEY = 0x0312, WM_NCLBUTTONDOWN = 0xA1, HTCAPTION = 2, ULW_ALPHA = 2,
            MOD_CONTROL = 2, MOD_SHIFT = 4, MOD_NOREPEAT = 0x4000,
            WM_DPICHANGED = 0x02E0, WM_DISPLAYCHANGE = 0x007E, WM_TABLET_QUERYSYSTEMGESTURESTATUS = 0x02CC,
            SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10, VK_ESCAPE = 0x1B;
        // Windows Ink: geen 'lang drukken = rechtermuisklik', geen tikrondjes, geen flicks
        public const int TABLET_FLAGS = 0x00000001 | 0x00000008 | 0x00000010 | 0x00010000;
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1), HWND_NOTOPMOST = new IntPtr(-2);

        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; public POINT(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int cx, cy; public SIZE(int x, int y) { cx = x; cy = y; } }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAPINFOHEADER
        {
            public uint biSize; public int biWidth, biHeight; public ushort biPlanes, biBitCount;
            public uint biCompression, biSizeImage; public int biXPelsPerMeter, biYPelsPerMeter;
            public uint biClrUsed, biClrImportant;
        }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize,
            IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
        [DllImport("user32.dll", SetLastError = true, EntryPoint = "UpdateLayeredWindow")]
        public static extern bool UpdateLayeredWindowSize(IntPtr hwnd, IntPtr hdcDst, IntPtr pptDst, ref SIZE psize,
            IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("gdi32.dll", SetLastError = true)] public static extern bool BitBlt(IntPtr hdcDest, int x, int y, int w, int h, IntPtr hdcSrc, int sx, int sy, uint rop);

        // Het hele scherm kopieren, met doorzichtige vensters erbij (de tekenlaag en het bord).
        // .NET weigert SourceCopy samen met CaptureBlt, daarom rechtstreeks via Windows.
        public static bool CopyScreen(Graphics g, Rectangle r)
        {
            IntPtr src = GetDC(IntPtr.Zero);
            if (src == IntPtr.Zero) return false;
            try
            {
                IntPtr dst = g.GetHdc();
                try { return BitBlt(dst, 0, 0, r.Width, r.Height, src, r.X, r.Y, 0x00CC0020u | 0x40000000u); }   // SRCCOPY | CAPTUREBLT
                finally { g.ReleaseHdc(dst); }
            }
            finally { ReleaseDC(IntPtr.Zero, src); }
        }
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr hDC);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr hObject);
        [DllImport("gdi32.dll")] public static extern bool GdiFlush();
        [DllImport("gdi32.dll")] public static extern int GetPixel(IntPtr hdc, int x, int y);
        [DllImport("user32.dll")] public static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool redraw);

        // Glas: Windows maakt wat achter het venster ligt wazig (Windows 10 en 11). Niet officieel beschreven, maar al jaren
        // gebruikt door o.a. Windows Terminal en veel WPF-programma's; lukt het niet, dan blijft het venster gewoon dicht.
        [StructLayout(LayoutKind.Sequential)] struct AccentPolicy { public int AccentState, AccentFlags, GradientColor, AnimationId; }
        [StructLayout(LayoutKind.Sequential)] struct CompositionData { public int Attribute; public IntPtr Data; public int SizeOfData; }
        [DllImport("user32.dll")] static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref CompositionData data);
        public static bool SetBlurBehind(IntPtr hwnd, bool on)
        {
            try
            {
                AccentPolicy ap = new AccentPolicy();
                ap.AccentState = on ? 3 : 0;   // 3 = wazig erachter, 0 = uit
                int size = Marshal.SizeOf(typeof(AccentPolicy));
                IntPtr p = Marshal.AllocHGlobal(size);
                try
                {
                    Marshal.StructureToPtr(ap, p, false);
                    CompositionData d = new CompositionData(); d.Attribute = 19; d.Data = p; d.SizeOfData = size;   // 19 = WCA_ACCENT_POLICY
                    return SetWindowCompositionAttribute(hwnd, ref d) != 0;
                }
                finally { Marshal.FreeHGlobal(p); }
            }
            catch (Exception) { return false; }   // oud Windows of niet beschikbaar
        }
        [DllImport("gdi32.dll")] public static extern bool StretchBlt(IntPtr hdcDest, int x, int y, int w, int h, IntPtr hdcSrc, int sx, int sy, int sw, int sh, uint rop);
        [DllImport("gdi32.dll")] public static extern int SetStretchBltMode(IntPtr hdc, int mode);
        [DllImport("gdi32.dll")] public static extern bool SetBrushOrgEx(IntPtr hdc, int x, int y, IntPtr old);

        // ---- de muis in een opname
        [StructLayout(LayoutKind.Sequential)] public struct CURSORINFO { public int cbSize, flags; public IntPtr hCursor; public POINT ptScreenPos; }
        [StructLayout(LayoutKind.Sequential)] public struct ICONINFO { public bool fIcon; public int xHotspot, yHotspot; public IntPtr hbmMask, hbmColor; }
        [DllImport("user32.dll")] public static extern bool GetCursorInfo(ref CURSORINFO ci);
        [DllImport("user32.dll")] public static extern bool GetIconInfo(IntPtr icon, out ICONINFO info);
        [DllImport("user32.dll")] public static extern bool DrawIconEx(IntPtr hdc, int x, int y, IntPtr icon, int w, int h, int step, IntPtr brush, int flags);

        // ---- microfoon (waveIn)
        [StructLayout(LayoutKind.Sequential)] public struct WAVEFORMATEX { public short wFormatTag, nChannels; public int nSamplesPerSec, nAvgBytesPerSec; public short nBlockAlign, wBitsPerSample, cbSize; }
        [StructLayout(LayoutKind.Sequential)] public struct WAVEHDR { public IntPtr lpData; public int dwBufferLength, dwBytesRecorded; public IntPtr dwUser; public int dwFlags, dwLoops; public IntPtr lpNext, reserved; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] public struct WAVEINCAPS { public short wMid, wPid; public int vDriverVersion; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szPname; public int dwFormats; public short wChannels, wReserved1; }
        [DllImport("winmm.dll")] public static extern int waveInGetNumDevs();
        [DllImport("winmm.dll", CharSet = CharSet.Unicode, EntryPoint = "waveInGetDevCapsW")] public static extern int waveInGetDevCaps(IntPtr id, out WAVEINCAPS caps, int size);
        [DllImport("winmm.dll")] public static extern int waveInOpen(out IntPtr handle, IntPtr id, ref WAVEFORMATEX format, IntPtr callback, IntPtr instance, int flags);
        [DllImport("winmm.dll")] public static extern int waveInPrepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] public static extern int waveInUnprepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] public static extern int waveInAddBuffer(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] public static extern int waveInStart(IntPtr h);
        [DllImport("winmm.dll")] public static extern int waveInStop(IntPtr h);
        [DllImport("winmm.dll")] public static extern int waveInReset(IntPtr h);
        [DllImport("winmm.dll")] public static extern int waveInClose(IntPtr h);
        [DllImport("msimg32.dll")] public static extern bool AlphaBlend(IntPtr hdcDest, int x, int y, int w, int h, IntPtr hdcSrc, int sx, int sy, int sw, int sh, BLENDFUNCTION bf);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
        [DllImport("gdi32.dll")] public static extern int SelectClipRgn(IntPtr hdc, IntPtr hrgn);
        [DllImport("gdi32.dll")]
        public static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER pbmi, uint usage,
            out IntPtr ppvBits, IntPtr hSection, uint offset);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, int fsModifiers, int vk);
        // toetsenbord-haak voor sneltoetsen die overal werken
        public delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc fn, IntPtr hMod, uint threadId);
        [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr hook, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string name);
        // Pen van een tablet of touchscreen: hoe hard je drukt (Windows 8 en nieuwer)
        [StructLayout(LayoutKind.Sequential)]
        public struct POINTER_INFO
        {
            public uint pointerType, pointerId, frameId, pointerFlags;
            public IntPtr sourceDevice, hwndTarget;
            public POINT ptPixelLocation, ptHimetricLocation, ptPixelLocationRaw, ptHimetricLocationRaw;
            public uint dwTime, historyCount; public int InputData; public uint dwKeyStates; public ulong PerformanceCount; public int ButtonChangeType;
        }
        [StructLayout(LayoutKind.Sequential)]
        public struct POINTER_PEN_INFO { public POINTER_INFO pointerInfo; public uint penFlags, penMask, pressure, rotation; public int tiltX, tiltY; }
        [DllImport("user32.dll")] public static extern bool GetPointerType(uint pointerId, out uint type);
        [DllImport("user32.dll")] public static extern bool GetPointerPenInfo(uint pointerId, ref POINTER_PEN_INFO info);

        [StructLayout(LayoutKind.Sequential)] public struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam, lParam; public uint time; public int ptX, ptY; }
        [DllImport("user32.dll")] public static extern int GetMessage(out MSG msg, IntPtr hwnd, uint min, uint max);
        [DllImport("user32.dll")] public static extern bool PeekMessage(out MSG msg, IntPtr hwnd, uint min, uint max, uint remove);
        [DllImport("user32.dll")] public static extern bool PostThreadMessage(uint threadId, uint msg, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Explicit)] struct InputUnion { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
        [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint type; public InputUnion u; }
        [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] inputs, int size);

        // Een "lege" toets (0xE8 heeft geen betekenis) indrukken en loslaten. Zo ziet Windows niet "alleen Ctrl+Shift"
        // (wisselen van toetsenbordtaal) of "alleen Alt" (menu openen) als NexusPen de letter ertussen gebruikte.
        public static void TapMaskKey()
        {
            try
            {
                INPUT[] inp = new INPUT[2];
                inp[0].type = 1; inp[0].u.ki.wVk = 0xE8;
                inp[1].type = 1; inp[1].u.ki.wVk = 0xE8; inp[1].u.ki.dwFlags = 2;   // KEYEVENTF_KEYUP
                SendInput(2, inp, Marshal.SizeOf(typeof(INPUT)));
            }
            catch { }
        }
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern bool ReleaseCapture();
        [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wp, IntPtr lp);
        [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")] public static extern void CopyMemory(IntPtr dest, IntPtr src, UIntPtr count);
        [DllImport("kernel32.dll", EntryPoint = "RtlZeroMemory")] public static extern void ZeroMemory(IntPtr dest, UIntPtr count);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vKey);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, int flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SetProp(IntPtr hWnd, string name, IntPtr data);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [DllImport("shcore.dll")] public static extern int SetProcessDpiAwareness(int value);
        [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(POINT pt, int flags);
        [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint affinity);

        // Venster wel of niet zichtbaar in schermdelen (Zoom, Teams). Werkt vanaf Windows 10 versie 2004.
        // Alleen buiten opnames laten (nooit zwart maken): kan vanaf Windows 10 versie 2004. false = kan niet.
        [DllImport("dwmapi.dll")] public static extern int DwmFlush();
        public static bool ExcludeFromCapture(IntPtr hwnd, bool on)
        {
            try
            {
                if (on && Environment.OSVersion.Version.Build < 19041) return false;
                return SetWindowDisplayAffinity(hwnd, on ? 0x11u : 0u);
            }
            catch { return false; }
        }

        // geeft terug of het venster nu echt buiten schermfoto's valt (dan ziet ook ons eigen glas wat erachter staat)
        public static bool HideFromCapture(IntPtr hwnd, bool hide)
        {
            try
            {
                if (SetWindowDisplayAffinity(hwnd, hide ? 0x11u : 0u)) return hide;
                if (hide) SetWindowDisplayAffinity(hwnd, 1u);   // oud Windows: alleen zwart in een opname
            }
            catch { }
            return false;
        }

        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
        // ---- opnemen: welk venster ligt onder de muis (zonder NexusPen zelf)
        public delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out RECT r, int size);
        [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] static extern int DwmGetWindowAttributeInt(IntPtr hwnd, int attr, out int v, int size);
        public static Rectangle VisibleWindowAt(Point p, uint skipPid) { IntPtr h; return VisibleWindowAt(p, skipPid, out h); }

        // Het echte venster onder de muis: geen bureaublad, geen taakbalk, en geen onzichtbare hulpvensters van programma's
        // (die zijn doorzichtig of hebben geen naam; die zag NexusPen eerst soms als een venster)
        public static Rectangle VisibleWindowAt(Point p, uint skipPid, out IntPtr hwnd)
        {
            Rectangle found = Rectangle.Empty;
            IntPtr hit = IntPtr.Zero;
            System.Text.StringBuilder cls = new System.Text.StringBuilder(64), title = new System.Text.StringBuilder(8);
            EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                if (!IsWindowVisible(h) || IsIconic(h)) return true;
                uint pid; GetWindowThreadProcessId(h, out pid);
                if (pid == skipPid) return true;
                int cloaked; if (DwmGetWindowAttributeInt(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;   // verborgen (andere bureaubladen, apps op de achtergrond)
                int ex = GetWindowLong(h, -20);
                if ((ex & 0x80) != 0) return true;           // WS_EX_TOOLWINDOW: geen echt venster
                if ((ex & 0x20) != 0) return true;           // WS_EX_TRANSPARENT: klikken gaan erdoorheen, dus geen venster om op te nemen
                if ((ex & 0x08000000) != 0 && (ex & 0x40000) == 0) return true;   // WS_EX_NOACTIVATE zonder knop in de taakbalk: een zwevend hulpje
                if ((ex & 0x80000) != 0)
                {
                    byte alpha; int flags; uint key;
                    if (GetLayeredWindowAttributes(h, out key, out alpha, out flags) && (flags & 2) != 0 && alpha < 30) return true;   // (bijna) onzichtbaar
                }
                RECT r;
                if (DwmGetWindowAttribute(h, 9, out r, Marshal.SizeOf(typeof(RECT))) != 0 && !GetWindowRect(h, out r)) return true;   // 9: de zichtbare rand, zonder schaduw
                Rectangle rr = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
                if (rr.Width < 40 || rr.Height < 40 || !rr.Contains(p)) return true;
                cls.Length = 0; GetClassName(h, cls, 64);
                string c = cls.ToString();
                if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd" || c == "NotifyIconOverflowWindow") return true;   // bureaublad en taakbalk
                title.Length = 0;
                if (InternalGetWindowText(h, title, 4) == 0) return true;   // echte vensters hebben een naam (in de taakbalk en bij Alt+Tab); dit vraagt niets aan het venster zelf
                found = rr; hit = h; return false;
            }, IntPtr.Zero);
            hwnd = hit;
            return found;
        }

        // De zichtbare rand van een venster (zonder schaduw), in schermpixels. Leeg = het venster is er niet meer.
        public static Rectangle WindowFrame(IntPtr h)
        {
            RECT r;
            if (DwmGetWindowAttribute(h, 9, out r, Marshal.SizeOf(typeof(RECT))) != 0 && !GetWindowRect(h, out r)) return Rectangle.Empty;
            return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
        }
        [DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(IntPtr hwnd, out uint key, out byte alpha, out int flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int InternalGetWindowText(IntPtr hWnd, System.Text.StringBuilder text, int max);
        delegate bool MonitorEnumProc(IntPtr hMon, IntPtr hdc, ref RECT r, IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc cb, IntPtr data);

        // De schermen zoals Windows ze nu ziet (Screen.AllScreens onthoudt een oude lijst tot Windows een wissel meldt)
        public static List<Rectangle> MonitorRects()
        {
            List<Rectangle> list = new List<Rectangle>();
            try { EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr m, IntPtr d, ref RECT r, IntPtr x) { list.Add(Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom)); return true; }, IntPtr.Zero); }
            catch { }
            return list;
        }
        // De schermen met hun naam van Windows (\\.\DISPLAY1 ...): zo herken je een scherm ook als het ergens anders is komen te staan
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        public struct MONITORINFOEX
        {
            public int cbSize; public RECT rcMonitor, rcWork; public int dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
        }
        [DllImport("user32.dll", CharSet = CharSet.Auto)] public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX info);
        public static List<KeyValuePair<string, Rectangle>> NamedMonitors()
        {
            List<KeyValuePair<string, Rectangle>> list = new List<KeyValuePair<string, Rectangle>>();
            try
            {
                EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr m, IntPtr d, ref RECT r, IntPtr x)
                {
                    Rectangle rect = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
                    string name = "";
                    try { MONITORINFOEX mi = new MONITORINFOEX(); mi.cbSize = Marshal.SizeOf(typeof(MONITORINFOEX)); if (GetMonitorInfo(m, ref mi)) name = mi.szDevice ?? ""; } catch { }
                    bool dup = false;
                    foreach (KeyValuePair<string, Rectangle> kv in list) if (kv.Value == rect) dup = true;
                    if (!dup) list.Add(new KeyValuePair<string, Rectangle>(name, rect));
                    return true;
                }, IntPtr.Zero);
            }
            catch { }
            return list;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct UPDATELAYEREDWINDOWINFO
        {
            public int cbSize; public IntPtr hdcDst, pptDst, psize, hdcSrc, pptSrc;
            public int crKey; public IntPtr pblend; public int dwFlags; public IntPtr prcDirty;
        }
        [DllImport("user32.dll", SetLastError = true)] public static extern bool UpdateLayeredWindowIndirect(IntPtr hwnd, ref UPDATELAYEREDWINDOWINFO info);

        static IntPtr ulwBuf = IntPtr.Zero;

        // Werkt alleen het gewijzigde stuk van het scherm bij (veel sneller op grote schermen)
        public static bool UpdateLayeredDirty(IntPtr hwnd, POINT dst, SIZE size, IntPtr hdcSrc, BLENDFUNCTION bf, Rectangle dirty)
        {
            if (ulwBuf == IntPtr.Zero) ulwBuf = Marshal.AllocHGlobal(64);
            POINT src = new POINT(0, 0);
            RECT rc = new RECT(); rc.Left = dirty.Left; rc.Top = dirty.Top; rc.Right = dirty.Right; rc.Bottom = dirty.Bottom;
            Marshal.StructureToPtr(dst, ulwBuf, false);
            Marshal.StructureToPtr(size, new IntPtr(ulwBuf.ToInt64() + 8), false);
            Marshal.StructureToPtr(src, new IntPtr(ulwBuf.ToInt64() + 16), false);
            Marshal.StructureToPtr(bf, new IntPtr(ulwBuf.ToInt64() + 24), false);
            Marshal.StructureToPtr(rc, new IntPtr(ulwBuf.ToInt64() + 32), false);
            UPDATELAYEREDWINDOWINFO info = new UPDATELAYEREDWINDOWINFO();
            info.cbSize = Marshal.SizeOf(typeof(UPDATELAYEREDWINDOWINFO));
            info.pptDst = ulwBuf; info.psize = new IntPtr(ulwBuf.ToInt64() + 8); info.hdcSrc = hdcSrc;
            info.pptSrc = new IntPtr(ulwBuf.ToInt64() + 16); info.pblend = new IntPtr(ulwBuf.ToInt64() + 24);
            info.dwFlags = ULW_ALPHA; info.prcDirty = new IntPtr(ulwBuf.ToInt64() + 32);
            return UpdateLayeredWindowIndirect(hwnd, ref info);
        }

        // Windows 11: gladde ronde hoeken en een randkleur van Windows zelf. Geeft false op Windows 10.
        public static bool RoundCorners(IntPtr hwnd, Color border)
        {
            try
            {
                int pref = 2;   // DWMWCP_ROUND
                if (DwmSetWindowAttribute(hwnd, 33, ref pref, 4) != 0) return false;
                int c = border.R | (border.G << 8) | (border.B << 16);
                DwmSetWindowAttribute(hwnd, 34, ref c, 4);
                return true;
            }
            catch { return false; }
        }

        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] public static extern IntPtr SetCursor(IntPtr hCursor);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, IntPtr pid);
        [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool attach);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll")] static extern IntPtr SetFocus(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr hWnd);

        // Het toetsenbord echt naar dit venster halen. Windows weigert dat soms als een ander programma
        // vooraan stond; dan koppelen we heel even aan dat programma, zodat het wel mag.
        public static void ForceForeground(IntPtr h)
        {
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == h) { SetFocus(h); return; }
                // meestal mag het gewoon (je klikte net op de tekenlaag); alleen als Windows weigert even koppelen
                if (SetForegroundWindow(h)) { SetFocus(h); return; }
                uint me = GetCurrentThreadId(), other = fg != IntPtr.Zero ? GetWindowThreadProcessId(fg, IntPtr.Zero) : 0;
                // nooit koppelen aan een programma dat vastzit: dan zou NexusPen meehangen
                bool attached = other != 0 && other != me && !IsHungAppWindow(fg) && AttachThreadInput(me, other, true);
                try { SetForegroundWindow(h); }
                finally { if (attached) AttachThreadInput(me, other, false); }
                SetFocus(h);   // pas na het loskoppelen
            }
            catch { }
        }

        // Staat er nu een ander programma bovenop dat zelf 'altijd bovenop' wil zijn (Knipprogramma, Win+Shift+S,
        // schermopname)? Dan gaan wij er niet overheen, anders botsen we met het maken van een schermafbeelding.
        static uint myPid;

        public static bool OtherTopmostInFront()
        {
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) return false;
                uint pid;
                GetWindowThreadProcessId(fg, out pid);
                if (myPid == 0) myPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
                if (pid == myPid) return false;
                if ((GetWindowLong(fg, GWL_EXSTYLE) & WS_EX_TOPMOST) == 0) return false;
                // de taakbalk en het startmenu zijn ook 'bovenop'; daar willen we wel weer overheen zodra je verder gaat
                System.Text.StringBuilder cls = new System.Text.StringBuilder(64);
                GetClassName(fg, cls, 64);
                string c = cls.ToString();
                if (c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") return false;
                return true;
            }
            catch { return false; }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder name, int max);

        // Staat het startmenu, de taakbalk, zoeken of het meldingenvak van Windows vooraan?
        public static bool ShellInFront()
        {
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) return false;
                System.Text.StringBuilder cls = new System.Text.StringBuilder(64);
                GetClassName(fg, cls, 64);
                string c = cls.ToString();
                if (c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd" || c == "NotifyIconOverflowWindow" || c == "TopLevelWindowForOverflowXamlIsland" || c == "XamlExplorerHostIslandWindow") return true;
                if (c == "Windows.UI.Core.CoreWindow")
                {
                    // startmenu en zoeken horen bij Windows zelf (niet bij een gewone app). Per venster onthouden: dan hoeft het maar een keer
                    if (fg == shellCheckedHwnd) return shellCheckedResult;
                    string n = ProcessFileName(fg);
                    bool shell = n == "startmenuexperiencehost.exe" || n == "searchhost.exe" || n == "searchapp.exe" || n == "shellexperiencehost.exe" || n == "explorer.exe";
                    shellCheckedHwnd = fg; shellCheckedResult = shell;
                    return shell;
                }
                return false;
            }
            catch { return false; }
        }

        [DllImport("user32.dll")] static extern bool IsClipboardFormatAvailable(uint format);
        // staat er een afbeelding (of een gekopieerd bestand) op het klembord? Werkt vanaf elke draad, zonder het klembord te openen
        public static bool ClipboardHasImage()
        {
            try { return IsClipboardFormatAvailable(2) || IsClipboardFormatAvailable(8) || IsClipboardFormatAvailable(17) || IsClipboardFormatAvailable(15); }   // bitmap, DIB, DIBV5, bestanden
            catch { return false; }
        }

        static IntPtr shellCheckedHwnd; static bool shellCheckedResult;
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool QueryFullProcessImageName(IntPtr h, uint flags, System.Text.StringBuilder name, ref int size);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        // de naam van het programma achter een venster (licht: zonder een lijst van alle programma's te maken)
        static string ProcessFileName(IntPtr hwnd)
        {
            uint pid; GetWindowThreadProcessId(hwnd, out pid);
            IntPtr h = OpenProcess(0x1000, false, pid);   // PROCESS_QUERY_LIMITED_INFORMATION
            if (h == IntPtr.Zero) return "";
            try
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder(512); int n = sb.Capacity;
                return QueryFullProcessImageName(h, 0, sb, ref n) ? System.IO.Path.GetFileName(sb.ToString()).ToLowerInvariant() : "";
            }
            finally { CloseHandle(h); }
        }

        public static void KeepOnTop(IntPtr hwnd)
        {
            SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }

        // Op een groot scherm (meer dan 1080 punten hoog na de schaal van Windows) groeit de werkbalk mee, tot 1,5 keer
        public static float ScreenFactorAt(Point p, float dpiScale)
        {
            try
            {
                Rectangle b = Screen.FromPoint(p).Bounds;
                float logical = b.Height / Math.Max(1f, dpiScale);
                return Math.Max(1f, Math.Min(1.5f, logical / 1080f));
            }
            catch { return 1f; }
        }

        // Schaal voor de werkbalk en de kleine vensters: schaal van Windows maal de grootte van het scherm
        public static float ScaleForTest;   // alleen voor de beelden van de website: alles groter tekenen (0 = gewoon)
        public static float UiScaleAt(Point p)
        {
            if (ScaleForTest > 0) return ScaleForTest;
            float d = DpiScaleAt(p);
            return d * ScreenFactorAt(p, d);
        }

        public static float DpiScaleAt(Point p)
        {
            try
            {
                IntPtr mon = MonitorFromPoint(new POINT(p.X, p.Y), 2);
                uint dx, dy;
                if (GetDpiForMonitor(mon, 0, out dx, out dy) == 0 && dx > 0) return Math.Max(1f, dx / 96f);
            }
            catch { }
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return Math.Max(1f, g.DpiX / 96f);
        }
    }
}
