---
title: "Windows- und Visio-Qualitätsanalyse"
status: "active"
last_updated: "2026-12-01"
---

# Windows- und Visio-Qualitätsanalyse

Die anschließende Untersuchung eines neuen LibreOffice-Laufs mit tatsächlichem
Reader-Modell steht in
[Verfolgung der Verbindungsverluste](CONNECTOR_PIPELINE_ANALYSIS.md).

### Nachtrag: automatisierter Visio-Provider

Die nachfolgende Paket- und Textanalyse dokumentiert weiterhin die manuelle
Visio-Referenz gegen die frueheren LibreOffice-Projektdateien und den
historischen Stand vom 29. November 2026. Seitdem wurde ein Visio-Provider
implementiert und real mit beiden VSD-Quellen sowie den drei Repository-
Fixtures ausgefuehrt. Alle fuenf Dateien wurden gespeichert, in Visio erneut
geoeffnet und als VSDX-Pakete geprueft; Quellhash-Schutz und Bereinigung der
eigenen Visio-Prozesse bestanden. Die neuen Messwerte und der direkte
Providervergleich stehen in [VISIO_PROVIDER.md](../VISIO_PROVIDER.md).

Bei DB und Ueberwachung stimmen die gemessenen Seiten-, Shape-, Connect-,
Layer-, Master-Property-, Text- und Fontzaehler des Providerpakets jeweils
mit der manuellen Referenz ueberein. Das ist ein Strukturzaehlervergleich,
kein Nachweis identischer Text-/Property-Werte, Layer-Mitgliedschaften,
Connector-Glue oder visueller Treue. Die folgenden Analysen zu den
LibreOffice-Endstaenden und ihren Textunterschieden bleiben davon unberuehrt;
sie ordnen die Verluste weiterhin keiner einzelnen Pipeline-Stufe zu.

## Vergleich der vorliegenden Dateien vom 29. November 2026

Die folgenden Ergebnisse ergänzen den historischen Zwischenstand unten.
Untersucht wurden ausschließlich die sechs vom Anwender bereitgestellten
Dateien in `C:\Users\Eidolf.A\Downloads\VisioTest`. Die beiden Dateien
ohne Zusatz `-LibreOffice` werden entsprechend der Angabe des Anwenders als
manuell von Visio gespeicherte Referenzen verwendet; die beiden Dateien mit
Zusatz als Projektresultate. Zum damaligen Analysezeitpunkt war weder ein
Provider noch COM-Code implementiert oder ausgeführt; der spaetere reale
Providerlauf ist im Nachtrag oben dokumentiert.

| Datei | SHA-256 |
| --- | --- |
| `DB_Ablauf.vsd` | `8fe2ae88cdec608dabbdd1c2c67678919a1892457726886862fbb5e32a84abb6` |
| `DB_Ablauf.vsdx` | `f158ba3f5ac4798cac80d47d8f8741592b7381533a8e79c43aff2b77e81e35ac` |
| `DB_Ablauf-LibreOffice.vsdx` | `7db1a82bfbd26a2c807f9949583135c412deeb2e60aaf970373622f0240f6b4b` |
| `Ablaufdiagramm Überwachung.vsd` | `fdfbe64f7790d71e3e0205d1e0d043e53bb4f1f237519a038e66a433c193d054` |
| `Ablaufdiagramm Überwachung.vsdx` | `74962e4a02e1f6e8bcab80e87da04aec013c99061dfa759bc6d16ac3beddf456` |
| `Ablaufdiagramm_Ueberwachung-LibreOffice.vsdx` | `390664c099f03954e99e661a5c42ee4f2d8b9bb5c5cec4ce38d9218933b21757` |

### Methode und Grenzen

Die vier VSDX-ZIP-Dateien wurden mit Python 3.14 und
`xml.etree.ElementTree` lokal gelesen; ZIP-Integritätsprüfungen verliefen
ohne Fehler. Gezählt wurden `Shape`-, `Text`- und `Connect`-Elemente der
Seiten-XML, Layer-Zeilen des PageSheet sowie Property-Abschnitte in Seiten
und verwendeten Mastern. Master-IDs wurden über `masters.xml` und dessen
Beziehungen aufgelöst. Die Quelldateien wurden nicht verändert.

