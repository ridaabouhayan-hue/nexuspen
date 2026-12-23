# NexusPen: werkafspraken voor Claude Code

NexusPen is een lichtgewicht tekenprogramma over je scherm (vervanger van Epic Pen) voor Rida Abouhayan, docent NT2 bij Nexus of Language.

## Altijd eerst lezen
1. `BOUWPLAN.md`: alle afgesproken keuzes. Dit gaat voor bij twijfel.
2. `docs/STATUS.md` en `docs/SPEC-verkoopversie.md`: wat er nu gebeurt en wat de verkoopversie moet kunnen. Werk STATUS.md bij na elke taak die je afrondt (afvinken met datum). Rida werkt ook met Claude in de chat; die werkt dezelfde bestanden bij voor de zakelijke kant (Store, KVK, juridisch, website). Lees ze dus elke keer opnieuw.
3. `docs/ontwerp/`: afbeeldingen van de borden uit het design canvas. In `docs/ontwerp/html/` staat de bron van elk bord, ook van de interactieve borden (6 Tekst, 7 Timer, 8 Thema's). Nieuwere borden (10 t/m 18) gaan voor op oudere.

## Werkafspraken met Rida
- Schrijf in het Nederlands. Gebruik nooit het lange gedachtestreepje, ook niet in code-commentaar, teksten of commits.
- Vraag altijd eerst voordat je iets groots bouwt of verandert. Begin pas met bouwen als Rida "begin met bouwen" zegt.
- Rida is geen programmeur. Leg kort en in gewone woorden uit wat je doet en wat hij moet doen.
- Neem zelf de technische beslissingen en vraag alleen wat alleen Rida kan weten.

## Techniek
- C# 5 met WinForms op .NET Framework 4.8. Dat zit al in Windows, er hoeft niets extra geïnstalleerd te worden.
- De code staat in `src/` (opgesplitst per onderdeel). `docs/NexusPen-1.1-oud.cs` is de oude versie 1.1, ter vergelijking.
- Snelheid: zie `docs/SNELHEID-PLAN.md`. De werkbalk en kleine vensters tekenen zichzelf met UpdateLayeredWindow (zachte hoeken, scherpe rand). Icoontjes staan op hele pixels (Icons.Snapped).
- Icoontjes: Lucide (ISC). Neem de paden letterlijk over uit lucide-static (zie `BOUWPLAN.md`). De SVG-lezer moet path, circle, rect, line, polyline en ellipse kunnen lezen.
- Lettertypes: `assets/fonts/` (SIL OFL), ingebouwd als resource.
- Logo: `assets/` (NexusPen.ico) en `src/Logo.cs`. Het witte potlood is de goedgekeurde versie.
- Tests: `tests/Tests.cs`.

## GitHub
- Privé repository `nexuspen`.
- GitHub Actions op `windows-latest`: bouwen, tests draaien en een installer maken (NexusPen-Setup.exe, bijvoorbeeld met Inno Setup, zonder beheerdersrechten, in %LOCALAPPDATA%\Programs\NexusPen).
- Release gaat vanzelf: staat er een nieuw versienummer op main (`Version` in `src/Program.cs`) en is alles groen, dan maakt GitHub Actions tag vX.Y.Z en een Release met NexusPen-Setup.exe en NexusPen.exe, met `docs/RELEASE.md` als tekst. Verhoog het versienummer dus pas als een versie klaar en nagekeken is, en werk `docs/RELEASE.md` dan bij.
- NexusPen Test (`src/App.cs`, gebouwd met TESTVERSIE) staat los naast de gewone NexusPen en wordt bij elke groene stand van main vernieuwd (tag `test`, een voorlopige Release). Laat Rida nieuwe dingen daar eerst proberen.
- Na elke versie: een aparte code-review (veiligheid, stabiliteit, snelheid) voordat Rida hem krijgt.

## Gebruik
- De pagina Gebruik in Instellingen is alleen voor Rida (`MakerView`); klanten zien hem niet.
- Gebruiksgegevens alleen lokaal (`%APPDATA%\NexusPen\gebruik`). Nooit inhoud van het scherm of wat er geschreven wordt. Er gaat niets naar internet, behalve de optionele check op een nieuwe versie.
