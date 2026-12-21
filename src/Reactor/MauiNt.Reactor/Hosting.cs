// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Maui.Controls;
using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Hosting;
using NT.Reactor;

namespace MauiNt.Reactor;

/// <summary>Starting an application whose main page is a component.</summary>
public static class ReactorAppBuilderExtensions
{
    /// <summary>
    /// Makes <typeparamref name="TComponent"/> the application: its render is the main window's page (a
    /// <c>ContentPage()</c>, a <c>NavigationPage()</c>, a <c>Shell()</c>...). In <c>MauiProgram.CreateMauiApp</c>, in place
    /// of <c>UseMauiApp&lt;App&gt;()</c>.
    /// </summary>
    public static MauiAppBuilder UseReactorApp<TComponent>(this MauiAppBuilder builder, Action<Application>? configure = null)
        where TComponent : VisualNode, new()
    {
        builder.UseMauiApp(_ =>
        {
            var app = new ReactorApplication(() => new TComponent());
            configure?.Invoke(app);
            return app;
        });
        return builder;
    }
}

/// <summary>The application <see cref="ReactorAppBuilderExtensions.UseReactorApp"/> runs: each window shows a root
/// rendered from the component.</summary>
public class ReactorApplication(Func<VisualNode> create) : Application
{
    protected override Window CreateWindow(Microsoft.Maui.IActivationState? activationState)
    {
        var window = new Window();
        var root = ReactorHosting.CreateRoot(Dispatcher, native => window.Page = native as Page
            ?? new ContentPage { Content = native as View });
        root.Render(create());
        return window;
    }
}

/// <summary>A view that shows a tree of nodes inside ordinary MAUI content (a XAML page), so an application can adopt
/// NT Reactor one view at a time.</summary>
public class ReactorView : ContentView
{
    private ReactorRoot? _root;
    private VisualNode? _node;

    /// <summary>The node shown. Setting it renders it, reconciled with the previous one.</summary>
    public VisualNode? Node
    {
        get => _node;
        set
        {
            _node = value;
            _root ??= ReactorHosting.CreateRoot(Dispatcher, native => Content = native as View);
            _root.Render(value);
        }
    }
}

/// <summary>Pages pushed and popped from a component: <c>await Navigator.PushAsync(new DetailsPage { Props = { Id = 3 } })</c>.</summary>
public static class Navigator
{
    /// <summary>Renders <paramref name="page"/> (a component whose render is a page) in a root of its own and pushes it on
    /// the navigation stack of the current page.</summary>
    public static async Task PushAsync(VisualNode page, bool animated = true)
    {
        var navigation = CurrentNavigation();
        Page? native = null;
        var root = ReactorHosting.CreateRoot(Application.Current!.Dispatcher, n => native = n as Page);
        root.Render(page);
        if (native is null)
            throw new InvalidOperationException("The node pushed does not render a page.");
        native.Disappearing += (_, _) => { if (!navigation.NavigationStack.Contains(native)) root.Unmount(); };
        await navigation.PushAsync(native, animated);
    }

    /// <summary>Pops the current page.</summary>
    public static Task PopAsync(bool animated = true) => CurrentNavigation().PopAsync(animated);

    private static INavigation CurrentNavigation()
    {
        var page = Application.Current?.Windows.FirstOrDefault()?.Page ?? throw new InvalidOperationException("No window.");
        return page switch
        {
            Shell shell => shell.Navigation,
            NavigationPage nav => nav.Navigation,
            _ => page.Navigation,
        };
    }
}

internal static class ReactorHosting
{
    public static ReactorRoot CreateRoot(IDispatcher? dispatcher, Action<object?> setNative) =>
        new(action =>
        {
            if (dispatcher is null || !dispatcher.Dispatch(action))
                action();
        }, setNative);
}
