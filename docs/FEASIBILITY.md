---
title: "ER-VSD2VSDX-Converter: Machbarkeitsbericht"
schema_version: "1.0"
version: "0.2.0"
last_updated: "2026-11-27T23:37:28Z"
tier: 2
ai_usage: "selective"
status: "draft"
---

# ER-VSD2VSDX-Converter: Phase 1 Feasibility Report

Date: 2026-11-27
Status: Historical feasibility analysis written before the license decision.
Option C was subsequently selected; at the time, the project license and
distribution rights remained unresolved. See the status update at the end.

## 1. Summary

1. **LibreOffice cannot write VSDX.** Its Visio filter only imports files. This was checked on LibreOffice 24.2.7 in two ways: the filter registry flags are `IMPORT ALIEN 3RDPARTYFILTER PREFERRED`, and `soffice --convert-to vsdx` fails with `no export filter`. So the idea of using "LibreOffice headless VSD to VSDX" as one step does not work.
2. **The inspected libvisio test fixtures imported in the local experiment.** All 17 fixture files (Visio 5, Visio 2000 and Visio 2003 formats) imported in that run. They are upstream regression fixtures, not a representative end-user corpus; this result does not establish general reliability.
3. **The implemented path uses separate import and write components.** This is a description of the selected implementation, not a claim that no other converter exists:
   - libvisio, which reads VSD and VSDX
   - Python `vsdx` and similar libraries, which edit VSDX files but cannot read VSD
4. **The project has a no-Visio conversion pipeline, but its output validity and fidelity are not yet established.** The examined routes are:
   - **LibreOffice-based route:** LibreOffice/libvisio imports the file, then the project VSDX writer produces the output. VSDX is a documented format ([MS-VSDX]), but that fact alone does not establish output validity or fidelity.
   - **Commercial route:** Aspose.Diagram, which supports .NET and Java and runs on Linux.
5. No independent comparative test establishes which engine produces the highest fidelity. The LibreOffice import path reduces Visio semantics to drawing objects; output equivalence has not been demonstrated.

## 2. Test setup

- LibreOffice 24.2.7.2 (`libreoffice-draw-nogui`) on Ubuntu 24.04, plus `libvisio-tools`.
- Test files: 17 `.vsd` fixtures from the libvisio regression corpus (`src/test/data/*.vsd`), covering format versions 5, 6 (Visio 2000) and 11 (Visio 2002–2013). They include images, embedded DWG, multi-page documents, text fields, ms1252 and UTF-8 text, and German text. They are not a representative end-user corpus.
- Method: run `soffice --headless --convert-to odg`, then read the ODF XML (`content.xml`, `styles.xml`, `meta.xml`) to see what survived.

## 3. What survives the LibreOffice/libvisio import

| Element | Result | Evidence |
|---|---|---|
| Shapes and geometry | Kept as plain polygons and paths, with groups kept as groups | e.g. 283 paths, 224 polygons, 172 groups in `tdf154379` |
| Text | Kept, including German text and ms1252/UTF-8 encodings | `tdf76829`: 23 text blocks such as "Fertigstellungsphase III - Versuche" |
| Text fields (dates, numbers, units) | Shown with the correct values, but as **fixed text**, so they no longer update | `Visio11TextFieldsWithUnits`: "1 cm", "1 mm", "1%" |
| Text rotation | Kept | `rotate(...)` transforms on text frames |
| Pages | Kept | 2-page samples gave 2 pages |
| Page size and orientation | Kept | 27.94 × 21.59 cm, landscape |
| Images | Kept | `bitmaps.vsd`: 20 images |
| Formatting (fill, line colour, font colour, font size, arrowheads) | Kept | Style attributes `draw:fill`, `svg:stroke-color`, `fo:color`, `fo:font-size`, `draw:marker-end` |
| Curves | Kept as Bézier paths (`c`/`s` commands) | `tdf154379`, `fdo86729` |
| Embedded DWG/OLE | Only the preview image is kept | `dwg.vsd` gave polygons only |
| **Layers** | **Lost.** Every shape ended up on LibreOffice's default `layout` layer | `draw:layer="layout"` on all shapes |
| **Masters / stencils** | **Lost.** Shapes are no longer linked to a master | |
| **Connector glue** | **Lost.** Connectors become plain lines and no longer follow the shapes they connect. None of the 17 samples contained a `draw:connector` or `draw:custom-shape` element | |
| **Shape data / custom properties, ShapeSheet formulas, hyperlinks, macros/VBA** | Not carried over by the import (not confirmed one by one) | |
| Document metadata (title, author, ...) | Not carried over in the samples. `meta.xml` held only dates | |

### Parser format versions (libvisio `VisioDocument.cpp`)
- The parser source accepts format versions 1–6 and 11. This does not establish support for every file of those versions; encrypted, damaged, unusual, or feature-rich documents require separate testing.
- `.vdx` (Visio XML 2003–2010) is also supported.
- **Password-protected or encrypted VSD is not supported.** These files fail to load.

### Error behaviour
| Input | Result |
|---|---|
| Truncated VSD, random bytes, text file renamed to `.vsd` | `Error: source file could not be loaded`, and no output file is written |
| Read-only source file | Converts normally |

| Exit code of `soffice` | **Always 0**, for both a corrupt file and a successful conversion |
| Source file | Stays unchanged (SHA-1 identical before and after) |

