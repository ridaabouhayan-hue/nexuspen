# Status verkoopversie NexusPen

Eén gedeelde lijst voor Rida, Claude Code (bouwen) en Claude in de chat (zakelijke kant: Store, KVK, juridisch, website).
Werk dit bestand bij als je iets afrondt of als er iets verandert. Zet de datum erbij. Haal niets weg; vink af of zet het onder "Klaar".

De spec staat in `docs/SPEC-verkoopversie.md`.

## Bouwen (Claude Code)

Stap 1 (review), stap 2 (spec punt 3 en 4), stap 3 (spec punt 2 en 5) stap 4 (spec punt 1) en stap 5 (spec punt 6, 7 en 8) zijn klaar. Hierna: wachten op Partner Center, dan het echte pakket maken, kopen testen en indienen.

- [x] 22-12-2026: Code review afronden en de ernstige punten herstellen (versie 1.17.0)
  - [x] 21-12-2026: review van het hele programma gedaan, 6 ernstige, 10 middel en 13 kleine punten, plus 3 beslissingen voor Rida. Zie `docs/REVIEW-verkoopversie.md`
  - [x] 22-12-2026: beslissingen B1 tot B3 van Rida (zijn voorstellen akkoord)
  - [x] 22-12-2026: hersteld: alle ernstige, middel en kleine punten behalve K11 (alleen snelheid, uitgesteld)
- [x] 22-12-2026 (versie 1.18.0): Spec punt 3: gebruiksstatistieken standaard uit, echt anoniem
  - [x] 22-12-2026: het vinkje staat op het akkoordscherm (uit). Er wordt niets verstuurd, dus er is nog geen installatienummer
  - [x] 22-12-2026: keuze van Rida: de pagina Gebruik is alleen voor hem. Klanten zien hem niet; zij hebben een schakelaar bij Over NexusPen (uitzetten wist ook wat er bewaard was)
- [x] 22-12-2026 (versie 1.18.0): Spec punt 4: updates via de Store (GitHub-controle uit in de Store-versie)
  - [ ] Nog nakijken in het echte Store-pakket (punt 7), ook na een herstart door NexusPen zelf
- [x] 22-12-2026 (versie 1.19.0): Spec punt 2: akkoordscherm bij de eerste start
- [x] 22-12-2026 (versie 1.19.0): Spec punt 5: scherm Over met licenties
- [x] 23-12-2026 (versie 1.20.0): Spec punt 1: Pro-slot met proef van 14 dagen (add-on `nexuspen_pro`)
  - Alleen in de Store-versie; Rida's eigen installer is altijd volledig. Geef die installer dus niet aan klanten
  - Gratis is ook: Opnieuw, Opslaan (de tekening voor de volgende keer), de vorige tekening terughalen, en terug naar het gewone uiterlijk. Pro is ook: verpixelen, vervagen, rand om lijnen, felle en zachte kleurenset. Klopt dit met de tabel Gratis en Pro in het hoofdtabblad?
  - De proef loopt af om middernacht na 14 dagen, nooit terwijl je bezig bent
  - 23-12-2026 (versie 1.20.1), keuze van Rida: een klein kaartje bij de knop met alle info en meteen de knop naar het betaalvenster, geen los venster (alleen vanuit Instellingen nog een venster)
  - De Store ID van de add-on is niet nodig: NexusPen zoekt de aankoop op met `nexuspen_pro`
  - Codes (idee van Rida, 23-12-2026): 100 voor altijd (F001 tot F100) en 50 voor 90 dagen (T001 tot T050). In te vullen bij Over NexusPen. De lijst heeft alleen Rida; in de repo staan alleen controlegetallen. Meer codes of een code intrekken: zie `tools/maak_codes.py`
  - [ ] Echt kopen testen zodra Partner Center en het Store-pakket er zijn (kopen, tweede pc, zonder internet, geld terug)
- [x] 23-12-2026 (versie 1.21.0): Spec punt 6: knop Probleem melden
- [x] 23-12-2026 (versie 1.21.0): Spec punt 7: MSIX-pakket (nu met testcertificaat)
  - De testcomputer maakt het pakket bij elke versie, installeert het, start het, kijkt het na en verwijdert het. De keuring van Microsoft (App Certification Kit) zegt PASS
  - [ ] Zodra Partner Center klaar is: Name en Publisher letterlijk overnemen in `installer/store/identiteit.json`. Het pakket staat daarna bij GitHub Actions als `NexusPen-Store-<versie>`
  - [ ] Bij het indienen vraagt Microsoft waarom NexusPen `runFullTrust` nodig heeft. Antwoord: het is een gewoon Windows-programma (WinForms) dat over het hele scherm tekent, sneltoetsen gebruikt en het scherm opneemt
  - [ ] Nog niet getest: vanzelf starten bij het aanmelden bij Windows (aan en uit zetten werkt wel)
