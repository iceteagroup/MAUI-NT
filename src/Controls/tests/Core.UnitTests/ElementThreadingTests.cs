using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	// dotnet/maui#37441
	public class ElementThreadingTests : BaseTestFixture
	{
		class ManyProperties : Element
		{
			public static readonly BindableProperty[] Properties = Enumerable.Range(0, 8)
				.Select(i => BindableProperty.Create("Property" + i, typeof(int), typeof(ManyProperties), 0))
				.ToArray();
		}

		class Reentrant : Element
		{
			public static readonly BindableProperty ValueProperty = BindableProperty.Create(nameof(Value), typeof(int), typeof(Reentrant), 0,
				propertyChanged: (bindable, _, _) => ((Reentrant)bindable).ValueChanged?.Invoke());

			public Action ValueChanged { get; set; }

			public int Value
			{
				get => (int)GetValue(ValueProperty);
				set => SetValue(ValueProperty, value);
			}

			public void RaiseValueChanged() => OnPropertyChanged(nameof(Value));
		}

		class RecordingHandler : IElementHandler
		{
			public List<string> Updates { get; } = new();
			public object PlatformView => null;
			public IElement VirtualView { get; private set; }
			public IMauiContext MauiContext => null;
			public void DisconnectHandler() { }
			public void Invoke(string command, object args = null) { }
			public void SetMauiContext(IMauiContext mauiContext) { }
			public void SetVirtualView(IElement view) => VirtualView = view;
			public void UpdateValue(string property) => Updates.Add(property);
		}

		[Fact]
		public async Task DifferentPropertiesCanBeSetFromSeveralThreads()
		{
			var element = new ManyProperties();
			foreach (var property in ManyProperties.Properties)
				element.SetValue(property, -1);

			using var barrier = new Barrier(ManyProperties.Properties.Length);
			await Task.WhenAll(ManyProperties.Properties.Select(property => Task.Factory.StartNew(() =>
			{
				barrier.SignalAndWait();
				for (var i = 0; i <= 20000; i++)
					element.SetValue(property, i);
			}, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)));

			Assert.All(ManyProperties.Properties, property => Assert.Equal(20000, element.GetValue(property)));
		}

		[Fact]
		public void TheHandlerIsUpdatedOnceAfterThePropertyChangedCallback()
		{
			var handler = new RecordingHandler();
			var other = new Reentrant { Handler = new RecordingHandler() };
			var element = new Reentrant { Handler = handler };
			handler.Updates.Clear();
			((RecordingHandler)other.Handler).Updates.Clear();

			var updatesInCallback = -1;
			element.ValueChanged = () =>
			{
				// The same property of another element, and this one raised again
				other.Value = 5;
				element.RaiseValueChanged();
				updatesInCallback = handler.Updates.Count;
			};

			element.Value = 1;

			Assert.Equal(0, updatesInCallback);
			Assert.Equal(new[] { nameof(Reentrant.Value) }, handler.Updates);
			Assert.Equal(new[] { nameof(Reentrant.Value) }, ((RecordingHandler)other.Handler).Updates);
		}

		[Fact]
		public void AnExceptionInTheCallbackDoesNotStopLaterHandlerUpdates()
		{
			var handler = new RecordingHandler();
			var element = new Reentrant { Handler = handler };
			element.ValueChanged = () => throw new InvalidOperationException();
			Assert.Throws<InvalidOperationException>(() => element.Value = 1);
			handler.Updates.Clear();

			element.RaiseValueChanged();

			Assert.Equal(new[] { nameof(Reentrant.Value) }, handler.Updates);
		}
	}
}
