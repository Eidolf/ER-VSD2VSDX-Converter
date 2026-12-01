# Microsoft Visio Provider

## Zweck und Architektur

Der `visio`-Provider ist fuer zentrale Migrationen auf einem Windows-Rechner
mit lokal installierter Microsoft-Visio-Desktopanwendung vorgesehen. Er
verwendet das bestehende `IConversionProvider`-Modell und ersetzt den
LibreOffice-ODG-Zwischenschritt:

```text
VSD -> eigene Visio.InvisibleApp-COM-Instanz -> SaveAs(VSDX) -> Visio-Reopen- und Paketpruefung
```

`AppHost` registriert beide integrierten Provider. Die Auswahl ohne
`--provider` verwendet die hoechste verfuegbare Prioritaet: Visio `20`,
LibreOffice `10`. Ist Visio nicht installiert, nicht COM-registriert oder
fehlt Windows PowerShell 5.1, bleibt LibreOffice die automatische Auswahl.
Ein Konvertierungsfehler in Visio loest keinen stillen erneuten Versuch mit
LibreOffice aus; der Fehler wird fuer die Datei gemeldet.

Die Erkennung liest die 64- und 32-Bit-Registryansicht und versucht zuerst
die zur Anwendung passende Ansicht. Der Worker startet die PowerShell-
Installation derselben Architektur wie die gefundene Visio-Registrierung.
Damit wird auch 32-Bit-Visio erkannt; ein realer 32-Bit-COM-End-to-End-Lauf
ist gesondert auf einer passenden Windows-Installation zu pruefen.

Jede Visio-Konvertierung laeuft in einem separaten STA-PowerShell-Prozess.
Das Worker-Skript ist in der Provider-Assembly eingebettet. Der Provider
serialisiert seine Aufrufe, damit parallele Batch-Worker keine konkurrierenden
Visio-Automatisierungen starten. Er ermittelt die Windows-PID ueber das von
der neuen `InvisibleApp` gelieferte Fensterhandle, vergleicht Prozessname,
Startzeit und vorbestehende Visio-Prozesse und beendet ausschliesslich die
verifizierte eigene Instanz. Bei Timeout wird der Worker zuerst kooperativ
zum Abbruch aufgefordert; reagiert er nicht innerhalb der begrenzten Frist,
wird er beendet und anschliessend nur die verifizierte eigene Visio-Instanz
bereinigt.

Die Quelle wird in ein privates temporaeres Verzeichnis kopiert und niemals
an Visio zum Speichern uebergeben. Der Worker oeffnet diese Kopie mit
Schreibschutz und deaktivierten Makros, speichert nach VSDX und oeffnet die
Ausgabe erneut in Visio. Vor der atomaren Veroeffentlichung wird das Paket
gelesen, seine XML-Parts werden geparst und der SHA-256-Hash der Quelle
ueberprueft. Erfolgsmeldungen enthalten Provider, Visio-Version, Laufzeit,
Paketzaehler und erkannte Schriftfamilien. Erfolgreiche Konvertierungen
bleiben vorsichtshalber `SucceededWithWarnings`, da ein erfolgreicher
Visio-Reopen keine vollstaendige inhaltliche Treue beweist.

## Voraussetzungen und Lizenz

- Windows mit registrierter `Visio.InvisibleApp`-COM-Klasse und vorhandenem
  `VISIO.EXE`.
- Installierte und aktivierte Microsoft-Visio-Desktopanwendung mit gueltiger
  Lizenz fuer das verwendete Konto und den konkreten Rechner.
- Windows PowerShell 5.1. Visio wird nicht mit dem Projekt verteilt.
- Fuer die Betriebspruefung: `vsd2vsdx providers`. Die Ausgabe nennt
  Installationsversion, EXE-Pfad und Verfuegbarkeitsstatus. Die Registrierung
  prueft nicht, ob ein Lizenzdialog, Erststart oder Richtlinienprompt das
  spaetere Oeffnen blockiert; das wird erst beim echten COM-Lauf sichtbar.

