// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using CoreGraphics;
using Foundation;
using UIKit;

namespace MauiNt.Platform.iOS;

/// <summary>
/// An application delegate that hosts an NT application, whatever its toolkit (MAUI NT, docs/IOS.md): it creates the
/// UIWindow, the root view controller with the <see cref="IosHostView"/> and the <see cref="IosPlatform"/>, selects the
/// platform, starts the UI thread once the view has its size and calls <see cref="RunApplication"/> there, which runs
/// the application's loop until it quits (MAUI NT: <c>the generated entry point</c>). The windows lay out
/// inside the safe area and above the soft keyboard; the soft keyboard shows while an element that takes text has the
/// focus (<see cref="MauiNt.Platform.Web.IPageToolkit"/>) and it is kept in view. The lifecycle maps to the platform:
/// becoming inactive and active again deactivates and activates the active window, the background stops rendering, a
/// memory warning drops the frames of hidden windows.
/// </summary>
/// <remarks>
/// The application has one window, in one scene (the package adds the scene manifest to Info.plist, see
/// <see cref="HostSceneDelegate"/>; without one, the application delegate's lifecycle): the whole screen (or the app's area in Split View, Slide Over and Stage Manager). Derive from this class, register it
/// (<c>[Register("AppDelegate")]</c>) and start it with <c>UIApplication.Main(args, null, typeof(AppDelegate))</c>.
/// </remarks>
[System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
public abstract class HostAppDelegate : UIApplicationDelegate
{
    private static IosPlatform? s_platform;
    private static bool s_started;

    /// <summary>Gets the platform.</summary>
    protected IosPlatform Platform => s_platform!;

    /// <summary>Gets the platform, once the application launched.</summary>
    public static IosPlatform? CurrentPlatform => s_platform;

    /// <summary>Gets the view that shows the windows.</summary>
    protected IosHostView? HostView { get; private set; }

    /// <summary>Gets the root view controller (status bar, orientations).</summary>
    internal NtViewController? ViewController { get; private set; }

    /// <inheritdoc/>
    public override UIWindow? Window { get; set; }

    /// <summary>Gets the launch arguments (<c>xcrun simctl launch ... --args</c>, or the scheme's arguments).</summary>
    protected static string[] Arguments => NSProcessInfo.ProcessInfo.Arguments;

    /// <summary>Runs the application on the UI thread (the screen has its size) until it quits.</summary>
    protected abstract void RunApplication();

    /// <inheritdoc/>
    public override bool FinishedLaunching(UIApplication application, NSDictionary? launchOptions)
    {
        bool scenes = HostSceneDelegate.IsEnabled;
        var controller = new NtViewController();
        ViewController = controller;
        IosHostView view = controller.HostView;
        HostView = view;

        var platform = new IosPlatform(view);
        s_platform = platform;
        PlatformServices.Use(platform);

        // Microsoft.Maui.Controls.Device: the launch link and notification, the notification center's delegate.
        platform.DeviceFeatures.OnLaunching(launchOptions);
        platform.OnAppearanceChanged(view.TraitCollection.UserInterfaceStyle == UIUserInterfaceStyle.Dark);
        IosLog.Info($"launched: {UIDevice.CurrentDevice.Model} iOS {UIDevice.CurrentDevice.SystemVersion}, screen scale {UIScreen.MainScreen.Scale}, .NET {Environment.Version}");
        view.SizeChanged += () =>
        {
            if (s_started || view.Bounds.Width <= 0 || view.Bounds.Height <= 0)
            {
                return;
            }

            s_started = true;
            platform.StartUiThread(RunApplication);
        };
        if (scenes)
        {
            // The scene shows the window. When iOS launches the application in the background (a push) there may be none:
            // the view gets its size without it.
            NSTimer.CreateScheduledTimer(1, false, _ =>
            {
                if (!s_started)
                {
                    view.SetNeedsLayout();
                    view.LayoutIfNeeded();
                }
            });
        }
        else
        {
            Show(new UIWindow(UIScreen.MainScreen.Bounds));
        }

        return true;
    }

    /// <summary>The scene connected: the window with the view, in it (again, when iOS had released the scene).</summary>
    internal UIWindow ShowInScene(UIWindowScene scene)
    {
        if (Window is { } previous)
        {
            previous.RootViewController = null;
        }

        return Show(new UIWindow(scene));
    }

    private UIWindow Show(UIWindow window)
    {
        Window = window;
        window.RootViewController = ViewController;
        window.MakeKeyAndVisible();
        return window;
    }

    /// <summary>The scene of the application's window (the scene life cycle): <see cref="HostSceneDelegate"/>.</summary>
    public override UISceneConfiguration GetConfiguration(UIApplication application, UISceneSession connectingSceneSession, UISceneConnectionOptions options)
    {
        UISceneConfiguration configuration = connectingSceneSession.Configuration;
        if (configuration.DelegateClass is not null)
        {
            return configuration; // the application's own scene manifest names a scene delegate
        }

        return new UISceneConfiguration("Default", connectingSceneSession.Role) { DelegateType = typeof(HostSceneDelegate) };
    }

    /// <summary>
    /// The user picked a shortcut of the application on the home screen (<c>Device.AppShortcuts</c>, MAUI's
    /// <c>AppActions</c>); also when it starts the application. An application that overrides it calls the base method.
    /// </summary>
    public override void PerformActionForShortcutItem(UIApplication application, UIApplicationShortcutItem shortcutItem, UIOperationHandler completionHandler)
    {
        PlatformDeviceEvents.RaiseAppShortcutActivated(shortcutItem.Type, launched: !s_started);
        completionHandler(true);
    }

    /// <summary>A custom URL scheme link (declared in Info.plist, <c>CFBundleURLTypes</c>): <c>Device.AppLinks</c>.</summary>
    public override bool OpenUrl(UIApplication app, NSUrl url, NSDictionary options)
    {
        IosAppLinks.OnLink(url.AbsoluteString, launch: false);
        return true;
    }

    /// <summary>
    /// APNs gave the device token (<c>Device.PushNotifications</c>). An application that overrides it calls the base
    /// method.
    /// </summary>
    public override void RegisteredForRemoteNotifications(UIApplication application, NSData deviceToken)
        => IosPushNotifications.OnRegistered(deviceToken);

    /// <summary>The registration with APNs failed (<c>Device.PushNotifications</c>). Overrides call the base method.</summary>
    public override void FailedToRegisterForRemoteNotifications(UIApplication application, NSError error)
        => IosPushNotifications.OnRegistrationFailed(error);

    /// <summary>
    /// A remote notification for the app: data-only pushes (<c>content-available</c>, with <c>remote-notification</c>
    /// in <c>UIBackgroundModes</c>) raise <c>Device.PushNotifications.MessageReceived</c>. Overrides call the base
    /// method (which calls <paramref name="completionHandler"/>).
    /// </summary>
    public override void DidReceiveRemoteNotification(UIApplication application, NSDictionary userInfo, Action<UIBackgroundFetchResult> completionHandler)
        => IosPushNotifications.OnRemoteNotification(application, userInfo, completionHandler);

    /// <inheritdoc/>
    public override void OnActivated(UIApplication application) => s_platform?.OnActiveChanged(true);

    /// <inheritdoc/>
    public override void OnResignActivation(UIApplication application) => s_platform?.OnActiveChanged(false);

    /// <inheritdoc/>
    public override void DidEnterBackground(UIApplication application) => s_platform?.OnVisible(false);

    /// <inheritdoc/>
    public override void WillEnterForeground(UIApplication application)
    {
        if (s_platform is { } platform)
        {
            platform.OnVisible(true);
            ((IosClipboard)platform.Clipboard).CheckForChanges();
        }
    }

    /// <inheritdoc/>
    public override void ReceiveMemoryWarning(UIApplication application) => s_platform?.OnMemoryWarning();

    /// <summary>
    /// Writes how the host view is presented (main thread): its frame, window and scene, whether its layer has
    /// contents, and how many frames were composed and presented. A diagnostic for the CI tour.
    /// </summary>
    public static void DumpPresentation()
    {
        if (s_platform is not { } platform)
        {
            IosLog.Info("presentation: no platform");
            return;
        }

        platform.RunOnMainThread(() =>
        {
            IosHostView view = platform.View;
            UIWindow? window = view.Window;
            (int composed, int presented) = view.FrameCounts;
            string scene = window?.WindowScene is { } s ? s.ActivationState.ToString() : "none";
            IosLog.Info(
                $"presentation: app {UIApplication.SharedApplication.ApplicationState}, visible {platform.IsVisible}, " +
                $"view {view.Frame.Width}x{view.Frame.Height} hidden {view.Hidden} alpha {view.Alpha}, " +
                $"window {(window is null ? "none" : $"{window.Frame.Width}x{window.Frame.Height} key {window.IsKeyWindow} hidden {window.Hidden}")}, " +
                $"scene {scene}, root {(window?.RootViewController?.View == view)}, " +
                $"contents {(view.Layer.Contents is not null)}, frames composed {composed} presented {presented}, " +
                $"windows {platform.VisibleWindows.Count}");
        });
    }
}

/// <summary>
/// The root view controller: its view is the <see cref="IosHostView"/>; the status bar's style follows the colors
/// under it (dark text on light headers), every orientation is supported, and the home indicator auto-hides only when
/// the application asks.
/// </summary>
internal sealed class NtViewController : UIViewController
{
    private UIStatusBarStyle _statusBarStyle = UIStatusBarStyle.Default;
    private bool _statusBarHidden;
    private bool? _edgeIsLight;

    /// <summary>Initializes a new instance of the <see cref="NtViewController"/> class.</summary>
    public NtViewController()
    {
        HostView = new IosHostView(UIScreen.MainScreen.Bounds);
        HostView.TopLuminanceChanged += luminance =>
        {
            _edgeIsLight = luminance > 150;
            UpdateStatusBar();
        };
    }

    /// <summary>
    /// The status bar's style and visibility (main thread): <c>Device.StatusBar</c>'s when the application set them
    /// (<see cref="IosPlatform.StatusBarTextDark"/>), else dark text over a light top edge of the windows.
    /// </summary>
    internal void UpdateStatusBar()
    {
        IosPlatform? platform = HostAppDelegate.CurrentPlatform;
        bool? dark = platform is not null ? platform.StatusBarTextDark(_edgeIsLight ?? !platform.SystemSettings.PrefersDarkTheme) : _edgeIsLight;
        UIStatusBarStyle style = dark switch { true => UIStatusBarStyle.DarkContent, false => UIStatusBarStyle.LightContent, null => UIStatusBarStyle.Default };
        bool hidden = platform?.StatusBarVisible == false;
        if (style != _statusBarStyle || hidden != _statusBarHidden)
        {
            _statusBarStyle = style;
            _statusBarHidden = hidden;
            SetNeedsStatusBarAppearanceUpdate();
        }
    }

    /// <inheritdoc/>
    public override bool PrefersStatusBarHidden() => _statusBarHidden;

    /// <summary>Gets the view that shows the windows.</summary>
    public IosHostView HostView { get; }

    /// <inheritdoc/>
    public override void LoadView() => View = HostView;

    /// <inheritdoc/>
    public override UIStatusBarStyle PreferredStatusBarStyle() => _statusBarStyle;

    /// <summary>Gets or sets the orientations the application supports (default: all).</summary>
    public UIInterfaceOrientationMask Orientations { get; set; } = UIInterfaceOrientationMask.All;

    /// <inheritdoc/>
    public override UIInterfaceOrientationMask GetSupportedInterfaceOrientations() => Orientations;

    /// <summary>Limits the application to some orientations and rotates to one of them (main thread; iOS 16 and later).</summary>
    public void RequestOrientations(UIInterfaceOrientationMask orientations)
    {
        Orientations = orientations;
        if (!OperatingSystem.IsIOSVersionAtLeast(16))
        {
            return;
        }

        SetNeedsUpdateOfSupportedInterfaceOrientations();

        // Already in one of them (a phone in portrait asked for portrait): no geometry request, which iOS 26 refuses
        // in that case (BSActionErrorDomain error 2).
        if (View?.Window?.WindowScene is { } current && ((1UL << (int)current.InterfaceOrientation) & (ulong)orientations) != 0)
        {
            return;
        }

        View?.Window?.WindowScene?.RequestGeometryUpdate(
            new UIWindowSceneGeometryPreferencesIOS(orientations),
            error => IosLog.Info($"orientation: {error.LocalizedDescription}"));
    }

    /// <inheritdoc/>
    public override void ViewDidAppear(bool animated)
    {
        base.ViewDidAppear(animated);
        HostView.BecomeFirstResponder();
    }
}
