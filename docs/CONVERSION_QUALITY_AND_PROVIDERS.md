---
title: "Konvertierungsqualität und Provider-Bewertung"
schema_version: "1.0"
version: "0.1.0"
last_updated: "2026-11-28T19:00:00Z"
tier: 2
ai_usage: "selective"
status: "active"
---

# Konvertierungsqualität und Provider-Bewertung

Der aktuelle Stand zur Windows-/Visio-Referenz einschließlich offener
Prüfungen steht in
[Windows- und Visio-Qualitätsanalyse](WINDOWS_VISIO_QUALITY_ANALYSIS.md).
Die neuere Untersuchung des laufenden UNO-Modells und der separate,
noch nicht erfolgreich end-to-end getestete Visio-Skriptprototyp stehen in
[UNO-Importmodell und experimenteller Visio-Prototyp](VISIO_PROTOTYPE_AND_UNO_ANALYSIS.md).

## LibreOffice-Erkennung und Installation

Die Anwendung installiert oder lädt LibreOffice nicht selbst. Der Status
bedeutet „Executable gefunden“, nicht „Version/Funktionen getestet“:
`soffice --version` wird bei der Erkennung nicht gestartet. Bei fehlender
Installation erklärt die GUI die Voraussetzung und bietet getrennte Aktionen
für Installationshilfe, die offizielle Download-Seite und portable Hinweise.
Der Anwender wählt aus; es gibt keine automatische Installation.

Die automatische Suche prüft:

- explizit ausgewählten Pfad und `VSD2VSDX_SOFFICE`;
- neben der Anwendung `libreoffice/program/soffice[.exe]` und
  `LibreOfficePortable/App/libreoffice/program/soffice[.exe]`;
- `PATH` (unter Linux außerdem den Namen `libreoffice`);
- Windows: `Program Files`/`Program Files (x86)`, den üblichen
  `%LOCALAPPDATA%\Programs\LibreOffice`-Pfad, Scoop-Standardpfad und
  registrierte Windows-App-Paths;
- Linux: `/usr/lib`, `/usr/lib64`, `/opt`, `/snap/bin` sowie
  `/opt/libreoffice*`;
- macOS: `/Applications/LibreOffice.app/Contents/MacOS/soffice`.

Die manuelle Ordnerauswahl akzeptiert die Executable oder übliche Wurzel-
und Unterordner einer portablen Installation. Für nicht erkannte
benutzerdefinierte Pfade kann die Datei `soffice`/`soffice.exe` direkt
ausgewählt oder `VSD2VSDX_SOFFICE` gesetzt werden. Die Pfade prüfen nur
Existenz; Berechtigungen, Importfähigkeit und Version zeigen sich erst beim
Start bzw. bei der Konvertierung.

### Getestete LibreOffice-Versionen

| Version | Plattform/Prüfung | Ergebnis |
|---|---|---|
| 24.2.7.2 (Build 420) | Linux; ODG-Testfixture, Integrationstests und erneuter Import der `Visio11PlanWithDimensions.vsd`-Fixture | Import nach ODG beobachtet; bekannte Verluste und die in diesem Dokument beschriebene Textbox-Padding-Korrektur reproduziert |
| 26.2.4.2 Portable | Windows; zwei reale VSD-Dateien, ODG- und UNO-Modellanalyse | Connector-Beziehungen und originale Layer bereits im geprüften UNO-Modell nicht als solche vorhanden; Details im neueren Bericht |

Es gibt keinen Testnachweis für weitere LibreOffice-Versionen oder macOS.
Das ist keine Aussage, dass andere Versionen
nicht funktionieren; deren Verhalten ist hier nicht verifiziert.

## Text- und Layoutanalyse

Die spätere Untersuchung einer realen Anwenderdatei, einschließlich der
Textstil-Korrektur und ihrer Grenzen, steht in
[Reale Textqualität](REAL_FILE_TEXT_ANALYSIS.md). Die nachfolgenden Befunde
beschreiben den früheren Fixture-Stand.

### Reproduzierbarer Befund

Die überprüfbare Testdatei ist
`tests/Vsd2Vsdx.Tests/Data/Visio11PlanWithDimensions.vsd`, eine
libvisio-Testfixture und keine Anwenderdatei. LibreOffice 24.2.7.2 importiert
sie als ODG. Ein Textframe wird dabei mit `8.177 × 3.123 cm` und drei
Textabsätzen ausgegeben. Die ergänzende Reader-Fixture
`tdf76829-datetime-format.odg` enthält mehrere Textboxen mit
`fo:padding-top/bottom="0.141cm"` und
`fo:padding-left/right="0.141cm"`.

Vor der Korrektur las `OdgReader` den Textinhalt, Schriftfamilie/-größe,
Absatz-Ausrichtung und vertikale Ausrichtung, ignorierte aber die vier
Textbox-Paddings. `VsdxWriter` schrieb deshalb auch keine expliziten
`LeftMargin`, `RightMargin`, `TopMargin` und `BottomMargin`-ShapeSheet-Zellen.
Visio verwendete damit seine Vorgaben statt der aus dem ODG importierten
Textboxränder. Unterschiedliche Ränder verschieben die nutzbare Textfläche;
Umbruch und sichtbare Textposition können dadurch vom Quelltextframe
abweichen. Das ist eine konkret belegte Ursache für Textverschiebungen, aber
ohne die gezeigte Anwenderdatei keine vollständige Diagnose ihres Einzelfalls.

Der Reader und Writer übertragen diese vier ODF-Paddings nun als explizite
Visio-Margins. `OdgReaderTests` prüft die Werte an der importierten Fixture,
`VsdxWriterTests` die ausgegebenen Zellen. Das belegt die Datenübertragung,
nicht bereits pixelgenaue Gleichheit in Microsoft Visio.

