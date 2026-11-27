---
title: "Qualitätskriterien für VSD-zu-VSDX"
schema_version: "1.0"
version: "0.1.0"
last_updated: "2026-11-27T19:05:37Z"
tier: 2
ai_usage: "selective"
status: "draft"
---

# Qualitätskriterien für VSD-zu-VSDX

Stand: 27. November 2026. Dies ist ein **konkreter Vorschlag zur Freigabe**,
keine Aussage, dass der vorhandene Prototyp die Kriterien bereits erfüllt.
Schwellenwerte, Referenzkorpus und die als „Soll“ gekennzeichneten
Semantikziele müssen vor einer Produktfreigabe bestätigt werden. Option C ist
die gewählte Architektur: ein LibreOffice-basierter Provider und ein
optionaler lizenzpflichtiger Provider. Die Projektlizenz ist ungeklärt; diese
Architekturentscheidung ist keine Aussage, dass das Projekt Open Source ist.

## Messverfahren und Geltungsbereich

- Ein versionierter, rechtlich geklärter Referenzkorpus enthält pro Merkmal
  mindestens einen positiven Fall und einen Grenzfall, zusätzlich mehrseitige
  und kombinierte Fälle. Referenzwerte werden **aus der VSD-Quelle** mit einem
  geeigneten unabhängigen Werkzeug ermittelt und als überprüftes Manifest
  gespeichert; die Ausgabe desselben Konverters ist kein Referenzwert.
- Für jedes Referenzobjekt werden Seite, eindeutige Referenz-ID und
  Objektzuordnung festgehalten. Bei mehreren zulässigen Entsprechungen ist die
  Zuordnung im Manifest vorzugeben; fehlende oder doppelte Zuordnungen zählen
  als Fehler. Messungen sind pro Provider und Testfall zu veröffentlichen.
- Gültigkeit: Bei jedem als erfolgreich gemeldeten Referenzfall ist die Ausgabe
  ein lesbares ZIP-Paket mit auflösbaren Beziehungen und verpflichtenden
  Bestandteilen; zusätzlich muss sie in einer unabhängigen Zielanwendung
  geöffnet werden. Visio-Version und Prüfumgebung sind vor Freigabe
  festzulegen. Bloße Dateiexistenz oder ZIP-Lesbarkeit genügt nicht.
- „Muss“ bedeutet: **100 %** der betreffenden Referenzfälle bestehen die unten
  genannten Prüfungen; ein bekannter nicht unterstützter Fall darf nicht
  stillschweigend als gleichwertig erfolgreich gelten. „Soll“ bedeutet:
  Messung für **100 %** der betreffenden Referenzfälle; bei Abweichung wird der
  konkrete Verlust pro Datei im Ergebnis ausgewiesen, und es darf keine
  Erhaltung behauptet werden. Ein Soll-Ziel ist nicht bereits dadurch erfüllt,
  dass eine Warnung erscheint. Ein fehlender Prüffall oder eine fehlende
  Referenz ist **nicht geprüft**, nicht bestanden.
- Numerische Größen beziehen sich auf dieselbe Einheit und dasselbe
  Seitenkoordinatensystem. Vergleich vor Rundung, absolute Grenzwerte
  einschließlich Grenze. Bei Farben sind RGB-Kanäle jeweils im Bereich 0–255.
  Diese Toleranzen sind Vorschläge, keine aus dem aktuellen Code abgeleiteten
  Garantien.

## Merkmale und messbare Ziele

Der *Ist*-Status beschreibt den aktuellen LibreOffice-Pfad, nicht Aspose.
„Teilweise“ bedeutet, dass Teilfunktionen implementiert bzw. punktuell getestet,
aber nicht für alle Varianten end-to-end verifiziert sind.

