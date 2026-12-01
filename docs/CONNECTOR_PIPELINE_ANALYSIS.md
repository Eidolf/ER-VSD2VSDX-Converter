---
title: "Verfolgung von Verbindungen und Daten durch die Konvertierung"
status: "active"
last_updated: "2026-11-29"
---

# Verfolgung der Verbindungsverluste

## Gegenstand und Einschränkungen

Am 29. November 2026 wurden die beiden VSD-Dateien aus
`C:\Users\Eidolf.A\Downloads\VisioTest` erneut untersucht. Die zugehörigen
manuell in Visio gespeicherten VSDX-Dateien dienen wie im
[Referenzvergleich](WINDOWS_VISIO_QUALITY_ANALYSIS.md) als Referenz.
Die VSD-Dateien sind OLE-Container mit einem `VisioDocument`-Stream; ihre
binären Verbindungs-, Layer- und Property-Daten wurden **nicht unabhängig
dekodiert**. Die unten genannten 25 und 22 Verbindungszeilen sind daher
direkt in den **Referenz-VSDX**, nicht direkt in den VSD gemessen. Dass
Visio beim Speichern jede dieser Beziehungen unverändert übernommen hat,
ist nicht separat nachgewiesen.

Der neue Messlauf ist von den zuvor gelieferten Projekt-VSDX-Dateien zu
unterscheiden: Er verwendet **LibreOffice Portable 26.2.4.2**, Build
`0229ac93fcf0d7cbc6376066c6f35021cef002dc`, und den hier vorliegenden
Projektcode, Git-Stand `b7a23ed`. Die früheren Projektdateien und ihre
Entstehungsumgebung wurden nicht überschrieben; ihre konkreten
Zwischenstände bleiben unbekannt.

Für jede VSD wurde eine hashgleiche Kopie unter neutralem Namen in einem
separaten Sitzungsverzeichnis verarbeitet. LibreOffice wurde wie der
Provider headless mit eigenem Profil und `--convert-to odg` gestartet.
Anschließend las ein kleines Diagnoseprogramm den **unveränderten**
`OdgReader`, fasste das echte Modell ohne Zeichnungstext in JSON zusammen
und rief den **unveränderten** `VsdxWriter` auf. Die Provider-Methode
selbst wurde dabei nicht ausgeführt. .NET SDK 8.0.428 wurde isoliert für
diese Untersuchung verwendet; es wurde kein Projektcode geändert.

LibreOffice meldete `Could not find platform independent libraries <prefix>`;
die Ausgabedateien wurden trotzdem laut Konvertierungsausgabe neu
geschrieben und konnten als ODG-ZIP und XML gelesen werden. Das ist keine
Garantie für eine vollständige oder fehlerfreie Konvertierung. Es gibt
keinen Visio-Öffnungstest, keine visuelle Prüfung und keine
Connector-Verschiebeprobe für den neuen Lauf.

Die Quellen blieben während des Laufs hashgleich:

| Quelle | SHA-256 |
| --- | --- |
| `DB_Ablauf.vsd` | `8fe2ae88cdec608dabbdd1c2c67678919a1892457726886862fbb5e32a84abb6` |
| `Ablaufdiagramm Überwachung.vsd` | `fdfbe64f7790d71e3e0205d1e0d043e53bb4f1f237519a038e66a433c193d054` |

Die Zwischenstände und der Diagnosequelltext liegen lokal unter
`C:\Users\Eidolf.A\.copilot\session-state\bb2b4e7f-6022-415f-b3de-d8738f1308c1\files\connector-trace-20261129`.
ODG und VSDX können vertrauliche Zeichnungsinhalte enthalten und gehören
nicht ungeprüft ins Repository.

