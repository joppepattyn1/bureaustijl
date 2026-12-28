# Bureaustijl

**[Bureaustijl.exe downloaden](https://github.com/joppepattyn1/bureaustijl/raw/download/Bureaustijl.exe)** (testversie, Windows 10 en 11)

Windows-programma om je taakbalk, achtergronden en Verkenner aan te passen.

- **Thema's:** 16 stuks, van Kerst en Halloween tot Lente, Oceaan, Regenstad en Feest
- **Taakbalk:** doorzichtig, eigen kleur, matglas, kleurverlopen, zuurstok of regenboog, iconen links, midden of rechts
- **Versiering:** lampjes, sneeuw, bloesem, blaadjes, hartjes, belletjes, regen, slingers, sterretjes of een neonlijn
- **Huisdier:** een kat, hond, eend, pinguïn of spookje dat over je taakbalk wandelt
- **Achtergronden:** per scherm een andere foto, video, gif, een van de 12 vaste achtergronden of een van de 14 live achtergronden
- **Verkenner:** gekleurde vensterrand en titelbalk, hoeken, gekleurde mappen en weergaveopties
- **Alles herstellen** zet je oorspronkelijke instellingen terug

De plaats van de iconen, de kleurverlopen, zuurstok en regenboog werken alleen op Windows 11.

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
