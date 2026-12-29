using Avalonia.Controls;

namespace Wcl.Controls;

/// <summary>A native Avalonia CheckBox that selects WCL-owned theme styles.</summary>
public sealed class WclCheckBox : CheckBox
{
    protected override Type StyleKeyOverride => typeof(WclCheckBox);
}
