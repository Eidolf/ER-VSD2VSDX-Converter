# Reale Textqualität des LibreOffice-Konvertierungswegs

Stand: 28. November 2026. Untersucht wurden
`/home/dev/Downloads/DB_Ablauf.vsd` (SHA-256:
`8fe2ae88cdec608dabbdd1c2c67678919a1892457726886862fbb5e32a84abb6`) und die
später bereitgestellte `/home/dev/Downloads/Ablaufdiagramm_Ueberwachung.vsd`
(SHA-256: `fdfbe64f7790d71e3e0205d1e0d043e53bb4f1f237519a038e66a433c193d054`).
Die Quelldateien wurden nicht ins Repository übernommen; ihre Hashes blieben
bei den untersuchten Konvertierungen unverändert.

## Methode und Grenzen

Linux, LibreOffice 24.2.7.2 und libvisio 0.1.7: VSD mit `vsd2raw` auslesen,
mit LibreOffice nach ODG und mit der Anwendung nach VSDX konvertieren. ODG-
und VSDX-XML wurden verglichen; anschließend wurde das VSDX sowohl mit
`vsd2raw` als auch mit LibreOffice erneut eingelesen. Für den Vergleich
wurden die 14 Textframes in Dokumentreihenfolge und ihre Absätze zugeordnet.
Das Kommando `fc-match Calibri` lieferte DejaVu Sans; eine Calibri-Familie
war laut `fc-list` hier nicht installiert.

`vsd2raw` verwendet selbst libvisio. Seine VSD-Ausgabe ist daher **keine
unabhängige vollständige Interpretation der originalen Visio-ShapeSheets**;
eine bereits dort verlorene Eigenschaft kann damit nicht nachgewiesen werden.
Ebenso sind LibreOffice und `vsd2raw` beim VSDX-Wiederimport keine voneinander
unabhängigen Rendering-Engines. Es gab keinen Vergleich in Microsoft Visio,
keine pixelgenaue Vermessung und keinen Nachweis dafür, welcher konkrete
Umbruch oder welches überlagerte Zeichen im Original wie dargestellt wurde.
Die folgenden Aussagen betreffen die genannten Daten und Werkzeuge.

## Umfang und Warnungen

| Stufe | Seiten | Objekte | Text |
| --- | ---: | --- | --- |
| VSD über `vsd2raw` | 1 | 38 `drawPath`-Aufrufe und 26 `startLayer`-Aufrufe; keine belastbare Zahl originaler Visio-Shapes | 14 Textobjekte, 27 Absätze/Zeichenläufe |
| ODG | 1 | 26 Gruppen, 24 Polygone, 3 Polylinien, 11 Linien, 14 Textframes: 78 gezählte Zeichenobjekte einschließlich Gruppen | 14 Textframes, 27 nichtleere Absätze und 27 Spans |
| VSDX vor und nach Änderung | 1 | 78 `Shape`-Elemente, davon 26 Gruppen und 52 sonstige Shapes | 14 Text-Shapes, 27 Absatz- und 27 Zeichenlaufmarkierungen |

Die Zahlen der verschiedenen Repräsentationen sind nicht gleichbedeutend mit
einer 1:1-Zählung der Original-Shapes. Die 27 Absatztexte stimmen in
Dokumentreihenfolge zwischen ODG und VSDX überein. Das ODG enthält in diesen
Frames keine expliziten `text:line-break`-Elemente; automatische Umbrüche
sind damit nicht als gespeicherte Zeilenumbrüche nachgewiesen.

Die Anwendung meldete vor und nach der Änderung dieselben fünf Warnungen:
nicht unabhängig verifizierte Qualität/Visio-Kompatibilität; nicht erhaltene
Original-Layer, Master-/Stencilbezüge und Connector-Glue; möglicherweise nicht
erhaltene Live-Textfelder, Shape-Daten, Hyperlinks, Makros und
ShapeSheet-Formeln; nicht vollständig untersuchte weitere Quellfeatures;
Ersetzung eines Gradienten durch eine Volltonfarbe. Diese allgemeinen
Warnungen beweisen nicht, dass jedes genannte Feature in dieser Datei vorkommt.

## Befunde je Stufe: DB_Ablauf

### VSD zu LibreOffice-ODG

