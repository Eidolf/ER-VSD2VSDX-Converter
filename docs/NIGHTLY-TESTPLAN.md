---
title: "ER-VSD2VSDX-Converter: Nightly-Testplan"
schema_version: "1.0"
version: "0.1.0"
last_updated: "2026-12-01T16:13:02Z"
tier: 2
ai_usage: "selective"
status: "draft"
---

# ER-VSD2VSDX-Converter: Nightly-Testplan

Dieser Plan beschreibt eine manuelle Smoke-Prüfung veröffentlichter
Nightly-Pakete. Er ist kein Testprotokoll und bescheinigt keinen bereits
durchgeführten Lauf. Für CI, lokale Tests und Paketvoraussetzungen siehe
[BUILD.md](../BUILD.md); Release-Artefakte und ihre Regeln stehen in
[RELEASE.md](../RELEASE.md).

## Vorbereitung

- Das passende ZIP von der Projektseite
  [GitHub Releases](https://github.com/Eidolf/ER-VSD2VSDX-Converter/releases)
  auswählen. Nightlies sind Vorabversionen, keine Stable-Releases.
- Runtime-ID, Betriebssystem, Paketquelle und verfügbare externe Provider
  notieren. Keine vertraulichen Zeichnungen oder privaten Pfade in öffentliche
  Fehlerberichte aufnehmen.
- Eine rechtmäßig nutzbare, freigegebene VSD-Testdatei und ein separates,
  beschreibbares Zielverzeichnis verwenden.

## Smoke-Prüfung

1. ZIP vollständig entpacken und GUI starten. Prüfen, dass ein Desktopfenster
   erscheint und Providerstatus beziehungsweise fehlende Voraussetzungen
   verständlich gemeldet werden.
2. CLI mit `vsd2vsdx --help` aufrufen. Prüfen, dass Hilfe ohne Konvertierung
   angezeigt wird.
3. Mit einem freigegebenen Beispiel eine Einzeldatei konvertieren. Provider,
   Laufzeit, Ergebnisstatus, Warnungen und Bericht festhalten. Ein Warnstatus
   ist nicht als Nachweis von Visio-Kompatibilität zu werten.
4. Bei einer Ordnerkonvertierung vorhandene Ziele prüfen: Sie dürfen gemäß
   GUI-Verhalten nicht überschrieben werden. Ergebnis und Bericht je Datei
   prüfen.
5. Quellhash vor und nach dem Lauf vergleichen und sicherstellen, dass Quelle
   und Ziel getrennt sind.
6. Falls Visio verwendet wird, Ausgabe in der tatsächlich unterstützten
   Zielversion öffnen und fachlich anhand der freigegebenen Referenz prüfen.
   Für 32-Bit-Visio die Provider-Erkennung und einen vollständigen Lauf
   separat dokumentieren. Eine bloße COM-Registrierung oder Paketprüfung
   reicht nicht aus.
7. Nightly-Paket nicht als Stable kennzeichnen. Abweichungen mit Runtime-ID,
   OS, Version/Run-ID und minimalem, freigabefähigem Beispiel in der
   vorgesehenen Testquelle festhalten.

Die Ergebnisse dieses Plans sind nur für den jeweils geprüften Paket- und
Umgebungskombinationsstand gültig. ARM64-Artefakte werden cross-published;
ohne native Prüfung ist daraus keine Laufzeitfreigabe abzuleiten.
