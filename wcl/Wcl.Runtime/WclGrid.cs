namespace Wcl.Runtime;

/// <summary>Framework-independent Grid with WinUI-oriented cell grouping and track sizing.</summary>
public sealed class WclGrid : WclPanel
{
    private List<Track> _measuredRows = new();
    private List<Track> _measuredColumns = new();
    private double _rowSpacing;
    private double _columnSpacing;
    private bool _isLayoutPass;

    /// <summary>Creates an empty Grid with implicit single-cell behavior.</summary>
    public WclGrid()
    {
        RowDefinitions = new WclGridDefinitionCollection<WclRowDefinition>(InvalidateMeasure, EnsureDefinitionsMutable);
        ColumnDefinitions = new WclGridDefinitionCollection<WclColumnDefinition>(InvalidateMeasure, EnsureDefinitionsMutable);
    }

    /// <summary>Gets the ordered row definitions. An empty axis has one implicit Star track.</summary>
    public WclGridDefinitionCollection<WclRowDefinition> RowDefinitions { get; }
    /// <summary>Gets the ordered column definitions. An empty axis has one implicit Star track.</summary>
    public WclGridDefinitionCollection<WclColumnDefinition> ColumnDefinitions { get; }

    /// <summary>Gets or sets the gap between adjacent rows.</summary>
    public double RowSpacing
    {
        get => _rowSpacing;
        set => SetSpacing(ref _rowSpacing, value);
    }

    /// <summary>Gets or sets the gap between adjacent columns.</summary>
    public double ColumnSpacing
    {
        get => _columnSpacing;
        set => SetSpacing(ref _columnSpacing, value);
    }

    /// <inheritdoc />
    protected override WclSize MeasureOverride(WclSize availableSize)
    {
        if (_isLayoutPass) throw new InvalidOperationException("Grid layout cannot be re-entered.");
        _isLayoutPass = true;
        try { return MeasureCore(availableSize); }
        finally { _isLayoutPass = false; }
    }

    private WclSize MeasureCore(WclSize availableSize)
    {
        var implicitOverlay = RowDefinitions.Count == 0 && ColumnDefinitions.Count == 0;
        var rows = CreateTracks(RowDefinitions.Cast<WclGridDefinition>(), availableSize.Height);
        var columns = CreateTracks(ColumnDefinitions.Cast<WclGridDefinition>(), availableSize.Width);
        if (implicitOverlay)
        {
            var desiredWidth = 0d;
            var desiredHeight = 0d;
            foreach (var child in Children.OfType<FrameworkElement>())
            {
                child.Measure(availableSize);
                if (child.Visibility == WclVisibility.Collapsed) continue;
                desiredWidth = Math.Max(desiredWidth, child.DesiredSize.Width);
                desiredHeight = Math.Max(desiredHeight, child.DesiredSize.Height);
            }
            _measuredRows = rows;
            _measuredColumns = columns;
            return new WclSize(desiredWidth, desiredHeight);
        }

        var cells = Children.OfType<FrameworkElement>()
            .Select(child => CreateCell(child, rows, columns))
            .ToArray();
        var group1 = cells.Where(x => x.Group == CellGroup.One).ToArray();
        var group2 = cells.Where(x => x.Group == CellGroup.Two).ToArray();
        var group3 = cells.Where(x => x.Group == CellGroup.Three).ToArray();
        var group4 = cells.Where(x => x.Group == CellGroup.Four).ToArray();

        MeasureGroup(group1, rows, columns);
        var hasAutoRowStarColumnDependency = group2.Length > 0 && group3.Length > 0;
        if (hasAutoRowStarColumnDependency)
        {
            // WinUI's bounded cycle break: first measure Group 2 with an infinite row constraint.
            MeasureGroup(group2, rows, columns, forceRowToInfinity: true, ignoreRowContribution: true);
            ResolveStars(columns, availableSize.Width - ColumnSpacing * Math.Max(0, columns.Count - 1));
            MeasureGroup(group3, rows, columns);
            ResolveStars(rows, availableSize.Height - RowSpacing * Math.Max(0, rows.Count - 1));
            // The second Group 2 pass contributes row requirements, but not additional column width.
            MeasureGroup(group2, rows, columns, ignoreColumnContribution: true);
        }
        else
        {
            // Group 2 contains Auto-row / Star-column children. Resolve the Star
            // columns first so width-sensitive content (for example wrapped text)
            // is measured against the actual viewport width and can contribute its
            // correct height to the Auto row. Group 3 then sees the resolved rows.
            ResolveStars(columns, availableSize.Width - ColumnSpacing * Math.Max(0, columns.Count - 1));
            MeasureGroup(group2, rows, columns);
            ResolveStars(rows, availableSize.Height - RowSpacing * Math.Max(0, rows.Count - 1));
            MeasureGroup(group3, rows, columns);
        }

        ResolveStars(columns, availableSize.Width - ColumnSpacing * Math.Max(0, columns.Count - 1));
        ResolveStars(rows, availableSize.Height - RowSpacing * Math.Max(0, rows.Count - 1));
        MeasureGroup(group4, rows, columns);
        ResolveStars(columns, availableSize.Width - ColumnSpacing * Math.Max(0, columns.Count - 1));
        ResolveStars(rows, availableSize.Height - RowSpacing * Math.Max(0, rows.Count - 1));

        _measuredRows = rows;
        _measuredColumns = columns;
        return new WclSize(TotalSize(columns, ColumnSpacing), TotalSize(rows, RowSpacing));
    }