- Die libvisio-VSD-Ausgabe enthält 14 Textobjekte, 27 Absätze, Calibri 6 pt,
  mittige vertikale und horizontale Ausrichtung sowie 120 % Zeilenhöhe. Für
  das erste Textobjekt meldet sie `x=2,7559 in`, `y=0,9350 in`,
  `width=1,8898 in`, `height=0,2953 in` und je `0,0278 in` Padding.
- Im ODG besitzt derselbe erste Frame `x=7 cm`, `y=2,236 cm`,
  `width=4,8 cm`, `height=1,028 cm` und je `0,071 cm` Padding. Die libvisio-
  Höhe entspricht rund `0,750 cm`, die Y-Position rund `2,375 cm`. Insgesamt
  ändern sich bei acht von 14 zugeordneten Frames Y-Position und Höhe um mehr
  als 0,002 cm; die erste Frame-Mitte bleibt dabei näherungsweise gleich.
  Dies belegt eine Änderung zwischen libvisio-VSD-Ausgabe und gespeichertem
  ODG, aber nicht deren Ursache oder einen Vergleich mit Visios Darstellung.
- Im ODG stehen die Schriftattribute in `T1`/`T2`/`T3`: Calibri, 6 pt,
  grün `#00b050` beziehungsweise schwarz; `T3` enthält zudem weißen
  Zeichenhintergrund. `P3` enthält zentrierte Ausrichtung, `120%` Zeilenhöhe,
  Null-Abstände und Null-Einzug. `gr5` enthält mittige vertikale Ausrichtung
  und viermal `0,071 cm` Padding; `gr8` enthält viermal `0,141 cm`.
  Die Angaben bleiben also im ODG verfügbar. Ein individueller ursprünglicher
  Visio-Textanker bzw. ShapeSheet-Textblock kann aus diesem Vergleich nicht
  unabhängig ermittelt werden.

### ODG zu Reader-Modell

- Der Reader übernimmt die 14 Frames, Textabsätze, Schriftfamilie und
  Schriftgröße der Spans, die beiden Textfarben, die zentrierte Absatz- und
  mittige vertikale Ausrichtung sowie die vier Paddingwerte. Rahmengeometrie
  wird aus dem ODG in das Modell übertragen; Gruppenpositionen werden in
  relative Koordinaten umgerechnet.
- `P3` enthält `fo:line-height="120%"`. Ursprünglich wurde dieser Wert nicht
  ins Modell übernommen; die unten beschriebene spätere Korrektur überträgt
  ihn nun. Absatzabstände und Einzug sowie `T3` mit
  `fo:background-color="#ffffff"` werden weiterhin nicht ins Modell übernommen.
  Die Größe der Auswirkungen wurde nicht visuell gemessen.
- Die ODG-Gradientenfüllung wird laut Reader-Warnung durch eine Volltonfarbe
  ersetzt. Weitere Verluste von Quellfeatures lassen sich aus dieser Datei
  ohne unabhängige Visio-Referenz nicht zuverlässig beziffern.

### Modell zu VSDX und erneute Lesung

