---
title: "Architektureinstieg"
schema_version: "1.0"
version: "0.1.0"
last_updated: "2026-11-27T23:37:28Z"
tier: 2
ai_usage: "selective"
status: "draft"
---

# Architektureinstieg

## Ziel und Qualitätsanforderungen

GUI und CLI lesen ältere Visio-`VSD`-Zeichnungen und schreiben ein `VSDX`-Paket.
Priorität haben Quelldateischutz, nachvollziehbare Verluste und unabhängige
Kompatibilitätsnachweise. Aktuell sind Visio-Öffnung und verlustfreie
Übertragung nicht nachgewiesen.

## Systemkontext und Bausteine

1. `Vsd2Vsdx.Cli` parst Einzeldatei- oder Ordnerbefehle und erzeugt Berichte.
2. `Vsd2Vsdx.Hosting` erstellt Provider und Logging; `IConversionProvider`
   abstrahiert den Konvertierungspfad.
3. Der LibreOffice-Provider startet den externen `soffice`-Prozess und
   importiert VSD nach ODG.
4. `OdgReader` liest die ODG-Struktur in ein internes Diagrammmodell;
   `VsdxWriter` schreibt daraus ein Office-Open-XML-ZIP.
5. Optionale Plugins können Provider implementieren. Sie laufen im selben
   Prozess wie das CLI und bilden keine Sandbox.
6. `Vsd2Vsdx.Gui` verwendet Avalonia als plattformübergreifenden Desktop-
   Adapter. Es nutzt dieselbe `AppHost`-Providerregistrierung, denselben
   `BatchConverter` und `ReportWriter` wie die CLI. Die Engine selbst bleibt
   unverändert. Die GUI begrenzt sich auf rekursive Ordner, Skip bei
   Zielkonflikten und einen automatisch benannten Textbericht.
7. `ThemeManager` registriert zwei Produkt-Themes mit je einer validierten
   Palette pro Modus und stellt semantische Rollen als Avalonia-Ressourcen
   bereit. Fluent liefert native Kontrollzustände; der Systemmodus nutzt die
   Betriebssystempräferenz. Die Wahl bleibt nur während der Sitzung erhalten.

LibreOffice, Betriebssystembibliotheken und optionale Plugins liegen außerhalb
des Anwendungsprozesses bzw. Distributionspakets. Es gibt keine Datenbank oder
Netzwerkdienstkomponente.

## Laufzeit und Verteilung

GitHub Actions testet auf Windows und Linux x64; Linux-CI installiert
LibreOffice für Integrationstests. Self-contained Single-File-Pakete werden
für `win-x64`, `linux-x64`, `win-arm64` und `linux-arm64` erzeugt. ARM64 ist
Cross-Publish, nicht nativ validiert. LibreOffice wird nicht gebündelt.
Zukünftige ZIPs enthalten getrennte GUI- und CLI-Programme; die Versions- und
Release-Regeln ändern sich nicht. Die GUI-Suche verwendet den bestehenden
Locator; eine manuelle Auswahl wird für die Sitzung als Pfad an den Provider
übergeben. Die Dateiexistenz belegt keine funktionierende LibreOffice-Version.

## Risiken und offene Nachweise

- Die Import-/Writer-Kette kann Visio-Semantik vereinfachen oder verlieren.
- Eine ZIP-lesbare VSDX-Ausgabe belegt nicht, dass Visio sie korrekt öffnet.
- Plugins sind ausführbarer Code ohne Prozessisolation.
- .NET 8 hat das Supportende erreicht.
- Die GUI wurde bisher nur headless und nicht auf Windows-/Linux-Desktops,
  mit Screenreader oder nativ auf ARM64 geprüft. ER-Theme- und
  Barrierefreiheitskonformität sind nicht nachgewiesen.
- Projektcode, Dokumentation und Projektassets stehen unter MIT; Testdaten
  und Drittanbieterkomponenten behalten separate Lizenzen. Die
  Rechteinhaberschaft der Beiträge kann aus dem Checkout allein nicht
  nachgewiesen werden.
- Reale Anwenderdateien, repräsentativer Referenzkorpus und unabhängige
  Microsoft-Visio-Tests fehlen.

Weitere Details und messbare Kriterien stehen in
[QUALITY_CRITERIA.md](../../QUALITY_CRITERIA.md) und
[REPORT.md](../../REPORT.md).