    /// <inheritdoc />
    protected override void ArrangeOverride(WclSize finalSize)
    {
        if (_isLayoutPass) throw new InvalidOperationException("Grid layout cannot be re-entered.");
        _isLayoutPass = true;
        try { ArrangeCore(finalSize); }
        finally { _isLayoutPass = false; }
    }

    private void ArrangeCore(WclSize finalSize)
    {
        var rows = CreateTracks(RowDefinitions.Cast<WclGridDefinition>(), finalSize.Height);
        var columns = CreateTracks(ColumnDefinitions.Cast<WclGridDefinition>(), finalSize.Width);
        if (RowDefinitions.Count == 0 && ColumnDefinitions.Count == 0)
        {
            foreach (var child in Children.OfType<FrameworkElement>()) child.Arrange(ArrangedRect);
            return;
        }

        RestoreMeasuredTrackState(columns, _measuredColumns);
        RestoreMeasuredTrackState(rows, _measuredRows);
        ResolveStars(columns, finalSize.Width - ColumnSpacing * Math.Max(0, columns.Count - 1));
        ResolveStars(rows, finalSize.Height - RowSpacing * Math.Max(0, rows.Count - 1));
        SetActualSizes(rows, columns);

        var columnOffsets = BuildOffsets(columns, ColumnSpacing);
        var rowOffsets = BuildOffsets(rows, RowSpacing);
        foreach (var child in Children.OfType<FrameworkElement>())
        {
            if (child.Visibility == WclVisibility.Collapsed)
            {
                child.Arrange(new WclRect(ArrangedRect.X, ArrangedRect.Y, 0, 0));
                continue;
            }

            var cell = CreateCell(child, rows, columns);
            var width = RangeSize(columns, cell.Column, cell.ColumnSpan) + ColumnSpacing * (cell.ColumnSpan - 1);
            var height = RangeSize(rows, cell.Row, cell.RowSpan) + RowSpacing * (cell.RowSpan - 1);
            child.Arrange(new WclRect(
                ArrangedRect.X + columnOffsets[cell.Column],
                ArrangedRect.Y + rowOffsets[cell.Row], width, height));
        }
    }

