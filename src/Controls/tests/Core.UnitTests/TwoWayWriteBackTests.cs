using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	// What a TwoWay binding writes to its source: dotnet/maui#42156 and dotnet/maui#42275
	public class TwoWayWriteBackTests : BaseTestFixture
	{
		internal class ViewModel : INotifyPropertyChanged
		{
			string _name;
			double _amount;
			ViewModel _child;

			public event PropertyChangedEventHandler PropertyChanged;

			public List<object> Writes { get; } = new();

			public string Name
			{
				get => _name;
				set
				{
					Writes.Add(value);
					_name = value;
					PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
				}
			}

			public double Amount
			{
				get => _amount;
				set
				{
					Writes.Add(value);
					_amount = value;
					PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Amount)));
				}
			}

			public ViewModel Child
			{
				get => _child;
				set
				{
					_child = value;
					PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Child)));
				}
			}
		}

		static void BindName(BindableObject target, bool compiled, IValueConverter converter = null, string stringFormat = null, object targetNullValue = null)
		{
			if (compiled)
				target.SetBinding(Entry.TextProperty, Binding.Create(static (ViewModel vm) => vm.Name, BindingMode.TwoWay, converter, stringFormat: stringFormat, targetNullValue: targetNullValue));
			else
				target.SetBinding(Entry.TextProperty, new Binding(nameof(ViewModel.Name), BindingMode.TwoWay, converter, stringFormat: stringFormat) { TargetNullValue = targetNullValue });
		}

		class UpperCase : IValueConverter
		{
			public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => ((string)value)?.ToUpperInvariant();

			public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value;
		}

		// Shows the name in brackets
		class Brackets : IValueConverter
		{
			public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => $"[{value}]";

			public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => ((string)value).Trim('[', ']');
		}

		static void BindAmount(BindableObject target, BindableProperty property, bool compiled)
		{
			if (compiled)
				target.SetBinding(property, Binding.Create(static (ViewModel vm) => vm.Amount, BindingMode.TwoWay));
			else
				target.SetBinding(property, new Binding(nameof(ViewModel.Amount), BindingMode.TwoWay));
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void AValueFromTheSourceIsNotWrittenBack(bool compiled)
		{
			var vm = new ViewModel { Name = "first" };
			var entry = new Entry();
			BindName(entry, compiled);
			vm.Writes.Clear();

			entry.BindingContext = vm;
			Assert.Equal("first", entry.Text);
			Assert.Empty(vm.Writes);

			vm.Name = "second";
			Assert.Equal("second", entry.Text);
			Assert.Equal(new object[] { "second" }, vm.Writes);

			vm.Writes.Clear();
			entry.Text = "third";
			Assert.Equal(new object[] { "third" }, vm.Writes);
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void AConvertedValueIsWrittenBack(bool compiled)
		{
			var vm = new ViewModel { Name = "first" };
			var entry = new Entry();
			BindName(entry, compiled, new UpperCase());

			entry.BindingContext = vm;
			Assert.Equal("FIRST", entry.Text);
			Assert.Equal("FIRST", vm.Name);

			vm.Name = "second";
			Assert.Equal("SECOND", entry.Text);
			Assert.Equal("SECOND", vm.Name);
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void AConvertedValueThatConvertsBackToTheSourcesIsNotWrittenBack(bool compiled)
		{
			var vm = new ViewModel { Name = "first" };
			var entry = new Entry();
			BindName(entry, compiled, new Brackets());
			vm.Writes.Clear();

			entry.BindingContext = vm;
			Assert.Equal("[first]", entry.Text);
			Assert.Empty(vm.Writes);

			entry.Text = "[second]";
			Assert.Equal(new object[] { "second" }, vm.Writes);
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void ATargetNullValueIsWrittenBack(bool compiled)
		{
			var vm = new ViewModel();
			var entry = new Entry();
			BindName(entry, compiled, targetNullValue: "Untitled");

			entry.BindingContext = vm;

			Assert.Equal("Untitled", entry.Text);
			Assert.Equal("Untitled", vm.Name);
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void AFormattedValueIsWrittenBack(bool compiled)
		{
			var vm = new ViewModel { Name = "x" };
			var entry = new Entry();
			BindName(entry, compiled, stringFormat: "<{0}>");

			entry.BindingContext = vm;

			Assert.Equal("<x>", vm.Name);
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void AConvertedValueIsNotWrittenToTheNextBindingContext(bool compiled)
		{
			var first = new ViewModel { Name = "FIRST" };
			var second = new ViewModel { Name = "SECOND" };
			var entry = new Entry();
			BindName(entry, compiled, new UpperCase());
			entry.BindingContext = first;
			var replaced = false;
			entry.TextChanged += (_, _) =>
			{
				if (replaced)
					return;
				replaced = true;
				first.Name = "queued";
				entry.BindingContext = second;
			};
			second.Writes.Clear();

			first.Name = "changed";

			Assert.Empty(second.Writes);
			Assert.Equal("SECOND", entry.Text);
		}

		[Theory]
		[InlineData(false, false)]
		[InlineData(true, false)]
		[InlineData(false, true)]
		[InlineData(true, true)]
		public void AValueIsNotWrittenToASourceSetWhileItChanges(bool compiled, bool newBinding)
		{
			var first = new ViewModel { Name = "first" };
			var second = new ViewModel { Name = "second" };
			var entry = new Entry();
			BindName(entry, compiled);
			entry.BindingContext = first;
			var replaced = false;
			entry.PropertyChanging += (_, e) =>
			{
				if (replaced || e.PropertyName != nameof(Entry.Text))
					return;
				replaced = true;
				if (newBinding)
					entry.SetBinding(Entry.TextProperty, new Binding(nameof(ViewModel.Name), BindingMode.TwoWay, source: second));
				else
					entry.BindingContext = second;
			};
			second.Writes.Clear();

			first.Name = "changed";

			Assert.Empty(second.Writes);
			Assert.Equal("second", entry.Text);
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void AQueuedValueIsNotWrittenToTheNextBindingContext(bool compiled)
		{
			var first = new ViewModel { Name = "first" };
			var second = new ViewModel { Name = "second" };
			var entry = new Entry();
			BindName(entry, compiled);
			entry.BindingContext = first;
			var replaced = false;
			entry.TextChanged += (_, _) =>
			{
				if (replaced)
					return;
				replaced = true;
				first.Name = "queued";
				entry.BindingContext = second;
			};
			second.Writes.Clear();

			first.Name = "changed";

			Assert.Empty(second.Writes);
			Assert.Equal("second", second.Name);
			Assert.Equal("second", entry.Text);
		}

		[Fact]
		public void AQueuedClampedValueIsNotWrittenToTheNextBindingContext()
		{
			var first = new ViewModel();
			var second = new ViewModel { Amount = 0.25 };
			var slider = new Slider();
			BindAmount(slider, Slider.ValueProperty, compiled: false);
			slider.BindingContext = first;
			var replaced = false;
			slider.ValueChanged += (_, _) =>
			{
				if (replaced)
					return;
				replaced = true;
				first.Amount = 9;
				slider.BindingContext = second;
			};
			second.Writes.Clear();

			first.Amount = 0.5;

			Assert.Empty(second.Writes);
			Assert.Equal(0.25, slider.Value);
		}

		[Fact]
		public void AQueuedValueIsNotWrittenToTheNextObjectOfThePath()
		{
			var first = new ViewModel { Name = "first" };
			var second = new ViewModel { Name = "second" };
			var root = new ViewModel { Child = first };
			var entry = new Entry { BindingContext = root };
			entry.SetBinding(Entry.TextProperty, new Binding("Child.Name", BindingMode.TwoWay));
			var replaced = false;
			entry.TextChanged += (_, _) =>
			{
				if (replaced)
					return;
				replaced = true;
				first.Name = "queued";
				root.Child = second;
			};
			second.Writes.Clear();

			first.Name = "changed";

			Assert.Empty(second.Writes);
			Assert.Equal("second", entry.Text);
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void AClampedValueIsWrittenBack(bool compiled)
		{
			var vm = new ViewModel();
			var slider = new Slider { Maximum = 1 };
			BindAmount(slider, Slider.ValueProperty, compiled);
			slider.BindingContext = vm;

			vm.Amount = 5;

			Assert.Equal(1d, slider.Value);
			Assert.Equal(1d, vm.Amount);
		}

		[Fact]
		public void ALaterMaximumRestoresTheSourcesValue()
		{
			var slider = new Slider { Maximum = 10 };
			BindAmount(slider, Slider.ValueProperty, compiled: false);
			slider.BindingContext = new ViewModel { Amount = 10 };
			var vm = new ViewModel { Amount = 50 };

			slider.BindingContext = vm;
			slider.Maximum = 100;

			Assert.Equal(50d, slider.Value);
			Assert.Equal(50d, vm.Amount);
		}

		[Fact]
		public void AnIndexThatWaitsForTheItemsIsNotWrittenBack()
		{
			var vm = new ViewModel { Amount = 1 };
			var picker = new Picker();
			picker.SetBinding(Picker.SelectedIndexProperty, new Binding(nameof(ViewModel.Amount), BindingMode.TwoWay));
			picker.BindingContext = vm;
			Assert.Equal(1d, vm.Amount);

			picker.ItemsSource = new[] { "a", "b" };

			Assert.Equal(1, picker.SelectedIndex);
			Assert.Equal(1d, vm.Amount);
		}
	}
}
