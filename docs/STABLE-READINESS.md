---
title: "ER-VSD2VSDX-Converter: Stable-Readiness"
schema_version: "1.0"
version: "0.1.0"
last_updated: "2026-12-01T16:13:02Z"
tier: 2
ai_usage: "selective"
status: "draft"
---

# ER-VSD2VSDX-Converter: Stable-Readiness

## Status

Derzeit ist eine Nightly-Vorabversion verfügbar. Dieses Dokument ist eine
Prüfliste und keine Stable-Freigabe oder Behauptung, dass alle Kriterien
erfüllt sind. Die maßgeblichen Tag- und Veröffentlichungsregeln stehen in
[RELEASE.md](../RELEASE.md).

## Freigabepunkte

- Einen rechtmäßig nutzbaren, repräsentativen VSD-Referenzkorpus und
  unabhängige Zielanwendungsprüfungen festlegen; Ergebnisqualität und
  dokumentierte Verluste pro Datei bewerten.
- Für beide Provider die Dateiintegrität, Fehlerpfade, Quelldateischutz und
  Ergebniswarnungen an den Kriterien in
  [QUALITY_CRITERIA.md](../QUALITY_CRITERIA.md) messen.
- Visio-Ausgaben nicht nur auf Öffnung oder Paketstruktur prüfen, sondern
  Inhalte, Geometrie, Connectoren und weitere relevante Merkmale anhand der
  Referenzen abnehmen. Die vorhandenen Befunde und Prüfgrenzen stehen in
  [VISIO_PROVIDER.md](../VISIO_PROVIDER.md) und
  [Windows- und Visio-Qualitätsanalyse](WINDOWS_VISIO_QUALITY_ANALYSIS.md).
- Die automatische Erkennung und den COM-Lauf mit 32- und 64-Bit-Visio auf
  Windows verifizieren. Die 32-Bit-Erkennung ist implementiert, ein realer
  32-Bit-End-to-End-Lauf ist aber nicht belegt.
- GUI-Bedienbarkeit, Barrierefreiheit, Plattformabhängigkeiten und
  ARM64-Pakete auf nativen Zielsystemen bewerten. Der Build- und
  Plattformstatus steht in [BUILD.md](../BUILD.md).
- Eine unterstützte .NET-LTS-Version sowie die Rechtekette, Drittanbieter-
  und Testdatenhinweise vor einem dauerhaft unterstützten Produktrelease
  bestätigen.
- Den vollständigen Stable-Release-Preflight gemäß
  [RELEASE.md](../RELEASE.md) ausführen und die Freigabe separat dokumentieren.

Die detaillierten Messziele und aktuellen Lücken stehen in
[QUALITY_CRITERIA.md](../QUALITY_CRITERIA.md), die bisherigen technischen
Beobachtungen in [REPORT.md](../REPORT.md) und den verlinkten Fachanalysen.
Einzelne erfolgreiche Konvertierungen oder bestandene Tests ersetzen keine
Freigabe.