    private void MeasureGroup(Cell[] cells, List<Track> rows, List<Track> columns,
        bool forceRowToInfinity = false, bool ignoreRowContribution = false, bool ignoreColumnContribution = false)
    {
        foreach (var cell in cells)
        {
            if (cell.Child.Visibility == WclVisibility.Collapsed) continue;
            var width = GetAxisConstraint(columns, cell.Column, cell.ColumnSpan, ColumnSpacing);
            var height = forceRowToInfinity
                ? double.PositiveInfinity
                : GetAxisConstraint(rows, cell.Row, cell.RowSpan, RowSpacing);
            cell.Child.Measure(new WclSize(width, height));
            if (cell.ColumnSpan == 1 && !ignoreColumnContribution)
                AccumulateSingleTrack(columns[cell.Column], cell.Child.DesiredSize.Width);
            if (cell.RowSpan == 1 && !ignoreRowContribution)
                AccumulateSingleTrack(rows[cell.Row], cell.Child.DesiredSize.Height);
        }

        if (!ignoreColumnContribution || !ignoreRowContribution)
            ApplySpanRequirements(cells, rows, columns, RowSpacing, ColumnSpacing,
                ignoreRowContribution, ignoreColumnContribution);
    }

    private static void ApplySpanRequirements(Cell[] cells, List<Track> rows, List<Track> columns,
        double rowSpacing, double columnSpacing, bool ignoreRows = false, bool ignoreColumns = false)
    {
        if (!ignoreColumns)
        {
            var spans = cells.Where(x => x.ColumnSpan > 1 && x.Child.Visibility != WclVisibility.Collapsed)
                .GroupBy(x => (x.Column, x.ColumnSpan))
                .Select(g => (g.Key.Column, g.Key.ColumnSpan, Desired: g.Max(x => x.Child.DesiredSize.Width)))
                .OrderBy(x => x.ColumnSpan).ThenBy(x => x.Column);
            foreach (var span in spans)
                DistributeSpan(columns, span.Column, span.ColumnSpan,
                    Math.Max(0, span.Desired - columnSpacing * (span.ColumnSpan - 1)));
        }
        if (!ignoreRows)
        {
            var spans = cells.Where(x => x.RowSpan > 1 && x.Child.Visibility != WclVisibility.Collapsed)
                .GroupBy(x => (x.Row, x.RowSpan))
                .Select(g => (g.Key.Row, g.Key.RowSpan, Desired: g.Max(x => x.Child.DesiredSize.Height)))
                .OrderBy(x => x.RowSpan).ThenBy(x => x.Row);
            foreach (var span in spans)
                DistributeSpan(rows, span.Row, span.RowSpan,
                    Math.Max(0, span.Desired - rowSpacing * (span.RowSpan - 1)));
        }
    }

    private static void DistributeSpan(List<Track> tracks, int start, int span, double desired)
    {
        var range = tracks.Skip(start).Take(span).ToArray();
        var deficit = desired - range.Sum(x => x.Size);
        if (deficit <= 0) return;

        // WinUI prefers non-Auto definitions for span deficits. The current WCL subset
        // models this with available Max capacity; exact preferred-size ordering is deferred.
        var nonAuto = range.Where(x => x.EffectiveType != WclGridUnitType.Auto).ToArray();
        deficit = GrowTracks(nonAuto, deficit);
        if (deficit <= 0) return;

        var autos = range.Where(x => x.EffectiveType == WclGridUnitType.Auto).ToArray();
        GrowTracks(autos, deficit);
    }

    private static double GrowTracks(Track[] candidates, double deficit)
    {
        var active = candidates.Where(x => x.Maximum > x.Size).ToList();
        while (deficit > 1e-9 && active.Count > 0)
        {
            var share = deficit / active.Count;
            var consumed = 0d;
            foreach (var track in active.ToArray())
            {
                var increase = Math.Min(share, track.Maximum - track.Size);
                if (double.IsPositiveInfinity(increase)) increase = share;
                track.Size += increase;
                if (track.EffectiveType == WclGridUnitType.Star ||
                    (track.EffectiveType == WclGridUnitType.Auto && track.Length.UnitType == WclGridUnitType.Star))
                    track.Minimum = Math.Max(track.Minimum, track.Size);
                consumed += increase;
                if (track.Size >= track.Maximum - 1e-9) active.Remove(track);
            }
            if (consumed <= 1e-9) break;
            deficit -= consumed;
        }
        return Math.Max(0, deficit);
    }

