# Code-review voor de verkoopversie (21-12-2026, versie 1.16.0)

Het hele programma nagekeken op veiligheid, stabiliteit en snelheid, in vijf delen. Elke vondst is daarna in de code gecontroleerd.
Nog niets hersteld: dat wacht op "begin met bouwen" van Rida. Vink af met datum als een punt klaar is.

## Eerst: beslissingen van Rida

Gekozen (22-12-2026): B1 alles wissen bij netjes afsluiten, B2 schakelaar "Ik deel ook mijn scherm" in Instellingen > Opnemen, B3 alleen het scherm onder de muis.

- [x] 22-12-2026: **B1. "Tekening bewaren: Nooit" bewaart toch.** De tekening (ook getypte tekst, bijvoorbeeld namen) wordt elke 1,5 s op schijf gezet om een crash op te vangen, en blijft daarna als "vorige tekening" staan. Op een gedeelde klas-pc is de les van gisteren dus terug te halen. Keuze: bij "Nooit" alles wissen bij netjes afsluiten (crash-herstel blijft), of zo laten en de tekst aanpassen.
- [x] 22-12-2026: **B2. Opnemen en tegelijk schermdelen.** Tijdens een opname van "Dit scherm" of "Een stuk" zien cursisten in Teams of Zoom je tekening niet (nodig voor een soepel filmpje). Keuze: een schakelaar "Ik deel ook mijn scherm" (dan zien ze hem wel, filmpje iets minder soepel), of alleen een melding bij de start.
- [x] 22-12-2026: **B3. Schermafbeelding met een beamer erbij.** Nu gaan alle schermen samen op de foto, ook je laptopscherm. Keuze: alleen het scherm waar je muis staat, of alles zoals nu.

## Ernstig

- [x] 22-12-2026: **E1. Opname onspeelbaar bij een abrupt einde.** Crash, stroom weg of schijf vol: het hele filmpje speelt niet af. Oplossing: MP4 in stukjes schrijven (gefragmenteerd), en netjes stoppen als er minder dan 300 MB vrij is. (Recorder.cs)
- [x] 22-12-2026: **E2. Starten van een opname kan NexusPen laten stoppen.** Duurt het starten lang (bluetooth-headset), dan denkt de bewaker dat NexusPen vastzit en stopt hem. Oplossing: de bewaker even laten wachten. (Overlay.Opnemen.cs)
- [x] 22-12-2026: **E3. Crash als het geheugen voor het tekenvlak niet lukt.** Zeldzaam, na slaapstand of schermwissel met heel grote schermen. Oplossing: controleren en later opnieuw proberen. (Overlay.Schermen.cs)
- [x] 22-12-2026: **E4. Crash bij +/- op een afbeelding** als er 13 of meer afbeeldingen op de pagina staan. (Overlay.Selecteren.cs)
- [x] 22-12-2026: **E5. Instellingen of tekening leeg na stroomuitval.** Het bestand wordt niet echt naar de schijf geschreven voor het vervangen; dan staat bijvoorbeeld de taal ineens op Nederlands. Oplossing: echt wegschrijven, reservekopie houden en die lezen als het bestand kapot is. (Settings.cs, Store.cs)
- [x] 22-12-2026: **E6. "Andere kleur" in het selectiebalkje opent een venster dat je niet kunt bereiken.** Oplossing: zoals bij Afbeelding kiezen. (Popups.cs)

## Middel

