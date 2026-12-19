// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Maui.Controls;

// The modern controls are used without a prefix, like MAUI's own (<KpiPanel/>, <ChartView/>), and also under their
// own namespace URI for tools that want one.
[assembly: XmlnsDefinition("http://schemas.microsoft.com/dotnet/2021/maui", "MauiNt.Modern")]
[assembly: XmlnsDefinition("http://schemas.iceteagroup.com/maui-nt/modern", "MauiNt.Modern")]
[assembly: Microsoft.Maui.Controls.XmlnsPrefix("http://schemas.iceteagroup.com/maui-nt/modern", "m")]
