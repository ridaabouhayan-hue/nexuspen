# Specificatie verkoopversie NexusPen

Voor Claude Code. Stand 21-12-2026. Geschreven op basis van versie 1.9.2; de huidige versie is 1.16.0, controleer dus of iets inmiddels al anders werkt. Dit bestand is de enige geldige versie van de spec (eerder stond hij in een Claude-document). Voortgang staat in `docs/STATUS.md`. Pas bouwen na het startsein van Rida (“begin met bouwen”).

## Probleem

NexusPen werkt goed voor Rida zelf, maar kan nog niet aan anderen verkocht worden. Er is geen scheiding tussen gratis en Pro, geen akkoord op de voorwaarden, de gebruiksgegevens staan standaard aan, en updates komen uit een privé GitHub-repo waar klanten niet bij kunnen. Zonder deze onderdelen kan de app niet in de Microsoft Store en is de verzekering (eis van Insify) niet rond.

## Doelen

1. NexusPen staat in de Microsoft Store als gratis app met Pro per jaar (€19,99), per maand (€2,50) of eenmalig voor altijd (€49,99). Tot 23-12-2026 was het plan alleen eenmalig.
2. Elke nieuwe gebruiker gaat aantoonbaar akkoord met de licentievoorwaarden en de privacyverklaring.
3. Zonder toestemming worden geen gebruiksgegevens verzameld.
4. Updates lopen alleen nog via de Store.
5. Bestaande functies werken hetzelfde als nu.

## Buiten deze versie

- **Schoollicenties en facturen:** later, eerst losse kopers.
- **Verkoop buiten de Store (Paddle):** de Store dekt de start.
- **Mac-versie:** niet gepland.
- **Gebruiksgegevens versturen naar de server:** in deze versie alleen de toestemming; het versturen volgt later.
- **Nieuwe tekenfuncties:** niet in deze ronde.

## Gebruikersverhalen

- Als nieuwe gebruiker wil ik meteen kunnen tekenen met pen, markeerstift, gum en vormen, zodat ik zonder te betalen kan zien of het werkt.
- Als nieuwe gebruiker wil ik 14 dagen alles kunnen proberen, zodat ik weet of Pro het waard is.
- Als gebruiker na de proef wil ik bij een Pro-knop zien dat het Pro is en met één klik kunnen kopen, zodat ik niet hoef te zoeken.
- Als koper wil ik Pro op al mijn eigen pc’s hebben zonder code in te voeren.
- Als gebruiker wil ik bij de eerste start zien waar ik mee akkoord ga en zelf kiezen of ik statistieken deel.
- Als gebruiker wil ik met één knop een probleem kunnen melden.
- Als gebruiker zonder internet wil ik gewoon verder kunnen werken.

## Eisen

### Moet (P0)

**1. Pro-slot en proef van 14 dagen**

- Gratis: pen, markeerstift, gum, vormen, ongedaan maken, alles wissen, inklappen, 5 vaste kleuren, alle talen, schermafbeelding naar klembord, drukgevoeligheid en rustige lijn. Zie de tabel Gratis en Pro in het hoofdtabblad.
- Pro: al het andere, waaronder tekst, stempels, bord, timer, laser, spotlight, loep, afbeeldingen, selecteren, schermopname, klikken laten zien, krijt en kalligrafie, eigen kleur, opslaan in map, thema’s en werkbalk aanpassen.
- Pro wordt gekocht als duurzame add-on in de Store (Windows.Services.Store, StoreContext). In WinForms op .NET Framework 4.8 het venster koppelen met IInitializeWithWindow.
- De proef van 14 dagen begint bij de eerste start en wordt lokaal bijgehouden; een duurzame add-on heeft in de Store zelf geen proef. Kleine kans op omzeilen accepteren.
- De Pro-add-on wordt in Partner Center aangemaakt als duurzame add-on met Product ID `nexuspen_pro`. Zet de Store ID van de add-on in een constante; tot die bekend is een placeholder.
- Pro-knoppen tonen na de proef een klein slotje; een klik opent een kort venster met “Koop Pro” (Store-aankoop) en “Niet nu”.
- Zonder internet: de laatst bekende licentiestatus geldt. Nooit een betaalde gebruiker blokkeren omdat de Store niet bereikbaar is.
- **Klaar als:** na 14 dagen zijn Pro-functies op slot; na aankoop gaan ze direct open zonder herstart; op een tweede pc met hetzelfde Microsoft-account is Pro er ook; offline blijft een koper Pro houden.

**2. Akkoordscherm bij de eerste start**

- Toont in de taal van de gebruiker de korte samenvatting en links naar de licentievoorwaarden en de privacyverklaring (op de website).
- Knop “Akkoord” en “Afsluiten”. Zonder akkoord start de app niet.
- Datum, tijd en versie van de voorwaarden lokaal opslaan in de instellingen.
- Bij een nieuwe versie van de voorwaarden het scherm opnieuw tonen.
- **Klaar als:** de eerste start toont het scherm; na akkoord nooit meer, tot het versienummer van de voorwaarden verandert.

**3. Gebruiksstatistieken standaard uit**