| Merkmal | Ziel | Messbare Erfolgsbedingung | Aktuelle Unterstützung / Grenzen |
|---|---|---|---|
| Texte | **Muss** | Für jedes referenzierte Textobjekt sind Textinhalt und Absatz-/Zeilenumbrüche nach Unicode-NFC-Normalisierung identisch; keine fehlenden oder zusätzlichen Textobjekte. | **Teilweise unterstützt:** Text und Runs werden gelesen/geschrieben; Schrift- und Formatzuordnung sowie vollständige Treue sind nicht end-to-end belegt. Dynamische Felder sind hier als sichtbarer Text gemeint. |
| Shapes und Geometrie | **Muss** | Für jedes referenzierte Shape genau eine zugeordnete Entsprechung, gleicher offener/geschlossener Zustand; Referenzpunkte und Bézier-Kontrollpunkte innerhalb **0,5 mm** nach Koordinatenumrechnung. Referenzkorpus enthält Rechteck, Linie, Polygon, kubische Kurve und degenerierten Pfad. | **Teilweise unterstützt:** ausgewählte Typen; Custom-Shapes vereinfacht, unbekannte Typen übersprungen. Erkannte elliptische Bögen werden ausdrücklich abgelehnt statt als Geraden ausgegeben. Degenerierte Unterpfade und glatte quadratische Kurven sind gezielt getestet; End-to-End-Treue bleibt offen. |
| Positionen | **Muss** | X- und Y-Position des referenzierten Objektankers auf derselben Seite jeweils Abweichung höchstens **0,5 mm**, einschließlich verschachtelter Gruppen. | **Teilweise unterstützt:** Koordinatenumrechnung und einzelne Rotationstests; nicht alle Transformationen oder End-to-End-Fälle geprüft. |
| Größen und Drehung | **Muss** | Breite und Höhe je höchstens **0,5 mm** Abweichung; Rotation höchstens **1°**, Spiegelung identisch. | **Teilweise unterstützt:** Abmessungen und Rotation werden verarbeitet; Spiegelung/Transformationen nicht umfassend nachgewiesen. |
| Farben | **Muss** für Vollton | Für referenzierte Vollton-Füllung, Linie und Schrift weicht jeder RGB-Kanal um höchstens **2** ab; Transparenz höchstens **1 Prozentpunkt**. | **Teilweise unterstützt:** ausgewählte Attribute; ein ODG-Test prüft eine Füllfarbe. Vollständiger Quell-/Zielvergleich fehlt. Verläufe, Schraffuren und Bitmap-Füllungen werden vereinfacht. |
| Linien | **Muss** für Volltonlinien | Vorhandensein und Linienstil identisch; Stärke höchstens **0,1 mm** Abweichung; Linienfarbe nach Farbkriterium. Gestrichelte und gepunktete Varianten zusätzlich als Grenzfälle erfassen. | **Teilweise unterstützt:** Linie, Farbe, Breite und einfache Muster; genaue Mustertreue nicht belegt. |
| Pfeilspitzen | **Soll** | Für Anfang und Ende eines referenzierten Connectors jeweils Vorhandensein, Seite und Pfeiltyp identisch; Größe höchstens **0,5 mm** abweichend. | **Teilweise unterstützt:** Anfang/Ende als Boolean und feste Standardpfeilform; Typ und Größe nicht allgemein erhalten. |
| Seiten | **Muss** | Seitenzahl, Reihenfolge und Namen identisch; Breite und Höhe jeder Seite jeweils höchstens **0,5 mm** Abweichung; Orientierung identisch. Testkorpus umfasst unterschiedliche Seitengrößen innerhalb einer Datei. | **Teilweise unterstützt:** Mehrseitigkeit, Name und Größe; Reader verwendet derzeit die erste gefundene Seitengröße für alle Seiten. |
| Gruppen | **Soll** | Für alle referenzierten Gruppen ist die Eltern-Kind-Hierarchie einschließlich Reihenfolge und Anzahl der Kinder identisch; ihre Positionen erfüllen das Positionskriterium. | **Teilweise unterstützt:** Gruppenmodell und Koordinatenumrechnung vorhanden; Hierarchietreue bei komplexen Transformationen nicht nachgewiesen. |
| Layer | **Soll** | Namen, Sichtbarkeit und Mitgliedschaft aller referenzierten Shapes je Seite identisch; keine zusätzlichen Layerzuordnungen. | **Nicht für originale VSD-Layer unterstützt:** Modell/Writer können Layer schreiben, der LibreOffice-Import liefert laut Dokumentation nur den Standard-Layer. |
| Connectoren | **Muss** für sichtbare Liniengeometrie; **Soll** für Semantik | Liniengeometrie erfüllt Shape-/Positionskriterien; für Semantik sind Start-/Ziel-Shape und Verbindungspunkt identisch. Nach Verschieben eines verbundenen Shapes folgt der Connector in der Zielanwendung weiterhin. | **Teilweise unterstützt:** sichtbare Linien können übertragen werden; Verbindungs-/Glue-Semantik wird im LibreOffice-Pfad nicht erhalten. |
| Shape-Daten | **Soll** | Für jedes referenzierte Shape sind Anzahl, Schlüssel, Typ und Wert sämtlicher Eigenschaften identisch; keine zusätzlichen Einträge. | **Nicht unterstützt** im vorhandenen LibreOffice-Pfad; kein entsprechender Datenexport durch den Writer nachgewiesen. |
| Metadaten | **Soll** | Titel, Betreff, Autor, Beschreibung, Erstellungs- und Änderungszeit entsprechen dem Referenzmanifest; Zeitpunkte als UTC mit höchstens **1 s** Abweichung. Nicht vorhandene Werte bleiben leer. | **Teilweise unterstützt:** Reader und Writer verarbeiten ausgewählte ODG-Metadaten; Übernahme aus VSD ist nicht nachgewiesen. |