Das ist ein **Paketvergleich**, keine Visio-Öffnungs-, Rendering- oder
Funktionsprüfung. Eine direkte unabhängige Prüfung der VSD-Originale gegen
die Visio-Referenzen erfolgte nicht; eine vollständige Erhaltung beim
manuellen Visio-Speichern ist nicht belegt. Ein ODG und ein Reader-Modell
aus den **konkreten vorgelegten Projektläufen** sowie deren LibreOffice-/
Converter-Versionen und Warnungsberichte liegen im Testordner nicht vor.
Die älteren Linux-ODG-Messungen unten stammen von denselben Quellbytes, aber
nicht nachweislich von diesen Projektläufen. Sie werden deshalb nicht als
deren Zwischenstand für eine A-/B-/C-Zuordnung verwendet.

Beim Textvergleich wurden Shape-Texte mit Unicode-NFC und vereinheitlichten
Zeilenenden verglichen. Als zusätzliche Vergleichsvariante wurde genau ein
abschließender Zeilenumbruch je Text entfernt; ein weiterer Vergleich fasst
alle Whitespace-Folgen zusammen. Diese Varianten werden getrennt
ausgewiesen, weil sie tatsächliche Leerraumunterschiede verdecken können.
Objektzuordnungen anhand identischen normalisierten Textes sind nur bei
eindeutigem Text eindeutig; Shapes unterschiedlicher Struktur sind nicht
allein anhand ihrer Gesamtzahl 1:1 zuordenbar.

### Ergebnisse pro Datei

| Merkmal | DB: Visio / Projekt | Überwachung: Visio / Projekt |
| --- | --- | --- |
| Seiten | 1 / 1 | 1 / 1 |
| Seitengröße | jeweils 210 × 297 mm | jeweils 210 × 297 mm |
| `Shape`-Elemente, einschließlich Gruppen | 26 / 78 | 48 / 142 |
| davon `Type=Group` | 0 / 26 | 0 / 48 |
| nichtleere `Text`-Elemente | 14 / 14 | 33 / 33 |
| zusätzliche leere `Text`-Elemente | 1 / 0 | 4 / 0 |
| `Connect`-Einträge | 25 / 0 | 22 / 0 |
| verschiedene `FromSheet` in `Connect` | 13 / 0 | 13 / 0 |
| Layer-Zeilen | 2 / 1 | 4 / 1 |
| direkt auf Seiten-Shapes vorhandene Property-Abschnitte | 0 / 0 | 0 / 0 |
| Seiten-Shapes mit referenziertem Master, dessen XML Property-Zeilen enthält | 12 / 0 | 32 / 0 |

Die Seitengrößen sind aus `PageWidth` und `PageHeight` in Zoll mit Faktor
25,4 umgerechnet; Unterschiede liegen unter der angezeigten Rundung. Das
Projekt erzeugt zusätzliche Gruppen mit Kind-Shapes: Die größeren
Elementzahlen sind **keine** Aussage, dass zusätzliche Original-Shapes
erhalten wurden. Die Referenz enthält keine `Type=Group`-Seiten-Shapes;
eine vollständige visuelle oder semantische Geometriezuordnung wurde nicht
durchgeführt.

Die Referenz enthält in DB 13 `BeginX`- und 12 `EndX`-Verbindungen, in
Überwachung 13 beziehungsweise 9. Die Projektdateien enthalten keine
`Connect`-Einträge. Damit fehlen die in der Referenz gespeicherten
Verbindungsbeziehungen in beiden Projektpaketen; aus den Eintragszahlen
allein ergibt sich keine Anzahl vollständig verbundener Connectoren und
kein Nachweis über deren sichtbare Liniengeometrie oder das tatsächliche
Verhalten beim Verschieben.

Die Referenz-Layer heißen in DB `Flowchart` und `Connector` (universelle
Namen), in Überwachung zusätzlich `Irrigation System` und `Flow Segment`.
Das Projektpaket enthält jeweils nur `layout`. Im Referenzpaket sind
Layer-Mitgliedschaften ausdrücklich gespeichert, im Projekt nur
`LayerMember=0` für 52 beziehungsweise 94 Kind-Shapes. Ein vollständiger
objektweiser Mitgliedschaftsvergleich wurde nicht vorgenommen.

