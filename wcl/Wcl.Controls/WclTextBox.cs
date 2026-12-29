using Avalonia.Controls;

namespace Wcl.Controls;

/// <summary>WCL's TextBox customization point; its native editing template is retained.</summary>
public sealed class WclTextBox : TextBox
{
    public WclTextBox() => Classes.Add("wcl-text-box");

    protected override Type StyleKeyOverride => typeof(TextBox);
}
