using Avalonia.Controls;

namespace Wcl.Controls;

/// <summary>Avalonia ComboBox that retains native selection and popup behavior.</summary>
public sealed class WclComboBox : ComboBox
{
    protected override Type StyleKeyOverride => typeof(ComboBox);
}
