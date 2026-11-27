using System.Globalization;
using Vsd2Vsdx.Core.Model;

namespace Vsd2Vsdx.Providers.LibreOffice;

/// <summary>
/// Parses the subset of SVG path syntax LibreOffice writes into <c>svg:d</c> for
/// imported Visio shapes, scaling viewBox units to inches and flipping Y (SVG counts
/// down from the top, the model counts up from the bottom of the shape).
/// </summary>
internal static class SvgPathParser
{
    public static List<Geometry> Parse(string? d, double scaleX, double scaleY, double shapeHeight)
    {
        var result = new List<Geometry>();
        if (string.IsNullOrWhiteSpace(d))
            return result;

        var tokens = new Tokenizer(d);
        Geometry? current = null;
        // Current point and subpath start, in viewBox units.
        double cx = 0, cy = 0, startX = 0, startY = 0;
        // Last cubic control point, for the smooth-curve shorthand.
        double lastC2X = 0, lastC2Y = 0;
        double lastQX = 0, lastQY = 0;
        var lastWasCubic = false;
        var command = '\0';
        var lastCommand = '\0';

        // X maps linearly; Y is flipped inside the shape box.
        double MapX(double x) => x * scaleX;
        double MapY(double y) => shapeHeight - y * scaleY;

        while (tokens.TryPeekCommand(out var c))
        {
            if (char.IsLetter(c))
            {
                tokens.ReadCommand();
                command = c;
            }
            else if (command == '\0')
            {
                if (lastCommand == 'Z')
                    throw new InvalidDataException("SVG path contains coordinates after close without a new command.");
                break; // numbers before any command: malformed, stop.
            }
            else if (command is 'M' or 'm')
            {
                // Repeated coordinate pairs after a moveto are implicit linetos.
                command = command == 'M' ? 'L' : 'l';
            }

            var relative = char.IsLower(command);

            switch (char.ToUpperInvariant(command))
            {
                case 'M':
                {
                    if (!tokens.TryReadPair(out var x, out var y))
                        return Finish(result, current);
                    cx = relative ? cx + x : x;
                    cy = relative ? cy + y : y;
                    startX = cx;
                    startY = cy;
                    current = Push(result, current);
                    current.Segments.Add(new MoveTo(MapX(cx), MapY(cy)));
                    lastWasCubic = false;
                    break;
                }

                case 'L':
                {
                    if (!tokens.TryReadPair(out var x, out var y))
                        return Finish(result, current);
                    cx = relative ? cx + x : x;
                    cy = relative ? cy + y : y;
                    current = EnsureStarted(result, current, MapX(cx), MapY(cy));
                    current.Segments.Add(new LineTo(MapX(cx), MapY(cy)));
                    lastWasCubic = false;
                    break;
                }

                case 'H':
                {
                    if (!tokens.TryReadNumber(out var x))
                        return Finish(result, current);
                    cx = relative ? cx + x : x;
                    current = EnsureStarted(result, current, MapX(cx), MapY(cy));
                    current.Segments.Add(new LineTo(MapX(cx), MapY(cy)));
                    lastWasCubic = false;
                    break;
                }

                case 'V':
                {
                    if (!tokens.TryReadNumber(out var y))
                        return Finish(result, current);
                    cy = relative ? cy + y : y;
                    current = EnsureStarted(result, current, MapX(cx), MapY(cy));
                    current.Segments.Add(new LineTo(MapX(cx), MapY(cy)));
                    lastWasCubic = false;
                    break;
                }

                case 'C':
                {
                    if (!tokens.TryReadPair(out var c1x, out var c1y)
                        || !tokens.TryReadPair(out var c2x, out var c2y)
                        || !tokens.TryReadPair(out var x, out var y))
                        return Finish(result, current);
                    var a1x = relative ? cx + c1x : c1x;
                    var a1y = relative ? cy + c1y : c1y;
                    var a2x = relative ? cx + c2x : c2x;
                    var a2y = relative ? cy + c2y : c2y;
                    var ex = relative ? cx + x : x;
                    var ey = relative ? cy + y : y;
                    current = EnsureStarted(result, current, MapX(cx), MapY(cy));
                    current.Segments.Add(new CubicTo(MapX(a1x), MapY(a1y), MapX(a2x), MapY(a2y), MapX(ex), MapY(ey)));
                    lastC2X = a2x;
                    lastC2Y = a2y;
                    cx = ex;
                    cy = ey;
                    lastWasCubic = true;
                    break;
                }

                case 'S':
                {
                    if (!tokens.TryReadPair(out var c2x, out var c2y) || !tokens.TryReadPair(out var x, out var y))
                        return Finish(result, current);
                    // The first control point mirrors the previous one about the current point.
                    var a1x = lastWasCubic ? 2 * cx - lastC2X : cx;
                    var a1y = lastWasCubic ? 2 * cy - lastC2Y : cy;
                    var a2x = relative ? cx + c2x : c2x;
                    var a2y = relative ? cy + c2y : c2y;
                    var ex = relative ? cx + x : x;
                    var ey = relative ? cy + y : y;
                    current = EnsureStarted(result, current, MapX(cx), MapY(cy));
                    current.Segments.Add(new CubicTo(MapX(a1x), MapY(a1y), MapX(a2x), MapY(a2y), MapX(ex), MapY(ey)));
                    lastC2X = a2x;
                    lastC2Y = a2y;
                    cx = ex;
                    cy = ey;
                    lastWasCubic = true;
                    break;
                }

                case 'Q':
                case 'T':
                {
                    // Quadratic: convert to cubic, whose control points sit two thirds
                    // of the way from each endpoint towards the quadratic control point.
                    double qx, qy;
                    if (char.ToUpperInvariant(command) == 'Q')
                    {
                        if (!tokens.TryReadPair(out var px, out var py))
                            return Finish(result, current);
                        qx = relative ? cx + px : px;
                        qy = relative ? cy + py : py;
                    }
                    else
                    {
                        qx = lastCommand is 'Q' or 'T' ? 2 * cx - lastQX : cx;
                        qy = lastCommand is 'Q' or 'T' ? 2 * cy - lastQY : cy;
                    }
                    if (!tokens.TryReadPair(out var ex0, out var ey0))
                        return Finish(result, current);
                    var ex = relative ? cx + ex0 : ex0;
                    var ey = relative ? cy + ey0 : ey0;
                    var a1x = cx + 2.0 / 3.0 * (qx - cx);
                    var a1y = cy + 2.0 / 3.0 * (qy - cy);
                    var a2x = ex + 2.0 / 3.0 * (qx - ex);
                    var a2y = ey + 2.0 / 3.0 * (qy - ey);
                    current = EnsureStarted(result, current, MapX(cx), MapY(cy));
                    current.Segments.Add(new CubicTo(MapX(a1x), MapY(a1y), MapX(a2x), MapY(a2y), MapX(ex), MapY(ey)));
                    lastQX = qx;
                    lastQY = qy;
                    cx = ex;
                    cy = ey;
                    lastWasCubic = false;
                    break;
                }

                case 'A':
                    throw new InvalidDataException("SVG elliptical arcs are not supported; conversion would change the geometry.");

                case 'Z':
                {
                    if (current is not null)
                        current.Segments.Add(new ClosePath());
                    cx = startX;
                    cy = startY;
                    lastWasCubic = false;
                    break;
                }

                default:
                    return Finish(result, current);
            }
            lastCommand = char.ToUpperInvariant(command);
            if (lastCommand == 'Z')
                command = '\0';
        }

        return Finish(result, current);

        static Geometry Push(List<Geometry> result, Geometry? current)
        {
            if (current is not null && current.Segments.Any(s => s is LineTo or CubicTo))
                result.Add(current);
            return new Geometry();
        }

        static Geometry EnsureStarted(List<Geometry> result, Geometry? current, double x, double y)
        {
            if (current is not null)
                return current;
            // A path that starts with a draw command has an implicit origin.
            var g = new Geometry();
            g.Segments.Add(new MoveTo(x, y));
            return g;
        }

        static List<Geometry> Finish(List<Geometry> result, Geometry? current)
        {
            if (current is not null && current.Segments.Any(s => s is LineTo or CubicTo))
                result.Add(current);

            // A subpath that is not closed must not be filled, otherwise Visio would
            // fill the area under an open polyline.
            foreach (var g in result)
            {
                if (!g.Segments.Any(s => s is ClosePath))
                    g.NoFill = true;
            }
            return result;
        }
    }

