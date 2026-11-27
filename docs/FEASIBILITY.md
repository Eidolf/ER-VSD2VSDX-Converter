# ER-VSD2VSDX-Converter: Phase 1 Feasibility Report

Date: 2026-11-27
Status: Phase 1 is done. A decision is needed before Phase 2 starts (see section 6).

## 1. Summary

1. **LibreOffice cannot write VSDX.** Its Visio filter only imports files. This was checked on LibreOffice 24.2.7 in two ways: the filter registry flags are `IMPORT ALIEN 3RDPARTYFILTER PREFERRED`, and `soffice --convert-to vsdx` fails with `no export filter`. So the idea of using "LibreOffice headless VSD to VSDX" as one step does not work.
2. **LibreOffice reads legacy VSD files reliably.** All 17 of 17 real-world sample files (Visio 5, Visio 2000 and Visio 2003 formats) imported successfully. One headless process handled all of them in about 2.9 s.
3. **No open-source tool converts VSD to VSDX directly.** The open-source building blocks are:
   - libvisio, which reads VSD and VSDX
   - Python `vsdx` and similar libraries, which edit VSDX files but cannot read VSD
4. **A full conversion without Visio is possible in two ways:**
   - **Open-source route:** LibreOffice/libvisio imports the file, then our own VSDX writer produces the output. VSDX is a documented open format ([MS-VSDX]), so we can write it ourselves.
   - **Commercial route:** Aspose.Diagram, which supports .NET and Java and runs on Linux.
5. **Highest fidelity:** the commercial Aspose.Diagram SDK. libvisio turns Visio objects into plain drawing objects (see section 3), so the open-source route gives output that looks right but is not equivalent to a Visio file.

## 2. Test setup

- LibreOffice 24.2.7.2 (`libreoffice-draw-nogui`) on Ubuntu 24.04, plus `libvisio-tools`.
- Test files: the regression corpus from the libvisio repository (`src/test/data/*.vsd`). These are 17 real `.vsd` files covering format versions 5, 6 (Visio 2000) and 11 (Visio 2002–2013). They include images, embedded DWG, multi-page documents, text fields, ms1252 and UTF-8 text, and German text.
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

### Supported VSD versions (libvisio `VisioDocument.cpp`)
- Format versions 1–6 and 11 are accepted. This covers everything up to Visio 2000 plus the Visio 2002–2013 binary format, which is all real-world `.vsd` files.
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
| **LibreOffice Draw (headless)** | MPL-2.0, free to redistribute | Win/Linux/macOS, portable builds and AppImage exist | Yes, via libvisio | **No** | Medium: looks right, Visio meaning lost | CLI or UNO API; one process per user profile | Very good: actively maintained |
| **Apache OpenOffice Draw** | Apache-2.0 | Win/Linux | **No Visio import filter** | No | n/a | UNO | Poor: development has nearly stopped. **Rejected** |
| **Microsoft Visio Online / Graph** | Needs a Microsoft 365 licence | Cloud | Opens VSD | Only by hand in the browser; no supported conversion API | High | No supported automation | Breaks the offline and no-Microsoft requirements. **Rejected** |
| **libvisio (on its own)** | MPL-2.0 | C++ library | Yes | No (output is SVG, ODG or XHTML) | Same as LibreOffice | Library or CLI | Good |
| **Aspose.Diagram** (.NET / Java) | **Commercial**, per-developer licence; royalty-free redistribution | Win/Linux, no Visio needed | Yes | **Yes, directly** | **High**: keeps masters, connectors, layers and shape data | Full API | Good, but you depend on one vendor |
| GroupDocs.Conversion | Commercial (uses Aspose internally) | Win/Linux | Yes | Yes | High | API | Same as Aspose, at a higher price |

## 5. Licensing issues found
- **LibreOffice bundled with the app** (MPL-2.0): allowed. We must ship its licence files and point to its source. It adds roughly 250–350 MB, or the user can point the app at an existing installation.
- **Aspose.Diagram**: a paid licence is required. Without one, the trial adds watermarks and limits pages. Redistributing it inside our portable build is allowed once licensed. The licence key must not go into a public repository.
- **GUI toolkit**:
  - PySide6/Qt (LGPL-3.0) is fine if linked dynamically, which is what PyInstaller does by default.
  - Avalonia (MIT) is fine.
- **Format specification**: [MS-VSDX] is published under Microsoft's Open Specification Promise, so writing our own VSDX writer is not a legal risk.

## 6. Recommended architecture

Build a **pluggable provider architecture**. The UI, CLI, batch engine and reporting call only a `ConversionProvider` interface:

```
ConversionProvider (interface)
  capabilities()         -> what this provider keeps (layers, connectors, ...)
  is_available()         -> engine found / licence present
  convert(src, dst, opts) -> ConversionResult (status, warnings, error)

  AsposeProvider             commercial, best fidelity, optional
  LibreOfficeBridgeProvider  open source: LO imports VSD, we write VSDX
  (future) NativeVsdProvider read VSD at a lower level for better fidelity
```

### Open-source route in detail (LibreOfficeBridgeProvider)
1. A headless LibreOffice worker (one user profile per worker so they can run in parallel) imports the `.vsd` and saves it as ODG.
2. Our own **ODG to VSDX writer** turns pages, page size, groups, geometry, text, fonts, line and fill styles and images into VSDX ShapeSheet XML.
3. Validation: open the result again with LibreOffice/libvisio, which reads VSDX, to check it.
4. Each file gets a report of what was lost: layers, masters, connector glue, shape data and live fields.

### Decision needed
| Option | Fidelity | Cost | Effort |
|---|---|---|---|
| A. Open-source only (LibreOffice bridge) | Medium | Free | High: the VSDX writer has to be built |
| B. Aspose only | High | Licence fee | Low |
| **C. Both, with Aspose used when a licence is present (recommended)** | High if licensed, Medium if not | Licence is optional | High |

**Technology choice depends on this decision:**
- If Aspose is used, build on **.NET 8 with Avalonia**. Aspose's .NET library is its main product, and Avalonia gives single-file portable builds for Windows and Linux plus an AppImage.
- If the project is open-source only, **Python with PySide6, packaged with PyInstaller**, is also a good fit.

## 7. Limits that remain whatever engine is chosen
- Password-protected or DRM-protected VSD files cannot be converted. The batch engine reports them as failed and moves on.
- VBA macros and ActiveX controls are not converted to working equivalents.
- Embedded OLE objects (DWG, Excel) are kept as preview images at best.
- With the open-source route, the output is a **valid VSDX that looks the same**, but it does not behave like a VSDX saved by Visio itself (see section 3).