- Das VSDX enthält alle 27 Absatztexte und Zeichenlaufmarkierungen, 6-pt-
  Größen, grüne bzw. schwarze Farbwerte, horizontale und vertikale
  Ausrichtung und die vier expliziten Textmargins. Der Writer schreibt bei
  `Font` jedoch den Namen `Calibri` als Zellwert und keine `FaceNames`-Tabelle.
  Microsoft beschreibt die [Font-Zelle](https://learn.microsoft.com/en-us/office/client-developer/visio/font-cell-character-section)
  als Schrift**nummer**; die Bedeutung dieser Abweichung für Microsoft Visio
  wurde nicht getestet.
- Vor der unten beschriebenen Änderung fehlte an allen 14 Text-Shapes das
  `TextStyle`-Attribut. Beim VSDX-Wiederimport mit libvisio 0.1.7 wurden
  sämtliche 27 Läufe als Arial 12 pt und schwarz ausgegeben, obwohl die
  Zeichenzeilen im Paket Calibri, 6 pt und teils Grün enthalten. Nach der
  Änderung wurden alle 27 Läufe als Calibri 6 pt gelesen, aber weiterhin
  schwarz: 11 zuvor grüne Läufe sind beim Wiederimport nicht grün. Ob die
  verbleibende Farbabweichung am Writer, am libvisio-Reader oder an beiden
  liegt, ist nicht geklärt; ein Visio-Rendering wurde nicht geprüft.

## Umgesetzte Verbesserung: expliziter Textstil

Vorher: kein `TextStyle` an den 14 Text-Shapes; libvisio liest 27-mal Arial
12 pt. Im LibreOffice-Wiederimport wächst der erste Frame auf `2,415 cm` Höhe
und seine Y-Position liegt bei `1,542 cm`.

Nachher: der Writer verweist für nichtleere Text-Shapes explizit auf den
bereits im Dokument vorhandenen Stil `0`. Libvisio liest 27-mal Calibri 6 pt.
Der erste Frame im erneuten LibreOffice-ODG hat wieder `1,028 cm` Höhe und
`2,236 cm` Y-Position, entsprechend dem ersten importierten ODG. Anzahl
Shapes, Textobjekte und Absatztexte sowie die fünf Warnungen bleiben gleich.
Die Korrektur beweist keine identische visuelle Darstellung in Visio und
behebt weder die Farbe noch den schon beim ersten Import veränderten Frame.

Die vollständige Testsuite bestand vor der Änderung mit 98 Tests und nach der
Änderung mit 99 Tests. Der neue LibreOffice-Integrationstest schreibt ein
synthetisches gruppiertes Textshape und prüft Schriftname und 6 pt nach dem
Wiederimport; ohne LibreOffice wird er wie die bestehenden Integrationstests
übersprungen. Die private Anwenderdatei ist keine Testfixture.

## Zweite Referenz: Ablaufdiagramm_Ueberwachung

| Stufe | Seiten | Objekte | Text |
| --- | ---: | --- | --- |
| VSD über `vsd2raw` | 1 | 61 `drawPath`- und 48 `startLayer`-Aufrufe; originale Shapezahl nicht unabhängig bestimmbar | 35 Textobjekte, 66 Absätze, 80 Spans |
| ODG | 1 | 48 Gruppen, 28 Polygone, 17 Pfade, 11 Linien, 5 Polylinien, 35 Textframes: 144 gezählte Zeichenobjekte einschließlich Gruppen | 35 Textframes, davon 2 leer; 64 nichtleere Absätze und 78 Spans |
| VSDX vor und nach den folgenden Korrekturen | 1 | 142 `Shape`-Elemente, davon 48 Gruppen | 33 nichtleere Text-Shapes, 64 Absätze |

Die beiden leeren ODG-Frames haben `draw:stroke="none"` und
`draw:fill="none"`; der Reader entfernt diese unsichtbaren leeren Textframes.
Die Anwendung meldet für diese Datei die vier allgemeinen Warnungen aus der
ersten Analyse, aber keine Gradientwarnung.

### VSD zu ODG

Der Vergleich von `vsd2raw` und ODG zeigt bei 18 der 35 Textframes eine
Änderung von Y-Position und Höhe um mehr als 0,002 cm. Beispiel Frame 6:
Y rund `7,092 cm` zu `7,030 cm`, Höhe rund `2,000 cm` zu `2,123 cm`.
Schriftattribute sind im ODG vorhanden: Arial in 7, 8, 9 und 10 pt, teils
fett, mit zentrierten beziehungsweise im Blocksatz ausgerichteten Absätzen.
Die Absätze tragen `120%` Zeilenhöhe. Für zwei einzeichenlange Spans gibt
`T7` Rot an; beide bestehen ausschließlich aus einem Leerzeichen. Eine
originale Visio-Darstellung und die Ursache der Frameänderungen sind nicht
unabhängig überprüft. Lokal löst `fc-match Arial` zu Liberation Sans auf.

### ODG zu Reader und VSDX: Leerzeichen

**Vorher:** XML-Whitespace-only-Textknoten wurden beim Laden entfernt.
Die drei whitespace-only Spans im ODG enthielten zwei rote Leerzeichen
(`T7`) und ein schwarzes Leerzeichen (`T3`). Im VSDX fehlten rote
Zeichenzeilen; bei 7 der 33 nichtleeren Frames unterschied sich der Text
vom nach ODF-Regeln normalisierten ODG-Text.

**Nachher:** XML-Leerzeichen bleiben zunächst erhalten. Normale
Whitespace-Zeichen innerhalb der Absätze werden anschließend ODF-konform
zusammengefasst und am Absatzanfang/-ende entfernt; explizite `text:s`,
`text:tab` und `text:line-break` bleiben erhalten. Alle 33 zugeordneten
Texte stimmen nun mit dem so normalisierten ODG-Text überein. Das VSDX
enthält zwei rote Leerzeichen-Zeichenläufe. Das dritte betroffene Leerzeichen
fällt bei der vorgeschriebenen Zusammenfassung benachbarter normaler
Leerzeichen weg. Die Anzahl Shapes und Textobjekte bleibt gleich.
Da die roten Zeichen Leerzeichen sind, ist dadurch kein sichtbarer roter
Text nachgewiesen. Beim libvisio-Wiederimport bleiben alle Läufe schwarz;
die generelle Farb-/Laufdarstellung ist damit nicht gelöst.

### ODG zu Reader und VSDX: Zeilenabstand

**Vorher:** Keine der Absatzzeilen beider VSDX-Dateien enthielt `SpLine`,
obwohl das ODG jeweils `120%` angibt. Libvisio verwendete beim Wiederimport
bereits zuvor zufällig 120 % als Standard.

**Nachher:** Der Reader übernimmt positive Prozentwerte einschließlich
Style-Vererbung; der Writer setzt die zugehörige
[SpLine-Zelle](https://learn.microsoft.com/en-us/office/client-developer/visio/spline-cell-paragraph-section)
negativ als Verhältnis. `120%` ergibt `-1,2`: in `DB_Ablauf` jetzt 27 von
27 und in `Ablaufdiagramm_Ueberwachung` 64 von 64 Absatzzeilen. Ein
zusätzlicher synthetischer 150-%-Fall ergibt `-1,5`; libvisio liest diese
Zelle experimentell als 150 %. Absolute oder ungültige Zeilenhöhen werden
nicht umgedeutet, sondern mit einer Reader-Warnung gemeldet. Die explizite
Übertragung ist belegt; ein veränderter visueller Umbruch ist nicht belegt.

### Verbleibende Writer-/Wiederimportgrenzen

Das VSDX der zweiten Datei enthält 20 fette Zeichenzeilen, beim
libvisio-Wiederimport werden jedoch nur drei fette Spans ausgegeben. Der
Wiederimport liefert 64 statt 77 Zeichenläufe und nur schwarze Spans.
Die Ursache der fehlenden Laufunterscheidung ist nicht abschließend zwischen
Writer und libvisio-Reader eingegrenzt. Die Schriftzellen verwenden
weiterhin Namen statt nachgewiesener numerischer Fontreferenzen. Ein Test
in Microsoft Visio oder ein unabhängiger visueller Vergleich fehlt.

Vor den neuen Änderungen bestanden 99 Tests; nach jeder Änderung wurde die
vollständige Testsuite ausgeführt, zuletzt mit 101 bestandenen Tests.

## Verbleibende Probleme und Prioritäten

Die folgenden drei Maßnahmen sind für den aktuellen Linux-/LibreOffice-Weg
priorisierte nächste Untersuchungen, keine bereits nachgewiesenen Gewinne:

1. **Schriftzuordnung und Zeichenfarben im VSDX:** numerische Font-Referenzen
   und Fonttabelle spezifikationskonform untersuchen; die elf beim libvisio-
   Wiederimport schwarzen statt grünen Läufe anhand eines unabhängigen
   Zielreaders isolieren. Unterschiedliche installierte Fonts und
   Ersatzschriften bei allen Messungen festhalten.
2. **Zeichenläufe und übrige Absatzattribute untersuchen:** die beim
   Wiederimport verlorene Unterscheidung zwischen 20 fetten Zeichenzeilen
   und nur drei fetten Spans sowie den vorhandenen weißen Zeichenhintergrund
   mit einem unabhängigen Zielreader und gezielten Grenzfalltests prüfen.
3. **Importierte Textgeometrie und Umbrüche vergleichen:** die acht
   beziehungsweise 18 veränderten Frames sowie beobachtete Überlagerungen und automatische
   Umbrüche mit einer unabhängigen Originaldarstellung und denselben Fonts
   objektweise prüfen; erst danach messbar korrigierbare ODG- oder
   Writer-Abweichungen umsetzen.
