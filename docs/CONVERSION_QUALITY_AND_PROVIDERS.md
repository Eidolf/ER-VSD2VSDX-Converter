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

Es gibt keinen Testnachweis für weitere LibreOffice-Versionen, Windows/macOS
Versionen oder Portable Builds. Das ist keine Aussage, dass andere Versionen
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

## Optionaler Microsoft-Visio-Provider: Machbarkeit

Ein zusätzlicher Windows-Provider über Visios lokale COM-Automatisierung ist
technisch plausibel: COM kann über die registrierte Visio-Anwendung (ProgID
`Visio.Application`) gestartet, ein VSD-Dokument geöffnet und per Visios
`SaveAs`/`SaveAsEx` als VSDX gespeichert werden. Das kann als separater
`IConversionProvider` umgesetzt werden; der aktuelle Provider-Vertrag und die
GUI-Auswahl erlauben eine optionale Registrierung. Eine feste Aspose-
Abhängigkeit ist dafür nicht erforderlich. Dieser Provider ist derzeit
**nicht implementiert und nicht getestet**. Die Versions-/SKU-Einschätzung
bezieht sich auf die Verfügbarkeit einer lokalen Windows-Desktopanwendung,
nicht auf einen Test dieses Checkouts:

| Visio-Produkt | COM-Provider-Einschätzung | Prüfstatus |
|---|---|---|
| Visio 2016 | Erwartbar über die installierte Visio-COM-Serverregistrierung | Nicht auf Visio getestet |
| Visio 2019 | Erwartbar über die installierte Visio-COM-Serverregistrierung | Nicht auf Visio getestet |
| Visio LTSC | Erwartbar, sofern die Desktopanwendung installiert und COM registriert ist | Nicht auf Visio getestet |
| Visio Plan 2 | Erwartbar mit installierter Visio-Desktopanwendung und aktiver Lizenz; der Webzugriff allein stellt keine lokale COM-Anwendung bereit | Nicht auf Visio getestet |

### Chancen und Qualitätsgewinn

- Visio selbst liest das VSD und schreibt VSDX. Das umgeht den verlustbehafteten
  LibreOffice-ODG-Zwischenschritt und den vereinfachenden eigenen ODG-zu-VSDX-
  Writer. Native Visio-Master, ShapeSheet-Eigenschaften, Textanker,
  Zeichenformatierung und Connector-Verbindungen haben damit die beste Chance,
  erhalten zu bleiben.
- Für bearbeitbare Visio-Zeichnungen ist ein deutlich höherer Treuegrad als
  mit dem aktuellen LibreOffice-Pfad realistisch. Ein Prozentwert oder eine
  Garantie ist ohne denselben repräsentativen VSD-Korpus, Visio-Öffnung und
  visuellen/strukturellen Vergleich nicht belegt.
- LibreOffice bleibt der plattformübergreifende Standardweg. Ein Visio-
  Provider wäre optional und nur verfügbar, wenn die lokale Windows-
  Installation erkannt wird; es gäbe keine feste Aspose-Abhängigkeit.

### Risiken und Einschränkungen

- COM ist Windows-only, versions-/installationsabhängig und benötigt eine
  aktivierte lokale Visio-Desktoplizenz. Ein Web-only Visio-Zugang genügt
  nicht; Visio wird nicht mit der Anwendung gebündelt.
- Visio-Automatisierung muss in einem STA-Kontext serialisiert werden. Der
  vorhandene Batch-Runner arbeitet parallel; ein COM-Provider müsste diese
  Aufrufe intern einzeln auf einem eigenen STA-Thread abwickeln und COM-
  Objekte/Prozesse zuverlässig freigeben. Dialoge, First-run/activation-
  prompts, bereits geöffnete Dokumente und Prozessabstürze sind zusätzliche
  Betriebsrisiken.
- Office-COM-Automatisierung ist keine geeignete unbeaufsichtigte
  Server-/Dienstlösung. Dieser Provider wäre auf eine interaktive lokale
  Desktopnutzung begrenzt.
