---
title: "ER-Konformitätsprüfung und Projektaufnahmevorschlag"
schema_version: "1.0"
version: "0.2.0"
last_updated: "2026-12-01T16:13:02Z"
tier: 2
ai_usage: "selective"
status: "draft"
---

# ER-Konformitätsprüfung und Projektaufnahmevorschlag

## GUI-Nachtrag

Die Avalonia-Oberfläche nutzt gemeinsame Provider, Batch-Konvertierung und
Berichte; die CLI und Konvertierungsengine bleiben unverändert. Die lokal
registrierten Produkt-Themes `standard` und `violet` besitzen validierte
Hell-/Dunkelpaletten und stellen die semantischen Farb-, Typografie-, Abstands-,
Form- und Bewegungsrollen des ER-Vertrags bereit. Fehlende, transparente oder
für die definierten Text-, Status-, Fokus- und Akzentpaarungen kontrastarme
Farbpaletten werden vor der Registrierung abgelehnt. Theme- und Moduswechsel
erfolgen ohne Neustart. Default ist `standard` mit Systemmodus; Avalonia
verwendet bei fehlender Systemvorgabe Hell. Die Auswahl gilt ausschließlich
für die Sitzung, es gibt keine gespeicherten Kennungen.

Headless-Tests prüfen beide Themes und Modi, Tokenauflösung, definierte
Kontrastpaarungen (Text 4,5:1, Bedienelement/Fokus 3:1), sichtbare Akzent-
Ressourcen, Fokus-/Tabverhalten, ungültige Paletten und Registrierung eines
weiteren Themes. Für den Akzentknopf sind Normal-, Hover- und Druckzustand
jeweils geprüft. Ein Headless-Rendering wurde in heller Ansicht und in
dunkler Ansicht bei 320 DIP Fensterbreite visuell gesichtet; das ersetzt
keinen Zoomtest auf einem echten Desktop. Übergangsanimationen der Controls
sind deaktiviert.
Status werden nicht nur durch Farbe unterschieden und als Live-Region
gekennzeichnet.

**Ein vollständiger ER- bzw. WCAG-2.2-AA-Nachweis steht noch aus:** Die
automatisierten Farbtests decken nicht sämtliche Fluent-Zustände ab. Echte
Screenreader-, Zoom-/Reflow-, erzwungene Systemfarben- und native
Windows-/Linux-Desktoptests sowie ein Test einer laufenden Änderung der
Systemhelligkeit fehlen. Insbesondere ist die Übernahme erzwungener
Systemfarben nicht nachgewiesen. Vor Stable-Freigabe ist die vollständige
Prüfmatrix des ER-DesignSystems durchzuführen; die GUI ist eine Testversion.

Der Workflow wurde für GUI und CLI in jedem Nightly-/Stable-ZIP erweitert;
Versionierung, Stable-Tag- und Latest-Regeln bleiben gleich. Ein erfolgreicher
Remote-Lauf der geänderten Pipeline ist noch nicht nachgewiesen. Bereits
veröffentlichte Nightlies werden nicht ersetzt.

## Ergebnis und Prüfgrenze

Der lokale Projektname ist `ER-VSD2VSDX-Converter`. In den 13 Einträgen des
ER-KnowledgeBase-Projektkatalogs und im Portfolio wurde kein passender Eintrag
gefunden; auch die GitHub-
Repositorysuche unter `Eidolf` lieferte kein passendes Projekt. Es wird deshalb
ein **Aufnahmevorschlag**, kein Eintrag in der KnowledgeBase, erstellt. Die
KnowledgeBase bleibt unverändert.

Geprüft wurden der lokale Checkout und die zum Prüfzeitpunkt aktuellen
KnowledgeBase-/Standardquellen. Der Checkout hat kein Git-Remote und keine
Tags. Workflow-Datei und Projektdokumente sind lokal vorhanden, aber nicht
durch einen GitHub-Actions-Lauf oder eine GitHub-Veröffentlichung verifiziert.
Der Arbeitsbaum enthält außerdem umfangreiche geänderte und nicht versionierte
Dateien; ein Commit, Push oder Release ist daher nicht Teil dieses Befunds.

