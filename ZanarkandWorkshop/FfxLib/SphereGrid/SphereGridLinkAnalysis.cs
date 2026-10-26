using System;
using System.Collections.Generic;
using System.Linq;

namespace FFXProjectEditor.FfxLib.SphereGrid;

public sealed record SphereGridLinkDiagnostic(int LinkIndex, SphereGridLinkShape Shape);

public sealed class SphereGridLinkAnalysis
{
    public IReadOnlyList<SphereGridLinkDiagnostic> Links { get; }
    public int? PredictedPoints { get; }
    public int MinimumPoints { get; }
    public int MaximumPoints { get; }
    public int PossibleNodeTypeMaximum { get; }
    public string Summary { get; }
    public string Details { get; }

    public SphereGridLinkAnalysis(SphereGridFile file, SphereGridVisualWidths widths)
    {
        Links = file.Links.Select(link => new SphereGridLinkDiagnostic(link.Index,
            SphereGridLinkGeometry.ForLink(file, link, widths))).ToArray();
        SphereGridLinkPointBudget broad = SphereGridLinkPointBudget.Calculate(file.Links);
        MinimumPoints = broad.MinimumPoints;
        MaximumPoints = broad.MaximumPoints;
        PredictedPoints = Links.All(link => link.Shape.PointCount.HasValue)
            ? Links.Sum(link => link.Shape.PointCount!.Value) : null;

        int possible = 0;
        foreach (SphereGridLink link in file.Links)
        {
            if (!link.IsCurved) { possible += 2; continue; }
            int maximum = 8;
            if (widths.CoversAllNodeTypes && link.NodeAIndex < file.Nodes.Count &&
                link.NodeBIndex < file.Nodes.Count && link.AnchorNodeIndex < file.Nodes.Count)
            {
                SphereGridNode a = file.Nodes[link.NodeAIndex], b = file.Nodes[link.NodeBIndex],
                    c = file.Nodes[link.AnchorNodeIndex];
                maximum = 4;
                // The metric is the absolute value of a linear function of
                // the two nonnegative widths, so its maximum is at the smallest
                // or largest trim. Avoid a quadratic scan during node dragging.
                foreach (int half in new[] { widths.HalfWidths[0], widths.HalfWidths[^1] })
                    maximum = Math.Max(maximum, SphereGridLinkGeometry.Calculate(
                        new(a.X, a.Y), new(b.X, b.Y), new(c.X, c.Y), half, half).PointCount ?? 8);
            }
            possible += maximum;
        }
        PossibleNodeTypeMaximum = possible;

        const string basis = "predicted";
        Summary = PredictedPoints is int count
            ? $"Link points: {count:N0} / 4,096 ({basis}) · " +
              (count <= 4096 ? $"{4096 - count:N0} remaining" : $"{count - 4096:N0} over capacity")
            : $"Link points: {MinimumPoints:N0}–{MaximumPoints:N0} / 4,096 (unresolved)";
        var lines = new List<string> { widths.ProfileName, widths.Description,
            "Current count uses the node types shown in this editor. Existing saves may replace them.",
            $"Node-type variation upper estimate: {possible:N0} / 4,096. Assumes the same geometry and supported visual assets; this is not a save-game safety guarantee." };
        if (PredictedPoints > 4096) lines.Add("Warning: predicted point-buffer overflow. Shorten curves, change anchors, or remove unnecessary links.");
        else if (possible > 4096) lines.Add("Warning: node-type changes may exceed the point buffer.");
        var costly = Links.Where(link => link.Shape.PointCount.HasValue)
            .OrderByDescending(link => link.Shape.PointCount).ThenBy(link => link.LinkIndex).Take(5);
        lines.Add("Highest point costs: " + string.Join(", ", costly.Select(link =>
            $"#{link.LinkIndex}: {link.Shape.PointCount}")) + ".");
        SphereGridLinkDiagnostic[] problems = Links.Where(link => link.Shape.Problem is not null).ToArray();
        lines.AddRange(problems.Take(8).Select(link => $"Link #{link.LinkIndex}: {link.Shape.Problem}"));
        if (problems.Length > 8) lines.Add($"{problems.Length - 8} more links have diagnostics; select or hover a link for details.");
        Details = string.Join("\n", lines);
    }

    public string DescribeLink(int index)
    {
        SphereGridLinkDiagnostic? link = Links.FirstOrDefault(link => link.LinkIndex == index);
        if (link is null) return "";
        return $"Link #{index}: " + (link.Shape.PointCount is int count ? $"{count} predicted points" : "point count unresolved") +
            (link.Shape.Problem is string problem ? $"\n{problem}" : "");
    }
}
