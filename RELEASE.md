---
title: "Testveröffentlichungen und Stable-Releases"
schema_version: "1.0"
version: "0.1.0"
last_updated: "2026-11-27T23:37:28Z"
tier: 2
ai_usage: "selective"
status: "draft"
---

# Testveröffentlichungen und Stable-Releases

## Zweck und Qualitätsstatus

Die erste Veröffentlichung ist eine **Anwendertestversion**, keine
Produktionsfreigabe. Sie soll mit realen, rechtmäßig nutzbaren VSD-Dateien
getestet werden, um Konvertierungsqualität, Defekte und Inkompatibilitäten zu
ermitteln. Visio-Kompatibilität, verlustfreie Übertragung und die Erhaltung
aller VSD-Merkmale sind nicht nachgewiesen oder zugesichert.

Vorhandene Tests sind kein Ersatz für unabhängige Visio-Öffnungstests und
einen Referenzkorpus aus realen Dateien. Details und bekannte Grenzen stehen
in [`QUALITY_CRITERIA.md`](QUALITY_CRITERIA.md) und [`REPORT.md`](REPORT.md).
Bitte keine vertraulichen Unternehmenszeichnungen in öffentliche Issues oder
Pull Requests hochladen. Für Fehlerberichte reichen zunächst Runtime ID,
Betriebssystem, LibreOffice-Version, CLI-Ausgabe und ein minimales,
freigabefähiges Beispiel.

## Nightly- und CI-Builds

- Jeder Pull Request und Push erzeugt nach erfolgreichen Tests temporäre
  Actions-Artifacts für Windows/Linux x64 und ARM64.
- Jeder Push auf `main` erzeugt ein GitHub-Nightly-Pre-Release mit den vier
  ZIPs. Es wird ausdrücklich **nicht** als `Latest` markiert.
- Branch-, Pull-Request- und Nightly-Artefakte sind Testausgaben, keine
  Stable-Releases.
- Nightly verwendet den nächsten Stable-Kandidaten anhand der Stable-Tags im
  aktuellen UTC-Monat. Der UTC-Zeitstempel plus Actions-Laufnummer ist
  eindeutig; Nightlies erhöhen oder verbrauchen keine Stable-Version. Das
  Suffix hat die Form `nightly.YYYYMMDD.hHHMM.tLAUFNUMMER`; das `h` stellt
  sicher, dass Uhrzeiten mit führender Null gültige Versionsbestandteile sind.
- Projektcode, Dokumentation und Projektassets stehen unter MIT. Nightly-ZIPs
  enthalten Lizenztexte und Hinweise zu den mitgelieferten Komponenten; die
  frühere Lizenzdatei-Blockade für Nightlies ist aufgehoben.
- Stable-Releases behalten unverändert ihren Lizenzdatei-Preflight und ihre
  übrigen Regeln. Eine nichtleere `LICENSE` allein ersetzt keine Prüfung der
  Rechtekette oder der Drittanbieterbedingungen.

Artifacts werden im abgeschlossenen Workflow unter **Summary → Artifacts**
heruntergeladen. ZIP entpacken und `vsd2vsdx-gui` bzw. `vsd2vsdx-gui.exe`
für die Oberfläche starten; `vsd2vsdx` bzw. `vsd2vsdx.exe` bleibt die CLI. Für eine
Konvertierung ist zusätzlich lokal installiertes LibreOffice erforderlich;
Details je Betriebssystem stehen in [`BUILD.md`](BUILD.md).

## Stable-Release ausschließlich per Git-Tag

Stable-Releases entstehen ausschließlich durch Push eines Tags im exakten
Format `vYYYY.M.PATCH`, zum Beispiel:

```sh
git tag -a v2026.11.1 -m "VSD2VSDX test release v2026.11.1"
git push origin v2026.11.1
```

CalVer ist der ER-Standard. Gibt es im aktuellen UTC-Monat noch keinen
Stable-Tag, beginnt der PATCH mit `1`; andernfalls ist es die höchste PATCH-
Nummer des Monats plus eins. Der Tag verweist auf den Source-Commit und ist
die einzige Source of Truth für Stable-Versionen. Workflows erstellen oder
verschieben keine Stable-Tags und keine beweglichen `latest`-Git-Tags.
Nightly-Tags tragen einen Suffix und können kein Stable-Release auslösen.
Vor dem ersten Release muss ein Repository-Regelsatz `v*`-Tags gegen
Änderung und Löschung schützen; eine GitHub-Action allein kann die
Unveränderlichkeit eines Git-Tags nicht garantieren.

Nach bestandenen Tests und erfolgreicher Paketierung erstellt die Action das
GitHub Release für genau diesen Tag und hängt diese ZIPs an:

- `vsd2vsdx-<version>-win-x64.zip`
- `vsd2vsdx-<version>-linux-x64.zip`
- `vsd2vsdx-<version>-win-arm64.zip`
- `vsd2vsdx-<version>-linux-arm64.zip`

Nur dieser Stable-Release-Schritt setzt den GitHub-Release-Marker **Latest**.
Nightlies und andere CI-Builds setzen `make_latest: false` und können ihn nicht
verändern. Zukünftige ZIPs enthalten
jeweils zwei self-contained ausführbare Dateien; .NET SDK und .NET-Runtime
müssen auf dem Zielsystem nicht installiert sein. LibreOffice und passende
Systembibliotheken bleiben externe Voraussetzungen.

ARM64-Pakete werden im CI cross-published, aber nicht nativ getestet. Vor einer
breiteren Stable-Veröffentlichung sollten sie auf realer ARM64-Hardware geprüft
werden. Stable-Tags sollten erst nach Sichtung der CI-Ergebnisse angelegt
werden; ein erfolgreicher Build belegt nur, dass Tests bestanden und Pakete
erstellt wurden, nicht die Qualität oder Kompatibilität beliebiger VSD-Dateien.

Die GUI wird mit denselben Nightly- und Stable-Regeln wie die CLI gebaut.
Die zusätzlichen GUI-Abhängigkeiten und Lizenzhinweise vergrößern die ZIPs;
Stable benötigt vor Freigabe zusätzlich Desktop-, Barrierefreiheits- und
Lizenzprüfung. Bereits veröffentlichte Releases bleiben unverändert. Die
geänderte Pipeline ist erst nach einem erfolgreichen GitHub-Actions-Lauf
für die Veröffentlichung nachgewiesen.