- [x] 23-12-2026: Spec punt 8: nieuwe teksten in de 9 talen
  - 23-12-2026 (versie 1.21.1): alle teksten in 8 talen nagekeken met de woordenlijst van Microsoft, een taalcontroleprogramma en vier aparte lezers; ruim 700 verbeterd. De zelftest keurt nu af als een tekst in Instellingen wordt afgekapt. Een moedertaalspreker blijft fijn voor het akkoordscherm en het Pro-kaartje
  - [ ] Juridisch nakijken: het akkoordscherm vraagt nu akkoord op de licentie en op de privacyverklaring. Gebruikelijker is: akkoord met de licentie en "ik heb de privacyverklaring gelezen"
- [x] 23-12-2026 (versie 1.22.0): NexusPen zien als klant, en een aparte testversie
  - Bekijk als: Instellingen > Gebruik, kies Proef, Gratis of Pro. Eigen instellingen, tekening en bord staan zolang aan de kant en er wordt niets bewaard. Kopen is daar alleen oefenen. Zit niet in de Store-versie
  - NexusPen Test: los programma met een paars logo, eigen instellingen en eigen tekeningen. Vaste link: https://github.com/ridaabouhayan-hue/nexuspen/releases/download/test/NexusPen-Test-Setup.exe
  - De testversie wordt vanzelf vernieuwd bij elke wijziging op main die alle tests haalt. De gewone NexusPen verandert alleen als het versienummer omhoog gaat
- [x] 23-12-2026 (versie 1.23.0, akkoord van Rida): de lijst van Rida na het uitproberen
  - Werkbalk: staand kan altijd (wat niet past gaat achter de drie puntjes), Stand bovenaan Instellingen > Werkbalk, standaard 18 in plaats van 24 knoppen, alles wat aan staat kleurt oranje
  - Kleuren: Fel en Zacht wisselen weer in Instellingen. Gratis zie je alle kleuren, met een slotje op wat bij Pro hoort, en een plus voor eigen kleuren
  - Instellingen: 12 pagina's in plaats van 17, minder uitleg, en vooraf een slotje bij alles van Pro
  - De timer opent onder zijn eigen knop en is standaard anderhalf keer zo groot
  - Bij Hulp en ideeën staat naast Probleem melden ook Idee delen (opent een mail)
- [x] 23-12-2026 (versie 1.22.1): klaar om GitHub op privé te zetten (keuze van Rida). Bijwerken gaat dan via de browser, na inloggen bij GitHub; er zit geen sleutel in NexusPen. Later loopt bijwerken via de Microsoft Store
  - [ ] Rida zet de opslagplaats op privé: Settings, General, helemaal onderaan Change visibility. Tot dan kan iedereen de code en de volledige installer ophalen
  - Op privé kost elke testronde testtijd ($12 per maand gratis, ongeveer 150 rondes). Alleen een tekst in docs veranderen start daarom geen testronde meer. Testbestanden blijven 3 dagen staan
- [ ] Rida test het Store-pakket zelf (na Partner Center: eerst indienen voor een besloten groep, dan kun je hem gewoon uit de Store installeren)

## Zakelijk (Claude in de chat en Rida)

- [x] 21-12-2026: supportadres nexuspen@nexusoflanguage.com (doorsturen naar Gmail, label 7 NexusPen)
- [x] 21-12-2026: KVK-wijziging ingediend: softwareontwikkeling en online verkoop, SBI 58290 voorgesteld (kenmerk 85717304-20261221-O001). KVK verwerkt binnen 5 werkdagen
- [x] 21-12-2026: verwerkersovereenkomst Lovable geregeld via Business; database in Europa (Ierland)
- [x] 21-12-2026: Store-beelden (8), icoon en MSIX-iconen klaar in OneDrive NexusPen
- [ ] Partner Center: Company-account Nexus of Language ingediend op 21-12-2026, in controle bij Microsoft
- [ ] Na goedkeuring: uitgeversnaam verbeteren (typfout "Nexus of Languge"), naam NexusPen reserveren, de add-ons voor Pro aanmaken. Prijzen, keuze van Rida op 23-12-2026 (in plaats van alleen eenmalig €24,99):
  - `nexuspen_jaar`: abonnement, periode 1 jaar, €19,99
  - `nexuspen_maand`: abonnement, periode 1 maand, €2,50 (of €2,49 als de Store geen €2,50 kent)
  - `nexuspen_pro`: duurzaam, eenmalig, voor altijd, €49,99
  - Let op: van een abonnement kun je de prijs na het publiceren niet meer verhogen (verlagen wel) en de periode niet meer veranderen. Kortingsacties en promotiecodes werken er niet voor. Geen proefperiode van de Store kiezen: NexusPen heeft zelf de proef van 14 dagen, zonder betaalgegevens
  - [x] 23-12-2026 (versie 1.24.0, akkoord van Rida): Pro-kaartje met drie keuzes en het bijhouden van abonnementen
    - Zonder internet blijft een abonnement tot 5 dagen na de betaalde periode aan. Pro gaat nooit uit terwijl je bezig bent
    - Bij Over NexusPen staat tot wanneer er betaald is, met een knop naar het Microsoft-account om op te zeggen
    - Van abonnement naar voor altijd kan in NexusPen; het abonnement moet de klant dan zelf opzeggen (dat staat erbij)
    - [ ] Echt kopen testen met alle drie de add-ons, ook verlengen en opzeggen, zodra Partner Center er is
  - [ ] Claude in de chat: voorwaarden, website en Store-tekst aanpassen (abonnement, verlengen, opzeggen, geen geld terug voor de rest van de periode)