| Datei und Stufe | SHA-256 |
| --- | --- |
| DB, `db\input.odg` | `746f399edfcefd0ba4a4cd8286b38feddc7360a8be7470aba9a22db906ceac8e` |
| DB, `db\input.model.json` | `612d28b9eccf2659d9ccfbd96ac112496618771c3eb070dab0b068e3c21094e5` |
| DB, `db\input.trace.vsdx` | `4a8200c6c61529ad0fa59253e7a4ecbd7212e2aa04d2b5d1c6a99dada8a8c8d3` |
| Überwachung, `monitor\input.odg` | `a722f5eddb6ea6692d0e1e149c9e8b1904615de90936e3d74ece73e18fce144f` |
| Überwachung, `monitor\input.model.json` | `76903077e86d52affbb7fdea1ec0debcd25f83eda1de1b085c6f52b4209eb54f` |
| Überwachung, `monitor\input.trace.vsdx` | `06f76fd3c825ea64d9abb5187db3b452d164e744d62d06a6d3bd333a15f0bdea` |

Für die Codeidentität: SHA-256 `Diagram.cs` =
`601df2e07cbea796f5eff5606edbfcedf903422db350286fd808c6a2ab957616`,
`OdgReader.cs` =
`b9bc8a673e265306ff8d060b5506e8d105a89a813e0290dd4058f88abd16d6d3`,
`VsdxWriter.cs` =
`d87e2f53a89feddfcbc32c2ffdef0426f931e9a36188fd79ba4e81c1e458bcd8`.

## Stufenvergleich: DB_Ablauf

„VSD“ bedeutet hier: Original nicht unabhängig dekodiert; die in Visio
gespeicherte Referenz wird als beobachtbarer Ersatz getrennt genannt.
`Connect` zählt **Endpunktbeziehungen**, nicht vollständige Connectoren.

| Datenklasse | VSD / Visio-Referenz | ODG | Reader-Modell | VSDX Writer | Finales Trace-VSDX |
| --- | --- | --- | --- | --- | --- |
| Connectoren / Glue | VSD ungeprüft; Referenz: 25 `Connect`, davon 13 `BeginX`, 12 `EndX`, auf 13 `FromSheet`-Shapes | 0 `draw:connector`, 0 Start-/Ziel- oder Glue-Referenzen und keine Shape-IDs in den geprüften XML-Attributen; Liniengeometrie vorhanden | Kein Typ/Feld für Connector-Endpunkte oder Shape-IDs; 78 Shapes einschließlich 26 Gruppen | Schreibt Shapes/Geometrie, aber keinen `Connects`-Abschnitt | 0 `Connect`; 78 Shapes |
| Layer | VSD ungeprüft; Referenz: 2 Layer mit Mitgliedschaften | 5 LibreOffice-Standardlayer deklariert; alle 52 `draw:layer`-Attribute sind `layout` | Ein Layer `layout` | Schreibt Modell-Layer und passende Mitgliedschaften | Ein Layer `layout` |
| Shape Properties | VSD ungeprüft; Referenz: keine direkten `Property`-Abschnitte auf Seiten-Shapes | Keine entsprechende Shape-Property-Struktur gefunden | Keine Shape-Property-Sammlung | Keine `Property`-Abschnitte | Keine direkten `Property`-Abschnitte |
| Master Properties | VSD ungeprüft; Referenz: 12 Shapes verwenden zwei Master mit je 7 Property-Zeilen | Keine Visio-Master-Property-Struktur gefunden | Keine Visio-Master oder Master-Properties | Keine Visio-Master-Parts | Keine Visio-Master-Parts |
| Textattribute | VSD ungeprüft; Referenz: 14 nichtleere Texte | 14 Textframes, Calibri 6 pt und Farben; `T3` setzt weißen Zeichenhintergrund | 14 Texte, 27 Runs; Calibri 6 pt, davon 11 grün und 16 schwarz; kein Zeichenhintergrundfeld | Schreibt die Modell-Fonts/-Größen/-Farben, aber keinen Zeichenhintergrund | 14 Texte; 27 `Font=Calibri`-Zellen |

Im ODG gibt es 26 Gruppen, 11 Linien, 3 Polylinien und 24 Polygone. Diese
sichtbare Geometrie ist nicht gleichbedeutend mit einer gespeicherten
Endpunktbeziehung. Der Reader meldete bei 12 Shapes eine Ersetzung von
Gradientenfüllungen durch Volltonfarben.

## Stufenvergleich: Ablaufdiagramm Überwachung

