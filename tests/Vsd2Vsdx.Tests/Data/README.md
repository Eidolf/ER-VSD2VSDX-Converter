---
title: "Herkunft und Lizenz der Testdaten"
schema_version: "1.0"
version: "0.1.0"
last_updated: "2026-11-27T23:37:28Z"
tier: 3
ai_usage: "allowed"
status: "active"
---

# Testdaten

Die Beispieldateien stammen aus der libvisio-Testsuite
([LibreOffice/libvisio, `src/test/data`](https://github.com/LibreOffice/libvisio/tree/master/src/test/data))
und sind laut Upstream unter der [Mozilla Public License 2.0](MPL-2.0.txt)
lizenziert. Die MPL gilt für diese Fixtures und nicht für den Projektcode.
Sie werden nicht in den Anwendungs- oder Nightly-ZIPs mitgeliefert.

`tdf76829-datetime-format.odg` wurde durch LibreOffice 24.2 beim Import der
passenden `.vsd` erzeugt und bleibt abgeleitetes Testmaterial in diesem
Fixture-Bereich. Die Datei ermöglicht Reader-Tests ohne lokal installiertes
LibreOffice.
