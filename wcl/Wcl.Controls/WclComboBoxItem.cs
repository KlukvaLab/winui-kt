using Avalonia.Controls;

namespace Wcl.Controls;

/// <summary>Native item container used by WCL's static ComboBox item subset.</summary>
public sealed class WclComboBoxItem : ComboBoxItem
{
    protected override Type StyleKeyOverride => typeof(ComboBoxItem);
}