    private static void AccumulateSingleTrack(Track track, double desired)
    {
        if (track.EffectiveType == WclGridUnitType.Auto)
        {
            track.Size = Math.Clamp(Math.Max(track.Size, desired), track.Minimum, track.Maximum);
            if (track.Length.UnitType == WclGridUnitType.Star)
                track.Minimum = Math.Max(track.Minimum, track.Size);
        }
    }

    private static Cell CreateCell(FrameworkElement child, List<Track> rows, List<Track> columns)
    {
        var row = Math.Min(child.GetValue(WclGridProperties.RowProperty), rows.Count - 1);
        var column = Math.Min(child.GetValue(WclGridProperties.ColumnProperty), columns.Count - 1);
        var rowSpan = Math.Min(child.GetValue(WclGridProperties.RowSpanProperty), rows.Count - row);
        var columnSpan = Math.Min(child.GetValue(WclGridProperties.ColumnSpanProperty), columns.Count - column);
        var rowHasStar = Contains(rows, row, rowSpan, WclGridUnitType.Star);
        var columnHasStar = Contains(columns, column, columnSpan, WclGridUnitType.Star);
        var rowHasAuto = Contains(rows, row, rowSpan, WclGridUnitType.Auto);
        var columnHasAuto = Contains(columns, column, columnSpan, WclGridUnitType.Auto);
        var group = !rowHasStar && !columnHasStar ? CellGroup.One
            : rowHasStar && columnHasAuto && !columnHasStar ? CellGroup.Two
            : rowHasAuto && !rowHasStar && columnHasStar ? CellGroup.Three
            : CellGroup.Four;
        return new Cell(child, row, column, rowSpan, columnSpan, group);
    }

    private static bool Contains(List<Track> tracks, int start, int span, WclGridUnitType type) =>
        tracks.Skip(start).Take(span).Any(x => x.EffectiveType == type);

    private static double GetAxisConstraint(List<Track> tracks, int start, int span, double spacing)
    {
        var range = tracks.Skip(start).Take(span).ToArray();
        if (range.Any(x => x.EffectiveType == WclGridUnitType.Auto) &&
            range.All(x => x.EffectiveType != WclGridUnitType.Star))
            return double.PositiveInfinity;
        return range.Sum(x => x.Size) + spacing * Math.Max(0, span - 1);
    }

    private static List<Track> CreateTracks(IEnumerable<WclGridDefinition> definitions, double available)
    {
        var items = definitions.ToArray();
        if (items.Length == 0)
            return [new Track(WclGridLength.Star(),
                double.IsPositiveInfinity(available) ? WclGridUnitType.Auto : WclGridUnitType.Star,
                0, 0, double.PositiveInfinity)];

        return items.Select(definition =>
        {
            var length = definition.Length;
            var effectiveType = double.IsPositiveInfinity(available) && length.UnitType == WclGridUnitType.Star
                ? WclGridUnitType.Auto : length.UnitType;
            var effectiveMaximum = Math.Max(definition.Maximum, definition.Minimum);
            var initialSize = length.UnitType == WclGridUnitType.Pixel
                ? Math.Clamp(length.Value, definition.Minimum, effectiveMaximum)
                : definition.Minimum;
            return new Track(length, effectiveType, initialSize, definition.Minimum, effectiveMaximum);
        }).ToList();
    }

