# Third-party notices

The project license in [`LICENSE`](LICENSE) covers project-authored material
only. Third-party components retain their own licenses.

## Application dependencies

The published application uses Serilog 4.4.0, Serilog.Sinks.Console 6.1.1,
and Serilog.Sinks.File 7.0.0. Their NuGet package metadata declares
Apache-2.0. A copy of that license is in
[`LICENSES/Apache-2.0.txt`](LICENSES/Apache-2.0.txt).

Self-contained release packages include the `LICENSE.TXT` and
`THIRD-PARTY-NOTICES.TXT` files from the exact .NET runtime pack used to build
the package. These notices cover Microsoft .NET and its bundled third-party
components.

## Test fixtures and external engines

The files under `tests/Vsd2Vsdx.Tests/Data/` are separately identified as
libvisio test data under MPL-2.0 in that directory's README and are not
included in application release packages.

LibreOffice/libvisio is installed separately by users or by Linux CI; it is
not bundled. Aspose is only mentioned as a possible separately licensed
plugin and is not included or integrated.
