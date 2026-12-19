// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Runtime.CompilerServices;

// The host applies the theme (Application.ThemeMode); the modern controls and MCP read it.
[assembly: InternalsVisibleTo("MauiNt")]
[assembly: InternalsVisibleTo("MauiNt.Modern")]
