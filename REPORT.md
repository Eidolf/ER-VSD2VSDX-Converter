---
title: "Projekt-Audit: ER-VSD2VSDX-Converter"
schema_version: "1.0"
version: "0.2.0"
last_updated: "2026-11-27T23:37:28Z"
tier: 2
ai_usage: "selective"
status: "draft"
---

# Projekt-Audit: ER-VSD2VSDX-Converter

Stand: 27. November 2026. Prüfgegenstand ist der lokale Checkout einschließlich
nicht versionierter Dateien, nicht ein vermuteter Remote-Zustand. Der zunächst
geöffnete Ordner `ER-Monitoring` war nicht der Projekt-Checkout; der benachbarte
Konverter-Ordner wurde vom Auftraggeber als richtig bestätigt. Es wurden keine
Anwendungsdateien geändert oder gelöscht.

Die Abschnitte 1–12 halten den damaligen Audit- und Nachbereitungsstand fest;
Fortschritte und verbleibende Risiken stehen in den Abschnitten 13–14.

## 1. Projektstatus und Bestandsaufnahme

**Damals festgehaltener Status: Vor Phase 2 waren folgende Punkte zu klären.**
Ein ausführbarer .NET-8-Prototyp für den LibreOffice-basierten Weg war vorhanden;
Option C war vorbereitet, aber noch nicht vollständig umgesetzt.
Konvertierungsqualität und Visio-Kompatibilität waren nicht allgemein
nachgewiesen. Der lokale Testlauf war nicht grün. Umfangreiche vorhandene
Arbeit war noch nicht versioniert.

Git-Ausgangslage vor diesem Bericht: Branch `main`, HEAD `3c26253`, vier
modifizierte versionierte Dateien (`Vsd2Vsdx.sln` und drei Projektdateien) sowie
die unten als unversioniert gekennzeichneten Dateien. Lokale Tags und ein
konfigurierter Git-Remote wurden nicht angezeigt. Der Bericht selbst ist neu.
`bin/` und `obj/` enthalten generierte Build-Artefakte; ihre Inhalte sind keine
separaten implementierten Komponenten.

### Dateien und Komponenten

| Bereich | Vorhandene Dateien; Status vor dem Audit | Funktion |
|---|---|---|
| Root | `.gitignore`, `Vsd2Vsdx.sln` (modifiziert), lokale `.claude/settings.local.json` (ignorierte lokale Konfiguration) | Git-/Solution- und lokale Werkzeugkonfiguration |
| Dokumentation | [`docs/FEASIBILITY.md`](docs/FEASIBILITY.md) | Machbarkeitsbericht, historische Beobachtungen und Architekturvorschlag |
| Core | `Vsd2Vsdx.Core.csproj` (modifiziert), `Conversion/IConversionProvider.cs`, `Models.cs`, `PluginLoader.cs`, `ProviderRegistry.cs`, `Model/Diagram.cs`, `Vsdx/VsdxWriter.cs` | Providervertrag, Auswahl und Plugins; neutrales Modell; eigener VSDX-Paketschreiber |
| Core, unversioniert | `Conversion/BatchConverter.cs`, `SourceInspector.cs`, `Reporting/ReportWriter.cs` | Batchverarbeitung, Eingangsprüfung, TXT-/CSV-/JSON-Berichte |
| LibreOffice | `Vsd2Vsdx.Providers.LibreOffice.csproj` (modifiziert); `LibreOfficeProvider.cs`, `OdgReader.cs`, `Soffice.cs`, `SvgPathParser.cs` (unversioniert) | LibreOffice-Suche und -Aufruf, ODG-Import, Pfadübersetzung und Verbindung zum Writer |
| Hosting, unversioniert | `AppHost.cs`, `Vsd2Vsdx.Hosting.csproj` | Registrierung, Plugin-Laden und Serilog-Logging |
| CLI, unversioniert | `CliOptions.cs`, `Program.cs`, `Vsd2Vsdx.Cli.csproj` | Dateiauswahl, Batch-CLI, Fortschritt, Berichte und Exit-Codes |
| Tests | `Vsd2Vsdx.Tests.csproj` (modifiziert), `GlobalUsings.cs`, `VsdxWriterTests.cs`; unversioniert: `BatchConverterTests.cs`, `CliAndReportTests.cs`, `OdgReaderTests.cs` | Unit- und bedingt ausgeführte LibreOffice-Integrationstests |
| Testdaten, unversioniert | `Data/README.md`, `Visio11PlanWithDimensions.vsd`, `bitmaps2.vsd`, `tdf76829-datetime-format.vsd`, `tdf76829-datetime-format.odg` | Drei VSD-Beispiele und ein abgeleitetes ODG; Herkunft laut README libvisio-Testsuite/MPL-2.0 |

Es gibt keinen vorhandenen GUI-, Aspose-Provider-, Release-Workflow- oder
Deployment-Code im Checkout. Die 17 im Machbarkeitsbericht genannten VSD-Dateien
liegen nicht vollständig im Checkout; zugrunde liegende Rohprotokolle der
damaligen Untersuchung sind hier ebenfalls nicht vorhanden.