- [x] 22-12-2026: **M1.** Ingeklapt NexusPen klapt vanzelf open (en tekenmodus aan) als je de beamer loskoppelt. (Toolbar.cs)
- [x] 22-12-2026: **M2.** Geluid loopt 0,1 tot 0,6 s achter op het beeld in een opname. (Recorder.cs)
- [x] 22-12-2026: **M3.** De pen kan haperen tijdens een opname met het bord aan (opname en tekenen wachten op elkaar). (Overlay.Schermen.cs)
- [x] 22-12-2026: **M4.** Automatisch bewaren kan midden in een lijn een hapering geven, en schrijft ook pagina's die niet veranderd zijn. (Overlay.Tekenen.cs)
- [x] 22-12-2026: **M5.** Een verborgen timer op het hele scherm wordt toch elke seconde helemaal opnieuw getekend. (TimerForm.cs)
- [x] 22-12-2026: **M6.** De pagina Gebruik leest alle logs ooit, bij elke keer tekenen; logs worden nooit opgeruimd. (Usage.cs)
- [x] 22-12-2026: **M7.** Met 4 of meer afbeeldingen op een pagina wordt alles traag (ze worden steeds opnieuw verkleind). (Render.cs, Store.cs)
- [x] 22-12-2026: **M8.** "Een venster" opnemen valt zonder melding terug op het hele stuk scherm als Windows het venster weigert (dan komen meldingen en chat mee). Oplossing: melden in plaats van stil terugvallen. (Recorder.cs)
- [x] 22-12-2026: **M9.** Een goed filmpje wordt soms gemeld als mislukt, en na een mislukte start blijft een kapot bestand achter. (Recorder.cs)
- [x] 22-12-2026: **M10.** Twee schermafbeeldingen binnen een seconde: de eerste wordt overschreven. Opslaan gebeurt op de schermdraad (kort vastlopen). (Overlay.Schermafbeelding.cs)

## Klein

- [x] 22-12-2026: K1. Exporteren van instellingen neemt de opnamemap en de microfoonnaam mee (bevat je Windows-naam). (SettingsForm.cs)
- [x] 22-12-2026: K2. Lukt een sneltoets niet bij het starten, dan merk je dat niet. (Overlay.Opstarten.cs)
- [x] 22-12-2026: K3. "NexusPen draait al" staat altijd in het Nederlands. (Program.cs)
- [x] 22-12-2026: K4. Weggegumde gaatjes staan op de verkeerde plek na beamer aan/uit of "naar ander scherm". (Overlay.Schermen.cs)
- [x] 22-12-2026: K5. Pijltje ingedrukt houden met een selectie: blijft na loslaten doorschuiven op een volle pagina. (Overlay.Toetsen.cs)
- [x] 22-12-2026: K6. Vervagen: elke verdwenen lijn tekent het hele scherm opnieuw. (Overlay.Tekenen.cs)
- [x] 22-12-2026: K7. Ongedaan maken klopt niet meer na snel schuiven met twee verschillende groepen. (Overlay.Groep.cs)
- [x] 22-12-2026: K8. Pagina weg na Alles wissen: de gewiste tekening is zonder vraag voorgoed weg. (Overlay.Bord.cs)
- [x] 22-12-2026: K9. Bord sluiten terwijl je een tekst wijzigt (met wissen bij sluiten): die tekst ontbreekt in "vorige". (Overlay.Bord.cs)
- [x] 22-12-2026: K10. Opnieuw doen is weg na een klik in een tekst zonder te wijzigen. (Overlay.Tekst.cs)
- [ ] K11. (uitgesteld: alleen sneller, niet fout; later) Teksten en veel geselecteerde dingen: onnodig veel rekenwerk bij opnieuw tekenen en schuiven. (Render.cs, Overlay.Groep.cs)
- [x] 22-12-2026: K12. Vergrootglas, lange rechtsklikmenu's, diktetipje en de timer na "naar ander scherm" kunnen buiten het scherm vallen. (Loupe.cs, MenuPopup.cs, Popups.cs, TimerForm.cs)
- [x] 22-12-2026: K13. Een melding krijgt de verkeerde grootte bij schermen met een verschillende schaal. (Toolbar.cs)

## Hoort bij de spec (wordt daar gedaan)

- Spec punt 4: de Store-versie kijkt nu nog op GitHub naar updates (krijgt een fout, want de repo is privé).
- Spec punt 7: in het Store-pakket werken "Starten met Windows" en "map openen" / "foutlog openen" anders; daar aanpassen.
- Later: de eigen installer ondertekenen (certificaat) zodat een update ook gecontroleerd wordt op de uitgever.

## In orde bevonden

Updates alleen via HTTPS van GitHub met controle van de SHA-256; geen geheimen in de code; geen onveilige bestandspaden; gebruikslogboek en foutlog bevatten geen tekst, namen of schermbeelden; Windows-koppelingen (P/Invoke, DirectX, opnemen) kloppen voor 64-bit; draden vangen hun fouten af; GDI-handles en timers worden opgeruimd.