| Datenklasse | VSD / Visio-Referenz | ODG | Reader-Modell | VSDX Writer | Finales Trace-VSDX |
| --- | --- | --- | --- | --- | --- |
| Connectoren / Glue | VSD ungeprüft; Referenz: 22 `Connect`, davon 13 `BeginX`, 9 `EndX`, auf 13 `FromSheet`-Shapes | 0 `draw:connector`, 0 Start-/Ziel- oder Glue-Referenzen und keine Shape-IDs in den geprüften XML-Attributen; Liniengeometrie vorhanden | Kein Typ/Feld für Connector-Endpunkte oder Shape-IDs; 142 Shapes einschließlich 48 Gruppen | Schreibt Shapes/Geometrie, aber keinen `Connects`-Abschnitt | 0 `Connect`; 142 Shapes |
| Layer | VSD ungeprüft; Referenz: 4 Layer mit Mitgliedschaften | 5 LibreOffice-Standardlayer deklariert; alle 96 `draw:layer`-Attribute sind `layout` | Ein Layer `layout` | Schreibt Modell-Layer und passende Mitgliedschaften | Ein Layer `layout` |
| Shape Properties | VSD ungeprüft; Referenz: keine direkten `Property`-Abschnitte auf Seiten-Shapes | Keine entsprechende Shape-Property-Struktur gefunden | Keine Shape-Property-Sammlung | Keine `Property`-Abschnitte | Keine direkten `Property`-Abschnitte |
| Master Properties | VSD ungeprüft; Referenz: 32 Shapes verwenden sechs Master mit je 3 oder 4 Property-Zeilen | Keine Visio-Master-Property-Struktur gefunden | Keine Visio-Master oder Master-Properties | Keine Visio-Master-Parts | Keine Visio-Master-Parts |
| Textattribute | VSD ungeprüft; Referenz: 33 nichtleere Texte, direkte Arial-Angaben | 35 Frames, davon 33 nichtleer; `T1`–`T7` verweisen auf Font-ID `Arial1`, deren `font-face`-Familie `Arial` ist; `T5` setzt weißen Zeichenhintergrund | 33 Texte, 77 Runs; alle Fontwerte `Arial1`, kein Zeichenhintergrundfeld | Schreibt den Modellwert als `Font` | 77 `Font=Arial1`-Zellen |

Im ODG gibt es 48 Gruppen, 11 Linien, 5 Polylinien, 17 Pfade und 28
Polygone. Bei der Übertragung wurden keine Readerwarnungen ausgegeben.
Die zwei leeren Textframes werden nicht als Text-Shapes im Modell
behalten.

## Exakte Verlustgrenzen

### Verbindungen, Layer und Properties

Die ODG-Pakete enthalten `mimetype`, ein `Configurations2`-Verzeichnis,
`content.xml`, `styles.xml`, `meta.xml`, `settings.xml`, Manifest und
Vorschaubild; es wurden insbesondere alle
Zeichenobjekt-Tags und Attribute auf Connector-/Glue-/Shape-ID-Referenzen
untersucht. Das Ergebnis sind gewöhnliche Zeichenobjekte ohne gespeicherte
Zuordnung der Enden zu Ziel-Shapes. Beide VSDX-Referenzen speichern dagegen
die unten einzeln aufgeführten Beziehungen.

**Belegt:** Bei diesem Lauf sind die referenzierten Verbindungsbeziehungen,
die referenzierten Layernamen und die Visio-Master-Property-Definitionen
spätestens **nach der Kombination aus LibreOffice-VSD-Import und ODG-
Speicherung** nicht im ODG enthalten. Ohne Untersuchung des
LibreOffice-internen Modells lässt sich nicht entscheiden, ob sie beim
Einlesen selbst oder erst beim ODG-Export verschwanden. Da die VSD-Binärdaten
nicht unabhängig ausgewertet wurden, ist die vollständige Rückführung
jeder einzelnen Referenzbeziehung auf die VSD-Quelle nicht direkt belegt.
Aus fehlenden direkten Referenz-`Property`-Abschnitten folgt auch nicht,
dass die VSD keine individuellen Shape-Daten enthält.

