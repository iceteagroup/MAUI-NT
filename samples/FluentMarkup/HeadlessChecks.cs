// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;

namespace FluentMarkup;

/// <summary>
/// <c>FluentMarkup --headless-test</c>: drives the app with <see cref="HeadlessApp"/> as an application's own UI tests
/// would (docs/TESTING.md). Prints one line per check; exits with 0 when all pass.
/// </summary>
static class HeadlessChecks
{
	public static int Run()
	{
		var failed = 0;
		void Check(string name, bool ok)
		{
			Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {name}");
			failed += ok ? 0 : 1;
		}

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
		{
			Check("the app's first window is shown", app.Windows.Count == 1 && app.Windows[0].Page is MainPage);
			ShellColorChecks.Run(app, Check);

			var name = new Entry { AutomationId = "NameEntry", WidthRequest = 240 };
			var status = new Label { AutomationId = "Status" };
			var ok = new Button { AutomationId = "OkButton", Text = "OK" };
			ok.Clicked += (_, _) => status.Text = "Hello, " + name.Text;
			var fail = new Button { AutomationId = "FailButton", Text = "Fail" };
			fail.Clicked += (_, _) => throw new InvalidOperationException("handler failed");
			var window = app.Show(new ContentPage { Content = new VerticalStackLayout { Padding = 16, Spacing = 8, Children = { name, ok, fail, status } } });
			Check("Show opens a window", app.Windows.Count == 2);
			TabColorChecks.Run(app, Check);

			app.Type("NameEntry", "Linus");
			Check("Type types into the entry", app.Find<Entry>("NameEntry").Text == "Linus");
			SwipeEventChecks.Run(app, Check);
			app.Click("OkButton");
			Check("Click runs the handler", app.Find<Label>("Status").Text == "Hello, Linus");
			ToolbarThemeChecks.Run(app, Check);
			ToolbarBadgeChecks.Run(app, Check);

			try
			{
				app.Click("FailButton");
				Check("a handler's exception fails the click", false);
			}
			catch (InvalidOperationException e)
			{
				Check("a handler's exception fails the click", e.Message == "handler failed");
			}

			PanOverListChecks.Run(app, Check);
			var ticked = false;
			window.Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(30), () => ticked = true);
			app.WaitUntil(() => ticked);
			Check("WaitUntil runs delayed work", ticked);
			CarouselPositionChecks.Run(app, Check);

			FlyoutMenuButtonChecks.Run(app, Check);
			var frameTimes = 0;
			using (var listener = new System.Diagnostics.Metrics.MeterListener())
			{
				listener.InstrumentPublished = (instrument, l) =>
				{
					if (instrument.Meter.Name == MauiNt.Platform.Diagnostics.PlatformTelemetry.Name && instrument.Name == "ui.frame.duration")
						l.EnableMeasurementEvents(instrument);
				};
				listener.SetMeasurementEventCallback<double>((_, _, _, _) => frameTimes++);
				listener.Start();
				status.Text = "Redrawn";
				app.Screenshot(window);
				app.WaitUntil(() => frameTimes > 0, TimeSpan.FromSeconds(2));
			}
			Check("the MauiNt meter records frame times", frameTimes > 0);
			SwipeRevealChecks.Run(app, Check);

			var png = app.Screenshot(window);
			Check("Screenshot is a PNG", png.Length > 100 && png[1] == (byte)'P' && png[2] == (byte)'N' && png[3] == (byte)'G');
			EmptyViewSizeChecks.Run(app, Check);
			Check("Find throws for a missing element", Throws(() => app.Find("Missing")));
			NavBarShadowChecks.Run(app, Check);

			// Hot reload rebuilds the shown IMarkupView (the main page) and keeps its view model.
			var main = (MainPage)app.Windows[0].Page!;
			var oldContent = main.Content;
			ViewCaptureChecks.Run(app, Check);
			WebCaptureChecks.Run(app, Check);
			var rebuilt = false;
			Action<Type[]?> onUpdated = _ => rebuilt = true;
			MauiNt.Markup.MarkupHotReload.Updated += onUpdated;
			// As the runtime calls it: by reflection, from the MetadataUpdateHandler attribute.
			typeof(MauiNt.Markup.MarkupHotReload).GetMethod("UpdateApplication", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!.Invoke(null, [new[] { typeof(MainPage) }]);
			app.DoEvents();
			MauiNt.Markup.MarkupHotReload.Updated -= onUpdated;
			Check("hot reload rebuilds the page", rebuilt && main.Content is Grid && !ReferenceEquals(oldContent, main.Content) && main.BindingContext is CustomerViewModel);

			FocusSelectionChecks.Run(app, Check);
		}

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			AnimationChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			MotionChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			RefreshSpinnerChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			CollectionSyncChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			ClipHitTestChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			WindowChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			TouchChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			WebNavigationChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			WebCookieChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			WebPermissionChecks.Run(app, Check);

		PhoneWebChecks.Run(Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			ShellChromeChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			SwipeItemChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			ItemsUpdateChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			ControlPropertyChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			WindowPropertyChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			WindowUnloadChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			ClosedViewMemoryChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			ClosedFocusMemoryChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			RowHeightChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			NestedFlexChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			FlatGroupChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			LayerChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			ScrollTapChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			ItemGestureChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			QueryFieldsChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			ItemsUpdatingScrollChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			LongListChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			LoadMoreChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			LongPressChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			SchedulerHoursChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			CalendarChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			SceneViewChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			SwipeRowChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			TreeViewChecks.Run(app, Check);

		TreeDataGridSourceChecks.Run(Check);
		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			TreeDataGridChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			LookupBoxChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			SingleDashChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			CarouselLoopChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			ShellSearchChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			OutlineChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			PopupShadowChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			DashChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			CanvasResetChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			ChatBoxTimeFormatChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			ZeroScaleChecks.Run(app, Check);

		using (var again = HeadlessApp.Start(Program.CreateMauiApp))
			Check("Dispose closed the window; Start joins the running app", again.Windows.Count == 1);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			ItemBindingContextChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			ModernSemanticsChecks.Run(app, Check);

		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
			MaterialChecks.Run(app, Check);

		Console.WriteLine(failed == 0 ? "Headless checks: OK" : $"Headless checks: {failed} FAILED");
		return failed == 0 ? 0 : 1;
	}

	static bool Throws(Action action)
	{
		try
		{
			action();
			return false;
		}
		catch (InvalidOperationException)
		{
			return true;
		}
	}
}