### Dokumentiert, implementiert, offen

- **Implementiert:** CLI und Batch mit parallelen Workern, Konfliktstrategien,
  Abbruch und Berichten; LibreOffice-Import nach ODG; ein ODG-Reader mit
  ausgewählten Geometrie-, Text-, Bild- und Stilfunktionen; eigener VSDX-Writer;
  Provider-Registry und Plugin-Loader.
- **Nur vorgeschlagen bzw. nicht vorhanden:** Aspose-Integration samt
  Lizenzprüfung, GUI/Avalonia, portable Distribution, automatische
  VSDX-Wiederöffnung als Produktionsvalidierung, Releaseautomatisierung und
  Native-VSD-Provider. Ein Anbieter-Stub namens `aspose` in Tests ist keine
  Aspose-Integration.
- **Bekannte Lücken statt lediglich TODO-Markierungen:** Verläufe, Schraffuren
  und Bitmap-Füllungen werden auf eine Volltonfarbe reduziert; parametrische
  Shapes auf Rechtecke vereinfacht; unbekannte Shape-Typen übersprungen.
  SVG-Bögen werden als Geraden angenähert; `T`-Kurven übernehmen nicht den
  vorherigen quadratischen Kontrollpunkt. Der Reader verwendet die erste
  Seitenlayoutgröße für alle Seiten und verarbeitet Transformationen nur
  eingeschränkt. Siehe [`OdgReader.cs`](src/Vsd2Vsdx.Providers.LibreOffice/OdgReader.cs)
  und [`SvgPathParser.cs`](src/Vsd2Vsdx.Providers.LibreOffice/SvgPathParser.cs).
  Diese Einschränkungen widerlegen keine einzelnen funktionierenden Fälle,
  verbieten aber eine pauschale Treuezusage.

## 2. Gefundene Architektur und Option C

`CLI -> AppHost/ProviderRegistry -> IConversionProvider -> LibreOfficeProvider
-> soffice/libvisio -> ODG -> OdgReader/Diagram -> VsdxWriter -> VSDX`.
Der Batch arbeitet gegen die Provider-Schnittstelle; externe Plugins werden aus
einem Verzeichnis neben der Anwendung geladen. Ergebnisobjekte enthalten Status,
Fehler und Warnungen. LibreOffice läuft als lokaler Prozess mit getrennten,
wiederverwendeten Profilverzeichnissen, nicht als zusätzlicher Netzwerkdienst.

**Option C: teilweise erfüllt.** Der Open-Source-Pfad ist implementiert und
benötigt eine LibreOffice-Installation, aber keine Aspose-Lizenz. Es gibt keine
Aspose-Paketreferenz oder feste Aspose-Laufzeitabhängigkeit in den Projektdateien.
Die Schnittstellen [`IConversionProvider`](src/Vsd2Vsdx.Core/Conversion/IConversionProvider.cs),
[`ProviderRegistry`](src/Vsd2Vsdx.Core/Conversion/ProviderRegistry.cs) und
[`PluginLoader`](src/Vsd2Vsdx.Core/Conversion/PluginLoader.cs) sind bereits
vorgesehen. Die Registry wählt den verfügbaren Provider mit höchster Priorität;
ein Stub-Test zeigt den vorgesehenen Fallback, aber kein echtes Aspose-Verhalten.

Ein optionaler Aspose-Provider müsste diese Schnittstelle implementieren,
Lizenzverfügbarkeit tatsächlich prüfen, Priorität und explizite Auswahl
festlegen und ohne Lizenz auf LibreOffice zurückfallen. Lizenzbereitstellung,
Verteilung, Versionierung und Sicherheitsgrenzen des Plugins sind offen. Die
Plugin-Komplexität ist durch Option C motiviert, ihr realer Nutzen und die
Integration sind aber noch nicht end-to-end geprüft. Keine Architekturänderung
wurde im Audit vorgenommen.

## 3. Überprüfung der Aussagen

Die Einstufung bezieht sich auf die Aussage in ihrer allgemeinen Form, nicht
allein auf einzelne positive Beispiele.

