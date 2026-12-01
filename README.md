---
title: "ER-VSD2VSDX-Converter"
schema_version: "1.0"
version: "0.1.0"
last_updated: "2026-12-01T16:13:02Z"
tier: 2
ai_usage: "selective"
status: "active"
---

# ER-VSD2VSDX-Converter

![VSD2VSDX project logo](assets/vsd2vsdx-logo.png)

ER-VSD2VSDX-Converter konvertiert ältere Visio-`VSD`-Zeichnungen nach `VSDX`.
GUI und CLI verarbeiten einzelne Dateien oder Ordner. Unter Windows bevorzugt
der Auto-Modus lokal installiertes Visio; LibreOffice ist der alternative
Provider.

## Funktionen

- GUI und CLI für Datei- und rekursive Ordnerkonvertierungen.
- Auto-Auswahl oder explizite Wahl des Visio- beziehungsweise LibreOffice-
  Providers.
- Einzelergebnisse und Berichte; vorhandene Ziele werden in GUI-Ordnerläufen
  übersprungen.
- Quelldateischutz und explizite Warnungen; vollständiger Schutz vor allen
  Dateisystem-Rennen ist nicht nachgewiesen.

## Voraussetzungen

- Windows oder Linux; Visio benötigt Windows, eine aktivierte lokale
  Desktopinstallation und PowerShell 5.1. Die Erkennung umfasst 32-/64-Bit-
  Registrierungen und startet den passenden Worker; ein echter 32-Bit-Lauf
  ist noch nicht bestätigt.
- Alternativ LibreOffice mit VSD-Import. Es wird nicht mitgeliefert oder
  installiert; Linux benötigt passende Systembibliotheken.
- Pakete sind self-contained. ARM64 wird cross-published, aber nicht nativ
  validiert.

## Installation

Das passende ZIP von [GitHub Releases](https://github.com/Eidolf/ER-VSD2VSDX-Converter/releases)
herunterladen und entpacken. Verfügbar sind Nightly-Testpakete, keine Stable-
Releases; Quelländerungen erscheinen erst mit einem neuen Paket. Für lokale
Builds siehe [BUILD.md](BUILD.md).

## Nutzung

GUI: `vsd2vsdx-gui.exe` (Windows) oder `vsd2vsdx-gui` (Linux) starten,
Quelle und Ziel wählen und konvertieren. Quellordner werden rekursiv
verarbeitet; vorhandene Zieldateien werden übersprungen.

CLI:

```sh
vsd2vsdx --help
vsd2vsdx convert drawing.vsd --output converted
```

Ausgabe und Bericht vor der Verwendung prüfen. Exit-Code `5` bedeutet
Konvertierung mit Warnungen, nicht Visio-Kompatibilität.

## Projektstatus

Es gibt Nightly-Testpakete, aber kein Stable-Release. Das Projekt ist eine
kontrollierte Testversion, keine Produktionsfreigabe. Konvertierungstreue und
allgemeine Visio-Kompatibilität sind nicht zugesichert. Plugins laufen ohne
Sandbox im Anwendungsprozess; nur vertrauenswürdige Plugins verwenden.

## Weiterführende Dokumentation

- [Changelog](CHANGELOG.md)
- [Release-Regeln](RELEASE.md)
- [Stable-Readiness](docs/STABLE-READINESS.md)
- [Übergabe und README-Neuzuordnung](HANDOFF.md)
- [Nightly-Testplan](docs/NIGHTLY-TESTPLAN.md)
- [arc42-Architektur](docs/arc42/ARCHITECTURE.md)
- [Provider-Details und Erkennungsverhalten](docs/CONVERSION_QUALITY_AND_PROVIDERS.md)
- [Visio-Provider und Betriebsgrenzen](VISIO_PROVIDER.md)
- [Build und lokale Tests](BUILD.md)

## Lizenz

Projektcode, Projektdokumentation und Projektassets stehen unter MIT
([LICENSE](LICENSE)). Testdaten und Drittanbieterkomponenten behalten ihre
eigenen Lizenzen; siehe [Third-party notices](THIRD-PARTY-NOTICES.md) und die
[Testdatenhinweise](tests/Vsd2Vsdx.Tests/Data/README.md).
