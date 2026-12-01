---
title: "Build und CI"
schema_version: "1.0"
version: "0.1.0"
last_updated: "2026-11-27T23:37:28Z"
tier: 2
ai_usage: "selective"
status: "draft"
---

# Build und CI

## Voraussetzungen für lokale Builds

- .NET 8 SDK (das Projektziel ist aktuell `net8.0`).
- Für LibreOffice-Integrationstests muss `soffice` installiert und über `PATH`
  auffindbar sein. Ohne LibreOffice werden diese Tests übersprungen.
- Der Microsoft-Visio-Provider benötigt Windows, Visio Desktop und PowerShell
  5.1. Die Erkennung berücksichtigt 32- und 64-Bit-Registryansichten und
  verwendet den passenden PowerShell-Worker. Der echte Visio-End-to-End-Test
  ist aus Sicherheitsgründen opt-in; Einzelheiten und Grenzen stehen in
  [VISIO_PROVIDER.md](VISIO_PROVIDER.md).
- Die Testfixtures unter `tests/Vsd2Vsdx.Tests/Data/` müssen im Checkout
  vorhanden sein. Ihre Herkunft und Lizenz stehen in der dortigen README.

## Lokal testen und bauen

```sh
dotnet restore Vsd2Vsdx.sln
dotnet test Vsd2Vsdx.sln --configuration Release --verbosity minimal
dotnet publish src/Vsd2Vsdx.Cli/Vsd2Vsdx.Cli.csproj \
  --configuration Release --runtime linux-x64 --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  --output publish/linux-x64
dotnet publish src/Vsd2Vsdx.Gui/Vsd2Vsdx.Gui.csproj \
  --configuration Release --runtime linux-x64 --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  --output publish/gui-linux-x64
```

Den realen Visio-Test auf einer aktivierten Administratorinstallation
explizit einschalten:

```powershell
$env:VSD2VSDX_RUN_VISIO_E2E = "1"
$env:VSD2VSDX_VISIO_TEST_DIR = "C:\Users\Administrator\Downloads\VisioTest"
dotnet test tests\Vsd2Vsdx.Tests\Vsd2Vsdx.Tests.csproj `
  --configuration Release `
  --filter "FullyQualifiedName~VisioProviderEndToEndTests"
```

Der Lauf nimmt die `.vsd`-Dateien im angegebenen Verzeichnis sowie die
vorhandenen Testfixtures. Ohne `VSD2VSDX_VISIO_TEST_DIR` werden nur die
Fixtures verwendet. `VSD2VSDX_VISIO_TEST_SOURCE` kann alternativ eine einzelne VSD-Datei angeben
und ueberschreibt dann die Fixture-Auswahl. Der Test protokolliert
Strukturzaehler und Laufzeit, vergleicht den Quellhash und prueft, dass nach
jedem Konvertierungs- und Timeout-Lauf keine zusaetzliche Visio-Instanz
zurueckbleibt.

Für Windows x64, Windows ARM64 und Linux ARM64 den Runtime Identifier
(`--runtime`) auf `win-x64`, `win-arm64` beziehungsweise `linux-arm64` setzen.
Die Workflow-ZIPs enthalten jeweils beide ausführbaren Dateien und zugehörige
Lizenzhinweise. Debugsymbole und sonstige Buildausgaben werden nicht in das
ZIP aufgenommen. Auf Linux benötigt die GUI eine grafische Sitzung und
Avalonias native Systemabhängigkeiten; Dateidialoge können einen Desktop-
Portal-Dienst benötigen.

## GitHub Actions

