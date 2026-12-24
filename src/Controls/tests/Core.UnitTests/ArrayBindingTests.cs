using System;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	// dotnet/maui#15933: only a trimmed application fails without the fix, these keep what the binding does with an array
	public class ArrayBindingTests : BaseTestFixture
	{
		class ViewModel : MockViewModel
		{
			Array _values;

			public Array Values
			{
				get => _values;
				set
				{
					_values = value;
					OnPropertyChanged();
				}
			}
		}

		[Fact]
		public void ElementsAreReadAndWritten()
		{
			var values = new[] { 1, 2, 3 };
			var entry = new Entry { BindingContext = new ViewModel { Values = values } };
			entry.SetBinding(Entry.TextProperty, new Binding("Values[1]"));
			Assert.Equal("2", entry.Text);

			entry.Text = "20";
			Assert.Equal(new[] { 1, 20, 3 }, values);
		}

		[Fact]
		public void TheArrayCanChangeItsType()
		{
			var viewModel = new ViewModel { Values = new[] { 1, 2 } };
			var entry = new Entry { BindingContext = viewModel };
			entry.SetBinding(Entry.TextProperty, new Binding("Values[1]"));

			var names = new[] { "a", "b" };
			viewModel.Values = names;
			Assert.Equal("b", entry.Text);
			entry.Text = "c";
			Assert.Equal("c", names[1]);

			var numbers = new[] { 1.5, 2.5 };
			viewModel.Values = numbers;
			entry.Text = "3";
			Assert.Equal(3, numbers[1]);
		}

		[Fact]
		public void AnIndexOutsideTheArrayUsesTheFallback()
		{
			var label = new Label { BindingContext = new ViewModel { Values = new[] { 1, 2 } } };
			label.SetBinding(Label.TextProperty, new Binding("Values[5]") { FallbackValue = "none" });
			Assert.Equal("none", label.Text);
		}
	}
}