| Aussage | Einstufung | Belege und Grenzen |
|---|---|---|
| Formatierungen bleiben erhalten | **Teilweise verifiziert** | `OdgReaderTests` prüft bei einem gespeicherten ODG unter anderem eine Füllfarbe. Reader und Writer übertragen ausgewählte Linien-, Füll- und Texteigenschaften. Ein VSD-zu-VSDX-Vergleich der Formatierung fehlt; Verläufe und andere Füllungen werden ausdrücklich vereinfacht, Pfeilformen auf eine Standardform reduziert. |
| Kurven werden als Bézier-Pfade übernommen | **Teilweise verifiziert** | Parser-Test für `c`/`s` und Writer-Test für `RelCubBezTo` belegen Teilstücke. Ein Vergleich realer VSD-Kurven mit der ausgegebenen VSDX-Geometrie fehlt; Bögen werden zu Geraden und nicht alle Kurvenvarianten korrekt behandelt. |
| Connectoren gehen verloren | **Teilweise verifiziert** | Der LibreOffice-Provider warnt vor Verlust der **Verklebung/Verbindung**; der Writer erstellt keine Visio-Verbindungsbeziehungen. Liniengeometrie kann dennoch erhalten bleiben: „Connectoren gehen vollständig verloren“ ist nicht belegt. Ein gezielter Test mit bekannten Quell-Connectors und Verbindungspunkten fehlt. |
| `soffice` liefert immer Exit-Code 0 | **Nicht verifiziert** | Der Machbarkeitsbericht behauptet dies für erfolgreiche und fehlerhafte Versuche, enthält aber keine ausführbaren Nachweise oder Rohprotokolle. Vorhandene Tests prüfen den Exit-Code nicht; eine Aussage über *alle* Versionen und Fehler ist daraus nicht ableitbar. |
| Erfolg muss über Dateiprüfung validiert werden | **Teilweise verifiziert** | Die Implementierung prüft auf ODG-Existenz und liest das ZIP/XML mit mindestens einer Seite; ein defektes Beispiel schlägt im Integrationstest fehl. Der dokumentierte Grund (Exit-Code allein reicht nicht) ist hier nicht unabhängig nachgestellt. Das erzeugte VSDX wird vor Erfolgsmeldung weder extern geöffnet noch vollständig auf Schema, Inhalte oder visuelle Treue geprüft. Dateiexistenz allein wäre kein Gültigkeitsnachweis. |
| Quelldateien bleiben unverändert | **Teilweise verifiziert** | Der Provider kopiert die Quelle vor dem Import; Integrationstests vergleichen SHA-256 vor/nach der Konvertierung für drei Beispiele. Seit der Quelldateischutz-Änderung weist die Batchschicht Ziele zurück, die per Pfad oder Dateidentität auf eine Eingabe zeigen; die CLI prüft vor dem Öffnen des Logs auch Report-, Log- und Ausgabeziele. Regressionstests decken exakte Pfade und Hardlinks ab. Es besteht weiterhin ein Zeitfenster zwischen Prüfung und Schreiben, ein direkter Aufruf anderer Provider ist nicht geschützt und Fremdplugins sind nicht isoliert. |

### Audit-Verifikation

Am 27. November 2026 wurde mit installiertem .NET SDK 8.0.134 und LibreOffice
24.2.7.2 `dotnet test Vsd2Vsdx.sln --no-restore --verbosity minimal`
ausgeführt: **68 Fälle, 66 bestanden, 2 fehlgeschlagen**, Exit-Code 1.
LibreOffice war vorhanden; die Integrationstests kehrten daher nicht wegen der
Verfügbarkeitsbedingung vorzeitig zurück. Andernfalls würden sie laut Testcode
als bestanden statt als übersprungen erscheinen.

1. `ReportWriterTests.Csv_escapes_quotes_and_neutralises_formulas` erwartet für
   `/in/=cmd.vsd` ein vorangestelltes Apostroph. Der Code neutralisiert nur
   gefährliche Zeichen am **Anfang des gesamten Felds**; der konkrete
   absolute Pfad beginnt mit `/`. Ob Test oder gewünschte Schutzregel anzupassen
   ist, ist zu entscheiden; der Fehler allein beweist keine Ausnutzbarkeit.
2. `SvgPathParserTests.Malformed_or_degenerate_paths_yield_no_geometry` für
   `M0 0zM0 0z` erwartet keine Geometrie, erhält aber zwei.

Zusätzlich wurde `tdf76829-datetime-format.vsd` mit der CLI erfolgreich
konvertiert und das Ergebnis mit LibreOffice wieder als ODG geöffnet.
Das belegt einen einzelnen Import-/Wiederöffnungsfall, nicht eine
Schema-, Visio-, Bild- oder Qualitätsprüfung. Die Tests prüfen unter anderem
ZIP-Einträge und Seitenanzahl; ihr Name „valid VSDX“ ist kein umfassender
Validitätsnachweis.

## 4. Annahmen, Widersprüche und Risiken

Die historische Herkunft einzelner Entscheidungen ist nicht unabhängig
zuschreibbar. Als im bisherigen Machbarkeitsbericht dokumentierte Annahmen
lassen sich erkennen:

- LibreOffice/libvisio importiere 17 von 17 Beispielen zuverlässig, erhalte
  Formatierungen und Kurven und verliere Connector-Glue; die zugehörigen
  Einzelbelege und die vollständige Stichprobe fehlen im Checkout.
- Es gebe keinen direkten Open-Source-VSD-zu-VSDX-Konverter; Aspose liefere
  höchste Treue und erhalte unter anderem Masters, Connectoren und Layer.
  Dies sind nicht durch lokale Vergleichstests belegte Markt-/Produktbehauptungen.
- Passwortschutz, Makros und OLE seien generell für alle Engines begrenzt;
  Reichweite und Providerunterschiede sind nicht belegt.
- Lizenz-, Redistributions-, Plattform- und Packaging-Aussagen sind
  Annahmen des Berichts, keine hier bestätigte rechtliche oder technische
  Freigabe.