## Vorgeschlagener Projektsteckbrief

| Feld | Vorschlag |
| --- | --- |
| Projekt-ID und Name | `ER-VSD2VSDX-Converter` |
| Kurzbeschreibung | CLI-Prototyp zur Konvertierung älterer Visio-`VSD`-Zeichnungen nach `VSDX`, mit expliziten Warnungen für nicht nachgewiesene oder nicht erhaltene Eigenschaften. |
| Zweck | Reale VSD-Dateien kontrolliert konvertieren und anhand messbarer Kriterien Datenverluste, Defekte und Visio-Inkompatibilitäten untersuchen. |
| Status | Prototyp / kontrollierte Anwendertestversion in Vorbereitung. Laut letztem lokalen Teststand bestehen 92 Tests; reale Anwenderdateien und Öffnungstests in Microsoft Visio fehlen. Es gibt noch keinen GitHub-Workflowlauf oder veröffentlichten Build. |
| Technologie-Stack | C# / .NET 8 CLI; LibreOffice/libvisio importiert VSD nach ODG; eigener ODG-Reader und VSDX-Writer; Serilog; xUnit; GitHub Actions vorgesehen. |
| Lizenzmodell | Projektcode, Projektdokumentation und Projektassets unter MIT. Testfixtures und Drittanbieterkomponenten behalten separate Lizenzen; die Rechtekette der eigenen Beiträge ist aus dem Checkout nicht unabhängig beweisbar. |
| Release-Strategie | ER-CalVer: Stable `YYYY.M.PATCH` ausschließlich über unveränderliche `vYYYY.M.PATCH`-Git-Tags; Nightly vom `main`-Push als GitHub-Pre-Release aus dem nächsten Stable-Kandidaten, mit UTC-Zeit und eindeutiger Laufkennung. Nur Stable setzt GitHub `Latest`. |
| Bekannte Risiken | Nicht nachgewiesene Visio-Kompatibilität und Datenintegrität; Verluste bei Shape-Geometrie, Layer, Glue/Connector-Semantik, Shape-Daten, Makros und Metadaten; LibreOffice als externe Laufzeit; .NET 8 hat das Supportende erreicht; Plugin-Assemblies laufen ohne Sandbox im Prozess; Rechtekette der eigenen Beiträge nicht aus dem Checkout verifizierbar. |
| Bekannte Einschränkungen | Windows/Linux x64 sind die priorisierten Plattformen; ARM64-Pakete werden cross-published, aber nicht nativ getestet. macOS ist nicht vorgesehen. Echte VSD-Testdateien und unabhängige Visio-Öffnungstests fehlen. Qualitätsgrenzen stehen in [QUALITY_CRITERIA.md](../QUALITY_CRITERIA.md). |
| Geplante Entwicklung | Rechteinhaberschaft der Beiträge bestätigen; .NET-Upgrade; reale, rechtmäßig nutzbare Testdateien; automatisierte Paket- und Visio-Prüfung; ARM64-Hardwaretests; Abgleich der KnowledgeBase-Projektansichten nach Freigabe. |

Die Aufnahme in die private Tier-2-KnowledgeBase benötigt einen Steckbrief
und die dort vorgesehenen Projektunterlagen. Dieser lokale Vorschlag ist keine
Freigabe zur Übernahme oder öffentlichen Weitergabe.

## Abgleich Code, Dokumentation und ER-Standards

Quellenstände: ER-KnowledgeBase `e64af7f7244edf4399245e3d99c7ac900d876aa4`
(27.11.2026), Knowledge-Platform `8a45428478dc3513f11fe169b29bc7266323502b`
(16.11.2026) und ER-DesignSystem `b151186bffda4a44bcd5f8f010c32a1a19379e57`
(13.11.2026). Die verlinkten Standardtexte sind Entwurfsdokumente, sofern
deren jeweilige Metadaten keinen aktiven Status ausweisen.

