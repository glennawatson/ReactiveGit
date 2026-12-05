// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using ReactiveGit.Gui.Core.Models.Graph;

namespace ReactiveGit.Gui.Avalonia.Controls;

/// <summary>
/// Draws one row of the commit graph: the lines that pass through the row and the commit's dot. Each row draws only
/// itself, so the history list can virtualise and only the visible rows cost anything.
/// </summary>
[DebuggerDisplay("Lane {Row?.NodeLane}")]
public sealed class CommitGraphGlyph : Control
{
    /// <summary>Defines the <see cref="Row"/> property.</summary>
    public static readonly StyledProperty<GraphRow?> RowProperty = AvaloniaProperty.Register<CommitGraphGlyph, GraphRow?>(nameof(Row));

    /// <summary>The width of one lane.</summary>
    private const double LaneWidth = 14;

    /// <summary>The radius of a commit's dot.</summary>
    private const double NodeRadius = 4.5;

    /// <summary>Halves a length, to find the middle of a lane or row.</summary>
    private const double Half = 0.5;

    /// <summary>How close two x positions must be to count as the same lane.</summary>
    private const double SameLaneTolerance = 0.01;

    /// <summary>The thickness of the branch lines.</summary>
    private const double LineThickness = 2;

    /// <summary>
    /// The lane colours: the palette of the ReactiveGit logo, then shades picked to stay readable on light and dark
    /// backgrounds. Lanes reuse colours in turn.
    /// </summary>
    private static readonly IImmutableSolidColorBrush[] LaneBrushes =
    [
        new ImmutableSolidColorBrush(Color.FromRgb(0x7C, 0x5C, 0xFF)),
        new ImmutableSolidColorBrush(Color.FromRgb(0x14, 0xB8, 0xA6)),
        new ImmutableSolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
        new ImmutableSolidColorBrush(Color.FromRgb(0xEC, 0x48, 0x99)),
        new ImmutableSolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
        new ImmutableSolidColorBrush(Color.FromRgb(0x84, 0xCC, 0x16)),
        new ImmutableSolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44)),
        new ImmutableSolidColorBrush(Color.FromRgb(0xA7, 0x8B, 0xFA)),
    ];

    /// <summary>One pen per lane colour, built once.</summary>
    private static readonly ImmutablePen[] LanePens = CreatePens();

    /// <summary>Initializes static members of the <see cref="CommitGraphGlyph"/> class.</summary>
    static CommitGraphGlyph()
    {
        AffectsRender<CommitGraphGlyph>(RowProperty);
        AffectsMeasure<CommitGraphGlyph>(RowProperty);
    }

    /// <summary>Gets or sets the row to draw.</summary>
    public GraphRow? Row
    {
        get => GetValue(RowProperty);
        set => SetValue(RowProperty, value);
    }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (Row is not { } row)
        {
            return;
        }

        var height = Bounds.Height;
        var middle = height * Half;
        foreach (var edge in row.Edges)
        {
            var (top, bottom) = edge.IsUpper ? (0D, middle) : (middle, height);
            DrawEdge(context, LanePens[edge.ColorIndex % LanePens.Length], LaneCentre(edge.FromLane), top, LaneCentre(edge.ToLane), bottom);
        }

        var brush = LaneBrushes[row.NodeColorIndex % LaneBrushes.Length];
        var centre = new Point(LaneCentre(row.NodeLane), middle);

        // A merge is drawn as a ring so it stands out from ordinary commits.
        if (row.IsMerge)
        {
            context.DrawEllipse(null, LanePens[row.NodeColorIndex % LanePens.Length], centre, NodeRadius, NodeRadius);
        }
        else
        {
            context.DrawEllipse(brush, null, centre, NodeRadius, NodeRadius);
        }
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize) => new((Row?.LaneCount ?? 0) * LaneWidth, 0);

    /// <summary>Gets the horizontal centre of a lane.</summary>
    /// <param name="lane">The lane.</param>
    /// <returns>The x coordinate.</returns>
    private static double LaneCentre(int lane) => (lane * LaneWidth) + (LaneWidth * Half);

    /// <summary>Draws a line between lanes as a smooth S-curve, or a straight line when it stays in one lane.</summary>
    /// <param name="context">The drawing context.</param>
    /// <param name="pen">The pen.</param>
    /// <param name="fromX">The start x.</param>
    /// <param name="fromY">The start y.</param>
    /// <param name="toX">The end x.</param>
    /// <param name="toY">The end y.</param>
    private static void DrawEdge(DrawingContext context, IPen pen, double fromX, double fromY, double toX, double toY)
    {
        if (Math.Abs(fromX - toX) < SameLaneTolerance)
        {
            context.DrawLine(pen, new(fromX, fromY), new(toX, toY));
            return;
        }

        var geometry = new StreamGeometry();
        using (var stream = geometry.Open())
        {
            var controlY = (fromY + toY) * Half;
            stream.BeginFigure(new(fromX, fromY), isFilled: false);
            stream.CubicBezierTo(new(fromX, controlY), new(toX, controlY), new(toX, toY));
            stream.EndFigure(isClosed: false);
        }

        context.DrawGeometry(null, pen, geometry);
    }

    /// <summary>Builds one pen for each lane colour.</summary>
    /// <returns>The pens.</returns>
    private static ImmutablePen[] CreatePens()
    {
        var pens = new ImmutablePen[LaneBrushes.Length];
        for (var i = 0; i < pens.Length; i++)
        {
            pens[i] = new(LaneBrushes[i], LineThickness, lineCap: PenLineCap.Round);
        }

        return pens;
    }
}