In DB referenzieren 11 Seiten-Shapes Master 2 und ein Shape Master 5;
beide Master enthalten je sieben Property-Zeilen, darunter `Cost` und
`ProcessNumber`. In Überwachung referenzieren 32 Seiten-Shapes sechs
Master mit je drei oder vier Property-Zeilen, beispielsweise `Cost` und
`Duration`. Die Projektpakete enthalten weder Master-Parts noch
Property-Abschnitte auf den Seiten-Shapes. Damit fehlen die betreffenden
**in der Referenz vorhandenen Master-Property-Definitionen** im
Projektpaket. Individuelle ausgewertete Shape-Datenwerte und ihre
Bearbeitbarkeit wurden nicht in Visio geprüft; die Original-VSD wurde
hier nicht auf diese Eigenschaften ausgelesen.

### Texte, Fonts und Positionen

- **DB:** Nach Entfernen genau eines abschließenden Zeilenumbruchs stimmen
  alle 14 nichtleeren Texte als Multimenge überein; alle 14 sind dadurch
  eindeutig zuordenbar. In der Referenz enden alle 14 mit einem
  Zeilenumbruch, im Projekt keiner. Ob dieses Endzeichen die Darstellung
  oder Semantik verändert, wurde nicht geprüft.
- **Überwachung:** Nach derselben Behandlung stimmen 27 von 33 Texten
  als Multimenge überein. Nach zusätzlicher Zusammenfassung von Whitespace
  stimmen 33 von 33 überein; 29 Texte sind dabei eindeutig zuordenbar.
  Bei sechs eindeutig zugeordneten Paaren fehlen im Projekt gegenüber
  der Referenz insgesamt sieben einzelne Leerzeichen. Referenz-/Projekt-
  Shape-IDs: `26/63`, `31/74`, `54/117`, `47/105`, `30/71` und `23/137`;
  beim letzten Paar fehlen zwei Leerzeichen. Ein Effekt auf Umbrüche oder
  Darstellung ist nicht untersucht.
- **DB-Fonts:** Bei den 14 eindeutig zugeordneten Texten stimmen für
  744 nichtleere Zeichen die jeweils direkt angegebenen Character-Zellen
  `Font=Calibri` und `Size=6 pt` überein. Das ist keine Aussage über
  Fontverfügbarkeit, Vererbung oder Rendering.
- **Überwachung-Fonts:** Bei den 29 eindeutig zugeordneten Texten stimmen
  die direkt auf beiden Seiten angegebenen Größen für 1.636 Nicht-Whitespace-
  Zeichen überein; bei 33 Zeichen war mindestens eine Größe nicht direkt
  angegeben. Die direkten Fontangaben stimmen für 1.083 Zeichen überein;
  bei 586 war mindestens eine nicht direkt angegeben. Nicht aufgelöste
  Stil- oder Mastervererbung ist weder Übereinstimmung noch Abweichung.
  Referenz und Projekt enthalten direkte `Arial`-Angaben. Die Projekt-
  Character-Zellen enthalten auch 8-pt-Werte; aus rohen Zeilenzahlen allein
  folgt keine Schriftgrößenabweichung.
- **Positionsindikator:** Für 11 eindeutig zugeordnete DB-Texte und 21
  Überwachung-Texte mit explizitem Referenz-`TxtPin` gleich `LocPin` wurden
  die Seitenkoordinaten der Referenz-Textblockmitte mit den über
  Gruppenkoordinaten umgerechneten Projekt-Shape-Pins verglichen. Die größte
  absolute X- oder Y-Abweichung liegt bei rund 0,005 beziehungsweise
  0,0067 mm. Dies ist **kein** Nachweis gleicher Textposition: Die
  tatsächlichen Projekt-Textblockvorgaben und das Rendering wurden nicht
  aufgelöst.
- **Textblockgeometrie:** Bei DB-Referenz-Shape 7 und dem eindeutig über
  seinen Text zugeordneten Projekt-Shape 5 beträgt die gespeicherte
  Referenz-`TxtHeight` 7,5 mm und die Projekt-Shape-Höhe 10,28 mm.
  Diese Paketwerte unterscheiden sich um 2,78 mm; die tatsächliche
  Textblockhöhe im Ziel und eine sichtbare Wirkung sind damit nicht belegt.
  In der oben genannten eingeschränkten Stichprobe unterscheiden sich
  Referenz-`TxtHeight` und Projekt-Shape-Höhe bei 3 von 11 DB-Paaren und
  7 von 21 Überwachung-Paaren um mehr als 0,5 mm.