### Weitere Einflussfaktoren und Grenzen

- **Font-Mapping:** Erhaltene ODF-Schriftfamilie/-größe werden als Visio-
  Zeichenattribute geschrieben. Es gibt keine Ersatzfont-Tabelle und keine
  Einbettung von Fonts. Fehlt die Quellschrift auf dem Zielsystem, kann
  LibreOffice oder Visio eine Ersatzschrift mit anderen Zeichenbreiten
  verwenden; Umbrüche und optische Ausrichtung ändern sich. Zeichenspezifische
  Positionierung/Font-Kerning ist kein eigenes Feld im neutralen Modell.
- **Textboxen und Anker:** ODG-Textbox-Geometrie wird als Shape-Geometrie
  übernommen, und vertikale sowie Absatz-Ausrichtung werden unterstützt.
  Separate Visio-Textbox-Geometrie, ShapeSheet-Formeln, individuelle
  Textanker/Offsets oder nicht exportierte Textblock-Eigenschaften können im
  LO-Import bereits fehlen. Die Margin-Korrektur rekonstruiert keine
  Informationen, die LO nicht ausgibt.
- **Zeichenpositionierung:** Der Reader behält Textläufe und ihre Formatierung,
  nicht Visios vollständige interne Zeichenmetriken oder jedes Zeichen-
  Offset. Sichtbare Überlagerungen und Textfragmente können daher sowohl
  durch Font-Substitution/Umbruch als auch durch verlustbehaftete
  Importdarstellung entstehen.
- **Shape-Texte:** Der Reader behandelt Text in den unterstützten ODG-
  Textcontainern; beim Import bereits in Pfade umgewandelte, ausgelassene,
  anders strukturierte oder nicht unterstützte Inhalte lassen sich nicht
  wieder als bearbeitbarer Shape-Text herstellen.
- **LibreOffice-Importverluste:** Der VSD wird zuerst von LibreOffice/libvisio
  in ODG reduziert. ShapeSheet-Logik, Master-/Stencilbezüge, Connector-Glue,
  Shape-Daten und dynamische Felder gehen teilweise verloren oder werden
  statischer Inhalt. Der eigene VSDX-Writer kann diese verlorene Semantik nicht
  aus dem ODG rekonstruieren.

Die Textkorrektur ist eine nachweisbare Verbesserung für ODF-Textboxabstände.
Es wird keine allgemeine oder verlustfreie Texttreue behauptet. Für die
konkrete Anwenderdatei ist ein reproduzierbarer Vorher-/Nachher-Vergleich
in Microsoft Visio mit derselben Datei und denselben installierten Fonts
erforderlich.

## Microsoft-Visio-Provider

Der Microsoft-Visio-Provider ist als `IConversionProvider` integriert und im
Auto-Modus hoeher priorisiert als LibreOffice. Er startet pro Datei eine
eigene, serielle STA-COM-Worker-Instanz, speichert eine Quelldateikopie als
VSDX, oeffnet die Ausgabe in Visio erneut und prueft das Paket vor der
Veroeffentlichung. Erkennung, Administration, Lizenz, Fehler- und
Prozessbehandlung sowie die dateibezogenen Testresultate stehen in
[VISIO_PROVIDER.md](../VISIO_PROVIDER.md).

Die frueheren Referenzmessungen bleiben als Vergleichsbasis nuetzlich, sind
aber kein Messwert der neuen Provider-Ausgabe: In den beiden manuell
gespeicherten Referenzpaketen wurden 47 `Connect`-Endpunktdatensaetze,
Original-Layer und Master-Property-Definitionen gezaehlt. Die frueheren
LibreOffice-Projektpakete enthielten 0 `Connect`-Zeilen, je einen
`layout`-Layer und keine Master-Property-Parts. Der Vergleich belegt den
Unterschied dieser vier Pakete, nicht die Vollstaendigkeit des Visio-Providers
oder die Erhaltung jedes VSD-Originals.

Der Visio-Provider verlangt Windows, eine lokal aktivierte Visio-
Desktopanwendung, COM und Windows PowerShell 5.1. Auto-Modus faellt auf
LibreOffice zurueck, wenn Visio bei der Erkennung nicht verfuegbar ist; ein
Fehler waehrend einer Visio-Konvertierung wird dagegen nicht stillschweigend
mit LibreOffice wiederholt. Office-COM-Automatisierung ist nicht fuer einen
unbeaufsichtigten Server-/Dienstbetrieb vorgesehen. Visio-Lizenz und
Microsoft-Nutzungsrechte werden nicht mit dem Projekt bereitgestellt.

Der Visio-Pfad kann den LibreOffice-ODG-Zwischenschritt umgehen. Daraus folgt
weder verlustfreie Konvertierung noch pixelgenaue oder funktionale Gleichheit:
Jede Dateiausgabe muss anhand des freigegebenen Referenzkorpus fachlich
abgenommen werden.

## Technische Quellen

- Microsoft dokumentiert Visios `Document.SaveAs` in der
  [Visio VBA-Referenz](https://learn.microsoft.com/en-us/office/vba/api/visio.document.saveas).
- Microsoft beschreibt den [Desktop-App-Umfang von Visio Plan 2](https://www.microsoft.com/en-us/microsoft-365/visio/visio-plan-2).
- Microsoft weist auf die Einschränkungen und den nicht unterstützten Einsatz
  von Office-Automatisierung in unbeaufsichtigten, nicht interaktiven
  Anwendungen hin: [Considerations for unattended automation of Office](https://learn.microsoft.com/en-us/office/client-developer/integration/considerations-unattended-automation-office-microsoft-365-for-unattended-rpa).
