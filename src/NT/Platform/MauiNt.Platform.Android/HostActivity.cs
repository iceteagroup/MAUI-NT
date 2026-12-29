// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using Android.App;
using Android.OS;
using Android.Runtime;
using Android.Views;

namespace MauiNt.Platform.Android;

/// <summary>
/// An Activity that hosts an NT application, whatever its toolkit (MAUI NT, docs/ANDROID.md): it creates the
/// <see cref="AndroidHostView"/> and the <see cref="AndroidPlatform"/>, selects the platform, starts the UI thread once
/// the view has its size and calls <see cref="RunApplication"/> there, which runs the application's loop until it quits
/// (MAUI NT: <c>the generated entry point</c>); the activity finishes then. It draws edge to edge (the
/// windows lay out inside the system bars, the display cutout and the soft keyboard), shows the soft keyboard while an
/// element that takes text has the focus (<see cref="MauiNt.Platform.Web.IPageToolkit"/>) and keeps it in view, routes
/// Back to the platform (popups and dialogs close), and maps the lifecycle: pause and resume deactivate and activate
/// the active window, stop and start stop and resume rendering, and low memory drops the frames of hidden windows.
/// </summary>
/// <remarks>
/// Declare the activity with <c>ConfigurationChanges</c> for orientation and screen size so that a rotation resizes
/// the windows instead of recreating the activity. The application lives as long as the process: an activity created
/// again (after Back, or by the system) shows the same windows.
/// </remarks>
[System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
public abstract class HostActivity : Activity
{
    private static AndroidPlatform? s_platform;
    private static bool s_started;

    /// <summary>Gets the platform.</summary>
    protected AndroidPlatform Platform => s_platform!;

    /// <summary>The platform of the process, once an activity created it (scheduled notifications check that the app runs).</summary>
    internal static AndroidPlatform? CurrentPlatform => s_platform;

    /// <summary>Gets the view that shows the windows.</summary>
    protected AndroidHostView? HostView { get; private set; }

    /// <summary>Runs the application on the UI thread (the screen has its size) until it quits.</summary>
    protected abstract void RunApplication();

    /// <inheritdoc/>
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        DrawEdgeToEdge();
        RegisterBackCallback();
        var view = new AndroidHostView(this);
        HostView = view;
        SetContentView(view);
        HandleIntent(Intent, launch: savedInstanceState is null);
        if (s_platform is { } existing)
        {
            // The activity was created again while the process lived on: the application shows in the new view.
            existing.CurrentActivity = this;
            existing.AttachView(view);
            existing.ApplyStatusBar();
            return;
        }

        AndroidPlatform platform = new(view);
        platform.CurrentActivity = this;
        s_platform = platform;
        PlatformServices.Use(platform);
        view.SizeChanged += () =>
        {
            if (s_started || view.Width <= 0 || view.Height <= 0)
            {
                return;
            }

            s_started = true;
            platform.OnViewSizeChanged(view.Width, view.Height);
            platform.StartUiThread(RunApplication);
        };
    }

    // Edge to edge: transparent system bars over the view; the platform lays the windows out inside the insets.
    private void DrawEdgeToEdge()
    {
        if (Window is not { } window)
        {
            return;
        }

        window.SetSoftInputMode(SoftInput.AdjustResize | SoftInput.StateHidden);
        window.AddFlags(WindowManagerFlags.DrawsSystemBarBackgrounds);
        window.SetStatusBarColor(global::Android.Graphics.Color.Transparent);
        window.SetNavigationBarColor(global::Android.Graphics.Color.Transparent);
        if (Build.VERSION.SdkInt >= BuildVersionCodes.P && window.Attributes is { } attributes)
        {
            attributes.LayoutInDisplayCutoutMode = LayoutInDisplayCutoutMode.ShortEdges;
            window.Attributes = attributes;
        }

        if (Build.VERSION.SdkInt >= BuildVersionCodes.R)
        {
            window.SetDecorFitsSystemWindows(false);
        }
        else
        {
#pragma warning disable CS0618, CA1422 // System UI visibility flags: the API for Android 5 to 10.
            window.DecorView.SystemUiVisibility = (StatusBarVisibility)(SystemUiFlags.LayoutStable | SystemUiFlags.LayoutFullscreen | SystemUiFlags.LayoutHideNavigation);
#pragma warning restore CS0618, CA1422
        }
    }

    /// <inheritdoc/>
    protected override void OnActivityResult(int requestCode, [GeneratedEnum] Result resultCode, global::Android.Content.Intent? data)
    {
        // The document pickers of OpenFileDialog, SaveFileDialog and OpenFolderDialog (AndroidDialogs), and the pickers,
        // camera and composers of Microsoft.Maui.Controls.Device (AndroidDevice).
        if (!AndroidDialogs.OnActivityResult(requestCode, resultCode, data)
            && s_platform?.DeviceFeatures.OnActivityResult(requestCode, resultCode, data) != true)
        {
            base.OnActivityResult(requestCode, resultCode, data);
        }
    }

    /// <inheritdoc/>
    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, [GeneratedEnum] global::Android.Content.PM.Permission[] grantResults)
    {
        // Device.Permissions (AndroidPermissions): the user answered the system prompt.
        if (s_platform?.DeviceFeatures.OnRequestPermissionsResult(requestCode) != true)
        {
            base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        }
    }

    /// <inheritdoc/>
    protected override void OnNewIntent(global::Android.Content.Intent? intent)
    {
        base.OnNewIntent(intent);
        Intent = intent;
        HandleIntent(intent, launch: false);
    }

    /// <summary>
    /// The intent the activity was started or resumed with: deep links (ACTION_VIEW, declared by the application's
    /// intent filters) and taps on notifications, reported to <c>Device.AppLinks</c>, <c>Device.LocalNotification</c>
    /// and (notifications of a push provider) <c>Device.PushNotifications</c>.
    /// </summary>
    private static void HandleIntent(global::Android.Content.Intent? intent, bool launch)
    {
        if (intent is null)
        {
            return;
        }

        if (AndroidNotifications.From(intent) is { } notification)
        {
            // Once: a recreated activity gets the same intent again.
            intent.RemoveExtra(AndroidNotifications.ExtraId);
            PlatformDeviceEvents.RaiseNotificationResponded(notification.Id, notification.Title, notification.Body, notification.Data);
        }

        if (AndroidPushNotifications.FromIntent(intent) is { } push)
        {
            intent.RemoveExtra(AndroidPushNotifications.MessageIdExtra);
            PlatformDeviceEvents.RaisePushNotificationTapped(push, launch);
        }

        if (intent.GetStringExtra(AndroidAppShortcuts.ExtraId) is { Length: > 0 } shortcut)
        {
            intent.RemoveExtra(AndroidAppShortcuts.ExtraId);
            PlatformDeviceEvents.RaiseAppShortcutActivated(shortcut, launch);
        }

        if (intent.Action == global::Android.Content.Intent.ActionView && intent.DataString is { } data)
        {
            AndroidAppLinks.OnLink(data, launch);
        }
    }

    /// <inheritdoc/>
    protected override void OnStart()
    {
        base.OnStart();
        s_platform?.OnVisible(true);
    }

    /// <inheritdoc/>
    protected override void OnResume()
    {
        base.OnResume();
        if (s_platform is { } platform)
        {
            platform.CurrentActivity = this;
            platform.OnResumed(true);
        }
    }

    /// <inheritdoc/>
    protected override void OnPause()
    {
        s_platform?.OnResumed(false);
        base.OnPause();
    }

    /// <inheritdoc/>
    protected override void OnStop()
    {
        s_platform?.OnVisible(false);
        base.OnStop();
    }

    /// <inheritdoc/>
    protected override void OnDestroy()
    {
        if (s_platform is { } platform && platform.CurrentActivity == this)
        {
            platform.CurrentActivity = null;

            // The pickers and prompts started from this activity will not answer.
            platform.DeviceFeatures.CancelPending();
        }

        if (_backCallback is not null && OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            OnBackInvokedDispatcher.UnregisterOnBackInvokedCallback(_backCallback);
            _backCallback = null;
        }

        base.OnDestroy();
        s_platform?.EndProcess();
    }

    /// <inheritdoc/>
    public override void OnTrimMemory([GeneratedEnum] global::Android.Content.TrimMemory level)
    {
        base.OnTrimMemory(level);
        s_platform?.OnTrimMemory(level >= global::Android.Content.TrimMemory.UiHidden);
    }

    /// <inheritdoc/>
    public override void OnLowMemory()
    {
        base.OnLowMemory();
        s_platform?.OnTrimMemory(true);
    }

