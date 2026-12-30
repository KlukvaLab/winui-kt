using Wcl.IR;

namespace Wcl.Avalonia;

/// <summary>Bounds the complete IR graph before recursive backend materialization begins.</summary>
internal static class WclBuildTreeValidator
{
    internal const int MaximumDepth = 128;
    internal const int MaximumNodes = 100_000;

    public static void Validate(WclElement root)
    {
        ArgumentNullException.ThrowIfNull(root);
        var pending = new Stack<(WclElement? Element, int Depth, bool Exit)>();
        var active = new HashSet<WclElement>(ReferenceEqualityComparer.Instance);
        pending.Push((root, 1, false));
        var count = 0;

        while (pending.TryPop(out var entry))
        {
            var element = entry.Element;
            if (element is null)
                continue;
            if (entry.Exit)
            {
                active.Remove(element);
                continue;
            }

            if (!active.Add(element))
                throw new WclException("The WCL IR graph contains a cycle and cannot be materialized.", element.Source);
            if (entry.Depth > MaximumDepth)
                throw new WclException($"WCL visual and template nesting cannot exceed {MaximumDepth} levels.", element.Source);
            if (++count > MaximumNodes)
                throw new WclException($"WCL build input cannot contain more than {MaximumNodes} element occurrences.", element.Source);

            pending.Push((element, entry.Depth, true));
            foreach (var child in element.Children)
                pending.Push((child, entry.Depth + 1, false));

            foreach (var propertyElement in element.PropertyElements)
            {
                foreach (var item in propertyElement.Items)
                    pending.Push((item, entry.Depth + 1, false));

                if (propertyElement.DataTemplate is { } dataTemplate)
                {
                    foreach (var visualRoot in dataTemplate.VisualRoots)
                        pending.Push((visualRoot, entry.Depth + 1, false));
                }

                if (propertyElement.ControlTemplate is { } controlTemplate)
                    pending.Push((controlTemplate.VisualRoot, entry.Depth + 1, false));
            }
        }
    }
}
