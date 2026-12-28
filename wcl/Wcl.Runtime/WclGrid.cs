namespace Wcl.Runtime;

/// <summary>Framework-independent Grid with Pixel, Auto and weighted Star tracks.</summary>
public sealed class WclGrid : WclPanel
{
    private List<Track> _measuredRows = new();
    private List<Track> _measuredColumns = new();

    /// <summary>Creates an empty Grid with implicit single-cell behavior.</summary>
    public WclGrid()
    {
        RowDefinitions = new WclGridDefinitionCollection<WclRowDefinition>(InvalidateMeasure);
        ColumnDefinitions = new WclGridDefinitionCollection<WclColumnDefinition>(InvalidateMeasure);
    }

    /// <summary>Gets the ordered row definitions. An empty collection means one implicit Star row.</summary>
    public WclGridDefinitionCollection<WclRowDefinition> RowDefinitions { get; }
    /// <summary>Gets the ordered column definitions. An empty collection means one implicit Star column.</summary>
    public WclGridDefinitionCollection<WclColumnDefinition> ColumnDefinitions { get; }

    /// <inheritdoc />
    protected override WclSize MeasureOverride(WclSize availableSize)
    {
        var rows = CreateTracks(RowDefinitions.Select(x => x.Length).ToArray(), availableSize.Height);
        var columns = CreateTracks(ColumnDefinitions.Select(x => x.Length).ToArray(), availableSize.Width);
        var implicitOverlay = RowDefinitions.Count == 0 && ColumnDefinitions.Count == 0;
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

        foreach (var child in Children.OfType<FrameworkElement>())
        {
            var placement = GetPlacement(child, rows.Count, columns.Count);
            var width = GetMeasureConstraint(columns, placement.Column, placement.ColumnSpan, availableSize.Width);
            var height = GetMeasureConstraint(rows, placement.Row, placement.RowSpan, availableSize.Height);
            child.Measure(new WclSize(width, height));
            if (child.Visibility == WclVisibility.Collapsed) continue;
            AccumulateSingleTrack(rows, placement.Row, placement.RowSpan, child.DesiredSize.Height);
            AccumulateSingleTrack(columns, placement.Column, placement.ColumnSpan, child.DesiredSize.Width);
        }

        ResolveStars(columns, availableSize.Width);
        ResolveStars(rows, availableSize.Height);

        // Spanning children contribute their remaining desired size to covered tracks.
        foreach (var child in Children.OfType<FrameworkElement>())
        {
            if (child.Visibility == WclVisibility.Collapsed) continue;
            var placement = GetPlacement(child, rows.Count, columns.Count);
            if (placement.ColumnSpan > 1)
                DistributeSpan(columns, placement.Column, placement.ColumnSpan, child.DesiredSize.Width);
            if (placement.RowSpan > 1)
                DistributeSpan(rows, placement.Row, placement.RowSpan, child.DesiredSize.Height);
        }
        ResolveStars(columns, availableSize.Width);
        ResolveStars(rows, availableSize.Height);

        _measuredRows = rows;
        _measuredColumns = columns;
        return new WclSize(SumDesired(columns), SumDesired(rows));
    }

    /// <inheritdoc />
    protected override void ArrangeOverride(WclSize finalSize)
    {
        var rows = CreateTracks(RowDefinitions.Select(x => x.Length).ToArray(), finalSize.Height);
        var columns = CreateTracks(ColumnDefinitions.Select(x => x.Length).ToArray(), finalSize.Width);
        if (RowDefinitions.Count == 0 && ColumnDefinitions.Count == 0)
        {
            foreach (var child in Children.OfType<FrameworkElement>())
                child.Arrange(ArrangedRect);
            return;
        }
        RestoreMeasuredAutoSizes(columns, _measuredColumns);
        RestoreMeasuredAutoSizes(rows, _measuredRows);
        ResolveStars(columns, finalSize.Width);
        ResolveStars(rows, finalSize.Height);
        for (var i = 0; i < ColumnDefinitions.Count; i++) ColumnDefinitions[i].SetActualSize(columns[i].Size);
        for (var i = 0; i < RowDefinitions.Count; i++) RowDefinitions[i].SetActualSize(rows[i].Size);
        var columnOffsets = BuildOffsets(columns);
        var rowOffsets = BuildOffsets(rows);
        foreach (var child in Children.OfType<FrameworkElement>())
        {
            var placement = GetPlacement(child, rows.Count, columns.Count);
            var x = ArrangedRect.X + columnOffsets[placement.Column];
            var y = ArrangedRect.Y + rowOffsets[placement.Row];
            var width = RangeSize(columns, placement.Column, placement.ColumnSpan);
            var height = RangeSize(rows, placement.Row, placement.RowSpan);
            child.Arrange(new WclRect(x, y, width, height));
        }
    }