#pragma warning disable CS0672 // OnBackPressed is obsolete on API 33+ (predictive back); this host targets API 24+.
    /// <inheritdoc/>
    public override void OnBackPressed()
    {
        bool handled = false;
        AndroidDispatcherLoop.Guard(() => handled = s_platform?.OnBack() == true);
        if (!handled)
        {
            base.OnBackPressed();
        }
    }

    // Back without MAUI NT's handling: what the system does (leave the activity, or move the task to the back).
    private void DefaultBack() => base.OnBackPressed();
#pragma warning restore CS0672

    private BackCallback? _backCallback;

    // Android 16 (API 36) no longer calls OnBackPressed for applications that target it (predictive back is on): Back
    // comes to a callback of the activity's OnBackInvokedDispatcher instead. On Android 13 to 15 the callback is only
    // used when the manifest opts in (enableOnBackInvokedCallback), and OnBackPressed otherwise: never both.
    private void RegisterBackCallback()
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            _backCallback = new BackCallback(this);
            OnBackInvokedDispatcher.RegisterOnBackInvokedCallback(global::Android.Window.IOnBackInvokedDispatcher.PriorityDefault, _backCallback);
        }
    }

    private sealed class BackCallback : Java.Lang.Object, global::Android.Window.IOnBackInvokedCallback
    {
        private readonly WeakReference<HostActivity> _activity;

        internal BackCallback(HostActivity activity) => _activity = new WeakReference<HostActivity>(activity);

        public void OnBackInvoked()
        {
            if (!_activity.TryGetTarget(out HostActivity? activity))
            {
                return;
            }

            bool handled = false;
            AndroidDispatcherLoop.Guard(() => handled = s_platform?.OnBack() == true);
            if (!handled)
            {
                activity.DefaultBack();
            }
        }
    }
}