**Zusätzliche eigene Begrenzung:** Das tatsächlich instanziierte
[`Diagram`-Modell](../src/Vsd2Vsdx.Core/Model/Diagram.cs) hat keine
Connector-Endpunkt- oder Master-/Shape-Property-Felder. Der
[`OdgReader`](../src/Vsd2Vsdx.Providers.LibreOffice/OdgReader.cs)
behandelt zudem `draw:connector` nicht als unterstützten Shape-Typ. Der
[`VsdxWriter`](../src/Vsd2Vsdx.Core/Vsdx/VsdxWriter.cs) schreibt keinen
`Connects`-Abschnitt und keine Visio-Master-Parts. Selbst wenn ein anderes
ODG entsprechende Semantik enthielte, wäre deren Übernahme im aktuellen
Code also nicht implementiert. Die im ODG fehlenden Beziehungen können
mit einer isolierten Writer-Korrektur nicht aus vorhandenen eindeutigen
Endpunktdaten wiederhergestellt werden.

### Textattribute und Textinhalt

- **Eigener Reader-Verlust, beide Dateien:** In DB verwenden zwei
  nichtleere ODG-Spans den Stil `T3`, in Überwachung vier den Stil `T5`;
  diese Stile setzen `fo:background-color="#ffffff"`. Das `CharStyle`-
  Modell enthält keinen Zeichenhintergrund und der Reader übernimmt ihn
  nicht. Der Writer kann ihn folglich nicht aus diesem Modell ausgeben.
  Ob der ursprüngliche Visio-Text denselben Hintergrund besaß oder wie
  stark dies sichtbar ist, wurde nicht geprüft.
- **Eigener Reader-Verlust, Überwachung:** In `content.xml` und
  `styles.xml` definiert `style:font-face` die ID `Arial1` mit
  `svg:font-family="Arial"`. Die Textstile `T1`–`T7` referenzieren
  `Arial1`. `ReadCharStyle` übernimmt diese **ODF-interne ID** direkt
  statt sie auf die Familienangabe aufzulösen: Alle 77 Modell-Runs und
  alle 77 Writer-Fontzellen enthalten `Arial1`. Dies ist ein konkreter
  Verlust der ODG-Familienzuordnung im Reader; ob Visio dadurch eine
  Ersatzschrift verwendet, ist nicht geprüft. Die zuvor vom Anwender
  gelieferte Projektdatei enthält `Arial`, nicht `Arial1`; die
  LibreOffice-Version ihres Laufs ist unbekannt.
- **Referenz zu ODG, Überwachung:** Die sechs zuvor anhand ihres Textes
  eindeutig zugeordneten Referenz-Shapes `26`, `30`, `31`, `47`, `54`,
  `23` unterscheiden sich bereits im ODG um insgesamt sieben Leerzeichen.
  Der Vergleich normalisiert NFC und Zeilenenden, entfernt ein letztes
  Referenz-Zeilenende und interpretiert ODF-Whitespace und explizites
  `text:s`. Alle 29 eindeutig zugeordneten Überwachung-Texttripel stimmen
  vom so interpretierten ODG bis zum Reader exakt überein; alle 33 Modell-
  Texte stimmen mit dem neuen Writer-Ausgang exakt überein. Das lokalisiert
  diese sieben Unterschiede für den neuen Lauf vor dem Reader, nicht
  unabhängig direkt auf die VSD.
- **DB-Texte:** Alle 14 eindeutig zugeordneten Referenztexte stimmen nach
  Entfernen eines letzten Referenz-Zeilenendes mit den interpretierten
  ODG- und Reader-Texten überein; alle 14 Modelltexte stimmen mit dem neuen
  Writer-Ausgang überein. Dies belegt nicht identische Darstellung oder
  vollständige Formatierung.

## Alle 47 Referenz-Endpunktbeziehungen

