---
title: "UNO-Importmodell und experimenteller Visio-Prototyp"
status: "draft"
last_updated: "2026-11-29"
---

# UNO-Importmodell und experimenteller Visio-Prototyp

## Ergebnis

Es gibt einen **isolierten Skript-Prototyp**, aber noch keinen nachweislich
funktionierenden Visio-Konvertierungsprovider: Das Öffnen eines VSD blieb
in der isolierten COM-Instanz an einem Office-Ersteinrichtungsdialog hängen.
Beim Fortsetzen der Ersteinrichtung meldete Visio, die vorhandene
Visio-Professional-2024-Lizenz sei bereits auf einem anderen Gerät
installiert und benötige einen Kauf oder eine Übertragung. Weder Kauf,
Lizenzübertragung noch Kontowechsel wurden durchgeführt. Eine VSDX-Ausgabe
des Prototyps und damit ein direkter Qualitätsvergleich sind nicht vorhanden.
Die GUI, CLI und Providerregistrierung sind unverändert.

Die lokale COM-Instanz meldete Version `16,0`; die installierte ausführbare
Datei meldet Dateiversion `16.0.20625.20142`. Der Ersteinrichtungsdialog
bezeichnete das Produkt als Visio Professional 2024. Eine funktionierende
Konvertierung mit dieser Version wurde **nicht** getestet.

## A: LibreOffice vor dem ODG-Export

Am 29. November 2026 wurden die beiden in
[Verfolgung der Verbindungsverluste](CONNECTOR_PIPELINE_ANALYSIS.md)
beschriebenen Anwenderdateien mit LibreOffice Portable 26.2.4.2 über UNO
schreibgeschützt im laufenden Draw-Modell untersucht. Das Diagnosewerkzeug
ist [`inspect-libreoffice-model.py`](../scripts/inspect-libreoffice-model.py);
es verwendet ein eigenes temporäres Profil, deaktiviert Makros und arbeitet
mit Dateikopien. Alle Shapes einschließlich der Kinder von Gruppen werden
rekursiv gezählt. Der Lauf inspiziert das Modell **vor** einer Speicherung.
Die VSD-Binärinhalte wurden nicht unabhängig dekodiert.

| Messung im UNO-Modell | DB | Überwachung |
| --- | ---: | ---: |
| Seiten | 1 | 1 |
| Shapes einschließlich Gruppen | 78 | 144 |
| Gruppen | 26 | 48 |
| nichtleere Shape-Texte | 14 | 33 |
| `ConnectorShape` | 0 | 0 |
| Shapes mit `StartShape`/`EndShape` | 0 | 0 |
| `LineShape` | 11 | 11 |
| `PolyLineShape` | 3 | 8 |
| deklarierte Layer | 5 | 5 |
| Shape-Layerzuordnung | 78 × `layout` | 144 × `layout` |
| Standard-Glue-Points (`IsUserDefined=false`) | 312 | 576 |
| benutzerdefinierte Glue-Points | 0 | 0 |

Die fünf Layer heißen `layout`, `background`, `backgroundobjects`,
`controls` und `measurelines`. Alle Shapes besitzen vier Standard-Glue-Points
mit IDs 0–3. Sie sind nicht identisch mit einer nachgewiesenen Verbindung:
Es gibt im geprüften Modell kein Connector-Shape und keine der genannten
Start-/End-Shape-Properties. In den früher erzeugten ODG-`content.xml`-Dateien
stehen keine expliziten `draw:glue-point`-Elemente. Die UNO-Standardpunkte
existieren also im laufenden Modell ohne explizite Speicherung; ob dieselben
Standardpunkte beim erneuten Laden implizit erzeugt werden, wurde nicht
untersucht. Daraus darf kein Verlust individueller VSD-Glue-Points oder ein
Erhalt der Referenzverbindungen abgeleitet werden.