### Zuordnung und belastbare Schlussfolgerungen

| Feststellung | Stufe | Begründung |
| --- | --- | --- |
| Referenz-`Connect`-Einträge fehlen in beiden Projektpaketen | Offen: A/B/C | Vergleich der beiden Endstände; der Zwischenstand des konkreten Laufs fehlt. |
| Referenz-Layernamen und gespeicherte Mitgliedschaften sind im Projekt nicht entsprechend vorhanden | Offen: A/B/C | Endstände verglichen; keine stufengenaue Messung. |
| Referenz-Master mit Property-Definitionen fehlen im Projekt | Offen: A/B/C | Master- und Seiten-XML verglichen; kein Zwischenstand dieses Laufs. |
| Sechs Überwachung-Texte verlieren zusammen sieben Leerzeichen | Offen: A/B/C | Eindeutig zugeordnete Texte; kein Zwischenstand dieses Laufs. |
| Referenz-Textblockhöhe und Projekt-Shape-Höhe unterscheiden sich bei den genannten Paaren | Offen | Unterschiedliche gespeicherte Größen; weder äquivalente effektive Textblockgeometrie noch Ursache belegt. |
| Andere Shape-/Gruppenzahlen und terminale Textzeilenumbrüche | Offen | Unterschiedliche Repräsentationen, deren funktionelle oder visuelle Relevanz nicht isoliert geprüft ist. |

Keine dieser aktuellen Endstandsmessungen belegt für sich A, B, C oder D.
Insbesondere ist „nur visuell“ ohne Prüfung der Semantik und Darstellung
nicht belegt. Der historische Linux-Lauf unten dokumentiert zwar
Reader-Verluste bei Gradient und Absatz-/Zeichenattributen; er beweist
aber nicht, dass die hier vorgelegten Projektdateien aus genau diesem Lauf
stammen. Für eine sichere Stufenzuordnung sind dessen ODG, Reader-Modell,
Versionen und objektbezogene Vergleiche nötig.

### Antworten und Bewertung eines optionalen Visio-Providers

1. **Bestehende Abweichungen:** In den Projektpaketen fehlen die in der
   Visio-Referenz gespeicherten Verbindungsbeziehungen, die ursprünglichen
   Layer und die genannten Master-Property-Definitionen. Bei Überwachung
   fehlen sieben Leerzeichen in sechs eindeutig zugeordneten Texten.
   Weitere Unterschiede und ihre praktischen Auswirkungen sind oben
   getrennt ausgewiesen.
2. **Sicher vor eigenem Code entstanden:** Für die konkreten vorgelegten
   Projektläufe keiner der genannten Unterschiede stufengenau belegt.
3. **Sicher im eigenen Code entstanden:** Für diese Läufe ebenfalls keine
   stufengenaue Zuordnung möglich. Historisch wurde ein Reader-Verlust beim
   Gradienten beobachtet; siehe unten, nicht als Messung dieses Laufs.
4. **Vermeidbarer Anteil durch Visio:** Die manuell gespeicherten
   Visio-Referenzen enthalten alle **47/47 hier gezählten
   Referenz-`Connect`-Einträge**, während die Projektpakete keinen
   enthalten. Ebenso enthalten nur die Referenzen die genannten
   Master-Property-Definitionen und ursprünglichen Layernamen. Das belegt
   einen Qualitätsunterschied zu diesen beiden Referenzdateien, **nicht**
   den Erhalt aller VSD-Originalinhalte. Der inzwischen ausgefuehrte
   Providerlauf stimmt bei den beiden Dateien in den gemessenen
   Strukturzaehlern mit den manuellen Referenzen ueberein; objektbezogene
   Original-vs.-Referenz-Treue und ein prozentualer Qualitaetsgewinn sind
   damit weiterhin nicht belegt.