    private static void ResolveStars(List<Track> tracks, double available)
    {
        if (double.IsPositiveInfinity(available)) return;
        var stars = tracks.Where(x => x.EffectiveType == WclGridUnitType.Star).ToArray();
        if (stars.Length == 0) return;
        var fixedSize = tracks.Where(x => x.EffectiveType != WclGridUnitType.Star).Sum(x => x.Size);
        var remaining = Math.Max(0, available - fixedSize);
        var active = stars.ToList();
        var assigned = new Dictionary<Track, double>();

        while (active.Count > 0)
        {
            var weight = active.Sum(x => x.Length.Value);
            if (weight <= 0)
            {
                foreach (var track in active) assigned[track] = track.Minimum;
                break;
            }

            var changed = false;
            foreach (var track in active.ToArray())
            {
                var proposed = remaining * track.Length.Value / weight;
                if (proposed < track.Minimum)
                {
                    assigned[track] = track.Minimum;
                    remaining = Math.Max(0, remaining - track.Minimum);
                    active.Remove(track);
                    changed = true;
                }
                else if (proposed > track.Maximum)
                {
                    assigned[track] = track.Maximum;
                    remaining = Math.Max(0, remaining - track.Maximum);
                    active.Remove(track);
                    changed = true;
                }
            }
            if (changed) continue;
            foreach (var track in active)
                assigned[track] = Math.Clamp(remaining * track.Length.Value / weight, track.Minimum, track.Maximum);
            break;
        }

        foreach (var track in stars)
            track.Size = assigned.GetValueOrDefault(track, track.Minimum);
    }

    private static void RestoreMeasuredTrackState(List<Track> arranged, List<Track> measured)
    {
        for (var i = 0; i < Math.Min(arranged.Count, measured.Count); i++)
        {
            if (arranged[i].EffectiveType == WclGridUnitType.Auto ||
                arranged[i].EffectiveType == WclGridUnitType.Pixel)
                arranged[i].Size = measured[i].Size;
            if (arranged[i].EffectiveType == WclGridUnitType.Star)
                arranged[i].Minimum = measured[i].Minimum;
        }
    }

    private void SetActualSizes(List<Track> rows, List<Track> columns)
    {
        for (var i = 0; i < ColumnDefinitions.Count; i++) ColumnDefinitions[i].SetActualSize(columns[i].Size);
        for (var i = 0; i < RowDefinitions.Count; i++) RowDefinitions[i].SetActualSize(rows[i].Size);
    }

    private static double TotalSize(List<Track> tracks, double spacing) =>
        tracks.Sum(x => x.Size) + spacing * Math.Max(0, tracks.Count - 1);

    private static double RangeSize(List<Track> tracks, int start, int span) =>
        tracks.Skip(start).Take(span).Sum(x => x.Size);

    private static double[] BuildOffsets(List<Track> tracks, double spacing)
    {
        var offsets = new double[tracks.Count];
        var offset = 0d;
        for (var i = 0; i < tracks.Count; i++)
        {
            offsets[i] = offset;
            offset += tracks[i].Size + spacing;
        }
        return offsets;
    }

    private void EnsureDefinitionsMutable()
    {
        if (_isLayoutPass)
            throw new InvalidOperationException("Grid definitions cannot be modified during Measure or Arrange.");
    }

    private void SetSpacing(ref double field, double value)
    {
        if (!double.IsFinite(value) || value < 0) throw new ArgumentOutOfRangeException(nameof(value));
        if (field == value) return;
        field = value;
        InvalidateMeasure();
    }

    private enum CellGroup { One, Two, Three, Four }
    private sealed record Cell(FrameworkElement Child, int Row, int Column, int RowSpan, int ColumnSpan, CellGroup Group);

    private sealed class Track(WclGridLength length, WclGridUnitType effectiveType, double size,
        double minimum, double maximum)
    {
        public WclGridLength Length { get; } = length;
        public WclGridUnitType EffectiveType { get; } = effectiveType;
        public double Size { get; set; } = size;
        public double Minimum { get; set; } = minimum;
        public double Maximum { get; } = maximum;
    }
}