Die MIT-Lizenz dieses Projekts lizenziert weder Microsoft Visio noch
Microsoft-Office-Komponenten. Der Administrator muss Visio-Lizenzumfang,
Nutzungsrechte, Aktivierung und den Einsatz auf dem Migrationsrechner selbst
gemaess den Microsoft-Lizenzbedingungen sicherstellen. Es werden keine
Anmeldedaten gespeichert oder Lizenzpruefungen umgangen.

## Administratives Migrationsszenario

1. Visio auf einem dedizierten, administrativ betreuten Windows-Desktop
   installieren und in der vorgesehenen Benutzer- bzw. Migrationssitzung
   aktivieren.
2. `vsd2vsdx providers` ausfuehren. Bei verfuegbarem Visio wird es im
   Auto-Modus vor LibreOffice gelistet.
3. Zunaechst mit einer Kopie eines freigegebenen VSD-Korpus und einem
   beschreibbaren Zielverzeichnis eine kleine Batch-Konvertierung ausfuehren.
   Fuer einen expliziten Test: `vsd2vsdx convert drawing.vsd --provider visio`.
4. Bericht und Logs auf Fehler, Warnungen und Laufzeiten pruefen. Die
   Quelldateien gegen Aenderungen schuetzen und Ausgabequalitaet in Visio
   anhand der fachlichen Referenzen abnehmen.
5. Erst nach dokumentierter Pilotabnahme Durchsatz und Batchgroesse erhoehen.
   LibreOffice bleibt als automatischer Ersatz verfuegbar, wenn Visio bei der
   Provider-Erkennung nicht verfuegbar ist.

Der Provider ist fuer eine kontrollierte interaktive Administrator-Sitzung
bestimmt, nicht fuer Endanwender ohne Visio. Microsoft unterstuetzt Office-
COM-Automatisierung nicht als unbeaufsichtigte Server-/Dienstarchitektur.
Dieser Provider stellt daher keine Serverisolation, Sicherheitsgrenze oder
Verfuegbarkeitsgarantie fuer einen Windows-Dienst bereit.

## Validierung und Qualitaetsvergleich

Der Worker validiert, dass Visio die erzeugte VSDX erneut oeffnet und
mindestens eine Seite findet. Die zusaetzliche Paketpruefung zaehlt Seiten,
Shapes, `Connect`-Endpunktdatensaetze, Layerzeilen, Master-Property-Zeilen,
nichtleere Textobjekte und deklarierte Fonts. `Connect`-Zeilen sind
Verbindungsendpunkte, nicht notwendigerweise eine Zahl vollstaendiger
Connectoren. Paketzaehler allein belegen weder Objektzuordnung noch visuelle
Gleichheit oder die Funktion beim Verschieben verbundener Shapes.

Fuer die am 29. November 2026 bereitgestellten Referenzen dokumentiert
[Windows- und Visio-Qualitaetsanalyse](docs/WINDOWS_VISIO_QUALITY_ANALYSIS.md)
folgenden Strukturvergleich zwischen manuell gespeicherten Visio-Referenzen
und frueheren LibreOffice-Projekt-VSDX-Dateien:

| Merkmal | DB: Visio-Referenz | DB: LibreOffice | Ueberwachung: Visio-Referenz | Ueberwachung: LibreOffice |
|---|---:|---:|---:|---:|
| Seiten | 1 | 1 | 1 | 1 |
| Shape-Elemente einschliesslich Gruppen | 26 | 78 | 48 | 142 |
| Nichtleere Text-Elemente | 14 | 14 | 33 | 33 |
| `Connect`-Endpunktdatensaetze | 25 | 0 | 22 | 0 |
| Layerzeilen | 2 | 1 | 4 | 1 |
| Shapes mit referenziertem Master, dessen XML Property-Zeilen enthaelt | 12 | 0 | 32 | 0 |

