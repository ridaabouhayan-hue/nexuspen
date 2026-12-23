using System;
using System.Drawing;
using System.IO;

namespace NexusPen
{
    // ------------------------------------------------------------------ Welke NexusPen is dit?
    // De gewone NexusPen, of "NexusPen Test" (build/build.ps1 bouwt die met TESTVERSIE). De testversie staat los naast de gewone:
    // eigen map, eigen instellingen en tekeningen, een paars logo en eigen nieuwe versies. Zo raakt er nooit iets door elkaar.
    static class App
    {
#if TESTVERSIE
        public static readonly bool Test = true;
        public const string Name = "NexusPen Test";
        const string Build = "." + BuildNumber.Text;   // het hoeveelste bouwsel dit is (out\Bouwnummer.cs)
#else
        public static readonly bool Test = false;
        public const string Name = "NexusPen";
        const string Build = "";
#endif
        // Bijvoorbeeld 1.22.0, en bij de testversie 1.22.0.57
        public const string Version = Program.Version + Build;
        public const string Full = Name + " " + Version;

        // Hier staan de instellingen, tekeningen en het foutlog
        public static string Folder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Name); } }

        // Het logo van de testversie is altijd paars, bij elk thema
        public static readonly Color TestColor = Color.FromArgb(124, 58, 237);
    }
}
