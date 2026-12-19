using System;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Maui.Controls.Diagnostics;
using Microsoft.Maui.Controls.Handlers;
using Microsoft.Maui.Controls.Handlers.Items;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platform;


namespace Microsoft.Maui.Controls.Hosting;

public static partial class AppHostBuilderExtensions
{
	/// <summary>
	/// Configures the <see cref="MauiAppBuilder"/> to use the specified <typeparamref name="TApp"/> as the main application type.
	/// </summary>
	/// <typeparam name="TApp">The type to use as the application.</typeparam>
	/// <param name="builder">The <see cref="MauiAppBuilder"/> to configure.</param>
	/// <returns>The configured <see cref="MauiAppBuilder"/>.</returns>
	internal static MauiAppBuilder UseMauiPrimaryApp<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TApp>(this MauiAppBuilder builder)
		where TApp : class, IApplication
	{
#pragma warning disable RS0030 // Do not used banned APIs - don't want to use a factory method here
		builder.Services.TryAddSingleton<IApplication, TApp>();
#pragma warning restore RS0030
		builder.SetupDefaults();
		return builder;
	}

	/// <summary>
	/// Configures the <see cref="MauiAppBuilder"/> to use the specified <typeparamref name="TApp"/> as the main application type.
	/// </summary>
	/// <typeparam name="TApp">The type to use as the application.</typeparam>
	/// <param name="builder">The <see cref="MauiAppBuilder"/> to configure.</param>
	/// <param name="implementationFactory">A factory to create the specified <typeparamref name="TApp"/> using the services provided in a <see cref="IServiceProvider"/>.</param>
	/// <returns>The configured <see cref="MauiAppBuilder"/>.</returns>
	internal static MauiAppBuilder UseMauiPrimaryApp<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TApp>(this MauiAppBuilder builder, Func<IServiceProvider, TApp> implementationFactory)
		where TApp : class, IApplication
	{
		builder.Services.TryAddSingleton<IApplication>(implementationFactory);
		builder.SetupDefaults();
		return builder;
	}

	internal static IMauiHandlersCollection AddControlsHandlers(this IMauiHandlersCollection handlersCollection)
	{
		handlersCollection.AddHandler<CollectionView>(static _ => new CollectionViewHandler());
		handlersCollection.AddHandler<CarouselView>(static _ => new CarouselViewHandler());
		handlersCollection.AddHandler<Label>(static _ => new LabelHandler());
		handlersCollection.AddHandler<Editor>(static _ => new EditorHandler());
		handlersCollection.AddHandler<Picker>(static _ => new PickerHandler());
		handlersCollection.AddHandler<RadioButton>(static _ => new RadioButtonHandler());
		handlersCollection.AddHandler<TimePicker>(static _ => new TimePickerHandler());
		handlersCollection.AddHandler<Switch>(static _ => new SwitchHandler());
		handlersCollection.AddHandler<ProgressBar>(static _ => new ProgressBarHandler());
		handlersCollection.AddHandler<ActivityIndicator>(static _ => new ActivityIndicatorHandler());
		handlersCollection.AddHandler<Image>(static _ => new ImageHandler());
		handlersCollection.AddHandler<SearchBar>(static _ => new SearchBarHandler());
		handlersCollection.AddHandler<Slider>(static _ => new SliderHandler());
		handlersCollection.AddHandler<DatePicker>(static _ => new DatePickerHandler());
		handlersCollection.AddHandler<Entry>(static _ => new EntryHandler());
		handlersCollection.AddHandler<Application>(static _ => new ApplicationHandler());
		handlersCollection.AddHandler<BoxView>(static _ => new BoxViewHandler());
		handlersCollection.AddHandler<Button>(static _ => new ButtonHandler());
		handlersCollection.AddHandler<CheckBox>(static _ => new CheckBoxHandler());
		handlersCollection.AddHandler<GraphicsView>(static _ => new GraphicsViewHandler());
		handlersCollection.AddHandler<Layout>(static _ => new LayoutHandler());
		handlersCollection.AddHandler<ScrollView>(static _ => new ScrollViewHandler());
		handlersCollection.AddHandler<Stepper>(static _ => new StepperHandler());
		handlersCollection.AddHandler<Page>(static _ => new PageHandler());
		handlersCollection.AddHandler<WebView>(static _ => new WebViewHandler());
		handlersCollection.AddHandler<HybridWebView>(static _ => new HybridWebViewHandler());

		handlersCollection.AddHandler<Border>(static _ => new BorderHandler());
		handlersCollection.AddHandler<IContentView>(static _ => new ContentViewHandler());
		handlersCollection.AddHandler<ContentView>(static _ => new ContentViewHandler());
		handlersCollection.AddHandler<Shapes.Ellipse>(static _ => new ShapeViewHandler());
		handlersCollection.AddHandler<Shapes.Line>(static _ => new LineHandler());
		handlersCollection.AddHandler<Shapes.Path>(static _ => new PathHandler());
		handlersCollection.AddHandler<Shapes.Polygon>(static _ => new PolygonHandler());
		handlersCollection.AddHandler<Shapes.Polyline>(static _ => new PolylineHandler());
		handlersCollection.AddHandler<Shapes.Rectangle>(static _ => new RectangleHandler());
		handlersCollection.AddHandler<Shapes.RoundRectangle>(static _ => new RoundRectangleHandler());
		handlersCollection.AddHandler<Window>(static _ => new WindowHandler());
		handlersCollection.AddHandler<ImageButton>(static _ => new ImageButtonHandler());
		handlersCollection.AddHandler<IndicatorView>(static _ => new IndicatorViewHandler());
		handlersCollection.AddHandler<RefreshView>(static _ => new RefreshViewHandler());
		handlersCollection.AddHandler<SwipeItem>(static _ => new SwipeItemMenuItemHandler());
		handlersCollection.AddHandler<SwipeView>(static _ => new SwipeViewHandler());

#pragma warning disable CA1416 //  'MenuBarHandler', MenuFlyoutSubItemHandler, MenuFlyoutSubItemHandler, MenuBarItemHandler is only supported on: 'ios' 13.0 and later
		handlersCollection.AddHandler<MenuBar>(static _ => new MenuBarHandler());
		handlersCollection.AddHandler<MenuFlyoutSubItem>(static _ => new MenuFlyoutSubItemHandler());
		handlersCollection.AddHandler<MenuFlyoutSeparator>(static _ => new MenuFlyoutSeparatorHandler());
		handlersCollection.AddHandler<MenuFlyoutItem>(static _ => new MenuFlyoutItemHandler());
		handlersCollection.AddHandler<MenuBarItem>(static _ => new MenuBarItemHandler());
#pragma warning restore CA1416







		return handlersCollection;
	}