5. **Betriebsreife:** Der Provider ist fuer einen kontrollierten
   Administrator-Pilotlauf implementiert und end-to-end mit fuenf Dateien
   getestet. Die Freigabe fuer zentrale Massenmigrationen bleibt offen, bis
   ein repraesentativer Korpus, Durchsatz, Wiederanlauf, Lizenz- und
   Betriebsbedingungen sowie Connector-Glue fachlich abgenommen sind.
   LibreOffice bleibt fuer Endanwender ohne Visio erforderlich. Die unten
   dokumentierten Microsoft-Einschraenkungen fuer unbeaufsichtigte
   Office-Automatisierung bleiben zu beachten.

## Historischer Zwischenstand vom 28. November 2026

## Status und Prüfgrenze

**Keine abgeschlossene Visio-Referenzanalyse:** Auf dem Windows-Rechner wurde
`VISIO.EXE` mit Dateiversion `16.0.20625.20142` gefunden; Edition,
Lizenzierung und Funktionsfähigkeit wurden nicht ermittelt. Die interaktive
Desktopbedienung war in der unbeaufsichtigten Sitzung nicht verfügbar. Die
VSD-Dateien wurden hier nicht in Visio geöffnet und es wurden keine
Visio-Referenzdateien gespeichert. Ein Visio-Provider oder COM-Code wurde
nicht entwickelt oder ausgeführt.

Auch ein neuer Windows-LibreOffice-Lauf war nicht möglich: `soffice` und
`dotnet` waren nicht im PATH oder an den geprüften üblichen Installations-
beziehungsweise Registrierungspfaden auffindbar, und ein vorhandener lokaler
Projektbuild wurde nicht gefunden. Das ist keine Aussage über sämtliche
möglichen benutzerdefinierten Installationsorte. WSL war nicht installiert.

Die beiden Windows-Quelldateien unter `C:\Users\Eidolf.A\Downloads\VisioTest`
wurden am 28. November 2026 gehasht. Ihre SHA-256-Werte stimmen mit den
bereits untersuchten Linux-Dateien überein:

| Datei auf Windows | SHA-256 |
| --- | --- |
| `DB_Ablauf.vsd` | `8fe2ae88cdec608dabbdd1c2c67678919a1892457726886862fbb5e32a84abb6` |
| `Ablaufdiagramm Überwachung.vsd` | `fdfbe64f7790d71e3e0205d1e0d043e53bb4f1f237519a038e66a433c193d054` |

Der zweite Dateiname lautete in der Linux-Analyse
`Ablaufdiagramm_Ueberwachung.vsd`. Der Hash belegt die Identität des
Dateiinhalts, nicht die Identität der Laufzeitumgebungen oder Ausgaben.
Die Quellen wurden in dieser Sitzung lediglich gelesen. Frühere
Konvertierungen und Hashkontrollen sind in
[Reale Textqualität](REAL_FILE_TEXT_ANALYSIS.md) dokumentiert.
Keine Zeichnungen oder deren Inhalte wurden für diesen Bericht hochgeladen.

## Verfügbare Messungen aus dem früheren Linux-Lauf

Die folgende Tabelle übernimmt die dort protokollierten Ergebnisse für
LibreOffice 24.2.7.2 und libvisio 0.1.7. `vsd2raw` verwendet selbst
libvisio und ist **keine unabhängige Visio-Interpretation**. Gruppen und
Zeichenobjekte im ODG beziehungsweise `Shape`-Elemente im VSDX sind nicht
ohne Zuordnung als gleichartige Original-Shapes zu zählen. Die Linux-
Zwischendateien wurden in dieser Windows-Sitzung nicht erneut geprüft.