Konkrete Widersprüche bzw. Überdehnungen:

1. Der Machbarkeitsbericht verlangt noch eine Entscheidung zwischen A/B/C;
   laut aktuellem Auftrag ist **C bereits entschieden**.
2. „Valid VSDX that looks the same“ und pauschal erhaltene Formatierung/Kurven
   sind angesichts der Reader-Vereinfachungen und fehlender visueller und
   semantischer End-to-End-Nachweise zu weitgehend.
3. Die empfohlene Wiederöffnung des Ergebnisses wird im Produktionspfad nicht
   ausgeführt. Eine einzelne manuelle Wiederöffnung ersetzt keine systematische
   Validierung.
4. Die Aussage, Quelldateien blieben unverändert, gilt nicht für alle
   aufrufbaren Pfadkombinationen; siehe Tabelle oben.
5. Die Behauptung, alle geschützten Dateien seien nicht konvertierbar, ist für
   den optionalen, nicht implementierten Aspose-Pfad nicht belegt.

Weitere Risiken: Der VSDX-Writer nummeriert Mediendateien pro Seite erneut;
bei Bildern auf mehreren Seiten können gleiche ZIP-Pfade entstehen. Für Plugins
werden Assemblys im Anwendungsprozess ausgeführt; sie sind keine Sandbox.
Der CLI-Reportfehler wird geloggt, beeinflusst aber den abschließenden
Erfolgs-Exit-Code nicht. Unversionierte Implementierungen und Testdaten gehen
bei einem Checkout ohne lokale Dateien verloren. Ein Projekt-Lizenztext sowie
eine überprüfbare Drittanbieter-/Testdaten-Lizenz- und
Redistributionsdokumentation fehlen im Checkout.

## 5. ER-Standard-Prüfung

| Regel | Bewertung |
|---|---|
| Externe Abhängigkeiten | LibreOffice ist für den gewählten Open-Source-Import funktional erforderlich; Hosting verwendet Serilog und zwei Sinks, Tests xUnit/Test SDK/coverlet. Ob jede Zusatzbibliothek erforderlich ist, ist noch nicht entschieden; keine pauschale Abweichung allein wegen ihrer Existenz. Aspose ist nicht fest eingebunden. |
| Dienste, Datenbanken, zusätzliche Repositories, Microservices | Im Checkout keine Datenbank, kein zusätzlicher Netzwerkdienst, kein weiteres Repository und keine Microservice-Architektur erkennbar. Lokaler `soffice`-Prozess und interne Projekte sind keine Microservices. |
| Nightly erhöht niemals die nächste Stable-Version | Der lokale Workflow berechnet Nightly aus Stable-Tags des aktuellen UTC-Monats und ergänzt Zeitstempel/Laufnummer. Keine Remote-Ausführung verifiziert. |
| Stable-Tags als Source of Truth | Der lokale Workflow akzeptiert Stable-Tags `vYYYY.M.PATCH` und verwendet den Tagwert für veröffentlichte Pakete. Es gibt lokal keine Tags; Remote-Ausführung unverifiziert. |
| `latest` ausschließlich durch Stable | Stable setzt `make_latest: true`, Nightly `false`; mangels Remote und GitHub-Lauf nicht extern verifiziert. |
| Einfachheit und Wartbarkeit | Lokaler Monolith mit klarer Trennung; eigener Writer und Plugin-Lader schaffen erhebliche Komplexität, sind durch fehlenden direkten Export bzw. Option C motiviert, benötigen aber Nachweise und Wartungsentscheidung. |
| UI und Themes | Keine UI implementiert und keine Festlegung auf ER Enterprise im Checkout gefunden. Avalonia ist ein Vorschlag, kein Nachweis einer Designentscheidung. ER hat kein festes Design; projektspezifische Themes und ein Theme-System sind zulässig. |
| Dokumentation und Risiken | Abweichung: Der vorhandene Bericht enthält überzogene bzw. nicht belegte Zusagen und einen veralteten Entscheidungsstand; Details oben. |

Nicht prüfbar bedeutet nicht regelkonform und nicht regelwidrig. Externe GitHub-,
Registry- und Releasezustände waren nicht Gegenstand dieses lokalen Audits.

## 6. Fehlende Entscheidungen und offene Punkte

1. Gewünschte Qualität und Akzeptanzkriterien: minimale visuelle Treue,
   Bearbeitbarkeit, unterstützte VSD-Versionen und verbindliche Verlustberichte.
2. Wie VSDX validiert werden soll: unabhängige Schema-/Paketprüfung,
   Wiederöffnung mit LibreOffice und insbesondere Tests mit Microsoft Visio;
   repräsentativer Testkorpus samt erwarteten Ergebnissen und Lizenzen.
3. Quell- und Zielpfadschutz, inklusive Bericht-/Logpfaden und Pluginvertrag;
   Umgang mit vorhandenen Zieldateien und Fehlern beim Berichtschreiben.
4. Zeitpunkt und konkrete Ausgestaltung des optionalen Aspose-Plugins:
   Lizenzprüfung, Installation, Priorität, Lizenzverteilung und Fallback.
   Option C selbst ist **nicht** mehr offen.
