---
title: "ER-VSD2VSDX-Converter"
schema_version: "1.0"
version: "0.1.0"
last_updated: "2026-11-27T19:05:37Z"
tier: 2
ai_usage: "selective"
status: "draft"
---

# ER-VSD2VSDX-Converter

![VSD2VSDX project logo](assets/vsd2vsdx-logo.png)

CLI-Prototyp zur Konvertierung älterer Visio-`VSD`-Zeichnungen nach `VSDX`.
Die erste Testveröffentlichung soll reale Dateien, Qualitätsverluste und
Kompatibilitätsprobleme erfassen. Sie ist **keine Produktionsfreigabe**.

## Qualitätsstatus

- Quelldateischutz ist für die getesteten CLI-/Batchfälle ergänzt; ein
  allgemeiner TOCTOU-Schutz ist nicht nachgewiesen.
- Der aktuelle LibreOffice-Pfad meldet die Konvertierung mit Warnungen; die
  Datenintegrität, verlustfreie Übertragung und Öffnung in Microsoft Visio sind
  **nicht nachgewiesen**.
- Testdateien stammen aus der libvisio-Regressionstestsuite. Ein repräsentativer
  Korpus rechtmäßig nutzbarer Anwenderdateien fehlt.
- ARM64-Pakete werden cross-published, aber nicht nativ getestet.
- .NET 8 hat das Supportende erreicht. Vor einem dauerhaft unterstützten
  Produktrelease ist ein Upgrade nötig.

Siehe [Qualitätskriterien](QUALITY_CRITERIA.md), [Projektbericht](REPORT.md)
und [ER-Konformitätsprüfung](docs/ER_CONFORMANCE.md) für Einzelheiten und
offene Risiken.

## Nutzung

Für den Betrieb wird LibreOffice mit Visio-Import benötigt. Die Pakete sind
self-contained und benötigen keine installierte .NET-Runtime; LibreOffice und
die erforderlichen Linux-Systembibliotheken werden **nicht** mitgeliefert.

```sh
vsd2vsdx --help
vsd2vsdx convert drawing.vsd --output converted
```

Eine Konvertierung kann erfolgreich mit Warnungen enden und Exit-Code `5`
liefern. Dieser Status ist kein Nachweis für Visio-Kompatibilität. Prüfe die
Ausgabe und den Bericht vor jeder Verwendung.

## Builds und Releases

- [Build-Anleitung](BUILD.md): Tests, Plattformen und Paketvoraussetzungen.
- [Release-Anleitung](RELEASE.md): CalVer-Tags, Nightly- und Stable-Regeln.
- GitHub Actions erzeugt ZIPs mit genau einer ausführbaren Datei pro
  Runtime-ID.
- Das Logo ist in diesem README sichtbar und als Icon in die Windows-CLI-
  ausführbare Datei eingebettet. Linux-CLI-Pakete haben kein grafisches Fenster.
- Zum Prüfzeitpunkt (27.11.2026) sind weder ein Remote noch ein erfolgreicher
  GitHub-Actions-Lauf oder ein Release nachgewiesen.

## Lizenz und Weitergabe

Im Repository ist keine Projektlizenz hinterlegt. Rechte an Projektcode,
Abhängigkeiten und Testdaten sind nicht vollständig geprüft. Vor der Klärung
keine Open-Source-Lizenz oder allgemeine Weitergabefreigabe annehmen. Der
Workflow blockiert GitHub-Releases, solange keine Projektlizenzdatei vorliegt;
das ersetzt keine Rechteprüfung.