| Merkmal | DB_Ablauf | Ablaufdiagramm Überwachung | Visio-Referenz |
| --- | --- | --- | --- |
| Seiten | 1 in libvisio, ODG und Projekt-VSDX | 1 in libvisio, ODG und Projekt-VSDX | Nicht erhoben |
| Shapes/Zeichenobjekte | ODG 78 einschließlich 26 Gruppen; Projekt-VSDX 78 einschließlich 26 Gruppen | ODG 144 einschließlich 48 Gruppen; Projekt-VSDX 142 einschließlich 48 Gruppen | Nicht erhoben; Original-Shapezahl nicht unabhängig bestimmbar |
| Texte | libvisio 14 Textobjekte; ODG 14 Frames und 27 nichtleere Absätze; Projekt-VSDX 14 Text-Shapes und 27 Absätze | libvisio 35 Textobjekte; ODG 35 Frames, davon 2 leer, und 64 nichtleere Absätze; Projekt-VSDX 33 nichtleere Text-Shapes und 64 Absätze | Nicht erhoben |
| Connectoren | Nicht objektweise gezählt oder Glue verglichen | Nicht objektweise gezählt oder Glue verglichen | Nicht erhoben |
| Layer | Für diese Datei kein vollständiger Vergleich dokumentiert | Für diese Datei kein vollständiger Vergleich dokumentiert | Nicht erhoben |
| Gruppen | 26 im ODG und Projekt-VSDX; Hierarchie nicht unabhängig verglichen | 48 im ODG und Projekt-VSDX; Hierarchie nicht unabhängig verglichen | Nicht erhoben |
| Fonts | ODG Calibri 6 pt; Projekt-VSDX enthält Fontangaben, libvisio las nach Korrektur Calibri 6 pt | ODG Arial 7, 8, 9 und 10 pt; weitere Laufattribute beim libvisio-Wiederimport abweichend | Nicht erhoben; installierte Windows-Fonts nicht geprüft |
| Datenfelder | Nicht objektweise geprüft | Nicht objektweise geprüft | Nicht erhoben |
| Seitengröße | Nicht im früheren Bericht beziffert | Nicht im früheren Bericht beziffert | Nicht erhoben |
| Warnungen | Vier allgemeine Providerwarnungen und eine Gradientwarnung | Vier allgemeine Providerwarnungen; keine Gradientwarnung | Öffnungs- und Speicherwarnungen nicht erhoben |

Die Providerwarnungen nennen unter anderem nicht unabhängig nachgewiesene
Qualität, nicht erhaltene Original-Layer und Connector-Glue sowie mögliche
Verluste bei Feldern und Shape-Daten. Allgemeine Warnungen belegen **nicht**,
dass die jeweilige Datei alle genannten Merkmale enthält. Die
Gradientwarnung bezieht sich auf einen im ODG vorgefundenen Gradienten.

## Nachgewiesene Unterschiede und Zuordnung

Zuordnung A bezeichnet einen nachweislichen Verlust beim LibreOffice-Import,
B einen beim Reader, C einen beim Writer und D einen ausschließlich
visuellen Unterschied. Ein Unterschied bleibt **offen**, wenn der Vergleich
die Stufe oder den Charakter nicht eindeutig bestimmt.

| Beobachtung | Zuordnung | Nachweis und Grenze |
| --- | --- | --- |
| DB_Ablauf: ODG-Gradient wird durch Vollton ersetzt | **B** | Frühere ODG-/Reader-Untersuchung und Readerwarnung; kein Urteil über den Originalgradienten ohne Visio. |
| DB_Ablauf: ODG-Absatzabstände/-einzug und weißer Zeichenhintergrund wurden laut Linux-Analyse nicht ins Modell übernommen | **B** | Vergleich ODG mit Reader-Modell; Größe der Auswirkung visuell nicht gemessen. |
| Beide Dateien: Y-Position und Höhe von 8/14 beziehungsweise 18/35 zugeordneten Textframes unterscheiden sich zwischen libvisio-VSD-Ausgabe und ODG um mehr als 0,002 cm | **Offen** | Eine beobachtete Repräsentationsänderung, aber weder Visio-Originalgeometrie noch Ursache oder sichtbarer Verlust sind belegt. |
| DB_Ablauf: 11 grüne Läufe sind beim libvisio-Wiederimport schwarz; Überwachung: 20 fette VSDX-Zeichenzeilen gegenüber 3 fetten wiederimportierten Spans | **Offen** | Die frühere Untersuchung konnte Writer und libvisio-Wiederimport nicht als Ursache trennen. Visio-Darstellung fehlt. |
| Überwachung: zwei unsichtbare, leere ODG-Frames fehlen im Projekt-VSDX | **B, Strukturänderung** | Laut früherer Analyse entfernt der Reader diese leeren Frames; keine Aussage über einen sichtbaren Verlust oder ihre Bedeutung im Original. |

Die früher untersuchten Leerzeichen-, Textstil- und Zeilenabstandsfehler
wurden anschließend laut Linux-Bericht korrigiert; ihre Vorher-Messungen
dürfen nicht als aktuelle Verluste ausgegeben werden. Für **A**, **C** und
**D** ist in diesen beiden Dateien anhand der vorliegenden Nachweise derzeit
keine eindeutige aktuelle Einzelzuordnung möglich. Dies bedeutet nicht, dass
solche Verluste ausgeschlossen sind.

