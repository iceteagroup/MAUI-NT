#nullable disable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	/// <summary>Many bindings to one source, which share a handler of its PropertyChanged event.</summary>
	public class SharedSourceBindingTests : BaseTestFixture
	{
		internal class Source : INotifyPropertyChanged
		{
			readonly object _lock = new();
			PropertyChangedEventHandler _changed;
			string _text = "start";

			public event PropertyChangedEventHandler PropertyChanged
			{
				add { lock (_lock) _changed += value; }
				remove { lock (_lock) _changed -= value; }
			}

			public void RaiseOther() => _changed?.Invoke(this, new PropertyChangedEventArgs("Other"));

			public int Subscribers => _changed?.GetInvocationList().Length ?? 0;

			public string Text
			{
				get => _text;
				set
				{
					_text = value;
					_changed?.Invoke(this, new PropertyChangedEventArgs(nameof(Text)));
				}
			}
		}

		class Target : BindableObject
		{
			public static readonly BindableProperty TextProperty = BindableProperty.Create(nameof(Text), typeof(string), typeof(Target),
				propertyChanged: (bindable, _, _) => ((Target)bindable).Changed?.Invoke((Target)bindable));

			public Action<Target> Changed { get; set; }

			public string Text => (string)GetValue(TextProperty);
		}

		static BindingBase CreateBinding(bool typed, object source = null)
			=> typed
				? Binding.Create(static (Source s) => s.Text, BindingMode.OneWay, source: source)
				: new Binding(nameof(Source.Text), BindingMode.OneWay, source: source);

		static Target[] CreateTargets(int count, bool typed, object source)
		{
			var targets = new Target[count];
			for (int i = 0; i < count; i++)
			{
				targets[i] = new Target();
				targets[i].SetBinding(Target.TextProperty, CreateBinding(typed));
				targets[i].BindingContext = source;
			}
			return targets;
		}

		[Theory, InlineData(false), InlineData(true)]
		public void NotifiesInTheOrderOfTheBindings(bool typed)
		{
			var source = new Source();
			var targets = CreateTargets(50, typed, source);
			var order = new List<int>();
			for (int i = 0; i < targets.Length; i++)
			{
				int index = i;
				targets[i].Changed = _ => order.Add(index);
			}

			source.Text = "a";
			Assert.Equal(Enumerable.Range(0, 50), order);

			// Most are removed, and one of them comes back, last
			order.Clear();
			for (int i = 0; i < targets.Length; i++)
			{
				if (i % 10 != 3)
					targets[i].RemoveBinding(Target.TextProperty);
			}
			targets[0].SetBinding(Target.TextProperty, CreateBinding(typed));
			order.Clear();
			source.Text = "b";
			Assert.Equal(new[] { 3, 13, 23, 33, 43, 0 }, order);
		}

		[Theory, InlineData(false), InlineData(true)]
		public void BindingsChangedDuringANotification(bool typed)
		{
			var source = new Source();
			var targets = CreateTargets(20, typed, source);
			Target added = null;
			int addedChanges = 0;
			targets[5].Changed = _ =>
			{
				if (added is not null)
					return;

				for (int i = 6; i < 20; i++)
					targets[i].RemoveBinding(Target.TextProperty);
				added = new Target();
				added.SetBinding(Target.TextProperty, CreateBinding(typed, source));
				added.Changed = _ => addedChanges++;
			};
			int removedChanges = 0;
			targets[19].Changed = target => removedChanges += target.Text is null ? 0 : 1;

			source.Text = "a";
			Assert.Equal("a", targets[0].Text);
			Assert.Equal("a", added.Text);
			Assert.Equal(0, addedChanges);
			Assert.Equal(0, removedChanges);

			source.Text = "b";
			Assert.Equal("b", targets[0].Text);
			Assert.Equal("b", added.Text);
			Assert.Equal(1, addedChanges);
		}

		[Theory, InlineData(1, false), InlineData(1, true), InlineData(3, false), InlineData(100, false), InlineData(100, true)]
		public void TheLastBindingRemovesTheHandler(int count, bool typed)
		{
			var source = new Source();
			for (int pass = 0; pass < 2; pass++)
			{
				var targets = CreateTargets(count, typed, source);
				Assert.Equal(1, source.Subscribers);
				foreach (var target in targets)
				{
					Assert.Equal(1, source.Subscribers);
					target.RemoveBinding(Target.TextProperty);
				}
				Assert.Equal(0, source.Subscribers);
			}
		}

		[Theory, InlineData(false), InlineData(true)]
		public void ManySourcesInTurn(bool typed)
		{
			// More sources than the recent handlers, used in turn, so that handlers are pushed out between two bindings
			var sources = Enumerable.Range(0, 1000).Select(_ => new Source()).ToArray();
			var targets = Enumerable.Range(0, 12).Select(_ => sources.Select(s => CreateTargets(1, typed, s)[0]).ToArray()).ToArray();

			for (int i = 0; i < sources.Length; i++)
				sources[i].Text = "a" + i;
			foreach (var pass in targets)
			{
				for (int i = 0; i < sources.Length; i++)
				{
					Assert.Equal("a" + i, pass[i].Text);
					pass[i].BindingContext = null;
				}
			}
			Assert.All(sources, s => Assert.Equal(0, s.Subscribers));
		}

		[Fact]
		public void ABindableSourceReportsItsBindingContext()
		{
			var source = new Target { BindingContext = "a" };
			var targets = Enumerable.Range(0, 20).Select(_ => new Target()).ToArray();
			foreach (var target in targets)
				target.SetBinding(Target.TextProperty, new Binding(nameof(BindableObject.BindingContext), source: source));
			Assert.All(targets, t => Assert.Equal("a", t.Text));

			source.BindingContext = "b";
			Assert.All(targets, t => Assert.Equal("b", t.Text));
		}

		[Theory, InlineData(false), InlineData(true)]
		public async Task CollectedTargetsAndSources(bool typed)
		{
			var source = new Source();
			var (weakTargets, weakSource) = Create();
			foreach (var target in weakTargets)
				Assert.False(await target.WaitForCollect(), "a shared source kept a target alive");
			Assert.False(await weakSource.WaitForCollect(), "the source was kept alive");

			// The finalizers remove the handler
			for (int i = 0; i < 40 && source.Subscribers > 0; i++)
			{
				GC.Collect();
				GC.WaitForPendingFinalizers();
				await Task.Delay(10);
			}
			Assert.Equal(0, source.Subscribers);

			[MethodImpl(MethodImplOptions.NoInlining)]
			(WeakReference[], WeakReference) Create()
			{
				var other = new Source();
				var targets = CreateTargets(20, typed, source).Concat(CreateTargets(20, typed, other)).ToArray();
				source.Text = other.Text = "a";
				return (targets.Select(t => new WeakReference(t)).ToArray(), new WeakReference(other));
			}
		}

		[Fact]
		public async Task BindingsOnSeveralThreads()
		{
			var sources = new[] { new Source(), new Source() };
			bool stop = false;
			var notifier = Task.Run(() =>
			{
				for (int i = 0; !Volatile.Read(ref stop); i++)
					sources[i % 2].RaiseOther(); // goes through the bindings, and doesn't set their targets on this thread
			});
			await Task.WhenAll(Enumerable.Range(0, 3).Select(seed => Task.Run(() =>
			{
				var random = new Random(seed);
				var targets = Enumerable.Range(0, 30).Select(_ => CreateTargets(1, seed == 1, null)[0]).ToArray();
				for (int i = 0; i < 5000; i++)
					targets[random.Next(30)].BindingContext = random.Next(3) is var s && s < 2 ? sources[s] : null;
				foreach (var target in targets)
					target.BindingContext = null;
			})));
			Volatile.Write(ref stop, true);
			await notifier;

			Assert.Equal(0, sources[0].Subscribers);
			Assert.Equal(0, sources[1].Subscribers);
			var last = CreateTargets(3, false, sources[0]);
			sources[0].Text = "last";
			Assert.All(last, t => Assert.Equal("last", t.Text));
		}

		[Theory, InlineData(false), InlineData(true)]
		public void MovingToAnotherSourceTakesMemoryInProportion(bool typed)
		{
			// Memory is exact where time isn't. With a handler for each binding it was 6 KB for each of 1,000 bindings.
			CreateTargets(10, typed, new Source());
			var targets = CreateTargets(2000, typed, new Source());
			var next = new Source();

			long before = GC.GetAllocatedBytesForCurrentThread();
			foreach (var target in targets)
				target.BindingContext = next;
			long each = (GC.GetAllocatedBytesForCurrentThread() - before) / targets.Length;

			Assert.True(each < 2000, $"{each} bytes for each binding");
		}
	}
}
