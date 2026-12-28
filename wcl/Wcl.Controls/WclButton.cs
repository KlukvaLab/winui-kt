using Avalonia.Controls;

namespace Wcl.Controls;

/// <summary>
/// WCL's Button customization point. It deliberately reuses Avalonia's Button style
/// so pointer, keyboard, focus and disabled behavior stay native to Avalonia.
/// </summary>
public sealed class WclButton : Button
{
    protected override Type StyleKeyOverride => typeof(Button);
}
