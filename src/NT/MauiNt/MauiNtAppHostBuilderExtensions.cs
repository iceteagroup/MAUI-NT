// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Maui.Animations;
using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Hosting;
using MauiNt;
using MauiNt.Mcp;

namespace Microsoft.Maui.Hosting;

/// <summary>MAUI NT's options of the app builder, next to MAUI's own (no using needed).</summary>
public static class MauiNtAppHostBuilderExtensions
{
	/// <summary>
	/// As <c>UseMauiApp</c>: the app created by <paramref name="createApp"/>, drawn on the NT platform layer. Plain
	/// <c>UseMauiApp</c> does the same in an app the MAUI NT entry point runs.
	/// </summary>
	[System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
	public static MauiAppBuilder UseMauiNt<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.PublicConstructors)] TApp>(this MauiAppBuilder builder, Func<IServiceProvider, TApp> createApp)
		where TApp : class, IApplication
		=> builder.UseMauiApp(createApp).UseMauiNt();

	/// <summary>
	/// Configures MAUI to draw every window itself on the NT platform layer: the drawn handlers, the dispatcher, the
	/// ticker and Essentials on NT's device layer. Done once; <see cref="MauiAppBuilder.Build"/> does it for an app
	/// configured with <c>UseMauiApp</c> alone.
	/// </summary>
	[System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
	public static MauiAppBuilder UseMauiNt(this MauiAppBuilder builder)
	{
		if (builder.Services.Any(s => s.ServiceType == typeof(MgBackendMarker)))
			return builder;
		builder.ConfigureMgBackend();
		// MAUI Essentials on NT's device layer (docs/DEVICE.md): MAUI bridges the Essentials services of the container
		// to the static facades, so the container gets the same implementations NtEssentials installs.
		MauiNt.Essentials.NtEssentials.Register(builder.Services);
		builder.Services.AddSingleton<IDispatcherProvider>(static _ => new NtDispatcherProvider());
		builder.Services.AddScoped(svc =>
		{
			DispatcherProvider.SetCurrent(svc.GetRequiredService<IDispatcherProvider>());
			return Dispatcher.GetForCurrentThread()!;
		});
		builder.Services.RemoveAll<ITicker>();
		builder.Services.AddSingleton<ITicker>(static _ => new NtTicker());
		return builder;
	}

	/// <summary>As <see cref="UseMauiNt{TApp}(MauiAppBuilder, Func{IServiceProvider, TApp})"/>, the app created with its parameterless constructor.</summary>
	[System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
	public static MauiAppBuilder UseMauiNt<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.PublicConstructors)] TApp>(this MauiAppBuilder builder)
		where TApp : class, IApplication, new()
		=> builder.UseMauiNt(static _ => new TApp());
}