- [ ] Na de lancering: weggeefcodes liever in Partner Center maken (promotiecodes: per persoon een keer te gebruiken, tot 1600 per half jaar, ook voor de add-on)
- [ ] Pakketidentiteit (Identity Name, Publisher CN) uit Partner Center hier invullen (de Store ID van de add-on is niet meer nodig)
- [ ] Verzekering voor softwareontwikkeling bij Insify (concept-mail staat klaar in Gmail)
- [ ] Btw-vraag aan Anton (concept-mail staat klaar in Gmail)
- [ ] Tekst van het akkoordscherm naast de echte voorwaarden en privacyverklaring leggen. Sinds 23-12-2026 staat er alleen nog: "Met Akkoord ga je akkoord met de licentievoorwaarden en de privacyverklaring" en de schakelaar "Anonieme statistieken delen" (staat uit). De twee zinnen over wat we niet bijhouden zijn weg (keuze van Rida: het klonk alsof er iets te verbergen was). Veranderen de voorwaarden na de lancering, dan moet Claude Code `TermsVersion` in `src/Akkoord.cs` ophogen
- [ ] (22-12-2026 nagekeken: deze drie geven nog "niet gevonden") Pagina's nexusoflanguage.com/nexuspen, /terms en /privacy live in Lovable (moeten er zijn voor het indienen)
- [ ] Landingspagina en design system via Stitch (prompts in OneDrive NexusPen/04 Verkoop en marketing)
  - 21-12-2026 (Claude Code): ontwerp staat in Stitch (project "NexusPen Landing Page Prompts"), met terms en privacy in het project "NexusPen website: terms and privacy". Kopieen in OneDrive NexusPen/04 Verkoop en marketing.
  - 21-12-2026 (Claude Code): alle beelden en filmpjes komen uit de echte app, gemaakt op GitHub met `NexusPen.exe --reclame docs/marketing/slides` (filmpjes in OneDrive NexusPen/03 Beelden en video/Website-filmpjes).
  - 23-12-2026 (Claude Code): nieuw eerste scherm in Stitch: de werkbalk groot, daaronder uitsneden met wat elk icoon doet (pen, markeerstift, opnemen, verpixelen, bord, vergrootglas, spotlicht, timer) op een gekleurde achtergrond. Op de telefoon een staande balk die meeloopt. De beelden maakt de app zelf (`AdScenes`).
  - 23-12-2026 (Claude Code): alle voorbeelden op het eerste scherm opnieuw gemaakt en haarscherp: de app tekent ze groot (`AdSharp`, dia's `g-*`) en ze worden daarna verkleind. Ook de vormen staan er nu bij (kader, pijl en cirkel samen, elk in een eigen kleur). Staat in Stitch. Het Pen-filmpje is van dichtbij gemaakt, met een zichtbare muis (`AdCloseUp`, afwerken met `docs/marketing/filmpje-afwerken.sh`). Nog te doen: de andere filmpjes op dezelfde manier, als Rida het Pen-filmpje goed vindt.
  - 23-12-2026 (Claude Code): alle filmpjes op de website opnieuw opgenomen, van dichtbij en met een zichtbare muis (`docs/marketing/alle-filmpjes.sh` werkt ze af, het vergrootglas apart met `vergrootglas-afwerken.sh`).
  - 23-12-2026 (Claude Code): een stuk om NexusPen op de pagina zelf te proberen is gemaakt en weer weggehaald. Keuze van Rida: onnodig, wie wil proberen downloadt de app.
  - 23-12-2026 (Claude Code): License Terms: terugbetalen loopt via de Microsoft Store (keuze van Rida). Btw-nummer en adres staan niet meer in de voettekst; de voettekst verwijst met "Company details" naar punt 1 van de License Terms.
  - 23-12-2026 (keuze van Rida): geen adres op de website. Het btw-identificatienummer staat alleen bij "Company details". Let op: artikel 3:15d BW noemt wel een vestigingsadres; opnieuw bekijken als er een zakelijk adres is.
  - [ ] Voor het indienen nakijken welke contactgegevens de Store openbaar laat zien (Company-account).
  - Nog nodig van Rida: Store-link.
- [ ] Store-pagina invullen en NexusPen indienen

## Gegevens uit Partner Center (invullen zodra bekend)

- Identity Name: nog niet bekend
- Publisher (CN): nog niet bekend
- Publisher display name: Nexus of Language
- Store ID add-on `nexuspen_pro`: nog niet bekend

## Klaar

(nog leeg)