Die Referenzpakete enthalten DB-Layer `Flowchart` und `Connector`; die
Ueberwachungsdatei hat vier Layer, darunter `Irrigation System` und
`Flow Segment`. Die Projektpakete enthalten jeweils nur `layout`. Die
Referenzen enthalten fuer die DB zwei Master mit je sieben Property-Zeilen
und fuer Ueberwachung sechs Master mit je drei oder vier Property-Zeilen;
die frueheren Projektpakete enthalten keine Master-Parts. Das sind
Referenz-vs.-LibreOffice-Paketbefunde und kein Beweis, dass diese Eigenschaften
aus jedem VSD-Original stammen oder dass der neue Provider sie vollstaendig
erhaelt.

Der reale End-to-End-Lauf wurde mit Microsoft Visio 16.0 auf allen zwei
bereitgestellten VSD-Dateien und den drei Repository-Fixtures ausgefuehrt.
Alle fuenf Quellen wurden geoeffnet, als VSDX gespeichert, durch Visio erneut
geoeffnet und vom Paket-Inspector validiert. Der Quellhash blieb unveraendert;
nach jedem Lauf blieb keine zusaetzliche Visio-Instanz zurueck.

| Eingabe | VSDX gueltig / Visio-Reopen | Seiten | Shapes | `Connect`-Datensaetze | Layer | Master-Property-Zeilen | Nichtleere Texte | Fonts | Dauer |
|---|---|---:|---:|---:|---:|---:|---:|---|---:|
| `Ablaufdiagramm Überwachung.vsd` | Ja / Ja | 1 | 48 | 22 | 4 | 19 | 33 | Arial | 10,2 s |
| `DB_Ablauf.vsd` | Ja / Ja | 1 | 26 | 25 | 2 | 14 | 14 | Calibri | 10,6 s |
| `bitmaps2.vsd` | Ja / Ja | 1 | 3 | 0 | 1 | 0 | 0 | Arial, Calibri | 8,6 s |
| `tdf76829-datetime-format.vsd` | Ja / Ja | 2 | 129 | 0 | 1 | 12 | 20 | Arial | 10,5 s |
| `Visio11PlanWithDimensions.vsd` | Ja / Ja | 1 | 44 | 0 | 5 | 133 | 1 | Arial, Liberation Sans, Times New Roman | 10,7 s |

Der Vergleich derselben Messgroessen fuer die beiden bereitgestellten
manuellen Referenzen und die frueheren LibreOffice-Ausgaben:

| Datei / Weg | Seiten | Shapes | `Connect`-Datensaetze | Layer | Master-Property-Zeilen | Nichtleere Texte | Fontangaben im Paket |
|---|---:|---:|---:|---:|---:|---:|---|
| DB: manuelle Visio-Referenz | 1 | 26 | 25 | 2 | 14 | 14 | Calibri |
| DB: Visio-Provider | 1 | 26 | 25 | 2 | 14 | 14 | Calibri |
| DB: fruehere LibreOffice-Ausgabe | 1 | 78 | 0 | 1 | 0 | 14 | Calibri |
| Überwachung: manuelle Visio-Referenz | 1 | 48 | 22 | 4 | 19 | 33 | Arial |
| Überwachung: Visio-Provider | 1 | 48 | 22 | 4 | 19 | 33 | Arial |
| Überwachung: frühere LibreOffice-Ausgabe | 1 | 142 | 0 | 1 | 0 | 33 | Arial |

