# Bureaustijl

**[Bureaustijl.exe downloaden](https://github.com/joppepattyn1/bureaustijl/raw/download/Bureaustijl.exe)** (testversie, Windows 10 en 11)

Windows-programma om je taakbalk en achtergronden aan te passen.

- **Thema's:** Kerst, Oud en nieuw, Winter, Halloween, Neon en Ruimte
- **Taakbalk:** doorzichtig, eigen kleur, matglas, kleurverloop of zuurstok, iconen links, midden of rechts, lampjes en sneeuw
- **Achtergronden:** per scherm een andere foto, video, gif of ingebouwde live achtergrond
- **Alles herstellen** zet je oorspronkelijke instellingen terug

De plaats van de iconen, het kleurverloop en de zuurstok werken alleen op Windows 11.

## Hoe het werkt

`app/` is het programma (C#, .NET Framework 4.8, dat al in Windows zit). `tap/` is een kleine module die
in Verkenner wordt geladen, omdat Windows 11 geen gewone instelling heeft voor de kleur van de taakbalk.
Stopt het programma, dan zet de module de taakbalk terug.

## Zelf bouwen

`./bouw.sh` op Linux met de .NET 10 SDK. Het resultaat staat in `uitgave/Bureaustijl.exe`.

## Updates

Het programma kijkt bij het starten en daarna om de zes uur op de tak `download` of er een nieuwere versie is.
`./uitbrengen.sh SLEUTEL.pem NIEUWS.txt MAP` bouwt en ondertekent een nieuwe versie. Verhoog eerst `<Version>` in
`app/Bureaustijl.csproj`. De geheime sleutel staat niet in deze repo en hoort daar ook niet.