## Fehlender Referenzlauf

Für jede Datei sind folgende Schritte noch auszuführen; Visio dient dabei
als Referenz, nicht als neue Projektkonvertierungslogik:

1. In einer interaktiven Windows-Sitzung Visio-Edition, Build, Lizenzstatus,
   Windows-Version, installierte beziehungsweise ersetzte Fonts und
   LibreOffice-Version protokollieren. Dateien lokal und vertraulich halten.
2. Von jeder VSD eine Arbeitskopie anlegen und deren Hash mit der Quelle
   vergleichen. In Visio die Kopie öffnen, etwaige Dialoge/Warnungen
   protokollieren und unter **neuem Namen und getrenntem Zielpfad** als VSDX
   speichern. Original-VSD und Visio-VSDX anschließend in Visio öffnen und
   hinsichtlich der relevanten Merkmale vergleichen: Auch die Visio-
   Speicherung darf nicht ungeprüft als verlustfrei gelten.
3. Dieselbe unveränderte Quelle mit dem aktuellen Projektstand nach ODG
   und VSDX konvertieren; ODG, VSDX, Versions-/Commitstand, Berichte,
   Warnungen und Hashes gesichert aufbewahren. Quellhash nach allen Läufen
   erneut kontrollieren. Weder Quelldateien noch Ausgaben ungeprüft
   veröffentlichen.
4. Pro Seite und zugeordnetem Objekt Seitenname/-größe, Shapes, Text und
   Formatierung, Connector-Endpunkte und Glue, Layer und Mitgliedschaft,
   Gruppenhierarchie, Fonts sowie Datenfelder mit Typ und Wert erfassen.
   Original-VSD, Visio-VSDX, ODG, Reader-Modell und Projekt-VSDX getrennt
   dokumentieren; nicht vorhandene Messwerte als **nicht geprüft** markieren.
   Bei ungleichen Objektmodellen eindeutige Zuordnungen oder deren Fehlen
   festhalten, statt Zählwerte allein als Verlustquote zu verwenden.
5. Für jede Abweichung die erste nachweislich abweichende Stufe mit
   Objekt-ID, Messwert, Werkzeug und Beleg angeben. Eigenschaft im ODG
   vorhanden, im Modell fehlend: B; im Modell vorhanden, im VSDX fehlend:
   C. A erfordert einen geeigneten unabhängigen Quellnachweis und den
   ODG-Vergleich. Darstellung bei gleichen semantischen Daten auf derselben
   Umgebung prüfen, bevor D vergeben wird. Wo dies nicht gelingt: offen.
   Connector-Funktion durch Verschieben verbundener Shapes prüfen.
6. Ansichten mit denselben Fonts, Seitengrößen und Zoom-/Exportbedingungen
   vergleichen; Textumbrüche und Überlagerungen objektweise dokumentieren.
   Die Toleranzen und Zuordnungsregeln der
   [Qualitätskriterien](../QUALITY_CRITERIA.md) heranziehen. Die zwei
   Dateien allein sind kein repräsentativer Korpus.

## Vorläufige Provider-Bewertung, keine Implementierungsfreigabe