Weitere Zeichenformatierung ist ein **Soll**: Schriftfamilie und Fett/Kursiv/
Unterstrichen identisch, Schriftgröße höchstens **0,25 pt** abweichend.
Bildübernahme ist ein **Soll**: Anzahl, Zuordnung und sichtbare Fläche stimmen;
für verlustfrei gespeicherte Bilder stimmen die dekodierten Pixel überein.
Diese Prüfungen benötigen eigene Referenzfälle.

## Nicht Teil des vorgeschlagenen Umfangs

Ausführung oder originalgetreue Migration von VBA-Makros und ActiveX sowie
Ausführung eingebetteter OLE-Objekte sind **nicht Teil dieses vorgeschlagenen
Umfangs**. Ihre Anwesenheit und ein Verlust sind, soweit erkennbar, pro Datei
auszuweisen; Vorschauabbildungen fallen unter die Bildprüfung. Erhalt von
dynamischem Feldverhalten und Master-/Stencil-Verknüpfungen ist derzeit
**nicht zugesagt**; eine spätere Erweiterung bleibt möglich.

## Quelldatei und Ergebnis

Für **jeden** Testfall, auch Fehler, Abbruch, Konflikt und alle Provider, muss
der SHA-256-Hash der Quelle vor und nach dem gesamten Lauf identisch sein; die
Quelle muss weiterhin unter ihrem ursprünglichen Namen lesbar sein. Zusätzlich
sind Ziel-, Bericht- und Logpfade auf Gleichheit beziehungsweise Alias auf
Quellen zu testen; Details und ein Regressionstestentwurf stehen in
[`REPORT.md`](REPORT.md#10-quelldateischutz--stand-und-verbleibende-nachweise). Ein Hashvergleich ist
ein Nachweis für getestete Fälle, allein aber kein Schutzmechanismus gegen
ungetestete Pfade oder fremden Plugin-Code. Der aktuelle Basisschutz vergleicht
Pfade und Dateidentitäten unter Linux und Windows; auf anderen Plattformen
werden bestehende, nicht eindeutig zuordenbare Schreibziele abgelehnt.
TOCTOU-Rennen und beliebiger Plugin-Code sind weiterhin nicht abgesichert.

Die Fehlerdiagnose und die offene Entscheidung zu Test und Parser stehen in
[`REPORT.md`](REPORT.md#8-nachbereitung-der-fehlgeschlagenen-tests).