**Rule for the converter:** the exit code of `soffice` is useless for detecting errors. Success must be decided by checking that the output file exists and is valid.

## 4. Engine comparison

| Engine | Licence | Platforms | VSD read | VSDX write | Quality | Automation | Long-term outlook |
|---|---|---|---|---|---|---|---|
| **LibreOffice Draw (headless)** | MPL-2.0 per upstream; review redistribution obligations | Win/Linux/macOS per upstream | Yes, via libvisio | **No** | Fixture import to ODG observed; end-to-end VSDX fidelity unverified | CLI or UNO API | Active upstream project; this is not a maintenance guarantee |
| **Apache OpenOffice Draw** | Apache-2.0 | Win/Linux | **No Visio import filter** | No | n/a | UNO | Poor: development has nearly stopped. **Rejected** |
| **Microsoft Visio Online / Graph** | Requires applicable Microsoft terms | Cloud | Not evaluated here | Not evaluated here | Not evaluated | Not evaluated | Outside current offline CLI scope |
| **libvisio (on its own)** | MPL-2.0 | C++ library | Yes | No (output is SVG, ODG or XHTML) | Same as LibreOffice | Library or CLI | Good |
| **Aspose.Diagram** (.NET / Java) | Commercial; review terms for the specific licence | Vendor-supported platforms; not tested here | Vendor-described support; not tested here | Vendor-described support; not tested here | Not independently evaluated in this project | Vendor API; not integrated | Vendor-dependent |
| GroupDocs.Conversion | Commercial; terms not evaluated | Not evaluated here | Not evaluated here | Not evaluated here | Not evaluated here | Not evaluated here | Not evaluated |

## 5. Licensing issues found
- **LibreOffice**: the installed runtime is external to the current app package. If it is bundled later, verify MPL-2.0 notice, source, and redistribution obligations before release; size estimates in this report are not current measurements.
- **Aspose.Diagram**: commercial terms and any redistribution rights must be reviewed against the specific licence. It is not integrated or included in the current package. Licence keys must not go into a public repository.
- **GUI toolkit**:
  - PySide6/Qt (LGPL-3.0) is fine if linked dynamically, which is what PyInstaller does by default.
  - Avalonia (MIT) is fine.
- **Format specification**: [MS-VSDX] is publicly documented. This does not determine the project's licence or establish redistribution rights for code, dependencies, or fixtures.

## 6. Recommended architecture

Build a **pluggable provider architecture**. The UI, CLI, batch engine and reporting call only a `ConversionProvider` interface:

```
ConversionProvider (interface)
  capabilities()         -> what this provider keeps (layers, connectors, ...)
  is_available()         -> engine found / licence present
  convert(src, dst, opts) -> ConversionResult (status, warnings, error)

  AsposeProvider             optional commercial provider, not independently evaluated
  LibreOfficeBridgeProvider  LibreOffice-based: LO imports VSD, we write VSDX
  (future) NativeVsdProvider read VSD at a lower level for better fidelity
```

### LibreOffice-based route in detail (LibreOfficeBridgeProvider)
1. A headless LibreOffice worker (one user profile per worker so they can run in parallel) imports the `.vsd` and saves it as ODG.
2. Our own **ODG to VSDX writer** turns pages, page size, groups, geometry, text, fonts, line and fill styles and images into VSDX ShapeSheet XML.
3. Validation: open the result again with LibreOffice/libvisio, which reads VSDX, to check it.
4. Each file gets a report of what was lost: layers, masters, connector glue, shape data and live fields.

### Architecture decision
| Option | Fidelity | Cost | Effort |
|---|---|---|---|
| A. LibreOffice-based path without Aspose | Unverified | No Aspose licence fee | High: the VSDX writer has to be built |
| B. Aspose only | Not independently evaluated | Licence fee | Low |
| **C. Both, with Aspose used when a licence is present (selected)** | Not yet measured | Licence is optional | High |

**The selected architecture is Option C.** This does not resolve the project
license, prove redistribution rights, or make the converter an open-source
project. **Technology choice depends on that decision:**
- The current implementation is a **.NET 8 CLI**, not an Avalonia application. A future Aspose integration or GUI would require a separate implementation and validation.
- A change of project license or distribution model requires a separate decision.

## 7. Limits that remain whatever engine is chosen
- Password-protected or DRM-protected VSD files cannot be converted. The batch engine reports them as failed and moves on.
- VBA macros and ActiveX controls are not converted to working equivalents.
- Embedded OLE objects (DWG, Excel) are kept as preview images at best.
- The current route writes a `.vsdx` package, but its validity and visual equivalence in Microsoft Visio are **not established**. The fixture-level ODG observations above do not prove end-to-end VSDX compatibility.

## License status update (2026-11-27)

The project has since adopted MIT for its project code, documentation, and
assets. This does not relicense third-party material. The libvisio fixtures
and derived ODG test file are identified separately as MPL-2.0 in
`tests/Vsd2Vsdx.Tests/Data/`; Serilog dependencies are Apache-2.0. LibreOffice
is external to the application package, and Aspose is not integrated or
included. The self-contained .NET runtime's own license and third-party
notices are included with runtime ZIPs.

No repository-documented license incompatibility with MIT was identified.
The checkout does not establish contributor or asset ownership, so this
decision is not independent proof of a complete rights chain. Nightly
publication is no longer blocked by the previously missing project license;
stable-release rules are unchanged.
