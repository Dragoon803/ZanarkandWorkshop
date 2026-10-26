using System;
using System.Collections.Generic;

namespace FFXProjectEditor.FfxLib.SphereGrid;

public readonly record struct SphereGridPoint(double X, double Y);
public sealed record SphereGridLinkShape(IReadOnlyList<SphereGridPoint> Points,
    int? PointCount, string? Problem);

/// <summary>Native-style centerlines and point counts, based on PC 0xA57710 / 0xA581F0.
/// Counts remain predictions until compared with runtime buffers; see the research notes.</summary>
public static class SphereGridLinkGeometry
{
    private const double Pi = 3.1415927410125732;
    private const double TwoPi = Pi * 2;

    public static SphereGridLinkShape Calculate(SphereGridPoint a, SphereGridPoint b,
        SphereGridPoint? anchor, int halfWidthA, int halfWidthB)
    {
        SphereGridPoint[] fallback = { a, b };
        if (halfWidthA < 0 || halfWidthB < 0 || !Finite(a) || !Finite(b) ||
            anchor is SphereGridPoint c0 && !Finite(c0))
            return new(fallback, null, "Invalid coordinates or node widths.");
        if (a == b) return new(fallback, null, "Endpoints occupy the same position.");
        if (anchor is not SphereGridPoint c)
        {
            float dx = (float)(b.X - a.X), dy = (float)(b.Y - a.Y);
            float length = (float)Math.Sqrt((float)((float)(dx * dx) + (float)(dy * dy)));
            float inverse = (float)(1.0 / length);
            float nx = (float)(inverse * dx), ny = (float)(inverse * dy);
            var points = new[] {
                new SphereGridPoint((float)(a.X + (double)nx * halfWidthA), (float)(a.Y + (double)ny * halfWidthA)),
                new SphereGridPoint((float)(b.X - (double)nx * halfWidthB), (float)(b.Y - (double)ny * halfWidthB)) };
            return new(points, 2, length <= halfWidthA + halfWidthB ? "Node icons overlap along this link." : null);
        }

        float ax = (float)(a.X - c.X), ay = (float)(a.Y - c.Y);
        float bx = (float)(b.X - c.X), by = (float)(b.Y - c.Y);
        float ra = (float)Math.Sqrt((float)((float)(ax * ax) + (float)(ay * ay)));
        float rb = (float)Math.Sqrt((float)((float)(bx * bx) + (float)(by * by)));
        if (ra == 0 || rb == 0)
            return new(fallback, null, "Anchor occupies an endpoint's position; the game divides by zero.");
        float angleA = (float)Math.Atan2(ay, ax), angleB = (float)Math.Atan2(by, bx);
        float delta = (float)(angleB - angleA);
        if (delta > Pi) delta = (float)(delta - TwoPi);
        if (delta < -Pi) delta = (float)(delta + TwoPi);
        double trimA = (double)halfWidthA / ra, trimB = (double)halfWidthB / rb;
        float start = (float)(angleA + (delta > 0 ? trimA : -trimA));
        float sweep = (float)(delta > 0 ? delta - trimA - trimB : trimB + delta + trimA);
        float metric = Math.Abs((float)(sweep * ((double)ra + rb)));
        double integer = Math.Truncate(metric / 20.0);
        if (!double.IsFinite(integer) || integer > short.MaxValue)
            return new(fallback, null, "Curve exceeds the game's signed point-calculation range.");
        int inner = Math.Clamp((int)integer, 2, 6);
        int count = inner + 2;
        float step = 1f / (inner + 1);
        float angleStep = (float)(step * sweep);
        float radiusStep = (float)(step * ((double)rb - ra));
        var samples = new SphereGridPoint[count];
        float angle = start, radius = ra;
        for (int i = 0; i < count; i++)
        {
            // Exact embedded native table; the integer conversion truncates
            // toward zero before the low 16 bits select the angle.
            int phase = unchecked((ushort)(int)Math.Truncate(angle * 32768.0 / Pi));
            double sin = SphereGridGameProfile.Sin16(phase);
            double cos = SphereGridGameProfile.Sin16(phase + 0x4000);
            samples[i] = new((float)(c.X + radius * cos), (float)(c.Y + radius * sin));
            radius = (float)(radius + radiusStep);
            angle = (float)(angle + angleStep);
        }
        bool overlap = delta == 0 || Math.Sign(sweep) != Math.Sign(delta);
        return new(samples, count, overlap ? "Node icons consume or reverse the curve's angular span." : null);
    }

    private static bool Finite(SphereGridPoint point) => double.IsFinite(point.X) && double.IsFinite(point.Y);

    public static SphereGridLinkShape ForLink(SphereGridFile file, SphereGridLink link,
        SphereGridVisualWidths widths)
    {
        if (link.NodeAIndex >= file.Nodes.Count || link.NodeBIndex >= file.Nodes.Count ||
            link.IsCurved && link.AnchorNodeIndex >= file.Nodes.Count)
            return new(Array.Empty<SphereGridPoint>(), null, "Invalid node reference.");
        SphereGridNode a = file.Nodes[link.NodeAIndex], b = file.Nodes[link.NodeBIndex];
        SphereGridPoint? anchor = link.IsCurved
            ? new SphereGridPoint(file.Nodes[link.AnchorNodeIndex].X, file.Nodes[link.AnchorNodeIndex].Y) : null;
        bool knownA = widths.TryGetHalfWidth(a.Type, out int ha);
        bool knownB = widths.TryGetHalfWidth(b.Type, out int hb);
        SphereGridLinkShape shape = Calculate(new(a.X, a.Y), new(b.X, b.Y), anchor, ha, hb);
        if (knownA && knownB) return shape;
        return shape with { PointCount = link.IsCurved ? null : shape.PointCount,
            Problem = string.Join(" ", "Node width unavailable; preview uses untrimmed ends where unknown.", shape.Problem) };
    }
}
