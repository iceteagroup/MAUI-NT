// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections.Specialized;

namespace MauiNt.Modern;

/// <summary>
/// Tells a view about changes of a collection that the application gave it. The collection can be a view model's that lives on:
/// it doesn't keep the view in memory.
/// </summary>
sealed class WeakCollectionWatch(ModernView view, Action<ModernView> changed)
{
	Subscription? _subscription;

	/// <summary>Follows a collection in place of the one before. <paramref name="changed"/> is a static lambda: one that captures the view would keep it.</summary>
	public void Follow(object? collection)
	{
		_subscription?.End();
		_subscription = collection is INotifyCollectionChanged source ? new Subscription(source, view, changed) : null;
	}

	sealed class Subscription
	{
		readonly INotifyCollectionChanged _source;
		readonly WeakReference<ModernView> _view;
		readonly Action<ModernView> _changed;

		internal Subscription(INotifyCollectionChanged source, ModernView view, Action<ModernView> changed)
		{
			(_source, _view, _changed) = (source, new WeakReference<ModernView>(view), changed);
			source.CollectionChanged += OnChanged;
		}

		internal void End() => _source.CollectionChanged -= OnChanged;

		void OnChanged(object? sender, NotifyCollectionChangedEventArgs e)
		{
			if (_view.TryGetTarget(out var view))
				_changed(view);
			else
				End();
		}
	}
}
