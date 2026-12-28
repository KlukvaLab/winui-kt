using Avalonia.Controls;

namespace Wcl.Controls;

/// <summary>WCL's TextBox customization point using Avalonia's native TextBox style.</summary>
public sealed class WclTextBox : TextBox
{
    protected override Type StyleKeyOverride => typeof(TextBox);
}