	static MauiAppBuilder SetupDefaults(this MauiAppBuilder builder)
	{
		builder.Services.AddScoped(_ => new HideSoftInputOnTappedChangedManager());

		builder.ConfigureImageSourceHandlers();

		builder.ConfigureMauiHandlers(handlers =>
		{
			handlers.AddControlsHandlers();
		});

		builder.Services.AddScoped<IHybridWebViewTaskManager>(_ => new HybridWebViewTaskManager());

		builder.ConfigureMauiControlsDiagnostics();


		builder.RemapForControls();

		// MAUI NT: the platform backend configures itself here, after Controls' mappings and before the app's own.
		builder.RaiseAppConfigured();

		return builder;
	}

	class MauiControlsInitializer : IMauiInitializeService
	{
		public void Initialize(IServiceProvider services)
		{
		}
	}

	static MauiAppBuilder ConfigureImageSourceHandlers(this MauiAppBuilder builder)
	{
		builder.ConfigureImageSources(services =>
		{
			services.AddService<FileImageSource>(svcs => new FileImageSourceService(svcs.CreateLogger<FileImageSourceService>()));
			services.AddService<FontImageSource>(svcs => new FontImageSourceService(svcs.GetRequiredService<IFontManager>(), svcs.CreateLogger<FontImageSourceService>()));
			services.AddService<StreamImageSource>(svcs => new StreamImageSourceService(svcs.CreateLogger<StreamImageSourceService>()));
			services.AddService<UriImageSource>(svcs => new UriImageSourceService(svcs.CreateLogger<UriImageSourceService>()));
		});

		return builder;
	}

	internal static MauiAppBuilder RemapForControls(this MauiAppBuilder builder)
	{
		// Update the mappings for IView/View to work specifically for Controls
		Element.RemapIfNeeded();
		Application.RemapForControls();
		VisualElement.RemapIfNeeded();
		Button.RemapForControls();
		DatePicker.RemapForControls();
		RadioButton.RemapForControls();
		FlyoutPage.RemapForControls();
		Toolbar.RemapForControls();
		Window.RemapForControls();
		Editor.RemapForControls();
		Entry.RemapForControls();
		SwipeView.RemapForControls();
		Picker.RemapForControls();
		SearchBar.RemapForControls();
		Stepper.RemapForControls();
		TabbedPage.RemapForControls();
		TimePicker.RemapForControls();
		Layout.RemapForControls();
		ScrollView.RemapForControls();
		RefreshView.RemapForControls();
		Shape.RemapForControls();
		WebView.RemapForControls();
		ContentPage.RemapForControls();
		ImageButton.RemapForControls();

		Slider.RemapForControls();


		return builder;
	}
}
