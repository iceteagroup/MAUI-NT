using System;
using System.ComponentModel;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	// A form that moves to another item: the limits of one item must not change the value of another (dotnet/maui#42473)
	public class BindingContextSwitchLimitsTests : BaseTestFixture
	{
		class Trip
		{
			public DateTime Start { get; set; }
			public DateTime Latest { get; set; }
			public DateTime End { get; set; }
		}

		class Setting
		{
			public double Minimum { get; set; }
			public double Maximum { get; set; }
			public double Value { get; set; }
		}

		static Trip TripIn(int month) => new()
		{
			Start = new DateTime(2026, month, 1),
			End = new DateTime(2026, month, 10),
			Latest = new DateTime(2026, month, 20),
		};

		static void Bind(BindableObject target, BindableProperty property, string path, bool twoWay = false)
			=> target.SetBinding(property, path, twoWay ? BindingMode.TwoWay : BindingMode.Default);

		[Theory]
		[InlineData("Start End")]
		[InlineData("End Start")]
		[InlineData("Latest End")]
		[InlineData("End Latest")]
		[InlineData("Start Latest End")]
		[InlineData("Latest Start End")]
		[InlineData("End Start Latest")]
		[InlineData("Start End Latest")]
		public void DatePickerKeepsTheDatesOfBothItems(string order)
		{
			var picker = new DatePicker();
			foreach (var path in order.Split(' '))
			{
				Bind(picker, path switch
				{
					"Start" => DatePicker.MinimumDateProperty,
					"Latest" => DatePicker.MaximumDateProperty,
					_ => DatePicker.DateProperty,
				}, path, path == "End");
			}

			var january = TripIn(1);
			var june = TripIn(6);

			foreach (var trip in new[] { january, june, january, june })
			{
				picker.BindingContext = trip;

				Assert.Equal(new DateTime(2026, 1, 10), january.End);
				Assert.Equal(new DateTime(2026, 6, 10), june.End);
				Assert.Equal(trip.End, picker.Date);
				if (order.Contains("Start", StringComparison.Ordinal))
					Assert.Equal(trip.Start, picker.MinimumDate);
				if (order.Contains("Latest", StringComparison.Ordinal))
					Assert.Equal(trip.Latest, picker.MaximumDate);
			}
		}

		[Fact]
		public void DatePickerStillLimitsTheDateOfTheNewItem()
		{
			var picker = new DatePicker();
			Bind(picker, DatePicker.MinimumDateProperty, nameof(Trip.Start));
			Bind(picker, DatePicker.DateProperty, nameof(Trip.End), true);

			picker.BindingContext = TripIn(1);
			picker.BindingContext = new Trip { Start = new DateTime(2026, 6, 1), End = new DateTime(2026, 5, 1) };

			Assert.Equal(new DateTime(2026, 6, 1), picker.Date);
		}

		[Fact]
		public void DatePickerLimitsAnUnboundDate()
		{
			var picker = new DatePicker { Date = new DateTime(2026, 1, 5) };
			Bind(picker, DatePicker.MinimumDateProperty, nameof(Trip.Start));

			picker.BindingContext = TripIn(6);

			Assert.Equal(new DateTime(2026, 6, 1), picker.Date);
		}

		[Fact]
		public void ALimitThatChangesLaterStillMovesTheDate()
		{
			var picker = new DatePicker();
			Bind(picker, DatePicker.MinimumDateProperty, nameof(Trip.Start));
			Bind(picker, DatePicker.DateProperty, nameof(Trip.End), true);
			var trip = TripIn(1);
			picker.BindingContext = trip;

			picker.MinimumDate = new DateTime(2026, 1, 15);

			Assert.Equal(new DateTime(2026, 1, 15), picker.Date);
			Assert.Equal(new DateTime(2026, 1, 15), trip.End);
		}

		[Theory]
		[InlineData(false, "Maximum Value")]
		[InlineData(false, "Value Maximum")]
		[InlineData(false, "Minimum Maximum Value")]
		[InlineData(false, "Value Maximum Minimum")]
		[InlineData(true, "Maximum Value")]
		[InlineData(true, "Value Maximum")]
		[InlineData(true, "Minimum Maximum Value")]
		[InlineData(true, "Value Maximum Minimum")]
		public void SliderAndStepperKeepTheValuesOfBothItems(bool stepper, string order)
		{
			View control = stepper ? new Stepper() : new Slider();
			foreach (var path in order.Split(' '))
			{
				Bind(control, path switch
				{
					"Minimum" => stepper ? Stepper.MinimumProperty : Slider.MinimumProperty,
					"Maximum" => stepper ? Stepper.MaximumProperty : Slider.MaximumProperty,
					_ => stepper ? Stepper.ValueProperty : Slider.ValueProperty,
				}, path, path == "Value");
			}

			var low = new Setting { Minimum = 10, Maximum = 20, Value = 15 };
			var high = new Setting { Minimum = 60, Maximum = 70, Value = 65 };

			foreach (var setting in new[] { low, high, low, high })
			{
				control.BindingContext = setting;

				Assert.Equal(15, low.Value);
				Assert.Equal(65, high.Value);
				Assert.Equal(setting.Value, stepper ? ((Stepper)control).Value : ((Slider)control).Value);
				Assert.Equal(setting.Maximum, stepper ? ((Stepper)control).Maximum : ((Slider)control).Maximum);
			}
		}

		class Draft
		{
			public double Maximum { get; set; }
			public double? Value { get; set; }
		}

		[Fact]
		public void ALimitedTargetNullValueIsNotWrittenToTheNewItem()
		{
			var slider = new Slider();
			Bind(slider, Slider.MaximumProperty, nameof(Draft.Maximum));
			slider.SetBinding(Slider.ValueProperty, new Binding(nameof(Draft.Value), BindingMode.TwoWay) { TargetNullValue = 50d });
			slider.BindingContext = new Draft { Maximum = 100 };
			Assert.Equal(50, slider.Value);

			var draft = new Draft { Maximum = 10 };
			slider.BindingContext = draft;

			Assert.Equal(10, slider.Value);
			Assert.Null(draft.Value);
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void AValueOutsideItsOwnLimitsIsLimited(bool valueFirst)
		{
			var slider = new Slider();
			if (valueFirst)
				Bind(slider, Slider.ValueProperty, nameof(Setting.Value), true);
			Bind(slider, Slider.MaximumProperty, nameof(Setting.Maximum));
			if (!valueFirst)
				Bind(slider, Slider.ValueProperty, nameof(Setting.Value), true);
			slider.BindingContext = new Setting { Maximum = 100, Value = 80 };

			var low = new Setting { Maximum = 10, Value = 30 };
			slider.BindingContext = low;

			Assert.Equal(10, slider.Value);
			Assert.Equal(10, low.Value);
		}

		[Fact]
		public void AnUnboundValueComesBackWhenTheNewLimitsAllowIt()
		{
			var slider = new Slider { Maximum = 100, Value = 80 };
			Bind(slider, Slider.MaximumProperty, nameof(Setting.Maximum));

			slider.BindingContext = new Setting { Maximum = 10 };
			Assert.Equal(10, slider.Value);

			slider.BindingContext = new Setting { Maximum = 200 };
			Assert.Equal(80, slider.Value);
		}
	}
}
