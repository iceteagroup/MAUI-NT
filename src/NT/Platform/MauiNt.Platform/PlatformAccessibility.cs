// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using MauiNt.Platform.Windowing;

namespace MauiNt.Platform;

/// <summary>
/// Accessibility (docs/ACCESSIBILITY.md): the backends call <see cref="EnsureDesktopBridge"/> on the UI thread when they
/// create their first window. It loads the <c>MauiNt.Accessibility</c> assembly when the application ships it and starts
/// its bridge: AT-SPI2 on Linux, UI Automation on Windows (<see cref="Win32GetObject"/>), NSAccessibility on macOS
/// (<see cref="MacOS"/>), and the tree for TalkBack and VoiceOver on Android and iOS (<see cref="Mobile"/>).
/// </summary>
/// <remarks>
/// The bridge assembly references MauiNt.Drawn (it reads the drawn scene's semantics), so backends reach it by
/// name. <c>MAUINT_ACCESSIBILITY=0</c> (or the <c>MauiNt.Accessibility</c> AppContext switch set to false) turns it off.
/// </remarks>
public static class PlatformAccessibility
{
    private const string AssemblyName = "MauiNt.Accessibility";
    private static int s_started;

    /// <summary>Gets the started desktop bridge, or null.</summary>
    public static IDisposable? DesktopBridge { get; private set; }

    /// <summary>
    /// Windows: answers <c>WM_GETOBJECT</c> for a platform window with the toolkit's UI Automation provider of its content, as
    /// <c>HwndTarget</c> does. Arguments: the window's client (the toolkit's presentation source), the window handle,
    /// <c>wParam</c> and <c>lParam</c>; returns the message result (0 when there is no provider). Set by the bridge;
    /// called on the window's UI thread.
    /// </summary>
    public static Func<IPlatformWindowClient, IntPtr, IntPtr, IntPtr, IntPtr>? Win32GetObject { get; set; }

    /// <summary>
    /// macOS: answers AppKit's accessibility questions about a platform window's content view (<c>NSView</c>) with
    /// NSAccessibility elements of the toolkit's automation peers (docs/ACCESSIBILITY.md). Set by the bridge; called on the main
    /// thread (the window's UI thread).
    /// </summary>
    public static IMacAccessibility? MacOS { get; set; }

    /// <summary>Android and iOS: the accessibility tree of the windows, for the backend's host view. Set by the bridge.</summary>
    public static IMobileAccessibility? Mobile { get; set; }

    /// <summary>
    /// Gets or sets the page of the browser backend: what the ARIA bridge writes the accessible elements to. Null on the
    /// other backends.
    /// </summary>
    public static IPageAccessibility? Page { get; set; }

    /// <summary>Gets whether accessibility is turned off by the application or the environment.</summary>
    public static bool IsDisabled =>
        (AppContext.TryGetSwitch(AssemblyName, out bool enabled) && !enabled)
        || Environment.GetEnvironmentVariable("MAUINT_ACCESSIBILITY") is "0" or "false" or "off";

    /// <summary>
    /// Starts the accessibility bridge once (UI thread). Does nothing when it is turned off or the
    /// application does not ship <c>MauiNt.Accessibility</c>; never throws.
    /// </summary>
    public static void EnsureDesktopBridge()
    {
        if (System.Threading.Interlocked.Exchange(ref s_started, 1) != 0 || IsDisabled)
        {
            return;
        }

        try
        {
            Type? type = FindBridgeType();
            if (type is not null && Activator.CreateInstance(type) is IDesktopAccessibilityBridgeFactory factory)
            {
                DesktopBridge = factory.Start();
            }
        }
        catch (Exception e)
        {
            Console.Error.WriteLine("MAUI NT: the accessibility bridge did not start: " + e.Message);
        }
    }

    [return: DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)]
    private static Type? FindBridgeType()
    {
        Assembly assembly;
        try
        {
            assembly = Assembly.Load(new AssemblyName(AssemblyName));
        }
        catch (Exception e) when (e is System.IO.FileNotFoundException or System.IO.FileLoadException or BadImageFormatException)
        {
            return null;
        }

        return assembly.GetCustomAttributes<MauiNtAccessibilityBridgeAttribute>().FirstOrDefault()?.FactoryType;
    }
}

/// <summary>
/// The NSAccessibility side of a macOS platform window's content view (<see cref="PlatformAccessibility.MacOS"/>). The
/// arguments are the window's client (the toolkit's presentation source) and its content view; results are Objective-C
/// objects (autoreleased) or zero.
/// </summary>
public interface IMacAccessibility
{
    /// <summary><c>accessibilityChildren</c> of the view: an <c>NSArray</c> of the elements of the window's content.</summary>
    nint GetChildren(IPlatformWindowClient client, nint view);

    /// <summary><c>accessibilityHitTest:</c> at a point in Cocoa screen coordinates (points from the bottom left).</summary>
    nint HitTest(IPlatformWindowClient client, nint view, double x, double y);

    /// <summary><c>accessibilityFocusedUIElement</c>: the element with the keyboard focus, or the view.</summary>
    nint GetFocusedElement(IPlatformWindowClient client, nint view);
}

/// <summary>
/// The page's side of accessibility (the browser backend's script): elements with ARIA roles over the canvas of each
/// window. The bridge sends them while <see cref="IsEnabled"/>; UI thread only.
/// </summary>
public interface IPageAccessibility
{
    /// <summary>Whether the page serves assistive technologies: the user, or the application, turned it on.</summary>
    bool IsEnabled { get; }

    /// <summary>Raised when <see cref="IsEnabled"/> changed; the page has no elements then.</summary>
    event Action? EnabledChanged;

    /// <summary>An assistive technology activated (true) or focused (false) the element of a window's node: window, node, activated.</summary>
    event Action<int, int, bool>? Performed;

    /// <summary>The page window of a window client: its id, the CSS pixels per logical unit, and whether a modal window blocks it. False: none.</summary>
    bool TryGetWindow(IPlatformWindowClient client, out int window, out double css, out bool blocked);

    /// <summary>Sends the elements of a window that changed (JSON).</summary>
    void Update(int window, string changes);

    /// <summary>Tells which element has the keyboard focus (0: none in the window).</summary>
    void SetFocus(int window, int node);

    /// <summary>Hides a window behind a modal one from assistive technologies, or shows it again.</summary>
    void SetBlocked(int window, bool blocked);

    /// <summary>Removes the elements of a window.</summary>
    void Remove(int window);

    /// <summary>Has a text spoken.</summary>
    void Announce(string text, bool assertive);
}

/// <summary>Starts a desktop accessibility bridge (implemented by <c>MauiNt.Accessibility</c>).</summary>
public interface IDesktopAccessibilityBridgeFactory
{
    /// <summary>Starts the bridge on the calling UI thread; returns it (dispose to stop), or null when there is none.</summary>
    IDisposable? Start();
}

/// <summary>Declares the <see cref="IDesktopAccessibilityBridgeFactory"/> of an accessibility bridge assembly.</summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class MauiNtAccessibilityBridgeAttribute : Attribute
{
    /// <summary>Initializes a new instance of the <see cref="MauiNtAccessibilityBridgeAttribute"/> class.</summary>
    public MauiNtAccessibilityBridgeAttribute([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] Type factoryType) => FactoryType = factoryType;

    /// <summary>Gets the factory type; it needs a public parameterless constructor.</summary>
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)]
    public Type FactoryType { get; }
}
