using System.Collections.Generic;
using System.ComponentModel;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	// A Slider or Stepper keeps the bound value when its range arrives after it (dotnet/maui#42334)
	public class RangeValueBindingTests : BaseTestFixture
	{
		class ViewModel : INotifyPropertyChanged
		{
			double _quantity;

			public ViewModel(double quantity) => _quantity = quantity;

			public double Quantity
			{
				get => _quantity;
				set
				{
					if (_quantity == value)
						return;
					_quantity = value;
					PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Quantity)));
				}
			}

			public double Minimum { get; set; }

			public double Maximum { get; set; } = 500;

			public event PropertyChangedEventHandler PropertyChanged;
		}

		static View Create(bool stepper, out BindableProperty value, out BindableProperty minimum, out BindableProperty maximum)
		{
			(value, minimum, maximum) = stepper
				? (Stepper.ValueProperty, Stepper.MinimumProperty, Stepper.MaximumProperty)
				: (Slider.ValueProperty, Slider.MinimumProperty, Slider.MaximumProperty);
			return stepper ? new Stepper() : new Slider();
		}

		[Theory]
		[InlineData(true, 150)]
		[InlineData(false, 150)]
		[InlineData(true, -50)]
		[InlineData(false, -50)]
		public void ValueBeforeTheRange(bool stepper, double quantity)
		{
			var viewModel = new ViewModel(quantity) { Minimum = -100 };
			var control = Create(stepper, out var value, out var minimum, out var maximum);
			control.BindingContext = viewModel;

			control.SetBinding(value, nameof(ViewModel.Quantity));
			control.SetBinding(minimum, nameof(ViewModel.Minimum));
			control.SetBinding(maximum, nameof(ViewModel.Maximum));

			Assert.Equal(quantity, viewModel.Quantity);
			Assert.Equal(quantity, control.GetValue(value));
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public void MaximumFromThePageOfARow(bool stepper)
		{
			var viewModels = new List<ViewModel> { new(150), new(300) };
			var layout = new VerticalStackLayout();
			_ = new ContentPage { Content = layout, BindingContext = new { PageMaximum = 500d } };
			BindableLayout.SetItemTemplate(layout, new DataTemplate(() =>
			{
				var control = Create(stepper, out var value, out _, out var maximum);
				control.SetBinding(maximum, new Binding("BindingContext.PageMaximum", source: new RelativeBindingSource(RelativeBindingSourceMode.FindAncestor, typeof(ContentPage))));
				control.SetBinding(value, nameof(ViewModel.Quantity));
				return control;
			}));

			BindableLayout.SetItemsSource(layout, viewModels);

			Assert.Equal(150, viewModels[0].Quantity);
			Assert.Equal(300, viewModels[1].Quantity);
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public void ALaterValueReplacesTheLimitedOne(bool stepper)
		{
			var viewModel = new ViewModel(150);
			var control = Create(stepper, out var value, out _, out var maximum);
			control.BindingContext = viewModel;
			control.SetBinding(value, nameof(ViewModel.Quantity));

			viewModel.Quantity = 0.5;
			control.SetValue(maximum, 500d);

			Assert.Equal(0.5, viewModel.Quantity);
			Assert.Equal(0.5, control.GetValue(value));
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public void TheValueOfTheUserReplacesTheLimitedOne(bool stepper)
		{
			var viewModel = new ViewModel(150);
			var control = Create(stepper, out var value, out _, out var maximum);
			control.BindingContext = viewModel;
			control.SetBinding(value, nameof(ViewModel.Quantity));

			control.SetValueFromRenderer(value, 0.5);
			control.SetValue(maximum, 500d);

			Assert.Equal(0.5, viewModel.Quantity);
			Assert.Equal(0.5, control.GetValue(value));
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public void AnotherItemReplacesTheLimitedValue(bool stepper)
		{
			var other = new ViewModel(0.5);
			var control = Create(stepper, out var value, out _, out var maximum);
			control.BindingContext = new ViewModel(150);
			control.SetBinding(value, nameof(ViewModel.Quantity));

			control.BindingContext = other;
			control.SetValue(maximum, 500d);

			Assert.Equal(0.5, other.Quantity);
			Assert.Equal(0.5, control.GetValue(value));
		}
	}
}
