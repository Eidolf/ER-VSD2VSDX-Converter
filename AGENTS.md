---
title: "Arbeitswegweiser für Agents"
schema_version: "1.0"
version: "0.1.0"
last_updated: "2026-11-27T23:37:28Z"
tier: 2
ai_usage: "selective"
status: "active"
---

# Arbeitswegweiser für Agents

- Lies zuerst [README.md](README.md), [Architektur](docs/arc42/ARCHITECTURE.md),
  [Qualitätskriterien](QUALITY_CRITERIA.md) und
  [ER-Konformitätsprüfung](docs/ER_CONFORMANCE.md).
- Behaupte keine verlustfreie Konvertierung, Visio-Kompatibilität oder
  Produktionsreife ohne neue Nachweise.
- Projektcode und Projektdokumentation stehen unter MIT; Fremdkomponenten und
  Testfixtures behalten die in ihren jeweiligen Hinweisen genannten Lizenzen.
- Bewahre den Schutz der Quelldatei und die expliziten Ergebniswarnungen.
- Teste Änderungen mit den passenden Befehlen aus [BUILD.md](BUILD.md).
- Vor Stable-Releases Rechtekette, Drittanbieter-/Testdatenhinweise und
  Plattformstatus prüfen; Release-Regeln stehen in [RELEASE.md](RELEASE.md).
- Plugins laufen im Prozess und sind nicht isoliert. Nicht vertrauenswürdige
  Plugin-Binaries daher nicht als sicher behandeln.