Die folgende Liste ist direkt aus `visio/pages/page1.xml` der beiden
Referenzdateien gelesen. `B` steht für `BeginX`, `E` für `EndX`;
`Ziel.Xn` bedeutet `ToSheet=Ziel`, `ToCell=Connections.Xn`, und
`Ziel.PinX` entsprechend `ToCell=PinX`. Die IDs gelten **nur für die
jeweilige Referenzseite**; sie werden nicht als ODG- oder Original-VSD-IDs
ausgegeben. Für jede Zeile fehlen im neuen ODG identifizierbare
Endpunktreferenzen und im finalen Trace-VSDX `Connect`-Zeilen.

| DB `FromSheet` | B-Ziel | E-Ziel |
| ---: | --- | --- |
| 9 | 7.PinX | 8.X4 |
| 13 | 8.X3 | 10.X4 |
| 14 | 11.X3 | 12.X4 |
| 15 | 12.X3 | 29.X4 |
| 16 | 10.X3 | 11.X4 |
| 17 | 29.X3 | 30.X4 |
| 18 | 30.X3 | 31.X4 |
| 19 | 31.X3 | 32.X4 |
| 20 | 32.X3 | 33.X4 |
| 21 | 33.X3 | 34.X4 |
| 22 | 34.X3 | 35.X3 |
| 23 | 35.X1 | 7.X1 |
| 24 | 35.X2 | — |

| Überwachung `FromSheet` | B-Ziel | E-Ziel |
| ---: | --- | --- |
| 10 | 7.X1 | 9.X4 |
| 13 | 12.X4 | — |
| 17 | 15.X3 | — |
| 20 | 18.X3 | 53.X4 |
| 21 | 12.X2 | 22.X1 |
| 35 | 34.X3 | 12.X3 |
| 36 | 9.X3 | 34.X4 |
| 38 | 22.X3 | 37.X4 |
| 39 | 37.X3 | — |
| 49 | 53.X3 | 19.X2 |
| 52 | 50.X3 | 16.X3 |
| 55 | 16.X4 | — |
| 56 | 16.X2 | 45.X1 |

Ein `—` bedeutet, dass in der Referenz für diesen Endpunkt keine
`Connect`-Zeile vorliegt; es wird nicht als zusätzlicher Verlust gezählt.

## Antworten und nächste Maßnahme

1. **Wo gehen die 47 Beziehungen verloren?** Die 25 beziehungsweise 22
   Beziehungen sind in den Visio-Referenzen nachgewiesen und im neuen
   LibreOffice-ODG nicht als Endpunktreferenzen vorhanden. Die engste
   nachgewiesene Grenze ist VSD → LibreOffice-Import **plus** ODG-Export.
   Ein direkter VSD-Binärnachweis und die Trennung von Import und Export
   fehlen. Reader und Writer sind außerdem selbst nicht dafür ausgelegt.
2. **Kann der aktuelle LibreOffice-Weg sie grundsätzlich liefern?** Für
   diese beiden Dateien und LibreOffice 26.2.4.2 liefert der getestete
   ODG-Pfad sie nicht. Das beweist keine Aussage über jede LibreOffice-
   Version, andere Formate oder ein alternatives Importverfahren.
3. **Gewinn einer Korrektur im bestehenden Code:** Eine reine
   Reader-/Writer-Korrektur kann die 47 Beziehungen aus diesen ODGs nicht
   anhand gespeicherter Endpunktreferenzen zurückholen. Ein Qualitätsgewinn
   ist konkret für die verlorene ODG-Fontfamilienzuordnung und den
   Zeichenhintergrund erreichbar; sein visueller Umfang ist nicht gemessen.
4. **Visio-Provider:** Die vorhandenen Visio-Referenzen enthalten die 47
   Beziehungen. Ob ein nicht implementierter Provider sie genauso erhält,
   ist nicht getestet; die Visio-Bewertung wird hier nicht weitergeführt.
5. **Höchster Nutzen:** Für Connector-Glue zunächst einen nachweislich
   semantikerhaltenden Zugang zur Quelle beziehungsweise zu einem
   Zwischenergebnis prüfen; keine Endpunkte aus bloßer Nähe als sicher
   rekonstruieren. Unabhängig davon ist die gezielte Auflösung von ODF-
   Font-Face-IDs im Reader die klar belegte Korrekturmöglichkeit für
   vorhandene Daten. Keine Implementierung wurde in dieser Analyse begonnen.
