using System;
using System.Runtime.InteropServices;

namespace NexusPen
{
    // ------------------------------------------------------------------ De versie uit de Microsoft Store
    // Uit de Store draait NexusPen in een pakket van Windows. Dan zorgt de Store voor nieuwe versies en kijkt NexusPen
    // zelf nooit op GitHub. De gewone installer heeft geen pakket: daar blijft alles zoals het was.
    static class StorePackage
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern int GetCurrentPackageFullName(ref int length, IntPtr name);

        public static bool ForTest;   // voor de tests: doen alsof
        static readonly bool packaged = Look();

        public static bool Active { get { return packaged || ForTest; } }

        static bool Look()
        {
            try
            {
                int len = 0;
                int r = GetCurrentPackageFullName(ref len, IntPtr.Zero);
                if (r == 122 || r == 0) return true;   // 122: er is een naam (maar geen ruimte om hem in te zetten); 15700: geen pakket
                // opnieuw gestart door NexusPen zelf: misschien zonder die naam, maar wel vanuit de map van de Store
                return System.Reflection.Assembly.GetExecutingAssembly().Location.IndexOf("\\WindowsApps\\", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch { return false; }          // heel oud Windows: dat kent geen pakketten
        }

        // De plek in de Store waar je bijwerkt
        public static void OpenUpdates()
        {
            try { System.Diagnostics.Process.Start("ms-windows-store://downloadsandupdates"); }
            catch (Exception ex) { Log.Error("Microsoft Store openen", ex); }
        }
    }
}
