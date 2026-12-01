---
title: "ER-VSD2VSDX-Converter: Übergabe"
schema_version: "1.0"
version: "0.1.0"
last_updated: "2026-12-01T16:13:02Z"
tier: 2
ai_usage: "selective"
status: "active"
---

# ER-VSD2VSDX-Converter: Übergabe

## Aktueller Stand

Das Produkt umfasst eine Avalonia-Desktopanwendung und eine CLI. Beide
verwenden denselben Konvertierungsablauf mit integriertem Microsoft-Visio- und
LibreOffice-Provider. Windows-Visio wird im Auto-Modus bevorzugt; LibreOffice
bleibt die alternative Laufzeit. Testpakete sind als Nightly-Vorabversion
veröffentlicht; ein Stable-Release ist nicht veröffentlicht.

Die Visio-Erkennung durchsucht die 32- und 64-Bit-Registryansichten und wählt
den PowerShell-Worker passend zur gefundenen Installation. Die Erkennung und
Architekturwahl sind durch plattformneutrale Tests abgedeckt; ein echter
End-to-End-Lauf mit einer 32-Bit-Visio-Installation ist noch nicht belegt.
Allgemeine Konvertierungstreue, Visio-Kompatibilität für beliebige Dateien,
repräsentativer Produktionskorpus und Produktionsreife sind nicht nachgewiesen.

Für den aktuellen Qualitäts- und Releasekontext sind
[Stable-Readiness](docs/STABLE-READINESS.md),
[Release-Regeln](RELEASE.md), [Visio-Provider-Betrieb](VISIO_PROVIDER.md) und
[Konvertierungsqualität](docs/CONVERSION_QUALITY_AND_PROVIDERS.md) maßgeblich.
Die ältere [ER-Konformitätsprüfung](docs/ER_CONFORMANCE.md) enthält
datierte Bestandsaufnahmen; frühere dortige Aussagen über fehlende GUI,
Workflow- oder Release-Nachweise sind keine aktuelle Statusquelle.

## README-Neuzuordnung

Die Root-README wurde nach dem in dieser Sitzung vorgegebenen
[ER-README-Standard](https://github.com/Eidolf/ER-MKV-Remux/blob/main/README_STANDARD.md)
als Produkteinstieg neu geordnet. Die folgende Tabelle ordnet jeden Abschnitt
des vorherigen README-Stands zu und hält die Begründung fest.

| Vorheriger Abschnitt/Inhalt | Entscheidung | Begründung und Ziel |
| --- | --- | --- |
| Titel, Logo und Kurzbeschreibung | Behalten und neu formulieren | Projektziel und Produktnutzen gehören an den Einstieg; Implementierungs-/Prototypdetails sind gekürzt. |
| Qualitätsstatus mit Quelldateischutz, Datenintegrität, Fixtures, ARM64 und .NET | Durch kurze Statuswarnung ersetzen | Wichtige nutzerrelevante Grenzen bleiben sichtbar; Nachweise und Detailrisiken liegen in [QUALITY_CRITERIA.md](QUALITY_CRITERIA.md), [REPORT.md](REPORT.md), [ER-Konformitätsprüfung](docs/ER_CONFORMANCE.md) und [Stable-Readiness](docs/STABLE-READINESS.md). |
| Nutzung, Voraussetzungen und Provider-Lizenz/Betrieb | Kürzen und aufteilen | Installations- und Erststartschritte bleiben. Provider-Voraussetzungen und Betriebsgrenzen stehen in [VISIO_PROVIDER.md](VISIO_PROVIDER.md), [Konvertierungsqualität und Provider](docs/CONVERSION_QUALITY_AND_PROVIDERS.md) und [BUILD.md](BUILD.md). |
| Grafische Oberfläche: rekursive Auswahl, Ziele, Warnungen | Kurz beibehalten | Das beschreibt den Anwenderablauf. Die GUI hat keinen Abbruch laufender Konvertierungen und keine Einstellungen für Konfliktstrategie, Berichtformat oder Workerzahl; dafür dient die CLI. Berichte und Warnungen sind teils englisch. Standard-Theme und Systemmodus sind voreingestellt; Theme- und Moduswahl (System/Hell/Dunkel) gilt nur für die Sitzung. |
| LibreOffice-Suchpfade und Installationshilfe | Auslagern/verlinken | Detaillierte Suchreihenfolge steht in [docs/CONVERSION_QUALITY_AND_PROVIDERS.md](docs/CONVERSION_QUALITY_AND_PROVIDERS.md); keine Installation oder Downloads durch die Anwendung behaupten. |
| CLI-Beispiele, Warn-Exit-Code und Ergebnisprüfung | Kurz beibehalten | Minimaler verifizierbarer Einstieg plus wichtige Warnung vor ungeprüfter Verwendung; weitere Build-/Testbefehle stehen in [BUILD.md](BUILD.md). |
| Builds und Releases, ZIP-Inhalt, Nightly-Historie und Logo-Implementierung | Durch Status und Links ersetzen | Releaseverfahren und Paketdetails stehen in [RELEASE.md](RELEASE.md), Builddetails in [BUILD.md](BUILD.md), Änderungen in [CHANGELOG.md](CHANGELOG.md); Nightly-Abnahme in [docs/NIGHTLY-TESTPLAN.md](docs/NIGHTLY-TESTPLAN.md). |
| Lizenz und Weitergabe mit Komponenten- und Rechtekettenhinweisen | Auf Lizenzkern kürzen und verlinken | Die MIT-Lizenz bleibt klar; Fremdkomponenten und Testdaten sind in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) und der [Fixture-Dokumentation](tests/Vsd2Vsdx.Tests/Data/README.md) maßgeblich dokumentiert. |

Die frühere README erwähnte außerdem, dass Themes und Hell-/Dunkelmodus nur
während der GUI-Sitzung gelten und nicht gespeichert werden. Diese
Bedienungsdetails sind kein Kernschritt der Konvertierung; die Anwendung
verfügt weiterhin über die entsprechenden Sitzungsoptionen.

## Weiterarbeit

- Einen realen End-to-End-Test mit 32-Bit-Visio auf einer unterstützten
  Windows-Installation ausführen.
- Die Testpakete mit dem [Nightly-Testplan](docs/NIGHTLY-TESTPLAN.md)
  kontrolliert prüfen; Ergebnisse gehören in die passende Test-/Übergabequelle,
  nicht in die README.
- Stable-Bereitschaft anhand der [Readiness-Kriterien](docs/STABLE-READINESS.md)
  und der [Release-Regeln](RELEASE.md) separat bewerten.
- Aktuelle Produktinformationen in der README pflegen; keine historischen
  Nachweise oder Architekturerklärungen in den Einstieg zurückkopieren.