    private sealed class Tokenizer(string input)
    {
        private int _pos;

        private void SkipSeparators()
        {
            while (_pos < input.Length && (char.IsWhiteSpace(input[_pos]) || input[_pos] == ','))
                _pos++;
        }

        public bool TryPeekCommand(out char c)
        {
            SkipSeparators();
            if (_pos >= input.Length)
            {
                c = '\0';
                return false;
            }
            c = input[_pos];
            return true;
        }

        public void ReadCommand() => _pos++;

        public bool TryReadNumber(out double value)
        {
            SkipSeparators();
            var start = _pos;
            if (_pos < input.Length && (input[_pos] == '+' || input[_pos] == '-'))
                _pos++;
            while (_pos < input.Length && char.IsDigit(input[_pos]))
                _pos++;
            if (_pos < input.Length && input[_pos] == '.')
            {
                _pos++;
                while (_pos < input.Length && char.IsDigit(input[_pos]))
                    _pos++;
            }
            if (_pos < input.Length && (input[_pos] == 'e' || input[_pos] == 'E'))
            {
                var save = _pos;
                _pos++;
                if (_pos < input.Length && (input[_pos] == '+' || input[_pos] == '-'))
                    _pos++;
                if (_pos < input.Length && char.IsDigit(input[_pos]))
                {
                    while (_pos < input.Length && char.IsDigit(input[_pos]))
                        _pos++;
                }
                else
                {
                    _pos = save;
                }
            }

            if (_pos == start)
            {
                value = 0;
                return false;
            }
            return double.TryParse(input.AsSpan(start, _pos - start), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        public bool TryReadPair(out double x, out double y)
        {
            y = 0;
            return TryReadNumber(out x) && TryReadNumber(out y);
        }
    }
}