- In Settings.cs staat nu `Usage = true`; voor de verkoopversie standaard `false`.
- Op het akkoordscherm een apart vinkje, standaard uit: “Help NexusPen beter maken met anonieme gebruiksstatistieken”.
- Echt anoniem: alleen een willekeurig installatienummer, appversie, Windows-versie en welke functies gebruikt worden. Geen naam, e-mail, bestandsnamen of schermbeelden, en de server slaat het IP-adres niet op. Zo gaan er geen persoonsgegevens naar Lovable.
- Bestaande instellingen van Rida zelf niet overschrijven.
- **Klaar als:** een schone installatie verzamelt niets; aanzetten kan op het akkoordscherm en in Instellingen > Gebruik.

**4. Updates via de Store**

- Update.cs zoekt nu in de GitHub-releases. In de Store-versie (app draait met een pakketidentiteit) deze controle helemaal uitschakelen.
- De versie zonder pakket (Rida’s eigen installer) mag de GitHub-controle houden.
- **Klaar als:** de Store-versie maakt geen verbinding met GitHub.

**5. Scherm Over**

- Versie, “© Nexus of Language”, KVK 85717304, supportadres nexuspen@nexusoflanguage.com en links naar voorwaarden, privacy en support (nexusoflanguage.com/nexuspen).
- Licentieteksten van de lettertypes (OFL), Lucide (ISC) en de herkomst van de geluiden. De bestanden staan al in `assets/`.
- **Klaar als:** alle licenties zijn vanuit de app te openen.

**6. Knop Probleem melden**

- In Instellingen > Hulp en foutlog: knop die een nieuwe mail opent naar nexuspen@nexusoflanguage.com met versie, Windows-versie en de foutlog als tekst.
- De gebruiker ziet de mail voor hij hem verstuurt; niets wordt automatisch verzonden.
- **Klaar als:** de knop opent een mail met die gegevens, en zonder mailprogramma verschijnt een melding met het adres en een knop om de log te kopiëren.

**7. MSIX-pakket**

- Partner Center-account is een Company-account op naam van Nexus of Language (wordt nu door Microsoft gecontroleerd). Na goedkeuring reserveert Rida de naam NexusPen; neem dan Identity Name, Publisher (CN) en Publisher display name over uit Product identity in Partner Center. Tot die tijd testen met een eigen testcertificaat.
- Pakket met de icoonformaten uit OneDrive NexusPen/01 Bouwen.
- Instellingen en logs in een map die werkt binnen een pakket.
- Testen: installeren, starten, alle Pro-functies, opnemen, schermdelen, meerdere schermen, verwijderen.
- **Klaar als:** het pakket door de Windows App Certification Kit komt.

**8. Alle nieuwe teksten in de 9 talen**

- Nieuwe teksten in LangData.cs in alle 9 talen.

### Graag (P1)

- Melding in de app als de proef over 3 dagen afloopt.
- Na de aankoop een kort bedankscherm.
- Proefdagen tonen in Instellingen.

### Later (P2)

- Schoollicentie met meerdere plekken.
- Gebruiksstatistieken anoniem versturen naar de server: Lovable Cloud, database in Europa (Ierland). De verwerkersovereenkomst met Lovable is geregeld via het Business-abonnement.
- Verkoop buiten de Store.

Houd de licentiecontrole in één eigen klasse, zodat een andere verkoopmanier later makkelijk kan.

## Succes meten

- **Snel:** 0 crashes in de eerste week na lancering; minder dan 5 supportvragen over het akkoordscherm of het Pro-slot.
- **Later:** 4 procent van de gebruikers koopt Pro binnen 3 maanden; minder dan 5 procent vraagt geld terug.

## Open vragen

| Vraag | Voor wie | Blokkeert? |
| --- | --- | --- |
| Supportadres: nexuspen@nexusoflanguage.com (doorstuuradres bij Namecheap naar Gmail, op het bestaande domein). Gebruik het adres als instelbare constante. | Rida | Nee, besloten |
| Links: https://nexusoflanguage.com/nexuspen/terms en https://nexusoflanguage.com/nexuspen/privacy. Ook als constante, zodat ze later kunnen wijzigen. | Rida (website) | Nee, besloten (pagina’s moeten live zijn voor de Store-lancering) |
| Pakketidentiteit (Identity Name, Publisher CN) en de Store ID van de Pro-add-on: komen uit Partner Center zodra het account is goedgekeurd. Tot dan placeholder-constanten. | Rida (Partner Center) | Alleen voor het indienen, niet voor het bouwen |
| Hoe zien de instellingen van een bestaande installatie eruit na overstap naar het pakket? | Claude Code | Nee |
| Blijft de eigen installer bestaan naast de Store? | Rida | Nee |

## Volgorde

1. Code review afronden en de ernstige punten herstellen.
2. Punt 3 en 4 (klein, verlaagt risico).
3. Punt 2 en 5.
4. Punt 1 (het grootste stuk).
5. Punt 6, 7 en 8.
6. Rida test zelf het Store-pakket (geen aparte testgroep; hij test NexusPen al twee maanden) en dient daarna in.

Uiterlijk: Rida laat in Stitch een design system maken (kleuren, knoppen, werkbalk, instellingen). Dat komt later als aparte opdracht; niet meenemen in deze ronde.
