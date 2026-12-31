// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections.Specialized;

namespace MauiNt.Suite;

/// <summary>Follows a collection of the application for a tree or a node, without keeping them in memory.</summary>
sealed class SourceWatch
{
	readonly INotifyCollectionChanged _source;
	readonly WeakReference<object> _target;

	SourceWatch(INotifyCollectionChanged source, object target)
	{
		(_source, _target) = (source, new WeakReference<object>(target));
		source.CollectionChanged += OnChanged;
	}

	internal static SourceWatch? Follow(object? source, object target) => source is INotifyCollectionChanged changes ? new SourceWatch(changes, target) : null;

	internal void End() => _source.CollectionChanged -= OnChanged;

	void OnChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		if (!_target.TryGetTarget(out var target))
		{
			End();
			return;
		}
		var tree = target as TreeView ?? (target as TreeNode)?.TreeView;
		// From another thread the collection has changed further by the time the tree gets to it: it is read again.
		if (tree is { Dispatcher.IsDispatchRequired: true })
			tree.Dispatcher.Dispatch(() => Tell(target, null));
		else
			Tell(target, e);
	}

	static void Tell(object target, NotifyCollectionChangedEventArgs? e)
	{
		if (target is TreeView tree)
			tree.OnSourceChanged(e);
		else
			((TreeNode)target).OnSourceChanged(e);
	}
}
