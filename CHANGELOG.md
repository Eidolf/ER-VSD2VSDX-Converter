---
title: "Changelog"
schema_version: "1.0"
version: "0.1.0"
last_updated: "2026-12-01T16:13:02Z"
tier: 2
ai_usage: "selective"
status: "draft"
---

# Changelog

## Unreleased

- Visio-Erkennung berücksichtigt die 32- und 64-Bit-Registryansichten und
  startet den PowerShell-Worker passend zur Architektur.
- README auf einen Produkteinstieg mit Nutzungs-, Status- und
  Dokumentationsnavigation reduziert; Readiness-, Übergabe- und
  Nightly-Prüfinformationen sind in Fachquellen verlinkt.
- Build-, Test- und Paketworkflow für Windows/Linux x64 sowie ARM64 ergänzt.
- Stable-Releases auf ER-CalVer und `main`-Pushes auf Nightly-Pre-Releases
  ausgerichtet; Stable allein darf GitHub `Latest` setzen.
- Erstes Projektlogo, Windows-Executable-Icon und Projektdokumentation ergänzt.
- Projektcode, Projektdokumentation und Projektassets unter MIT lizenziert;
  Nightly-Pakete enthalten Hinweise für mitgelieferte Drittanbieterkomponenten.
- libvisio-Fixtures sind ausdrücklich als MPL-2.0-Testdaten abgegrenzt.