Microsoft dokumentiert [Documents.OpenEx](https://learn.microsoft.com/en-us/office/vba/api/visio.documents.openex)
und [Document.SaveAs](https://learn.microsoft.com/en-us/office/vba/api/visio.document.saveas)
für Visio. Das belegt verfügbare API-Operationen, nicht einen erfolgreichen
VSD-zu-VSDX-Lauf oder Kompatibilität der konkreten Editionen.
Plan 2 umfasst laut [Microsoft](https://www.microsoft.com/en-us/microsoft-365/visio/visio-plan-2)
die Desktop-App; ein Webzugang allein ist kein Nachweis einer lokal
installierten und lizenzierten Desktop-App. Die jeweils benötigten
Lizenzrechte und Betriebsbedingungen sind gesondert zu prüfen.

| Produkt | Bewertung am 28. November 2026 |
| --- | --- |
| Visio 2016 | Nicht getestet; [erweiterter Support beendet](https://learn.microsoft.com/en-us/lifecycle/products/visio-2016), kein guter Ausgangspunkt für einen neuen unterstützten Betrieb. |
| Visio 2019 | Nicht getestet; [erweiterter Support beendet](https://learn.microsoft.com/en-us/lifecycle/products/visio-2019). |
| Visio LTSC | Nicht getestet. [LTSC 2021](https://learn.microsoft.com/en-us/lifecycle/products/visio-ltsc-2021) hat sein Supportende erreicht; [LTSC 2024](https://learn.microsoft.com/en-us/lifecycle/products/visio-ltsc-2024) ist laut Lifecycle-Tabelle bis Oktober 2029 unterstützt. Edition und konkreten Build testen. |
| Visio Plan 2 | Desktop-App im Produktumfang; lokaler Build, Aktivierung, Lizenzrechte und konkretes Verhalten nicht getestet. |

Ein optionaler Weg für **zentral administrierte Migrationen** würde die
LibreOffice- und Reader-/Writer-Stufen umgehen; der tatsächliche
Qualitätsgewinn ist ohne Referenzvergleich nicht quantifizierbar. Der Aufwand
umfasst mehr als Öffnen und Speichern: Quelldateischutz, getrennte Ziele,
Fehler und Warnungen je Datei, Wiederanlauf, Protokollierung, Rechte,
Datei-/Makrosicherheit, Dialoge, COM-Lebensdauer und Versionsmatrix. Aufwand,
Durchsatz und Kosten sind bisher nicht gemessen.

Microsoft beschreibt Office als STA-basiert und warnt vor Dialogblockaden,
Sicherheits- und Stabilitätsproblemen. Microsoft empfiehlt und unterstützt
Office-Automatisierung aus unbeaufsichtigten, nicht interaktiven Clients,
Diensten und Serverkomponenten nicht; die gesondert beschriebene
unattended-RPA-Lizenz macht diese Risiken nicht weg. Siehe
[Microsofts Hinweise zur unbeaufsichtigten Office-Automatisierung](https://learn.microsoft.com/en-us/office/client-developer/integration/considerations-unattended-automation-office-microsoft-365-for-unattended-rpa).
Ein Administrationsszenario muss daher interaktive Betreuung, Lizenzierung
und Betriebsgrenzen ausdrücklich berücksichtigen; eine unbeaufsichtigte
Serverfarm darf hier nicht als unterstützte Lösung zugesagt werden.

## Antworten und Entscheidung

1. **Sichere LibreOffice-Importverluste:** Für diese beiden Dateien noch
   keiner unabhängig gegenüber Visio nachgewiesen. Die gemessenen
   Textframeänderungen sind nicht automatisch ein nachgewiesener Verlust.
2. **Sichere Verluste im eigenen Code:** Im dokumentierten Linux-Lauf
   Gradientvereinfachung und nicht übernommene Absatz-/Zeichenattribute in
   DB_Ablauf; die zwei leeren Frames in Überwachung sind eine belegte
   Strukturänderung. Die tatsächliche visuelle Wirkung ist offen.
3. **Praktischer Unterschied zu Visio:** Nicht bestimmbar, da keine
   Visio-Referenz und kein visueller Vergleich vorliegen.
4. **Signifikanter Mehrwert eines Visio-Providers:** Für die genannten
   strukturellen Vereinfachungen prinzipiell relevant, aber Erhalt und
   Signifikanz für die konkrete Migration sind nicht nachgewiesen.
5. **Investitionsvergleich:** Wirtschaftlichkeit gegenüber weiterer
   LibreOffice-Optimierung ist ohne Qualitäts-, Durchsatz-, Mengen- und
   Kostenmessung nicht belastbar entscheidbar.

**Vorläufige Empfehlung A:** Den vorhandenen LibreOffice-Weg für Anwender
ohne Visio anhand bereits belegter eigener Verluste weiter untersuchen;
keine Provider-Implementierung freigeben, bevor der obige Referenzlauf
abgeschlossen ist. A ist eine Priorisierung unter Unsicherheit, **keine**
abschließende wirtschaftliche Entscheidung gegen B oder C. Erst die
Visio-Referenz und ein administratives Betriebskonzept erlauben die
geforderte Entscheidung zwischen A, B und C.