- Das Öffnen und erneute Speichern kann auch mit Visio Inhalte verändern,
  die inkompatibel, defekt, geschützt oder versionsspezifisch sind. Die
  Originaldatei darf nie überschrieben werden; Visio-Öffnung, Paketvalidität
  und Vorher-/Nachher-Qualität müssen separat getestet werden.
- Die Visio-Lizenzbedingungen und Verteilung der COM-Integration sind vor
  Veröffentlichung zu prüfen. Die lokale Produktlizenz ist nicht Teil des
  Projekts.

**Empfehlung:** Erst einen isolierten Windows-Prototyp mit Visio 2016/2019,
einem LTSC-Build und Plan 2 mit installierter Desktop-App gegen identische
Testdateien prüfen. Danach den Provider opt-in registrieren und mit niedrigerer
Standardpriorität als LibreOffice anbieten. Ohne Windows-Visio-Tests wird
kein COM-Provider als verfügbar oder qualitätsgeprüft ausgewiesen.

## Statusbericht

1. **Warum sind die Texte im gezeigten Testfall verschoben?** Im belegbaren
   Testmaterial wird mindestens ein konkreter Versatz dadurch begünstigt,
   dass LibreOffice Textbox-Paddings ausgibt, die die alte Pipeline verworfen
   hat. Die Ziel-ShapeSheet-Zellen für Textmargins blieben dadurch auf Visios
   Vorgaben. Font-Substitution, Umbruch und beim Import verlorene Textanker/
   Zeichenpositionen sind weitere plausible Ursachen. Die tatsächliche
   Anwenderdatei liegt hier nicht als Fixture vor; eine vollständige
   Einzelfalldiagnose ist daher nicht bewiesen.
2. **Kann der aktuelle LibreOffice-Weg verbessert werden?** Ja. Die vier
   aus ODG lesbaren Seitenabstände werden jetzt übertragen und mit Reader-
   sowie Writer-Regressionstests belegt. Darüber hinaus lassen sich nur
   tatsächlich im ODG vorhandene Eigenschaften abbilden; verlustene
   ShapeSheet-Informationen oder individuelle Zeichenmetriken kann der
   aktuelle Weg nicht rekonstruieren.
3. **Wie groß wäre der erwartete Qualitätsgewinn durch einen
   Microsoft-Visio-Provider?** Voraussichtlich der größte erreichbare Gewinn
   gegenüber dem LibreOffice-Weg, weil der native Visio-Import und -Export
   den ODG-Verlustschritt umgehen. Quantitative oder pixelgenaue Aussagen
   sind ohne identische, in Visio geprüfte Testdateien nicht belastbar.
4. **Welche Lösung bietet derzeit den höchsten realistischen Treuegrad?**
   Eine lokale Desktopversion von Microsoft Visio, die VSD direkt öffnet und
   als VSDX speichert, ist die realistisch treueste verfügbare Lösung. Für
   das Projekt ist dieser Weg noch nicht implementiert oder getestet. Der
   derzeit implementierte portable Standard bleibt LibreOffice mit den
   ausdrücklich dokumentierten Verlusten.

## Technische Quellen

- Microsoft dokumentiert Visios `Document.SaveAs` in der
  [Visio VBA-Referenz](https://learn.microsoft.com/en-us/office/vba/api/visio.document.saveas).
- Microsoft beschreibt den [Desktop-App-Umfang von Visio Plan 2](https://www.microsoft.com/en-us/microsoft-365/visio/visio-plan-2).
- Microsoft weist auf die Einschränkungen und den nicht unterstützten Einsatz
  von Office-Automatisierung in unbeaufsichtigten, nicht interaktiven
  Anwendungen hin: [Considerations for unattended automation of Office](https://learn.microsoft.com/en-us/office/client-developer/integration/considerations-unattended-automation-office-microsoft-365-for-unattended-rpa).
