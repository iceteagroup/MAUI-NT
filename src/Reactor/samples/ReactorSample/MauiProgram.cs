// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Reactor;

namespace ReactorSample;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseReactorApp<MainPage>();
        return builder.Build();
    }
}
