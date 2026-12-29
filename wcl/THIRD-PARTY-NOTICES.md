# Third-party notices

This file records third-party projects relevant to WCL. Keep this file with source and binary distributions that include the corresponding third-party software. Each package may bring additional transitive dependencies; their notices must also be retained when redistributing those packages. The package metadata and upstream notice files remain authoritative.

## Avalonia UI

WCL's rendering backend and Preview Host use Avalonia packages, currently version `12.2.2`:

- `Avalonia`
- `Avalonia.Desktop`
- `Avalonia.Headless`
- `Avalonia.Themes.Fluent`

Project: <https://github.com/AvaloniaUI/Avalonia>
License: MIT
Copyright (c) AvaloniaUI OÜ. All rights reserved.

The Avalonia framework is licensed under the MIT License. The copyright and permission notice below is reproduced so it can accompany distributions containing Avalonia.

```text
The MIT License (MIT)

Copyright (c) AvaloniaUI OÜ All Rights Reserved

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

Upstream license: <https://github.com/AvaloniaUI/Avalonia/blob/main/licence.md>
Upstream notices for code incorporated into Avalonia: <https://github.com/AvaloniaUI/Avalonia/blob/main/NOTICE.md>

## Microsoft WinUI / Windows UI Library

Compatibility reference: <https://github.com/microsoft/microsoft-ui-xaml>
License: MIT
Copyright (c) Microsoft Corporation. All rights reserved.

WCL currently treats WinUI as a behavioral and XAML compatibility reference. It does **not** link `Microsoft.UI.Xaml`, bundle the WinUI runtime, or copy/adapt source files from the Microsoft WinUI repository. Therefore this entry is an attribution of the upstream compatibility reference, not a claim that Microsoft source code is incorporated into WCL. If code or other copyrightable material is later copied or adapted from WinUI, retain the original file-level copyright/license notices and include the applicable upstream license and notices with the distribution.

Upstream license: <https://github.com/microsoft/microsoft-ui-xaml/blob/main/LICENSE>
Upstream third-party notices: <https://github.com/microsoft/microsoft-ui-xaml/blob/main/NOTICE.md>

For clarity, the upstream WinUI repository's MIT license notice is reproduced here as a reference to the compatibility target. It does not mean that WinUI implementation code is bundled in WCL.

```text
MIT License

Copyright (c) Microsoft Corporation. All rights reserved.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE
```

## Scope and maintenance

This is not yet a complete inventory of every dependency used by the whole `winui-kt` repository. WCL's direct NuGet package versions are declared in `Directory.Packages.props`. Before publishing a self-contained application or installer, generate and review a complete third-party license inventory for all direct and transitive runtime dependencies, and include each required notice in the published package.