5. Distribution von LibreOffice und Drittanbieterlizenzen. Die lokale
   Releasekonfiguration folgt nun CalVer; eine Remote-Veröffentlichung und
   Lizenzfreigabe fehlen weiterhin.
6. Ob und wann eine GUI benötigt wird; Framework und Themes separat entscheiden,
   ohne ein exklusives ER-Design zu unterstellen.
7. Wie die bereits bestehenden unversionierten Änderungen und Testdaten
   übernommen werden; vor einem Commit Herkunft und Lizenzen klären.

## 7. Empfehlung für die nächste Phase

Vor weiterer Featureentwicklung zuerst die zwei fehlgeschlagenen Tests samt
erwartetem Verhalten klären und beheben, Pfadschutz und Berichtfehler absichern
und den vorhandenen Arbeitsstand sichern. Danach mit einem repräsentativen,
rechtlich geklärten Korpus automatisierte End-to-End-Prüfungen für Formatierung,
Kurven, Connector-Semantik, Quellintegrität und VSDX-Kompatibilität aufbauen.
Qualitätszusagen im Machbarkeitsbericht an die tatsächlichen Nachweise anpassen.
Anschließend Aspose-Plugin und Releases gemäß den oben genannten Entscheidungen
gezielt planen. Bis zur Projektlizenz- und Rechteklärung keine externe
Weitergabe als Open-Source-Software behaupten.

**Vor Phase 2 sind folgende Punkte zu klären:** Testfehler, Quelldateischutz,
verbindliche Qualitäts-/Validierungskriterien sowie Umgang mit dem bestehenden
unversionierten Arbeitsstand.

## 8. Nachbereitung der fehlgeschlagenen Tests

Erneuter Lauf am 27. November 2026: `dotnet test Vsd2Vsdx.sln --no-restore
--verbosity minimal`, .NET SDK 8.0.134 und LibreOffice 24.2.7.2: **66 bestanden,
2 fehlgeschlagen, 68 insgesamt**, Exit-Code 1. Die Ursachen sind lokal und nicht
durch eine fehlende externe Abhängigkeit verursacht. Keine Fehler wurden behoben.

**Seit wann?** Beide Fehler sind spätestens seit dem im vorstehenden Audit
protokollierten Testlauf am 27. November 2026 nachgewiesen und im erneuten Lauf
reproduziert. Die beiden Testdateien und die zugehörigen
Implementierungsdateien sind unversioniert; `git log --all` liefert für sie
keinen Einführungs- oder Änderungskommit. Dateisystem-Zeitstempel sind kein
belastbarer Nachweis des ersten fehlschlagenden Laufs. Ein genauerer
Entstehungszeitpunkt ist daher nicht feststellbar.

### CSV-Formeltest

