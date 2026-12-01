---
title: "ER-VSD2VSDX-Converter"
schema_version: "1.0"
version: "0.1.0"
last_updated: "2026-11-27T23:37:28Z"
tier: 2
ai_usage: "selective"
status: "draft"
---

# ER-VSD2VSDX-Converter

![VSD2VSDX project logo](assets/vsd2vsdx-logo.png)

Desktop- und CLI-Prototyp zur Konvertierung älterer Visio-`VSD`-Zeichnungen nach `VSDX`.
Der Auto-Modus bevorzugt auf Windows einen lokal installierten Visio-Provider
und verwendet andernfalls LibreOffice. Der Visio-Weg ist fuer zentrale
Migrationen vorgesehen; Endanwender ohne Visio koennen LibreOffice verwenden.
Das Projekt ist **keine Produktionsfreigabe**.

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

Für den Betrieb wird entweder Microsoft Visio Desktop auf Windows oder
LibreOffice mit Visio-Import benötigt. Die Pakete sind self-contained und
benötigen keine installierte .NET-Runtime; Visio, LibreOffice und die
erforderlichen Linux-Systembibliotheken werden **nicht** mitgeliefert.

Der Microsoft-Visio-Provider benötigt eine aktivierte lokale Desktoplizenz
und Windows PowerShell 5.1. Er ist fuer kontrollierte
Administrator-Migrationen gedacht, nicht fuer unbeaufsichtigte Serverdienste.
Einzelheiten zu Prioritaet, Betrieb, bekannten Grenzen und Testresultaten
stehen in [VISIO_PROVIDER.md](VISIO_PROVIDER.md).

### Grafische Oberfläche

ZIP entpacken und `vsd2vsdx-gui.exe` (Windows) bzw. `vsd2vsdx-gui`
(Linux-Desktop) starten. Quelle und Zielordner auswählen, Anbieter prüfen und
die Konvertierung starten. Ein Quellordner wird rekursiv durchsucht;
vorhandene Zieldateien werden übersprungen. Warnungen und Fehler erscheinen
pro Datei; ein neuer Textbericht im Zielordner kann über „Bericht öffnen“
direkt in der Anwendung gelesen werden.

Unter „Darstellung“ können das Produkt-Theme und System-, Hell- oder
Dunkelmodus während der Sitzung gewechselt werden. Der Default ist
„Standard“ mit Systemmodus. Die Auswahl wird nicht gespeichert.

LibreOffice wird beim Start und über „Automatisch suchen“ gesucht:
Umgebungsvariable `VSD2VSDX_SOFFICE`, portable Ordner neben dem Programm,
`PATH`, übliche Installationsorte und (unter Windows) registrierte
Installationspfade. Alternativ eine vorhandene `soffice`-Datei oder einen
Installations-/Portable-Ordner auswählen; die Auswahl gilt nur für die
laufende Sitzung. Bei fehlendem LibreOffice bietet die GUI Installationshilfe,
einen Link zur offiziellen Download-Seite und portable Hinweise. Die Suche
prüft die Dateiexistenz, nicht Version, Funktion oder Visio-Import. Es wird
nichts heruntergeladen oder installiert. Die LibreOffice-Qualitätsbefunde
stehen in
[Konvertierungsqualität und Provider-Bewertung](docs/CONVERSION_QUALITY_AND_PROVIDERS.md);
Visio-Version, Betriebsstatus und Testresultate stehen in
[VISIO_PROVIDER.md](VISIO_PROVIDER.md).

Die GUI bietet derzeit keinen Abbruch laufender Konvertierungen und keine
Einstellung für Konfliktstrategie, Berichtformat oder Workerzahl; dafür steht
weiterhin die CLI zur Verfügung. Berichte und Providerwarnungen sind derzeit
teilweise englisch. Plugins sind ausführbarer Code ohne Sandbox und dürfen
nur aus vertrauenswürdigen Quellen stammen.

### Kommandozeile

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
- Der aktualisierte Workflow sieht pro Runtime-ID ein ZIP mit separater GUI,
  unveränderter CLI und Lizenzhinweisen vor. Bereits veröffentlichte Nightlies
  werden dadurch nicht nachträglich verändert.
- Das Logo ist im README sowie als Icon der Windows-Programme eingebunden.

## Lizenz und Weitergabe

Projektcode, Projektdokumentation und Projektassets stehen unter MIT; siehe
[`LICENSE`](LICENSE). Die MIT-Lizenz erstreckt sich nicht auf separat
lizenzierte Drittanbieterkomponenten oder Testdaten. Die libvisio-Fixtures
stehen laut Upstream unter MPL-2.0 und sind nur Testmaterial; NuGet-
Abhängigkeiten und Laufzeitkomponenten behalten ihre jeweiligen Lizenzen.
Einzelheiten stehen in [Third-party notices](THIRD-PARTY-NOTICES.md) und der
[Fixture-Dokumentation](tests/Vsd2Vsdx.Tests/Data/README.md). Die Nightly-ZIPs
enthalten zusätzliche Lizenztexte für die gebündelten Apache-2.0- und
.NET-Komponenten.

LibreOffice/libvisio und Aspose werden nicht mitgeliefert. Die Lizenzdatei
dokumentiert die Projektlizenz, ist aber kein Nachweis einer vollständigen
Rechtekette für Beiträge oder Marken/Logos;
diese muss der Rechteinhaber außerhalb des reinen Checkout-Inhalts bestätigen.
