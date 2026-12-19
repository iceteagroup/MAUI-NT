// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Reflection.Metadata;
using MauiNt.Markup;
using Microsoft.Maui;
using Microsoft.Maui.Controls;

[assembly: MetadataUpdateHandler(typeof(MarkupHotReload))]

namespace MauiNt.Markup;

/// <summary>
/// MAUI NT: a page or content view whose content is written in fluent markup in <see cref="Build"/>, which hot reload
/// (<c>dotnet watch</c>, Visual Studio's and Rider's Hot Reload) calls again after a code change, so the change shows
/// without restarting the app.
/// </summary>
/// <example>
/// <code>
/// sealed class MainPage : ContentPage, IMarkupView
/// {
///     public MainPage() =&gt; Build();
///
///     public void Build() =&gt; this.DataContext(_customer).Content(
///         new Entry().Bind((Customer c) =&gt; c.Name));
/// }
/// </code>
/// </example>
public interface IMarkupView
{
	/// <summary>Creates the content: the views, their bindings and handlers.</summary>
	void Build();
}

/// <summary>
/// MAUI NT: hot reload of the views written in fluent markup. After a code change is applied to the running app, every
/// shown <see cref="IMarkupView"/> is rebuilt: its content is cleared and <see cref="IMarkupView.Build"/> runs again on
/// the UI thread, so a change to the layout, a style or a handler shows at once. The data (the view model) stays:
/// bindings connect to it again.
/// </summary>
public static class MarkupHotReload
{
	/// <summary>Whether hot reload can apply code changes to this process (a debug build run by a tool that supports it).</summary>
	public static bool IsSupported => MetadataUpdater.IsSupported;

	/// <summary>
	/// Raised on the UI thread after a code change was applied and the views were rebuilt; the changed types, or null when
	/// the runtime does not say.
	/// </summary>
	public static event Action<Type[]?>? Updated;

	/// <summary>Rebuilds a view now: clears its content and runs <see cref="IMarkupView.Build"/> again.</summary>
	public static void Rebuild(Element view)
	{
		ArgumentNullException.ThrowIfNull(view);
		if (view is not IMarkupView markup)
			throw new ArgumentException($"{view.GetType().Name} is not an IMarkupView.", nameof(view));
		switch (view)
		{
			case ContentPage page:
				page.Content = null;
				break;
			case ContentView content:
				content.Content = null;
				break;
			case Layout layout:
				layout.Children.Clear();
				break;
		}
		markup.Build();
	}

	/// <summary>The shown views to rebuild: the outermost <see cref="IMarkupView"/> of each branch of the open windows.</summary>
	internal static List<Element> ShownViews()
	{
		var views = new List<Element>();
		if (Application.Current is not { } application)
			return views;
		foreach (var window in application.Windows.OfType<Window>().ToArray())
		{
			if (window.Page is { } page)
				Collect(page, views);
			foreach (var modal in window.Navigation.ModalStack)
				Collect(modal, views);
		}
		return views;

		static void Collect(Element element, List<Element> views)
		{
			if (element is IMarkupView)
			{
				views.Add(element);
				return;
			}
			foreach (var child in ((IVisualTreeElement)element).GetVisualChildren().OfType<Element>())
				Collect(child, views);
		}
	}

	/// <summary>Called by the runtime before <see cref="UpdateApplication"/>: nothing is cached.</summary>
	internal static void ClearCache(Type[]? types)
	{
	}

	/// <summary>Called by the runtime after a code change was applied (on a thread of its own).</summary>
	internal static void UpdateApplication(Type[]? types)
	{
		if (Application.Current?.Dispatcher is not { } dispatcher)
			return;
		if (dispatcher.IsDispatchRequired)
			dispatcher.Dispatch(() => Apply(types));
		else
			Apply(types);
	}

	internal static void Apply(Type[]? types)
	{
		foreach (var view in ShownViews())
		{
			try
			{
				Rebuild(view);
			}
			catch (Exception e) when (e is not OutOfMemoryException)
			{
				// A half-typed change must not end the app: the next change rebuilds again.
				Console.Error.WriteLine($"Hot reload: rebuilding {view.GetType().Name} failed: {e.Message}");
			}
		}
		Updated?.Invoke(types);
	}
}
