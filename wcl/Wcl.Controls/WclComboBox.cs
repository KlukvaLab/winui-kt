using Avalonia.Controls;

namespace Wcl.Controls;

/// <summary>Avalonia ComboBox with a WCL-owned visual customization class.</summary>
public sealed class WclComboBox : ComboBox
{
    public WclComboBox() => Classes.Add("wcl-combo-box");

    protected override Type StyleKeyOverride => typeof(ComboBox);
}
