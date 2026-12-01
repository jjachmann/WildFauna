# Beta-Upload – WildFauna 0.1.0 (Hexium)

Team: **ElrondAImladris** · Seite: https://valheim.hexium.gg · Mod-Seite danach: https://valheim.hexium.gg/mods/ElrondAImladris/WildFauna

## Paket (fertig gebaut)
| Datei | Abhängigkeiten im Manifest |
|---|---|
| `bin\WildFauna-0.1.0.zip` | denikson-BepInExPack_Valheim-5.4.2360, ValheimModding-Jotunn-2.30.3 |

Die zip enthält: `manifest.json`, `icon.png` (256×256), `README.md`, `CHANGELOG.md`, `LICENSE` (MIT) und `WildFauna.dll`
(Modelle, Felltexturen und die Texte Englisch/Deutsch sind in die DLL eingebettet, ca. 14 MB).

Das Paketformat lässt nur Versionen der Form `x.y.z` zu. „Beta“ steht deshalb im README (erster Absatz) und im
Changelog („0.1.0 – first beta“), nicht in der Versionsnummer.

## Vorschlag Kategorien
Valheim 1.0 · Client & Server · Enemies · Taming · Pieces · Crafting · Config · Language

## Bilder
Hexium hostet keine Bilder; sie erscheinen nur als `![alt](url)` mit öffentlicher Adresse. Die sieben Bilder aus
`images\` liegen im öffentlichen GitHub-Repo (https://github.com/jjachmann/WildFauna); `images\urls.json` zeigt auf deren Rohdateien
(`raw.githubusercontent.com/.../main/images/...`), der Paketschritt setzt die Links ins Paket-README.
Werden Bilder umbenannt oder verschoben, `urls.json` anpassen und neu bauen.

## Quelltext
https://github.com/jjachmann/WildFauna (öffentlich, MIT). Im Manifest als `website_url` eingetragen; das README lädt zu Issues und Pull Requests ein.

## Wichtig für Server und Mitspieler
- Server und alle Spieler brauchen die Mod in derselben Minor-Version (0.1.x). Wer sie nicht hat, wird beim Verbinden
  abgewiesen.
- Die Welt-Einstellungen (Spawn, Zucht, Füttern, Temperament, Arten) gibt der Server vor.
- In den eigenen Gruppen-Profilen („… with the Adventure People“) erst nach dem Upload die Version von Hexium
  installieren. Der Build liefert nur dorthin aus, wo die Mod schon liegt – derzeit nur das Testbed-Profil.

## Geprüft (01.12.2026, Valheim 1.0.32, Jötunn 2.30.3)
Siehe Abschnitt „Prüfprotokoll“ am Ende dieser Datei.

## Bekannte Grenzen (stehen auch im README)
- Mehrere Spieler gleichzeitig an denselben Tieren und von einem Spieler gehostete Spiele sind nicht getestet
  (nur ein Steam-Konto). Der Code für diesen Fall wurde durchgesehen und an drei Stellen nachgebessert, aber nicht
  im Spiel erprobt.
- Leistung nur auf einem Rechner gemessen (RTX 4050 Laptop).
- Spawn-Raten sind eine erste Balance.

## Nach dem Upload
- Im Testbed-Profil die lokal eingespielte Mod durch die Version von Hexium ersetzen (gleiche GUID, Config bleibt).
- README-Links prüfen (Abhängigkeiten, „Bugs & feature wishes“).

## Prüfprotokoll (finaler Build, DLL-SHA1 beginnt mit `984c5f0be1a9`)
Alle Läufe mit `tools\run-test.ps1` bzw. `tools\net-test.ps1` in einem eigenen Wegwerf-Profil; in jedem Lauf 0 Fehler im Log.
Spawn-Dichte und Leistung wurden mit dem Stand vor den letzten Korrekturen aus der Code-Durchsicht gemessen (diese
berühren weder Spawn-Raten noch Darstellung); alle anderen Zeilen stammen vom finalen Build.

| Prüfung | Ergebnis |
|---|---|
| Laden | 39 Kreaturen, 29 Items, 14 Bauteile; Texte: 152 Namen/Beschreibungen, 0 fehlend (Englisch im Spiel, Deutsch per Tabellenprüfung) |
| Beute | Tabelle aller 39 Tiere kontrolliert – nur eigene Einträge, Jungtiere von Fuchs, Polarfuchs, Biber, Kaninchen, Wolf, Dachs lassen nichts fallen |
| Verhalten (Einzelspieler) | Trog, Füttern, Zähmen, Zucht, Geburt, Familien-Spawn |
| Temperament | 18 von 20; die zwei Fehlschläge sind der Testfall „Tier beruhigt sich“ bei Wildschwein und Wolf (das Tier lässt sich im Test nicht vom Spieler wegsetzen) |
| Kadaver, Trophäen, Icons | alle 13 Arten; Reh-Trophäe und Wildschweinfell nachgebessert |
| Dedizierter Server | lädt ohne Grafik; Client: Verhaltenstest, Server-Einstellungen kommen an; Speichern + Neustart: alles noch da; der Server führt die Tiere allein weiter (Geburt und Heranwachsen ohne Spieler) |
| Client ohne Mod | wird abgewiesen („Missing mod on client: WildFauna“) |
| Neben 51 anderen Mods (Kopie des Testbed-Profils, u. a. Marlthon Land/Air/SeaAnimals, Seasons, Seasonality) | 52 Plugins geladen, Verhaltenstest bestanden |
| Spawn-Dichte | 14–16 Tiere im 120-m-Umkreis nach mehreren Tagen an einem Ort (ohne Obergrenze: 54 im Schwarzwald); Bären und Eisbären erscheinen |
| Leistung | 78 Tiere im Bild: +2,7 ms pro Bild gegenüber leerer Szene (Vanilla-Tiere: +0,8 ms), RTX 4050 Laptop, 1280×720 |
| Code-Durchsicht | unabhängig, Schwerpunkt Mehrspieler; fünf Befunde, vier behoben (Beute der Jungtiere, Dachse verschwanden morgens, Provokation über Spielergrenzen, Trog-Fressen), einer als Näherung dokumentiert (Obergrenze zählt nur geladene Tiere) |