    private static List<Track> CreateTracks(WclGridLength[] definitions, double available)
    {
        if (definitions.Length == 0) definitions = [WclGridLength.Star()];
        var result = new List<Track>(definitions.Length);
        foreach (var length in definitions)
        {
            var effective = double.IsPositiveInfinity(available) && length.UnitType == WclGridUnitType.Star
                ? WclGridUnitType.Auto : length.UnitType;
            result.Add(new Track(length, effective, length.UnitType == WclGridUnitType.Pixel ? length.Value : 0));
        }
        return result;
    }

    private static double GetMeasureConstraint(List<Track> tracks, int start, int span, double available)
    {
        var range = tracks.Skip(start).Take(span).ToArray();
        if (range.Any(x => x.EffectiveType == WclGridUnitType.Auto) &&
            range.All(x => x.EffectiveType != WclGridUnitType.Star))
            return double.PositiveInfinity;
        if (double.IsPositiveInfinity(available)) return double.PositiveInfinity;
        ResolveStars(tracks, available);
        return RangeSize(tracks, start, span);
    }

    private static void AccumulateSingleTrack(List<Track> tracks, int index, int span, double desired)
    {
        if (span != 1) return;
        var track = tracks[index];
        if (track.EffectiveType == WclGridUnitType.Auto)
            track.Size = Math.Max(track.Size, desired);
    }

    private static void DistributeSpan(List<Track> tracks, int start, int span, double desired)
    {
        var range = tracks.Skip(start).Take(span).ToArray();
        var deficit = desired - range.Sum(x => x.Size);
        if (deficit <= 0) return;
        var preferred = range.Where(x => x.EffectiveType != WclGridUnitType.Auto).ToArray();
        if (preferred.Length == 0) preferred = range;
        var share = deficit / preferred.Length;
        foreach (var track in preferred) track.Size += share;
    }

    private static void RestoreMeasuredAutoSizes(List<Track> arranged, List<Track> measured)
    {
        for (var i = 0; i < Math.Min(arranged.Count, measured.Count); i++)
            if (arranged[i].EffectiveType == WclGridUnitType.Auto)
                arranged[i].Size = measured[i].Size;
    }

    private static void ResolveStars(List<Track> tracks, double available)
    {
        if (double.IsPositiveInfinity(available)) return;
        var fixedSize = tracks.Where(x => x.EffectiveType != WclGridUnitType.Star).Sum(x => x.Size);
        var stars = tracks.Where(x => x.EffectiveType == WclGridUnitType.Star).ToArray();
        var totalWeight = stars.Sum(x => x.Length.Value);
        var remaining = Math.Max(0, available - fixedSize);
        foreach (var track in stars)
            track.Size = totalWeight > 0 ? remaining * track.Length.Value / totalWeight : 0;
    }

    private static double SumDesired(List<Track> tracks) => tracks.Sum(x => x.Size);
    private static double RangeSize(List<Track> tracks, int start, int span) => tracks.Skip(start).Take(span).Sum(x => x.Size);
    private static double[] BuildOffsets(List<Track> tracks)
    {
        var offsets = new double[tracks.Count];
        var offset = 0d;
        for (var i = 0; i < tracks.Count; i++) { offsets[i] = offset; offset += tracks[i].Size; }
        return offsets;
    }

    private static (int Row, int Column, int RowSpan, int ColumnSpan) GetPlacement(FrameworkElement child, int rowCount, int columnCount)
    {
        var row = Math.Min(child.GetValue(WclGridProperties.RowProperty), rowCount - 1);
        var column = Math.Min(child.GetValue(WclGridProperties.ColumnProperty), columnCount - 1);
        var rowSpan = Math.Min(child.GetValue(WclGridProperties.RowSpanProperty), rowCount - row);
        var columnSpan = Math.Min(child.GetValue(WclGridProperties.ColumnSpanProperty), columnCount - column);
        return (row, column, rowSpan, columnSpan);
    }

    private sealed class Track(WclGridLength length, WclGridUnitType effectiveType, double size)
    {
        public WclGridLength Length { get; } = length;
        public WclGridUnitType EffectiveType { get; } = effectiveType;
        public double Size { get; set; } = size;
    }
}
