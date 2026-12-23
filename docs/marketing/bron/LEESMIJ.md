# Dia's voor de filmpjes op de website

Deze dia's staan achter NexusPen als GitHub de korte filmpjes maakt (`NexusPen.exe --reclame docs/marketing/slides`).

- `bron/*.html`: de bron van elke dia (Engels). Lettertypes komen uit `assets/fonts`.
- `slides/*.png`: de dia's zelf, 1920 x 1080. Na een wijziging in de bron opnieuw maken (Claude doet dat met Playwright).
- De dia's die met `g-` beginnen zijn groot, voor de voorbeelden op het eerste scherm van de website (`AdSharp`). Zichtbaar is y 110 tot 970.
- Dia's met `c-` zijn voor filmpjes van dichtbij: bovenaan is ruimte voor de grote werkbalk (tot y 185).

De filmpjes zelf komen als bestand `NexusPen-reclame` bij de bouw op GitHub (bij een pull request of met de hand).