Die Strukturzaehler und Fontnamen der beiden neuen Visio-Ausgaben entsprechen
damit den jeweiligen manuellen Referenzpaketen. Die frueheren
LibreOffice-Ausgaben behalten hier dieselbe Anzahl nichtleerer Textobjekte,
haben aber mehr Shape-Elemente einschliesslich Gruppen, keine
`Connect`-Datensaetze, nur einen `layout`-Layer und keine Master-Parts mit
Property-Zeilen. Die LibreOffice-Pakete enthalten fuer DB direkte
Calibri-Angaben (6 pt) und fuer Ueberwachung Arial-Angaben (7, 8, 9 und
10 pt); der aktuelle Visio-Inspector weist Fontfamilien aus, nicht die
Zeichenformatierung. Die neue Messung belegt gleiche Paketzaehler, nicht
identische Textinhalte, Datenwerte, Layer-Mitgliedschaften, Connector-Glue,
Geometrie oder visuelle Ausgabe. `Connect` zaehlt Endpunktdatensaetze und
nicht vollstaendige Connectoren.

Der Visio-Weg ist fuer einen kontrollierten administrativen Pilotlauf
einsatzfaehig. Eine Freigabe fuer zentrale Massenmigrationen ist noch nicht
belegt: ein repraesentativer Produktionskorpus, objektbezogene
Inhalts-/Glue-Pruefung, Durchsatz- und Wiederanlaufmessung sowie Lizenz- und
Betriebsabnahme bleiben erforderlich.

## Fehlerbehandlung und bekannte Grenzen

- Fehlende, unlesbare oder ungueltige VSD-Datei wird vor dem Start erkannt
  bzw. als Visio-Oeffnungsfehler klassifiziert.
- Zugriffsfehler, COM-Fehler, Timeout und Abbruch liefern einen fehlgeschlagenen
  Ergebnisstatus mit Ursache; eine unvollstaendige Zieldatei wird nicht
  veroeffentlicht.
- Vorhandene Visio-Prozesse werden anhand Prozess-PID und Startzeit
  ausgeschlossen und nicht beendet. Die Provider-Instanz wird nach normalem
  Lauf geschlossen; bei Timeout wird kooperatives Schliessen versucht und
  nur ein nachgewiesener eigener Prozess zwangsweise beendet. Kann die
  Prozessidentitaet nicht verifiziert werden, beendet der Provider keine
  fremde Instanz.
- Zeitlimits koennen nicht alle Visio-Dialoge oder Office-Ersteinrichtung
  aufloesen. COM-Erkennung allein beweist weder Lizenzaktivierung noch
  erfolgreiche Oeffnung.
- Visio kann beim Speichern legacy-spezifische Inhalte normalisieren oder
  entfernen. Makros werden beim Oeffnen deaktiviert; Makroausfuehrung und
  Makroerhalt sind nicht zugesichert. Eingebettete OLE-/Add-in-Inhalte,
  dynamische Felder und kundenspezifische Shapes benoetigen eigene
  Referenztests.
- Endanwender benoetigen fuer die Konvertierung kein Visio, wenn sie den
  LibreOffice-Provider verwenden. Fuer das Oeffnen/Bearbeiten der resultierenden
  VSDX benoetigen sie weiterhin eine kompatible Zielanwendung.

## Stable-Release-Checkliste

- Den kompletten rechtmaessig nutzbaren Referenzkorpus im Ziel-Visio-Build
  erfolgreich end-to-end konvertieren und jede Datei in Visio erneut oeffnen.
- Connector-Glue durch Verschieben referenzierter Shapes pruefen; Seiten,
  Shape-/Master-Properties, Layer-Mitgliedschaften, Text und Fonts pro Datei
  gegen die manuelle Referenz auswerten.
- Timeout, COM-Fehler, Quellschutz, Prozessbereinigung und automatische
  Provider-Auswahl auf der tatsaechlichen Administrator-Installation testen.
- Lizenz- und Rechtekette, den fuer einen Produktrelease unterstuetzten
  .NET-LTS-Stand, Windows-Desktop-/Benutzersitzungsbetrieb und
  Batch-Durchsatz bestaetigen.

Einzelne erfolgreiche Konvertierungen oder die ZIP/XML-Pruefung reichen nicht
als Stable-Freigabe. Die spezifischen Testresultate, Versionen und noch offenen
Abweichungen gehoeren in die obige Tabelle und in den Release-Nachweis.
