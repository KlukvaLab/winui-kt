using Avalonia.Controls;

namespace Wcl.Controls;

/// <summary>
/// WCL's Button customization point. It deliberately inherits Avalonia's public Button
/// implementation so pointer, keyboard, focus and disabled behavior stay native to Avalonia.
/// </summary>
public sealed class WclButton : Button
{
}
