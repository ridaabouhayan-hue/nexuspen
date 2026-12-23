using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace NexusPen
{
    // ------------------------------------------------------------------ Gratis of Pro: alles over de licentie staat hier
    // Alleen in de versie uit de Microsoft Store. De eigen installer is altijd volledig (StorePackage.Active is daar false).
    // Pro is aan door: gekocht in de Store, een code van Rida, of de proef van 14 dagen vanaf de eerste start.
    // Zonder internet geldt wat het laatst bekend was: een koper raakt Pro nooit kwijt omdat de Store niet te bereiken is.
    static class Pro
    {
        // zo heten de aankopen in Partner Center (volgorde van Plan)
        public static readonly string[] ProductIds = { "nexuspen_pro", "nexuspen_jaar", "nexuspen_maand" };
        const int Grace = 5;   // zoveel dagen blijft een abonnement nog open als de Store niet te bereiken is
        public const int TrialDays = 14, CodeDays = 90;
        public enum Why { Own, Bought, Code, Trial, Free }

        public static ProShop Shop = new StoreShop();                                  // een andere verkoper later: hier wisselen
        public static Func<DateTime> Clock = delegate { return DateTime.Now; };     // voor de tests

        // Is er nu iets bezig (tekenen, een bord, een opname)? Dan komt er geen slot op, tot het klaar is.
        public static Func<bool> InUse = delegate { return false; };

        static Settings cfg;
        static Why state = Why.Own;
        static DateTime checkedAt = DateTime.MinValue, freeSince = DateTime.MinValue;

        // Bij het starten van NexusPen
        public static void Init(Settings c)
        {
            cfg = c;
            state = Why.Own; checkedAt = freeSince = askedAt = DateTime.MinValue;
            if (!StorePackage.Active) return;
            DateTime now = Clock();
            if (Day(c.TrialStart) == DateTime.MinValue) c.TrialStart = Stamp(now);
            // stond de klok bij de eerste start of bij het invullen van een code ver vooruit, dan loopt de tijd vanaf nu
            if (now.AddDays(1) < Day(c.TrialStart)) { c.TrialStart = Stamp(now); c.TrialSeen = ""; }
            if (now.AddDays(1) < Day(c.ProCodeAt)) c.ProCodeAt = Stamp(now);
            // een grote sprong vooruit (lang niet gebruikt, of een foute klok) telt pas bij de tweede start
            DateTime seen = Day(c.TrialSeen), jump = Day(c.TrialJump);
            bool far = seen != DateTime.MinValue && now > seen.AddDays(BigJump);
            trust = !far || (jump != DateTime.MinValue && now >= jump && now < jump.AddDays(BigJump));
            c.TrialJump = far && !trust ? Stamp(now) : "";
            state = Compute();
            checkedAt = now;
        }
        const int BigJump = 45;
        static bool trust = true;

        public static string Stamp(DateTime d) { return d.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture); }
        static DateTime Day(string s)
        {
            DateTime d;
            return DateTime.TryParseExact(s ?? "", "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d : DateTime.MinValue;
        }

        // De tijd die nooit teruggaat: de klok van de computer terugzetten maakt de proef niet langer
        static DateTime Latest()
        {
            DateTime now = Clock(), seen = Day(cfg.TrialSeen);
            if (!trust) return seen;
            if (now > seen.AddHours(1)) { cfg.TrialSeen = Stamp(now); return now; }
            return seen > now ? seen : now;
        }

        // Hoeveel dagen nog. Telt in hele dagen en loopt af om middernacht: nooit tijdens een les.
        static int Left(string from, int days)
        {
            DateTime a = Day(from);
            if (a == DateTime.MinValue) return 0;
            int gone = (int)(Latest().Date - a.Date).TotalDays;
            return Math.Max(0, Math.Min(days, days + 1 - gone));
        }

        static Why Compute()
        {
            if (!StorePackage.Active || cfg == null) return Why.Own;
            if (cfg.ProKnown && Paid()) return Why.Bought;
            int kind = KindOf(cfg.ProCode);
            if (kind == 1 || (kind == 2 && Left(cfg.ProCodeAt, CodeDays) > 0)) return Why.Code;
            return Left(cfg.TrialStart, TrialDays) > 0 ? Why.Trial : Why.Free;
        }

        // Voor altijd gekocht, of een abonnement dat nog loopt. Ook een abonnement eindigt om middernacht.
        static bool Paid()
        {
            if (cfg.ProPlan == (int)Plan.Forever) return true;
            DateTime until = Sane(Day(cfg.ProUntil)), over = Day(cfg.ProOver), now = Latest();
            if (over != DateTime.MinValue && now.Date > over.Date) return false;   // de Store zei gisteren of eerder: afgelopen
            return until == DateTime.MinValue || now.Date <= until.Date.AddDays(Grace);
        }
        // Wat er gekocht is en tot wanneer (MinValue = geen einde)
        public static Plan PlanNow { get { return cfg == null || cfg.ProPlan < 0 || cfg.ProPlan > 2 ? Plan.Forever : (Plan)cfg.ProPlan; } }
        public static DateTime Until { get { return cfg == null || PlanNow == Plan.Forever ? DateTime.MinValue : Sane(Day(cfg.ProUntil)); } }
        // Een datum die niet kan (het jaar 1601 of 9999): dan weten we het niet
        public static DateTime Sane(DateTime d) { return d.Year < 2000 || d.Year > 2100 ? DateTime.MinValue : d; }
        public static bool Subscribed { get { return State == Why.Bought && PlanNow != Plan.Forever; } }
        // Er was een abonnement, en dat is afgelopen
        public static bool Ended { get { return State == Why.Free && Until != DateTime.MinValue; } }

        // Loopt de betaalde periode af? Dan de Store nog eens vragen (elke zes uur): is hij verlengd?
        // Staat Pro al op slot (de computer sliep, of had lang geen internet), dan elk kwartier.
        static DateTime askedAt = DateTime.MinValue;
        public static bool AskAgain()
        {
            if (!StorePackage.Active || cfg == null || !cfg.ProKnown || PlanNow == Plan.Forever || Until == DateTime.MinValue) return false;
            bool paid = Paid();
            if (paid && Clock() < Until.AddDays(-1)) return false;
            if (Math.Abs((Clock() - askedAt).TotalHours) < (paid ? 6 : 0.25)) return false;
            askedAt = Clock();
            return true;
        }

        // Hoe het nu staat (hooguit eens per minuut opnieuw uitgerekend: dit wordt bij elke knop gevraagd)
        public static Why State
        {
            get
            {
                if (!StorePackage.Active) return Why.Own;
                DateTime now = Clock();
                if (Math.Abs((now - checkedAt).TotalSeconds) < 60) return state;
                checkedAt = now;
                Why w = Compute();
                if (w != Why.Free) freeSince = DateTime.MinValue;
                else if (state != Why.Free)
                {
                    // net voorbij, maar je bent bezig: wachten tot je klaar bent (hooguit een halve dag)
                    if (freeSince == DateTime.MinValue) freeSince = now;
                    if (InUse() && Math.Abs((now - freeSince).TotalHours) < 12) return state;
                }
                return state = w;
            }
        }
        public static bool Active { get { return State != Why.Free; } }
        public static void Recheck() { checkedAt = DateTime.MinValue; }

        // Dagen over (proef of code), of -1 als het niet afloopt
        public static int DaysLeft
        {
            get
            {
                Why w = State;
                if (w == Why.Trial) return Math.Max(1, Left(cfg.TrialStart, TrialDays));
                if (w == Why.Code && KindOf(cfg.ProCode) == 2) return Math.Max(1, Left(cfg.ProCodeAt, CodeDays));
                return -1;
            }
        }

        // ---- wat de Store zegt: 1 gekocht, 0 zeker niet, -1 niet te zeggen (geen internet, niet aangemeld)
        // Zeggen we eerder "gekocht", dan geloven we een "niet" pas na vijf verschillende dagen (bijv. geld teruggevraagd).
        // Is de betaalde periode van een abonnement voorbij, dan geloven we het meteen: om middernacht gaat Pro uit.
        public static void Heard(Held h)
        {
            if (cfg == null || h == null) return;
            DateTime now = Clock();
            if (h.Answer == 1 && cfg.ProKnown && cfg.ProPlan == (int)Plan.Forever && h.Plan != Plan.Forever && !Missed()) { }   // "voor altijd" niet meteen inruilen voor een abonnement dat nog loopt
            else if (h.Answer == 1)
            {
                cfg.ProKnown = true; cfg.ProPlan = (int)h.Plan; cfg.ProMissed = 0; cfg.ProMissedDay = ""; cfg.ProOver = "";
                // stond de klok eerder te ver vooruit, dan telt voor een betaler de tijd van nu
                if (h.Plan != Plan.Forever && Day(cfg.TrialSeen) > now) { cfg.TrialSeen = Stamp(now); trust = true; }
                DateTime until = Sane(h.Until);
                // de einddatum weten we nog niet (net gekocht): een periode vanaf nu
                if (until == DateTime.MinValue) until = h.Plan == Plan.Month ? now.AddMonths(1) : now.AddYears(1);
                if (until < now) until = now.AddDays(1);   // de Store zegt dat hij loopt
                cfg.ProUntil = h.Plan == Plan.Forever ? "" : Stamp(until);
            }
            else if (h.Answer == 0 && cfg.ProKnown)
            {
                bool over = PlanNow != Plan.Forever && Until != DateTime.MinValue && now > Until.AddDays(1);
                if (over && cfg.ProOver == "") cfg.ProOver = Stamp(now);   // vandaag nog aan: nooit midden op de dag op slot
                else if (over ? !Paid() : Missed()) { cfg.ProKnown = false; cfg.ProMissed = 0; cfg.ProMissedDay = ""; Log.Info("Pro: " + (over ? "het abonnement is afgelopen" : "de aankoop is er volgens de Store niet meer")); }
            }
            Recheck();
        }

        // Weer een dag dat de Store de aankoop niet kent. Waar na vijf verschillende dagen.
        static bool Missed()
        {
            string today = Clock().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (cfg.ProMissedDay != today) { cfg.ProMissedDay = today; cfg.ProMissed++; }
            return cfg.ProMissed >= 5;
        }

        // ---- codes: in het programma zitten alleen controlegetallen (ProCodes.cs), de codes zelf niet
        public static string Clean(string code)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c0 in (code ?? "").ToUpperInvariant())
            {
                char c = c0 == 'O' ? '0' : c0 == 'I' || c0 == 'L' ? '1' : c0;   // deze letters zitten nooit in een code
                if ((c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z')) sb.Append(c);
            }
            return sb.ToString();
        }

        public static string Hash(string clean)
        {
            using (SHA256 sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes("NexusPen-Pro:" + clean))).Replace("-", "").ToLowerInvariant();
        }

        // 1 voor altijd, 2 voor 90 dagen, 0 bestaat niet (of ingetrokken)
        static string kindFor; static int kindIs;
        static int KindOf(string code)
        {
            if (string.IsNullOrEmpty(code)) return 0;
            if (code == kindFor) return kindIs;
            string h = Hash(code);
            kindIs = Array.IndexOf(ProCodes.Forever, h) >= 0 ? 1 : Array.IndexOf(ProCodes.Days90, h) >= 0 ? 2 : 0;
            kindFor = code;
            return kindIs;
        }

        // Een code invullen: 1 goed, 0 bestaat niet, -1 is al verlopen
        public static int UseCode(string typed)
        {
            string c = Clean(typed);
            int kind = c.Length == 16 ? KindOf(c) : 0;
            if (kind == 0) return 0;
            if (cfg.ProCode != c)
            {
                // een code voor altijd niet laten vervangen door een van 90 dagen
                if (KindOf(cfg.ProCode) == 1) return 1;
                if (KindOf(c) == 2 && (";" + cfg.ProCodesDone + ";").IndexOf(";" + Hash(c).Substring(0, 12) + ";", StringComparison.Ordinal) >= 0) return -1;
                cfg.ProCode = c; cfg.ProCodeAt = Stamp(Latest());
                if (KindOf(c) == 2) cfg.ProCodesDone = (string.IsNullOrEmpty(cfg.ProCodesDone) ? "" : cfg.ProCodesDone + ";") + Hash(c).Substring(0, 12);
            }
            Recheck();
            return KindOf(c) == 1 || Left(cfg.ProCodeAt, CodeDays) > 0 ? 1 : -1;
        }

        // ---- wat er bij Pro hoort. De knoppen in de werkbalk:
        static readonly string[] Keys = { "selecteer", "krijt", "kalligrafie", "laser", "tekst", "stempel", "focus", "loep", "pixel", "timer", "bord", "opnemen", "afbeelding" };   // (Opslaan is gratis: je tekening is altijd van jou)
        public static bool IsPro(string key) { return Array.IndexOf(Keys, key) >= 0; }

        public static string ToolKey(Tool t)
        {
            switch (t)
            {
                case Tool.Select: return "selecteer";
                case Tool.Laser: return "laser";
                case Tool.Text: return "tekst";
                case Tool.Stamp: return "stempel";
                case Tool.Focus: return "focus";
                case Tool.Loupe: return "loep";
                case Tool.Pixel: return "pixel";
                case Tool.Image: return "afbeelding";
            }
            return null;   // pen, markeerstift, gum, vormen en de muis zijn gratis
        }

        // Welke kleuren van de standaardsets zijn gratis? (de eerste vijf van Fel)
        public static bool IsFreeColor(int set, int i) { return set == 0 && i < FreeColors.Length; }

        // De vijf vaste kleuren van de gratis versie: zwart, blauw, rood, groen en geel
        public static readonly System.Drawing.Color[] FreeColors = { Palette.Sets[0][0], Palette.Sets[0][1], Palette.Sets[0][2], Palette.Sets[0][3], Palette.Sets[0][4] };
    }

    // ------------------------------------------------------------------ De winkel waar Pro te koop is
    enum Plan { Forever = 0, Year = 1, Month = 2 }

    // Een prijs zoals de winkel hem laat zien ("€ 19,99"), en hetzelfde als getal (0 = weten we niet)
    class Offer
    {
        public string Price; public double Amount;
        public Offer(string price, double amount) { Price = price; Amount = amount; }
    }

    // Het antwoord op: is Pro gekocht? 1 ja, 0 zeker niet, -1 niet te zeggen. Bij ja: wat, en tot wanneer (MinValue = weten we niet, of geen einde).
    class Held
    {
        public int Answer; public Plan Plan; public DateTime Until;
        public static Held No { get { return new Held { Answer = 0 }; } }
        public static Held Unknown { get { return new Held { Answer = -1 }; } }
        public static Held Yes(Plan plan) { return Yes(plan, DateTime.MinValue); }
        public static Held Yes(Plan plan, DateTime until) { return new Held { Answer = 1, Plan = plan, Until = until }; }

        // De beste van twee: voor altijd wint, en anders wat het langst loopt
        public static Held Best(Held a, Held b)
        {
            if (a == null || a.Answer != 1) return b;
            if (b == null || b.Answer != 1 || a.Plan == Plan.Forever) return a;
            return b.Plan == Plan.Forever || b.Until > a.Until ? b : a;
        }
    }

    abstract class ProShop
    {
        public abstract Held Owned();       // kan even duren: niet op de schermdraad
        public abstract Offer[] Offers();   // de prijzen (volgorde van Plan; null = niet te koop), of null als het niet lukt. Kan ook even duren.
        public abstract void Buy(Plan plan, IntPtr window, Func<bool> wanted, Action<int> done); // vanaf de schermdraad; wanted: wil je het nog (venster niet gesloten). 1 gekocht, 0 niet gekocht, -1 lukte niet
    }

    // De Microsoft Store (Windows.Services.Store). De onderdelen van Windows worden op naam gevraagd (zie WinRt).
    sealed class StoreShop : ProShop
    {
        [ComImport, Guid("3E68D4BD-7135-4D10-8018-9FB6D9F33FA1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IInitializeWithWindow { void Initialize(IntPtr hwnd); }

        static object Context()
        {
            Type t = WinRt.Find("Windows.Services.Store.StoreContext");
            return WinRt.Unwrap(delegate { return t.GetMethod("GetDefault", Type.EmptyTypes).Invoke(null, null); });
        }

        static readonly Type[] OneList = { typeof(IEnumerable<string>) };
        static object[] Durable { get { return new object[] { new string[] { "Durable" } }; } }

        // De aankopen van NexusPen in dit antwoord van de Store (volgorde van Plan)
        static object[] Find(string method, out bool sure)
        {
            object r = WinRt.Wait(WinRt.Ask(Context(), method, OneList, Durable));
            sure = WinRt.Get(r, "ExtendedError") == null;   // een fout (niet aangemeld, geen internet): dan weten we het niet
            object[] found = new object[Pro.ProductIds.Length];
            foreach (object p in WinRt.Values(r.GetType().GetProperty("Products"), r))
            {
                int i = Array.IndexOf(Pro.ProductIds, (string)WinRt.Get(p, "InAppOfferToken"));
                if (i >= 0) found[i] = p;
            }
            return found;
        }

        static DateTime Local(object date) { return ((DateTimeOffset)date).LocalDateTime; }

        public override Held Owned()
        {
            try
            {
                // 1. wat op deze computer geldig is (ook zonder internet). Een abonnement dat voorbij is staat er niet meer bij.
                Held best = null;
                object lic = WinRt.Wait(WinRt.Ask(Context(), "GetAppLicenseAsync", Type.EmptyTypes, null));
                foreach (object a in WinRt.Values(lic.GetType().GetProperty("AddOnLicenses"), lic))
                {
                    int i = Array.IndexOf(Pro.ProductIds, (string)WinRt.Get(a, "InAppOfferToken"));
                    if (i < 0 || !(bool)WinRt.Get(a, "IsActive")) continue;
                    best = Held.Best(best, Held.Yes((Plan)i, i == 0 ? DateTime.MinValue : Pro.Sane(Local(WinRt.Get(a, "ExpirationDate")))));
                }
                if (best != null) return best;
                // 2. wat bij je account hoort (gekocht op een andere computer)
                bool sure;
                object[] mine = Find("GetUserCollectionAsync", out sure);
                if (mine[0] != null) return Held.Yes(Plan.Forever);
                for (int i = 1; i < mine.Length; i++)
                {
                    if (mine[i] == null) continue;
                    // een abonnement kan ook afgelopen zijn: alleen de einddatum telt. Is die er niet, dan weten we het niet.
                    DateTime until = DateTime.MinValue;
                    foreach (object sku in WinRt.Items(mine[i].GetType().GetProperty("Skus"), mine[i]))
                    {
                        object data = WinRt.Get(sku, "CollectionData");
                        if (data == null) continue;
                        DateTime end = Local(WinRt.Get(data, "EndDate"));
                        if (end > until) until = end;
                    }
                    if (until.Year < 2000) sure = false;
                    else if (until > DateTime.Now) best = Held.Best(best, Held.Yes((Plan)i, until));
                }
                return best ?? (sure ? Held.No : Held.Unknown);
            }
            catch (Exception ex) { LastError = WinRt.Short(ex); Log.Info("Pro: de Store geeft geen antwoord (" + LastError + ")"); return Held.Unknown; }
        }
        public string LastError = "";

        // Voor de zelftest: dezelfde manier van vragen (later antwoord, een lijst doorgeven en een lijst teruglezen) bij een
        // ander onderdeel van Windows, dat ook werkt zonder de Store. Geeft de grootte van het bestand terug.
        public static ulong ProveForTest(string file)
        {
            Type t = WinRt.Find("Windows.Storage.StorageFile");
            object f = WinRt.Wait(WinRt.Ask(t, null, "GetFileFromPathAsync", new[] { typeof(string) }, new object[] { file }));
            object props = WinRt.Get(f, "Properties");
            MethodInfo m = props.GetType().GetMethod("RetrievePropertiesAsync", OneList);
            object map = WinRt.Wait(WinRt.Ask(props, "RetrievePropertiesAsync", OneList, new object[] { new string[] { "System.Size" } }));
            List<object> v = WinRt.Values(m.ReturnType.GetGenericArguments()[0], map);
            // ook een gewone lijst en een datum, zoals bij een abonnement
            Type lang = WinRt.Find("Windows.System.UserProfile.GlobalizationPreferences");
            if (WinRt.Items(lang.GetProperty("Languages"), null).Count == 0 || Math.Abs((Local(WinRt.Get(f, "DateCreated")) - System.IO.File.GetCreationTime(file)).TotalMinutes) > 1) return 0;
            return v.Count == 1 ? Convert.ToUInt64(v[0]) : 0;
        }

        Offer[] offers; DateTime offersAt; readonly string[] storeIds = new string[3];
        public override Offer[] Offers()
        {
            try
            {
                if (offers != null && Math.Abs((DateTime.Now - offersAt).TotalHours) < 4) return offers;
                bool sure;
                object[] all = Find("GetAssociatedStoreProductsAsync", out sure);
                Offer[] o = new Offer[all.Length];
                bool any = false, full = sure;
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] == null) { full = false; continue; }
                    object price = WinRt.Get(all[i], "Price");
                    o[i] = new Offer(Word(price, "Formatted", i > 0), Number(Word(price, "Unformatted", i > 0)));
                    if (o[i].Price == null) full = false;
                    storeIds[i] = (string)WinRt.Get(all[i], "StoreId");
                    any = true;
                }
                if (full) { offers = o; offersAt = DateTime.Now; }   // alleen een volledig antwoord onthouden
                return any ? o : null;
            }
            catch (Exception ex) { Log.Info("Pro: prijs opvragen lukt niet (" + WinRt.Short(ex) + ")"); return null; }
        }

        // De prijs per keer (abonnement) of de gewone prijs. Oudere versies van Windows kennen niet elke soort.
        static string Word(object price, string kind, bool again)
        {
            foreach (string n in again ? new[] { "RecurrencePrice", "Price" } : new[] { "Price" })
                try { string s = (string)WinRt.Get(price, kind + n); if (!string.IsNullOrEmpty(s)) return s; } catch { }
            return null;
        }
        static double Number(string s)
        {
            double d;
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d) && d > 0 ? d : 0;
        }

        public override void Buy(Plan plan, IntPtr window, Func<bool> wanted, Action<int> done)
        {
            SynchronizationContext ui = SynchronizationContext.Current;
            object ctx;
            try { ctx = Context(); ((IInitializeWithWindow)ctx).Initialize(window); }   // het venster van de Store hoort bij dit venster
            catch (Exception ex) { Log.Error("Pro kopen: de Store openen", ex); done(-1); return; }
            ThreadPool.QueueUserWorkItem(delegate
            {
                string storeId = storeIds[(int)plan];
                if (storeId == null) { Offers(); storeId = storeIds[(int)plan]; }
                if (storeId == null) { done(-1); return; }
                ui.Post(delegate
                {
                    if (!wanted()) { done(0); return; }
                    try
                    {
                        WinRt.Ask(ctx, "RequestPurchaseAsync", new[] { typeof(string) }, new object[] { storeId }).ContinueWith(delegate(System.Threading.Tasks.Task t)
                        {
                            int r = -1;
                            try
                            {
                                if (t.IsFaulted) throw t.Exception;
                                object res = t.GetType().GetProperty("Result").GetValue(t, null);
                                string s = WinRt.Get(res, "Status").ToString();
                                r = s == "Succeeded" || s == "AlreadyPurchased" ? 1 : s == "NotPurchased" ? 0 : -1;
                                Log.Info("Pro kopen: " + plan + " " + s);
                            }
                            catch (Exception ex) { Log.Error("Pro kopen", ex); }
                            done(r);
                        });
                    }
                    catch (Exception ex) { Log.Error("Pro kopen", ex); done(-1); }
                }, null);
            });
        }
    }
}