| Bereich | Befund im Projekt | ER-Vorgabe / Bewertung |
| --- | --- | --- |
| Projektaufnahme | Kein Eintrag im [Projektkatalog](https://github.com/Eidolf/ER-KnowledgeBase/blob/e64af7f7244edf4399245e3d99c7ac900d876aa4/AI/PROJECT_CATALOG.md) oder [Portfolio](https://github.com/Eidolf/ER-KnowledgeBase/blob/e64af7f7244edf4399245e3d99c7ac900d876aa4/Human/Portfolio.md). | [Projektstart](https://github.com/Eidolf/Knowledge-Platform/blob/8a45428478dc3513f11fe169b29bc7266323502b/Documentation/NEW_PROJECT_WORKFLOW.md) sieht eindeutige ID, Projektsteckbrief und sechs Projektunterlagen vor. Aufnahme vorschlagen; nicht ohne freigegebenen Schreibzugriff in der KB ändern. |
| Name, Ziel und Status | Code-/Repositoryname ist eindeutig. Bisherige Qualitätsdokumente nennen eine erste Testversion, weisen aber weiterhin fehlende Realdateien und Visio-Nachweise aus. | Der Steckbrief oben hält Produktziel, Status und offene Punkte getrennt. Weder Testzahl noch ZIP-Erzeugung belegen Konvertierungstreue oder Produktionsreife. |
| Technologie und Architektur | CLI und Provider-Vertrag sind getrennt; der LibreOffice-Pfad nutzt einen externen Prozess. Optionale Plugins werden in den Anwendungsprozess geladen. | [Architekturprinzipien](https://github.com/Eidolf/Knowledge-Platform/blob/8a45428478dc3513f11fe169b29bc7266323502b/Architecture/ARCHITECTURE_PRINCIPLES.md) befürworten lose Kopplung, Einfachheit und Verifizierbarkeit. Vorhandener Provider-Vertrag ist passend; Plugin-Laden ist **keine Sandbox** und darf nicht als Sicherheitsgrenze dargestellt werden. |
| Lizenz | Projektcode und Dokumentation sind nun unter MIT lizenziert; die libvisio-Fixtures sind separat MPL-2.0. Serilog-Pakete sind Apache-2.0; das selbstenthaltende .NET-Runtime-Paket liefert eigene Hinweise. | Keine dokumentierte MIT-Inkompatibilität gefunden. Die Rechtekette eigener Beiträge kann der Checkout allein nicht belegen. |
| Release-Schema | Workflow und Anleitung sind auf CalVer umgestellt. Ein zentraler Versionjob leitet Stable aus dem Tag und Nightly aus Stable-Tags des aktuellen UTC-Monats ab; `main` erzeugt einen Pre-Release mit eindeutiger Laufkennung. Stable setzt `Latest`; Nightly setzt es nicht. Lokal gibt es keine Tags und keinen Remote-Lauf. | Entspricht den Regeln aus dem [Release-Standard](https://github.com/Eidolf/Knowledge-Platform/blob/8a45428478dc3513f11fe169b29bc7266323502b/Standards/RELEASE_STANDARDS.md). Die externe Ausführung und ein GitHub-Tag-Regelsatz sind weiterhin nicht verifiziert. |
| Build und Plattformen | GitHub Actions baut und testet Windows/Linux x64; ARM64 wird cross-published. ZIPs führen Projekt- und Drittanbieterhinweise mit; LibreOffice wird nicht mitgeliefert. Stable behält den Lizenzdatei-Preflight; Nightly ist davon nicht mehr blockiert. | ARM64 bleibt ausdrücklich unvalidiert. Kein erfolgreicher Remote-Workflowlauf. Die Lizenzdatei-Prüfung beweist keine vollständige Rechtefreigabe. |
| Projektdokumentation | README, AGENTS-Wegweiser, CHANGELOG, `docs/arc42/` und Lizenzhinweise wurden ergänzt; die MIT-Lizenz liegt im Repository. | Lizenzumfang und getrennte Fremdlizenzen sind dokumentiert; Herkunfts-/Rechteinhaberschaft bleibt vom Rechteinhaber zu bestätigen. |
| Sicherheit und Daten | Keine Remote-Konfiguration, keine lokale Releasehistorie und kein projektbezogener Meldeweg; unbekannte VSD-Dateien werden an LibreOffice übergeben. Workflow nutzt `contents: read` standardmäßig und Schreibrechte nur in Releasejobs. | [Sicherheitsrichtlinie](https://github.com/Eidolf/Knowledge-Platform/blob/8a45428478dc3513f11fe169b29bc7266323502b/Security/SECURITY_POLICY.md) verlangt minimale Rechte, Inhaltsprüfung/Secret-Scanning und einen geschützten Meldeweg vor produktiver Nutzung. Vor Remoteanlage Sichtbarkeit/Berechtigungen prüfen; keine vertraulichen Zeichnungen öffentlich hochladen. |
| Plugin-/Provider-Modell | `IConversionProvider` kapselt Engines; Plugin-Lader kann Drittanbieter-Assemblies laden, die im selben Prozess ausgeführt werden. Aspose ist nicht im aktuellen Paket integriert. | Lose Kopplung ist sinnvoll. Plugin-Rechte, Herkunft, Abhängigkeiten und Vertrauensgrenze sind vor Plugin-Verteilung zu prüfen; der Loader ersetzt weder Lizenzprüfung noch Isolation. |
| Design und Themes | CLI ohne grafische Oberfläche; Logo dient README/Executable-Metadaten. Kein Theme-System oder ER-Theme wird verwendet. | ER-DesignSystem-Themen und Theme-Regeln sind auf eine nicht vorhandene UI nicht anwendbar. Das Logo erzeugt keine Ausnahme von UI-/Theme-Standards. |

## Lizenzstatus-Update (27. November 2026)

Der Projektcode, die Projektdokumentation und die Projektassets stehen nun
unter MIT; die vollständige Lizenz liegt in [`LICENSE`](../LICENSE). Die
produktiven NuGet-Pakete (Serilog und die beiden Sinks) deklarieren Apache-2.0.
Das selbstenthaltende .NET-Runtime-Paket liefert eigene Lizenz- und
Drittanbieterhinweise; diese werden mit den Runtime-ZIPs verteilt.

Die drei VSD-Fixtures und das daraus erzeugte ODG sind im Testdatenverzeichnis
separat als libvisio/MPL-2.0 gekennzeichnet und nicht Teil der Anwendungs-ZIPs.
LibreOffice/libvisio wird zur Laufzeit extern installiert. Aspose ist nur als
möglicher separat lizenzierter Plugin-Anbieter dokumentiert und weder
referenziert noch mitgeliefert.

Es ist kein dokumentierter Lizenzwiderspruch mit MIT im Repository erkennbar.
Die statischen Projektdateien beweisen allerdings nicht, dass alle Beiträge
und Assets vom Lizenzgeber stammen oder für die Lizenzierung freigegeben
wurden; diese Rechtekette muss der Rechteinhaber bestätigen. Die bisherige
Nightly-Lizenzdatei-Blockade ist aufgehoben. Stable-Release-Preflight und
Stable-Tag-/Latest-Regeln bleiben unverändert.

## Abweichungen und Empfehlungen

1. Release-Versionierung auf CalVer umstellen. Git-Stable-Tags bleiben die
   einzige Stable-Quelle; Nightlies erhalten einen eindeutigen Zeit-/Lauf-
   Suffix und werden als Pre-Releases markiert. Bestehende Tags müssen nicht
   migriert werden, da keine lokalen oder veröffentlichten Tags gefunden wurden.
2. Fehlende Einstieg-/Architekturdokumente ergänzen und bestehende Aussagen zu
   Lizenz und Reife mit Code und Nachweisen abgleichen.
3. Nightly-Veröffentlichung ist durch die Projektlizenz nicht mehr blockiert;
   Stable-Preflight unverändert lassen. .NET 8 vor einem dauerhaft
   unterstützten Release auf eine unterstützte LTS-Version aktualisieren.
4. Vor öffentlichem Push Repository-Sichtbarkeit, vollständigen Arbeitsbaum,
   Historie, Testdatenrechte und Secret-Scan prüfen. Es gibt noch kein Remote;
   Push und Nightly-Publikation können hier nicht verifiziert werden.
5. Für Qualität reale Dateien nur nach Rechteprüfung verwenden. Microsoft-
   Visio-Öffnungstests, ein unabhängiger VSDX-Paketcheck und reproduzierbare
   Verlustberichte sind weiterhin offen; keine Produktionsreife behaupten.

## Umsetzung und verbleibender Status

Historischer Stand vom 27. November 2026; der GUI-Nachtrag oben ersetzt die
damaligen Aussagen zur nicht vorhandenen Oberfläche und zum Release-Nachweis.
Die Konformitätsprüfung wurde vor den Änderungen erstellt. Danach wurden
CalVer-Versionierung, Stable-only-`Latest`, Nightly-Pre-Releases und
Release-Lizenzchecks umgesetzt. README, AGENTS, CHANGELOG und ein
Architektureinstieg wurden ergänzt; die Logo-PNG erscheint im README und das
ICO wird als Windows-Executable-Icon eingebunden. Die CLI bleibt eine
Konsolenanwendung ohne grafische Oberfläche; Theme-Regeln sind weiterhin nicht
anwendbar.

Der Feasibility-Bericht bezeichnet die 17 libvisio-Dateien jetzt ausdrücklich
als Upstream-Testfixtures statt als reale Anwenderstichprobe. End-to-End-
Kompatibilität, Datenintegrität, Lizenzfreigabe und Qualität sind weiterhin
nicht belegt. Es wurden weder ein GitHub-Workflowlauf noch ein Release
ausgeführt. Das Repository hat kein Remote; der Arbeitsbaum enthält weiterhin
vorhandene, nicht versionierte Änderungen. Ein Commit, Push, KB-Eintrag oder
Nightly-Publish ist daher nicht erfolgt.

Lokale Verifikation: 92 .NET-Tests und vier Versionsberechnungstests bestanden;
actionlint akzeptiert den Workflow. Alle vier RIDs ließen sich cross-publishen.
Das entpackte Linux-x64-ZIP startete und konvertierte ein libvisio-Testfixture
mit Warn-Exit-Code 5; die Quelldatei blieb byte-identisch. Der VSDX-Ausgabepfad
war ZIP-lesbar. Diese lokale Stichprobe beweist weder Visio-Kompatibilität noch
allgemeine Datenintegrität; Windows und ARM64 wurden nicht nativ ausgeführt.

## Statusnachtrag (1. Dezember 2026)

Die vorstehenden Angaben zu fehlendem Remote, ausstehendem Nightly-Publish und
nicht vorhandenem KnowledgeBase-Eintrag beschreiben den Prüfstand vom
27. November 2026 und sind nicht mehr der aktuelle Status. Inzwischen ist ein
Nightly-Testpaket auf GitHub Releases verfügbar; ein Stable-Release ist nicht
bestätigt. Der Arbeitsstand vom 1. Dezember ergänzt die projektbezogene
KnowledgeBase mit Steckbrief, Architektur, Vision, Roadmap, Backlog und
Entscheidungen sowie Einträgen in Projektübersicht, Portfolio und
KI-Projektkatalog. Diese KnowledgeBase-Änderung ist privat und wurde für diese
Sitzung freigegeben; dadurch entsteht keine Freigabe zur Veröffentlichung.

Die Visio-Erkennung wurde um beide Registryansichten und den
architekturpassenden PowerShell-Worker ergänzt. Automatisierte Tests prüfen
Suchreihenfolge und Workerpfad; ein realer 32-Bit-Visio-End-to-End-Lauf bleibt
offen.