[`.github/workflows/build-release.yml`](.github/workflows/build-release.yml)
läuft bei Pull Requests, Pushes und manuellem Start. Tests laufen auf Linux
und Windows x64. Auf Linux installiert CI LibreOffice, damit die
Konvertierungs-Integrationstests tatsächlich ausgeführt und nicht übersprungen
werden. Ein fehlgeschlagener Test blockiert das Packaging. Pushes auf `main`
erzeugen zusätzlich ein GitHub-Nightly-Pre-Release. Die frühere
Lizenzdatei-Blockade für Nightlies ist aufgehoben; die ZIPs enthalten die
Projektlizenz und Lizenzhinweise der gebündelten Komponenten. Der abschließende
Status-Check weist Tests, Versionierung, ZIPs und
den für den Trigger erforderlichen Release-Schritt in der GitHub-Actions-
Zusammenfassung eindeutig aus. Die Stable-/Nightly-Versionsberechnung wird
zusätzlich durch `scripts/test_release_version.py` geprüft.

Nach bestandenen Tests entstehen vier Runtime-Pakete:

| Runtime ID | Build/ZIP | Tests werden nativ ausgeführt |
| --- | --- | --- |
| `win-x64` | Ja | Ja |
| `linux-x64` | Ja | Ja, inklusive LibreOffice-Integrationstests |
| `win-arm64` | Ja, Cross-Publish | Nein |
| `linux-arm64` | Ja, Cross-Publish | Nein |

ARM64 wird daher als testbares Paket bereitgestellt, aber erst nach Tests auf
nativer ARM64-Hardware als Laufzeit-validiert betrachtet. macOS ist nicht Teil
des aktuellen Supportziels.

Jede erfolgreiche Paketierung lädt eine ZIP-Datei pro Runtime ID als
GitHub-Actions-Artifact hoch. Artifacts sind 30 Tage verfügbar. Bei Pushes auf
`main` werden die vier ZIPs zusätzlich als Nightly-Pre-Release veröffentlicht;
der stabile Kandidat wird aus Stable-Tags ermittelt, nicht aus früheren
Nightlies. Pull-Request- und sonstige Branch-CI-Pakete sind temporäre
Actions-Artifacts. Stable-Verteilung verlangt weiterhin eine nichtleere
`LICENSE`; diese Dateiprüfung ersetzt keine Prüfung der Rechtekette oder
Drittanbieterbedingungen. Für jedes Runtime-Paket werden die MIT-
Projektlizenz, die Apache-2.0-Lizenz der Serilog-Pakete und die
Lizenz-/Hinweisdateien aus dem verwendeten .NET-Runtime-Pack beigelegt.

Veröffentlichte Pakete erhalten ihre Version aus dem Stable-Git-Tag oder dem
für `main` ermittelten Nightly-Kandidaten. Lokale Entwicklungsbuilds verwenden
`0.0.0` und sind keine Releaseversion.

## Self-contained-Entscheidung

Die ZIPs enthalten **zwei self-contained Single-File-Programme**. Die CLI-
und GUI-Bundles bringen jeweils ihre eigene Laufzeit mit und sind daher
größer als ein einzelnes Programm. Das ist deutlich größer als ein
framework-dependent Paket, vermeidet aber die Installation und Abstimmung
einer .NET-Runtime auf Test- und Firmenrechnern. Für eine erste Anwender-
Testversion überwiegen geringerer Installationsaufwand und reproduzierbarere
Laufzeitbedingungen die Downloadgröße. Die eingebetteten nativen
.NET-Komponenten werden beim Start in den Benutzerbereich entpackt; dafür muss
der Prozess in seinem Bundle-Extraktionsverzeichnis schreiben dürfen.

Self-contained bedeutet **nicht**, dass LibreOffice mitgeliefert wird. Für
eine Konvertierung muss LibreOffice lokal installiert sein oder über die
unterstützte Konfiguration auffindbar gemacht werden. Linux benötigt außerdem
die zu seiner Distribution passenden Systembibliotheken; CI baut auf Ubuntu
24.04. Es wird keine Administratorinstallation des .NET SDK oder der
.NET-Runtime benötigt.

Die derzeitige Projektzielversion .NET 8 hat ihr Supportende erreicht. Die
Self-contained-Pakete bleiben für kontrollierte Qualitätsversuche verwendbar,
aber vor einem dauerhaft unterstützten Produktrelease muss das Projekt auf
eine aktuell unterstützte .NET-LTS-Version aktualisiert und erneut getestet
werden.