Die `InteropGrabBag`-Property ist bei 64 bzw. 109 Shapes verfügbar, aber
ohne Einträge. `UserDefinedAttributes` und `ParaUserDefinedAttributes`
sind bei 52 bzw. 96 Shapes vorhanden und jeweils leer. Unter den
Shape-Property-Namen fand sich kein Name mit `master` oder `property`.
Das schließt unbekannte kodierte Informationen in anderen Properties nicht
aus; Visio-Master-Property-Definitionen wurden im Modell nicht identifiziert.
Die konkreten 25 bzw. 22 `Connect`-Zeilen, die originalen Layernamen und
Master-Property-Definitionen sind in den vorhandenen manuell gespeicherten
Visio-Referenzen nachgewiesen, aber die VSD wurde nicht unabhängig dekodiert.
Für diese beiden Fälle sind die entsprechenden Beziehungen und Layernamen
bereits im von UNO untersuchten Importmodell nicht als solche verfügbar;
der ODG-Export ist dafür nicht die erste beobachtbare Verlustgrenze.
Andere LibreOffice-Versionen oder Dateien sind damit nicht beurteilt.

Die UNO-Modellzahlen und die ODG-/Reader-Zahlen sind nicht immer direkt
vergleichbar: Überwachung hat 35 Text-Shapes im Modell, davon zwei leer;
der frühere Reader behielt 33 nichtleere Texte und meldete insgesamt
142 statt 144 Shapes. Ein objektweiser oder visueller Vergleich wurde nicht
durchgeführt.

### Wiederholung

```powershell
$lo = 'C:\Pfad\zu\LibreOffice\program'
& "$lo\python.exe" .\scripts\inspect-libreoffice-model.py `
  "$lo\soffice.exe" C:\Test\datei.vsd
```

Benötigt wird die zur LibreOffice-Installation passende Python-/UNO-Laufzeit.
Das Werkzeug startet eine eigene headless-Instanz mit temporärem Profil
und lokalem UNO-Socket; es ist ein Diagnosewerkzeug, kein sicher isolierter
Verarbeitungsdienst. Bei Startfehler oder abnormalem LibreOffice-Abbruch
kann eine manuelle Prüfung auf übrig gebliebene Prozesse/Profile nötig sein.
Ergebnisse können Dateinamen enthalten und sind vor Weitergabe zu prüfen.

## B: Visio-Prototyp

[`visio-prototype.ps1`](../scripts/visio-prototype.ps1) startet den
[`visio-prototype-worker.ps1`](../scripts/visio-prototype-worker.ps1)
als separaten STA-PowerShell-Prozess. Dieser erzeugt eine
`Visio.InvisibleApp`-Instanz, ermittelt ihre Windows-Prozess-ID über das
Fensterhandle, liest die Version und öffnet eine temporäre VSD-Kopie per
`OpenEx` schreibgeschützt, verborgen und mit deaktivierten Makros. `SaveAs`
soll VSDX erzeugen; anschließend werden Dokument und Instanz geschlossen.

Der aufrufende Prozess begrenzt die Laufzeit, prüft die Prozessidentität
anhand PID, Visio-Hauptfensterklasse und Startzeit sowie gegen vorher bestehende Visio-Prozesse und
beendet bei Bedarf nur die identifizierte eigene Instanz. Hängt die
COM-Aktivierung **vor** Identifizierung, kann der Prototyp einen möglichen
Visio-Restprozess nicht sicher zuordnen oder beenden und meldet das.
Zeitüberschreitungen und erzwungene Beendigung sind Fehler, keine Erfolge.
Vorhandene Zielpfade werden nie überschrieben. Nach einem erfolgreichen
Worker-Lauf prüft der Prototyp lesbare ZIP-Einträge und vier benötigte
XML-Parts, vergleicht den Quellhash und veröffentlicht eine temporäre
Zieldatei per Move. Diese Teilprüfung ist **keine** vollständige OPC-/
VSDX-Validierung und kein Visio-Öffnungstest.

```powershell
.\scripts\visio-prototype.ps1 `
  -Source C:\Test\datei.vsd -Target C:\Test\datei.vsdx `
  -TimeoutSeconds 120