- **Test:** [`Csv_escapes_quotes_and_neutralises_formulas`](tests/Vsd2Vsdx.Tests/CliAndReportTests.cs#L113).
- **Erwartet:** Für das CSV-Feld `/in/=cmd.vsd` wird ein Apostroph am
  Feldanfang erwartet; eingebettete Anführungszeichen werden verdoppelt.
- **Tatsächlich:** Die Anführungszeichen-Prüfung besteht; das Feld lautet
  `"/in/=cmd.vsd"` ohne Apostroph, daher schlägt die folgende Assertion fehl.
- **Ursache:** [`Csv`](src/Vsd2Vsdx.Core/Reporting/ReportWriter.cs#L120)
  prüft das erste Zeichen des **gesamten Werts**. Das ist `/`, nicht das `=`
  im Dateinamen. Die Testdaten beginnen damit nicht mit einem Formelzeichen.
- **Klassifikation: Defekt im Test**, bezogen auf die dokumentierte Feldanfangs-
  regel. Falls stattdessen jede gefährliche Pfadkomponente maskiert werden
  soll, ist das eine noch zu entscheidende zusätzliche Anforderung; daraus
  folgt nicht automatisch ein Produktdefekt. Der Test belegt den Schutz bei
  tatsächlich mit `=`, `+`, `-`, `@`, Tab oder CR beginnenden Werten nicht.
  Eine umfassende Bewertung des Verhaltens aller Tabellenkalkulationen ist
  damit ebenfalls nicht erbracht.

### Degenerierter SVG-Pfad

- **Test:** [`Malformed_or_degenerate_paths_yield_no_geometry`](tests/Vsd2Vsdx.Tests/OdgReaderTests.cs#L149),
  konkret `M0 0zM0 0z`.
- **Erwartet:** Eine leere Geometrieliste.
- **Tatsächlich:** Zwei Geometrien mit je `MoveTo` und `ClosePath`.
- **Ursache:** [`SvgPathParser`](src/Vsd2Vsdx.Providers.LibreOffice/SvgPathParser.cs#L193)
  fügt bei `z` ein `ClosePath` hinzu; `Push` und `Finish` übernehmen danach
  jede Geometrie mit mehr als einem Segment. Die Segmentzahl unterscheidet
  einen reinen `MoveTo`/`ClosePath` nicht von einer zeichnenden Geometrie.
- **Klassifikation: Unvollständige Implementierung.** Der im Test ausdrücklich
  definierte Umgang mit diesem degenerierten Eingabefall ist nicht erfüllt.
  Ein sichtbarer Schaden in einem konkreten End-to-End-Dokument wurde nicht
  gesondert nachgewiesen.

## 9. Messbare Qualität

Der Vorschlag mit Pflicht-/Soll-Zielen, Messverfahren, Grenzwerten, aktuellem
Unterstützungsstand und vorgeschlagenem Nichtumfang steht in
[`QUALITY_CRITERIA.md`](QUALITY_CRITERIA.md). Er ist noch keine Produktfreigabe:
Schwellen, Referenzkorpus und Zielanwendung müssen bestätigt werden.

## 10. Quelldateischutz – Stand und verbleibende Nachweise

**Vorhanden:** Der Integrationstest
[`Converts_real_vsd_files_to_valid_vsdx`](tests/Vsd2Vsdx.Tests/OdgReaderTests.cs#L172)
vergleicht für drei reale VSD-Dateien SHA-256 vor und nach erfolgreichem
LibreOffice-Provider-Aufruf bei getrenntem Ziel. Er ist ein automatisierter
Regressionstest für diesen begrenzten Normalfall, aber kein vollständiger
Schutztest: Fehler, Abbruch, kollidierende Ziele, direkte Provideraufrufe und
andere Provider fehlen. CLI-Bericht- und Logaliasfälle werden inzwischen in
separaten Tests geprüft. Ohne LibreOffice werden Integrationstests als
übersprungen markiert.

**Implementierter Basisschutz:** Vor der Batchkonvertierung werden alle
Eingabepfade indiziert; jedes Ziel wird gegen diese Pfade und – auf Linux
(`statx`) und Windows (Datei-/Volume-ID) – gegen die Dateiidentitäten geprüft.
Der LibreOffice-Provider weist direkte Quell-/Zielalias-Aufrufe zurück.
Vor Loggerinitialisierung prüft die CLI Log-, Report- und Ausgabeziele gegen
alle Eingaben. Damit werden auch Hardlinks erkannt. Wenn eine bestehende Datei
auf der jeweiligen Plattform nicht identifiziert werden kann, wird der
Schreibvorgang abgelehnt statt die Identität als verschieden anzunehmen.
Regressionstests belegen Hardlink-Targets im Batch sowie exakte und per
Hardlink aliasierte CLI-Report-/Logziele; die Quelle bleibt dabei lesbar und
unverändert.

**Noch fehlende Nachweise:** Für jede Variante sollten eigene temporäre Kopien
einer VSD verwendet und Hash, Länge und Lesbarkeit vor und nach dem gesamten
Lauf verglichen werden. Fehler, Abbruch und Konflikte sind mit und ohne
vorhandenes Ziel abzudecken. Noch offene Testmatrix:

1. Erfolg und Überspringen mit getrenntem Ziel; Fehler durch defekte Eingabe,
   Providerfehler und Abbruch, jeweils unabhängig von vorhandener Zieldatei.
2. Direkter Provider-Aufruf mit identischem Quell-/Zielpfad; relative und
   absolute Schreibweisen desselben Pfads sowie Symlink- und Hardlink-Aliase
   dort, wo das Dateisystem diese unterstützt.
3. CLI-Aufruf mit `--report` beziehungsweise `--log-file` auf der Quelle oder
   einem Alias, einzeln und zusammen mit anderen Eingaben; zusätzlich
   Ausgabekollision mit **einer anderen Quelle im selben Batch**.
4. Dieselben Schutzfälle für jeden verfügbaren Provider; Plugin-Testprovider,
   der versucht, seine Eingabe zu überschreiben, sowie explizite
   Abhängigkeits-/Skip-Meldung, wenn ein optionaler Provider fehlt.

**Verbleibendes Schutzrisiko:** Prüfung und spätere Dateizugriffe sind nicht
atomar; ein zwischenzeitlich ausgetauschter Link kann ein TOCTOU-Rennen
erzeugen. Die CLI schützt ihre Schreibziele, aber Bibliotheksaufrufe von
`ReportWriter` oder beliebigen Provider-Implementierungen umgehen die
CLI-Prüfung. Für eine stärkere Grenze müssten Dateihandles bzw. sichere
atomare Ablage verwendet und Provider in einem eingeschränkten Prozess
ausgeführt werden.

Ein unbeschränktes Plugin läuft derzeit im selben Prozess und kann unabhängig
vom Providervertrag beliebige für den Benutzer schreibbare Dateien verändern.
Ein absolutes „niemals“ gegen fehlerhaften oder bösartigen Plugin-Code ist
daher ohne wirksame Prozess-/Berechtigungsisolation oder eine ausdrücklich
engere Vertrauensannahme **nicht garantiert**. Hash-Tests beweisen nur die
geprüften Fälle; Systemfehler oder externe gleichzeitige Änderungen liegen
ebenfalls außerhalb einer bloßen Anwendungsprüfung.

## 11. Option C – Einbindung und Kompatibilität

Der Provider-Ansatz ist bereits vorhanden: [`IConversionProvider`](src/Vsd2Vsdx.Core/Conversion/IConversionProvider.cs)
definiert Identität, Priorität, Fähigkeiten, Verfügbarkeit und asynchrone
Konvertierung; [`Models.cs`](src/Vsd2Vsdx.Core/Conversion/Models.cs) definiert
Anfrage, Ergebnis und Fehler. [`ProviderRegistry`](src/Vsd2Vsdx.Core/Conversion/ProviderRegistry.cs)
wählt explizit oder nach Priorität, [`AppHost`](src/Vsd2Vsdx.Hosting/AppHost.cs)
registriert LibreOffice und lädt Plugins. Der
[`PluginLoader`](src/Vsd2Vsdx.Core/Conversion/PluginLoader.cs) sucht
`plugins/<Name>/<Name>.dll` neben der Anwendung, lädt öffentliche konkrete
Provider mit parameterlosem Konstruktor und teilt die Core-Assembly.

Ein späterer Aspose-Adapter könnte als **separates optionales Plugin** diese
Schnittstelle implementieren, sein SDK und die Lizenz separat bereitstellen,
in `CheckAvailability` eine gültige Lizenz prüfen und in `ConvertAsync`
die Datei konvertieren. Er muss Thread-Sicherheit, Abbruch, Quelldateischutz,
Ergebnis-/Warnungsvertrag und Fähigkeiten erfüllen. Bei fehlendem oder
unverfügbarem Plugin wählt die Registry den verfügbaren LibreOffice-Provider;
ein ausdrücklicher `--provider aspose` scheitert dagegen mit einer
Verfügbarkeits- bzw. Unbekannt-Meldung. Bei verfügbarem Aspose bestimmt die
vereinbarte Priorität die automatische Wahl. Es gibt bisher keinen realen
Aspose-Adapter oder Lizenztest.

**Ohne Breaking Changes möglich?** Grundsätzlich kann ein kompatibles Plugin
ohne Änderung der bestehenden öffentlichen Schnittstelle und ohne
Aspose-Abhängigkeit im Core ergänzt werden. Das ist eine Architekturabsicht,
keine bereits nachgewiesene Binär- oder Verhaltenskompatibilität: Ein echtes
Plugin, Abhängigkeitsauflösung, Lizenz-/Versionswechsel und Parallelbetrieb
sind nicht end-to-end getestet. Eine höhere Aspose-Priorität ändert bei
installiertem Plugin bewusst die automatische Providerwahl und möglicherweise
Ausgabe und Warnungen; ob dies eine akzeptierte Verhaltensänderung ist, muss
festgelegt werden. Neue Lizenzkonfiguration, zusätzliche Fähigkeiten oder
verschärfter Quelldateischutz können weitere API- bzw. Betriebsentscheidungen
erfordern.

## 12. Status nach der Nachbereitung

**Phase 2 eingeschränkt möglich:** Der CSV-Test und der gemeldete Parserfall
sind nachbereitet; der Basisschutz der Quelldatei ist implementiert und
gezielt getestet. Eine allgemeine Produkt-/Qualitätsfreigabe ist weiterhin
nicht möglich: breite Hash-Regressionen, Schutz gegen TOCTOU und nicht
vertrauenswürdige Plugins, Qualitätsvorschlag, unabhängiger Referenzkorpus,
Visio-Öffnungstests und Klärung des unversionierten Arbeitsstands bleiben offen.

## 13. Phase-2-Fortschritt: Qualität und Transparenz

Der CSV-Test prüft jetzt die dokumentierte Feldanfangsregel; die ursprünglich
fehlgeschlagenen Fälle sind behoben. Degenerierte Unterpfade werden nicht als
zeichnende Geometrie ausgegeben, glatte quadratische Kurven spiegeln den
vorherigen Kontrollpunkt. Erkannte elliptische SVG-Bögen werden ausdrücklich
abgelehnt, statt ohne Warnung durch Geraden ersetzt zu werden. VSDX-Bilder
verschiedener Seiten erhalten eindeutige Paketpfade. Parallele
LibreOffice-Providerinstanzen verwenden getrennte Profilverzeichnisse.

Der LibreOffice-Provider meldet `SucceededWithWarnings` und benennt die
nicht nachgewiesene Qualität, mögliche Verluste und unerkannte Risiken.
Batchverarbeitung übernimmt Providerwarnungen und weist bei jedem erfolgreichen
Ergebnis darauf hin, dass eine unabhängige Verifikation nicht erfasst ist.
Da es hierfür derzeit keinen Nachweisvertrag gibt, wird ein Batch-Ergebnis
niemals als uneingeschränkter Erfolg dargestellt. Die CLI zeigt Warnungen auch bei `--quiet` und
`--log-level error` auf stderr und liefert für Konvertierungen mit Warnungen
Exit-Code **5** statt 0; fehlgeschlagene Berichtschreibung liefert Exit-Code 1.
TXT-Berichte ordnen Warnungen einzelnen Dateien zu; CSV und JSON enthalten den
gesonderten Status und Warnungen. Das ist eine bewusste Änderung des CLI- und
Ergebnisvertrags; automatisierte Aufrufer müssen Exit-Code 5 behandeln.
LibreOffice-Integrationstests werden bei fehlendem LibreOffice als übersprungen
statt als bestanden ausgewiesen.

**Qualitätsgewinn:** erkannte Einschränkungen sind nicht mehr stiller Erfolg;
die genannten Geometrie- und Bildfehler sind gezielt abgesichert.
**Reduziertes Risiko:** verfälschte Kurven, kollidierende Bildteile, versteckte
Warnungen und Profilkonflikte.
**Weiterhin offen:** Der Basisschutz aus Abschnitt 10 verhindert die
nachgewiesenen Pfad- und Hardlink-Kollisionen in den geprüften CLI-/Batchfällen,
beweist aber keinen Schutz gegen TOCTOU, direkten Fremdprovider- oder
`ReportWriter`-Aufruf und beliebigen Plugin-Code. Der Import kann weitere
Verluste nicht erkennen; unabhängiger Referenzkorpus, Visio-Kompatibilität und
Qualitätsgrenzen sind nicht nachgewiesen. Die Änderungen bringen das Projekt
dem Ziel näher, belegen aber keine verlustfreie oder sichere Unternehmensnutzung.

## 14. ER-Konformität, Release und Logo

Der Projektkatalog und das ER-Portfolio enthalten keinen Eintrag für dieses
Projekt. Ein Aufnahmevorschlag mit Name, Zweck, Status, Stack, Lizenz,
Release-Strategie, Risiken und Planung steht in
[`docs/ER_CONFORMANCE.md`](docs/ER_CONFORMANCE.md); die KnowledgeBase selbst
wurde nicht geändert.

Die lokale Releasekonfiguration folgt nun CalVer. Stable-Tags sind
`vYYYY.M.PATCH` und Versionsquelle für Stable-Pakete; `main` berechnet den
nächsten Stable-Kandidaten für ein eindeutiges Nightly-Pre-Release. Nur Stable
setzt GitHub `Latest`. Workflow und Dokumentation sind lokal angepasst, jedoch
wegen fehlendem Remote und fehlendem GitHub-Actions-Lauf nicht extern
verifiziert.

README, AGENTS, CHANGELOG, Architektureinstieg und Dokumentationsmetadaten sind
ergänzt. Das Logo ist in README und Windows-Executable-Icon eingebunden. Die
17 Dateien aus der Feasibility-Untersuchung sind Upstream-Testfixtures, keine
repräsentative Anwenderstichprobe. Zum damaligen Auditzeitpunkt waren
Projektlizenz und Drittanbieterrechte offen; Realdaten, Visio-Öffnungstests
und .NET-Upgrade bleiben weiterhin offen. Nightly- und Stable-Releasejobs
waren bis zur Lizenzklärung blockiert. Mangels Git-Remote wurden Commit, Push
und Nightly-Publikation nicht durchgeführt.

Lokale Verifikation: **92/92 .NET-Tests** und **4/4** Versionsberechnungstests
bestanden; actionlint akzeptiert den Workflow. Für alle vier Runtime IDs
gelang ein Cross-Publish. Das Linux-x64-ZIP ließ sich entpacken und starten;
ein libvisio-Testfixture wurde mit dem erwarteten Warn-Exit-Code 5 konvertiert,
die Quelldatei blieb byte-identisch und das VSDX-Paket war als ZIP lesbar.
Diese Ergebnisse ersetzen keine nativen ARM64-/Windows-Lauftests oder
Microsoft-Visio-Öffnungstests.

## 15. Lizenzstatus-Update (27. November 2026)

Der spätere Lizenzentscheid ist in [`LICENSE`](LICENSE) dokumentiert:
Projektcode, Projektdokumentation und Projektassets stehen unter MIT. Die
produktiven NuGet-Abhängigkeiten Serilog/Console/File sind laut
Paketmetadaten Apache-2.0. Runtime-Pakete enthalten die Lizenz- und
Drittanbieterhinweise der verwendeten .NET-Runtime sowie die Apache-2.0-Lizenz.

Die drei VSD-Fixtures stammen laut ihrer [Daten-README](tests/Vsd2Vsdx.Tests/Data/README.md)
aus der libvisio-Testsuite und stehen unter MPL-2.0; das erzeugte ODG bleibt
abgeleitetes Testmaterial. Diese Dateien werden nicht in den Anwendungs-ZIPs
mitgeliefert. LibreOffice ist extern, Aspose weder integriert noch enthalten.
Damit ist kein im aktuellen Repository dokumentierter Widerspruch zu MIT
erkennbar. Die Rechtekette der eigenen Beiträge und Assets lässt sich aus
diesem Checkout jedoch nicht beweisen und muss vom Rechteinhaber bestätigt
werden. Nightly wird nicht länger wegen einer fehlenden `LICENSE` blockiert;
die Stable-Release-Regeln wurden nicht geändert.
