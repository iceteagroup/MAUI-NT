#nullable disable
using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Microsoft.Maui.Controls
{
	/// <summary>
	/// The one handler that all bindings to a source add to its PropertyChanged event (and to BindingContextChanged when
	/// the source is a <see cref="BindableObject"/>).
	/// </summary>
	/// <remarks>
	/// With a handler for each binding, .NET searches and copies the event's list of handlers whenever one is removed, so
	/// moving n bindings away from a shared view model took time and memory proportional to n². Here a removal takes the
	/// same time however many bindings there are.
	///
	/// It behaves like the event itself: the bindings are notified in the order in which they were added, one that is
	/// added during a notification waits for the next, and one that is removed during a notification isn't called.
	/// Bindings are added, removed (also by the finalizer thread) and notified on any thread. Neither the source's event
	/// accessors nor the bindings are called with the lock held.
	/// </remarks>
	sealed class SharedPropertyChangedHandler
	{
		const int MinimumLength = 4;

		// How a source's handler is found. Most sources have one binding, and an entry in a ConditionalWeakTable for each
		// would make creating that binding much slower. So the table has only the sources with several bindings, and the
		// first ones find the handler among the recent ones: two for each hash, the last used first. A source whose
		// handler was pushed out gets another one, which works as well. A handler doesn't keep its source, or the targets
		// of its bindings, alive.
		const int RecentSets = 64;
		const int BindingsForTable = 8;

		static readonly SharedPropertyChangedHandler[] s_recent = new SharedPropertyChangedHandler[RecentSets * 2];
		static readonly ConditionalWeakTable<INotifyPropertyChanged, SharedPropertyChangedHandler> s_table = new();
		static volatile bool s_tableUsed;

		readonly object _lock = new();
		readonly WeakReference<INotifyPropertyChanged> _source;
		readonly int _hash;
		bool _inTable;

		// Most sources have one binding, in _first: the array comes with the second. An array is replaced,
		// never reordered, because a notification may be going through it. A removed proxy leaves a null.
		BindingExpression.WeakPropertyChangedProxy _first;
		BindingExpression.WeakPropertyChangedProxy[] _proxies;
		int _count;
		int _live;

		SharedPropertyChangedHandler(INotifyPropertyChanged source, int hash, BindingExpression.WeakPropertyChangedProxy first)
		{
			_hash = hash;
			_source = new WeakReference<INotifyPropertyChanged>(source);
			_first = first;
			_count = _live = 1;
		}

		public bool TryGetSource(out INotifyPropertyChanged source) => _source.TryGetTarget(out source);

		public static void Subscribe(INotifyPropertyChanged source, BindingExpression.WeakPropertyChangedProxy proxy)
		{
			int hash = RuntimeHelpers.GetHashCode(source);
			var handler = Find(source, hash);
			if (handler is not null && handler.TryAdd(proxy))
			{
				if (handler._count >= BindingsForTable && !handler._inTable)
					handler.AddToTable(source);
				return;
			}

			handler = new SharedPropertyChangedHandler(source, hash, proxy);
			source.PropertyChanged += handler.OnPropertyChanged;
			if (source is BindableObject bindable)
				bindable.BindingContextChanged += handler.OnBindingContextChanged;

			// Another thread may have subscribed the same proxy meanwhile
			bool added;
			lock (handler._lock)
			{
				added = handler.Claim(proxy, 0);
				if (!added)
					handler._live = 0;
			}

			if (!added)
			{
				handler.RemoveFrom(source);
				return;
			}

			int set = (hash & (RecentSets - 1)) * 2;
			s_recent[set + 1] = s_recent[set];
			s_recent[set] = handler;
		}

		static SharedPropertyChangedHandler Find(INotifyPropertyChanged source, int hash)
		{
			// Other threads may change the entries meanwhile. At worst a handler isn't found.
			int set = (hash & (RecentSets - 1)) * 2;
			var recent = s_recent[set];
			if (recent is not null && recent.IsFor(source, hash))
				return recent;

			var older = s_recent[set + 1];
			if (older is not null && older.IsFor(source, hash))
			{
				s_recent[set + 1] = recent;
				s_recent[set] = older;
				return older;
			}

			return s_tableUsed && s_table.TryGetValue(source, out var handler) ? handler : null;
		}

		bool IsFor(INotifyPropertyChanged source, int hash)
			=> _hash == hash && _source.TryGetTarget(out var target) && ReferenceEquals(target, source);

		void AddToTable(INotifyPropertyChanged source)
		{
			lock (s_table)
			{
				_inTable = true;
				s_table.Remove(source);
				s_table.Add(source, this);
				s_tableUsed = true;
			}
		}

		void Forget(INotifyPropertyChanged source)
		{
			int set = (_hash & (RecentSets - 1)) * 2;
			if (s_recent[set] == this)
				s_recent[set] = null;
			if (s_recent[set + 1] == this)
				s_recent[set + 1] = null;

			if (source is null || !_inTable)
				return;

			lock (s_table)
			{
				if (s_table.TryGetValue(source, out var current) && current == this)
					s_table.Remove(source);
			}
		}

		// Returns false when the last proxy is gone, and with it the handler
		bool TryAdd(BindingExpression.WeakPropertyChangedProxy proxy)
		{
			lock (_lock)
			{
				if (_live == 0)
					return false;

				if (_proxies is null)
				{
					var proxies = new BindingExpression.WeakPropertyChangedProxy[MinimumLength];
					proxies[0] = _first;
					_proxies = proxies;
					_first = null;
				}
				else if (_count == _proxies.Length)
				{
					Resize(_live > _count / 2 ? _count * 2 : _count);
				}

				if (Claim(proxy, _count))
				{
					_proxies[_count++] = proxy;
					_live++;
				}
				return true;
			}
		}

		// Called with the lock. A proxy is in one place only, also when two threads apply its binding at the same time.
		bool Claim(BindingExpression.WeakPropertyChangedProxy proxy, int index)
		{
			if (Interlocked.CompareExchange(ref proxy.Shared, this, null) is not null)
				return false;

			proxy.Index = index;
			return true;
		}

		void RemoveFrom(INotifyPropertyChanged source)
		{
			source.PropertyChanged -= OnPropertyChanged;
			if (source is BindableObject bindable)
				bindable.BindingContextChanged -= OnBindingContextChanged;
		}

		public void Remove(BindingExpression.WeakPropertyChangedProxy proxy)
		{
			lock (_lock)
			{
				if (Interlocked.CompareExchange(ref proxy.Shared, null, this) != this)
					return;

				_live--;
				if (_proxies is not null)
				{
					_proxies[proxy.Index] = null;
					if (_live > 0 && _count > 4 * MinimumLength && _live < _count / 4)
						Resize(_count / 2);
				}

				if (_live > 0)
					return;
			}

			_source.TryGetTarget(out var source);
			Forget(source);
			if (source is not null)
				RemoveFrom(source);
		}

		void Resize(int length)
		{
			var proxies = new BindingExpression.WeakPropertyChangedProxy[length];
			int count = 0;
			for (int i = 0; i < _count; i++)
			{
				if (_proxies[i] is { } proxy)
				{
					proxy.Index = count;
					proxies[count++] = proxy;
				}
			}

			_proxies = proxies;
			_count = count;
		}

		void OnBindingContextChanged(object sender, EventArgs e)
			=> OnPropertyChanged(sender, new PropertyChangedEventArgs(nameof(BindableObject.BindingContext)));

		void OnPropertyChanged(object sender, PropertyChangedEventArgs e)
		{
			var first = _first;
			if (first is not null)
			{
				Notify(first, sender, e);
				return;
			}

			BindingExpression.WeakPropertyChangedProxy[] proxies;
			int count;
			lock (_lock)
			{
				proxies = _proxies;
				count = _count;
			}

			for (int i = 0; i < count; i++)
			{
				if (proxies[i] is { } proxy)
					Notify(proxy, sender, e);
			}
		}

		void Notify(BindingExpression.WeakPropertyChangedProxy proxy, object sender, PropertyChangedEventArgs e)
		{
			// An array that was replaced meanwhile still has the proxies removed since
			if (proxy.Shared == this)
				proxy.OnPropertyChanged(sender, e);
		}
	}
}