```

Nur Windows PowerShell 5.1 auf Windows mit lokal installiertem, lizenziertem
Desktop-Visio; kein GUI-Anschluss und keine Batchintegration. Der Versuch
muss in einer kontrollierten interaktiven Benutzersitzung stattfinden, nicht
als unbeaufsichtigter Serverdienst. Während eines Testlaufs dürfen keine
anderen Visio-Automatisierungen oder neuen Visio-Instanzen gestartet werden;
die Prozesszuordnung ist keine vollständige Isolation gegen parallele Starts.
Visio, Office-Ersteinrichtung und
Lizenzierung müssen vom berechtigten Administrator selbst abgeschlossen sein.
Nur vertrauenswürdige Testdateien verwenden: Makros werden beim Öffnen
deaktiviert, dies ist jedoch keine Sandbox gegen andere aktive Inhalte,
Add-ins oder Sicherheitsprobleme. Ein Makroerhalt ist nicht zugesichert.
Temporärkopien können vertrauliche Daten enthalten; Profil und Temp-Verzeichnis
müssen entsprechend geschützt sein. Es gibt keinen allgemeinen TOCTOU-Schutz.

### Tatsächliche Prüfungen und offene Akzeptanzkriterien

- COM-Aktivierung und Versionsabfrage funktionierten. Beim Aufruf von
  `OpenEx` mit `DB_Ablauf.vsd` blockierte der Office-Ersteinrichtungsdialog;
  dasselbe geschah mit der libvisio-Fixture
  `Visio11PlanWithDimensions.vsd`. Zeiten: 30/75 Sekunden für die reale
  Datei, 60 Sekunden für die Fixture; ein früherer Versuch dauerte
  90 Sekunden. Die eigene Visio-Instanz wurde jeweils nach Timeout beendet,
  der bereits laufende Visio-Prozess blieb unangetastet.
- Ein weiterer Aktivierungsversuch scheiterte vor der sicheren PID-Zuordnung
  am Fensterklassencheck; die erzeugte Instanz blieb zunächst als Restprozess
  bestehen. Der Zeitstempel und die Automation-Startargumente erlaubten die
  manuelle Zuordnung. In deren Ersteinrichtungsdialog wurde „Erste Schritte“
  gewählt; der folgende Lizenzdialog meldete die Belegung der Lizenz auf
  einem anderen Gerät. Nur dieser eindeutig zugeordnete Prozess wurde danach
  manuell beendet; der bereits laufende Visio-Prozess blieb bestehen. Die
  automatische Bereinigung vor PID-Zuordnung ist somit **nicht gewährleistet**.
- Bestehendes Ziel und falsche Zielendung wurden abgelehnt; der
  SHA-256-Hash der realen Quelle war danach unverändert. Die verwendeten
  temporären Verzeichnisse wurden in den beobachteten Timeoutläufen entfernt.
- Dieselben ZIP-/XML-Teilprüfungen akzeptierten die bereits vorhandene
  manuelle Visio-Referenz `DB_Ablauf.vsdx`; dies prüft nicht den
  erfolgreichen Prototyplauf oder die vollständige Paketkonformität.
- Öffnen, erfolgreiches Speichern, Paketprüfung, normale Prozessbeendigung
  und Bereinigung nach Erfolg sind **nicht bestanden bzw. nicht geprüft**.
  Es gibt keinen Visio-Provider-Ergebnisvergleich; den Test nach Abschluss
  Bereitstellung einer gültigen lokalen Lizenz mit beiden realen Dateien wiederholen und die
  Akzeptanzkriterien einzeln protokollieren.

## Qualitätsvergleich und Wirtschaftlichkeit

Die folgende Tabelle vergleicht **bestehende manuelle Visio-Referenzen**
mit zuvor vorliegenden LibreOffice-Projektdateien, nicht die Ausgabe dieses
Prototyps. Methode und Einschränkungen stehen in der
[Windows- und Visio-Qualitätsanalyse](WINDOWS_VISIO_QUALITY_ANALYSIS.md).
`Connect` zählt Endpunktbeziehungen, nicht vollständige Connectoren.

| Merkmal | DB: Visio / LibreOffice | Überwachung: Visio / LibreOffice |
| --- | --- | --- |
| Seiten | 1 / 1 | 1 / 1 |
| Shapes einschließlich Gruppen | 26 / 78 | 48 / 142 |
| nichtleere Texte | 14 / 14 | 33 / 33 |
| `Connect`-Einträge | 25 / 0 | 22 / 0 |
| Layer | 2 / 1 | 4 / 1 |
| Shapes mit Master-Property-Definitionen | 12 / 0 | 32 / 0 |

Die unterschiedlichen Shapezahlen ergeben keine 1:1-Zuordnung.
Bei DB stimmen die 14 Textinhalte nach Entfernen eines abschließenden
Referenz-Zeilenumbruchs überein; bei Überwachung stimmen 27 von 33 so,
alle 33 erst nach zusätzlicher Whitespace-Normalisierung. Visuelle
Gleichheit, Verschiebeverhalten, Shape-Datenwerte und vollständiger Erhalt
aus der ursprünglichen VSD sind nicht belegt.

Technisch ist eine zentrale Desktop-Visio-Migration plausibel und für die
untersuchten Referenzen qualitativ aussichtsreich: Die manuell gespeicherten
Visio-Dateien enthalten Beziehungen, Layer und Master-Property-Definitionen,
die die untersuchten LibreOffice-Ergebnisse nicht enthalten. Ob der
Prototyp diese Daten gleichermaßen erhält, ist offen. Wirtschaftlich kann
eine zentrale Lizenz gegenüber vielen manuellen Nacharbeiten sinnvoll sein;
ohne konkrete Lizenzbedingungen, Korpusgröße, Zeitmessungen, Fehlerraten
und Kosten ist keine belastbare Wirtschaftlichkeitsrechnung möglich.
Endanwender benötigen für die zentrale Konvertierung kein installiertes
Visio; ihre Möglichkeit, Ergebnisse zu öffnen oder zu bearbeiten, wurde
hier nicht untersucht.

## Schnittstellenquellen

- [Visio InvisibleApp](https://learn.microsoft.com/en-us/office/vba/api/visio.invisibleapp),
  [OpenEx und Flags](https://learn.microsoft.com/en-us/office/vba/api/visio.documents.openex),
  [SaveAs](https://learn.microsoft.com/en-us/office/vba/api/visio.document.saveas),
  [WindowHandle32](https://learn.microsoft.com/en-us/office/vba/api/visio.application.windowhandle32).
- [Visio ProcessID ist keine Windows-PID](https://learn.microsoft.com/en-us/office/vba/api/visio.application.processid).
- [Office-Automatisierung und unbeaufsichtigter Betrieb](https://learn.microsoft.com/en-us/office/client-developer/integration/considerations-unattended-automation-office-microsoft-365-for-unattended-rpa).
- [UNO ConnectorShape](https://api.libreoffice.org/docs/idl/ref/servicecom_1_1sun_1_1star_1_1drawing_1_1ConnectorShape.html),
  [GluePoint2](https://api.libreoffice.org/docs/idl/ref/structcom_1_1sun_1_1star_1_1drawing_1_1GluePoint2.html),
  [MacroExecMode](https://api.libreoffice.org/docs/idl/ref/namespacecom_1_1sun_1_1star_1_1document_1_1MacroExecMode.html).
