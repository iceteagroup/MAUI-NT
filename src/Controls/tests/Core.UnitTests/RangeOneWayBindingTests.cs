using System.ComponentModel;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	// A OneWay binding of Value keeps working after the range changes or the user moves the control (dotnet/maui#42442)
	public class RangeOneWayBindingTests : BaseTestFixture
	{
		class Media : INotifyPropertyChanged
		{
			double _position = 40;
			double _duration = 90;
			double _start;

			public event PropertyChangedEventHandler PropertyChanged;

			public double Position { get => _position; set => Set(ref _position, value, nameof(Position)); }
			public double Duration { get => _duration; set => Set(ref _duration, value, nameof(Duration)); }
			public double Start { get => _start; set => Set(ref _start, value, nameof(Start)); }

			void Set(ref double field, double value, string name)
			{
				field = value;
				PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
			}
		}

		static BindableProperty Property(bool stepper, string name) => name switch
		{
			"Start" => stepper ? Stepper.MinimumProperty : Slider.MinimumProperty,
			"Duration" => stepper ? Stepper.MaximumProperty : Slider.MaximumProperty,
			_ => stepper ? Stepper.ValueProperty : Slider.ValueProperty,
		};

		static View Create(bool stepper, string order)
		{
			View control = stepper ? new Stepper() : new Slider { Maximum = 100 };
			foreach (var name in order.Split(' '))
				control.SetBinding(Property(stepper, name), name, BindingMode.OneWay);
			return control;
		}

		[Theory]
		[InlineData(false, "Duration Position")]
		[InlineData(false, "Position Duration")]
		[InlineData(false, "Start Position")]
		[InlineData(true, "Duration Position")]
		[InlineData(true, "Position Duration")]
		[InlineData(true, "Start Position")]
		public void FollowsAfterTheRangeChanged(bool stepper, string order)
		{
			var control = Create(stepper, order);
			var media = new Media();
			control.BindingContext = media;
			Assert.Equal(40d, control.GetValue(Property(stepper, "Position")));

			media.Position = 60;
			Assert.Equal(60d, control.GetValue(Property(stepper, "Position")));

			media.Duration = 80;
			media.Start = 5;
			media.Position = 70;
			Assert.Equal(70d, control.GetValue(Property(stepper, "Position")));
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void FollowsAfterTheUserMovedIt(bool stepper)
		{
			var control = Create(stepper, "Position");
			var media = new Media();
			control.BindingContext = media;

			((IRange)control).Value = 55;
			Assert.Equal(55d, control.GetValue(Property(stepper, "Position")));

			media.Position = 60;
			Assert.Equal(60d, control.GetValue(Property(stepper, "Position")));
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void AStyleAppliedLaterDoesNotBreakTheLimits(bool stepper)
		{
			View control = stepper ? new Stepper() : new Slider();
			control.SetValue(Property(stepper, "Duration"), 50d);

			var style = new Style(control.GetType());
			style.Setters.Add(Property(stepper, "Position"), 80d);
			control.Style = style;

			Assert.Equal(50d, control.GetValue(Property(stepper, "Position")));
		}
	}
}
