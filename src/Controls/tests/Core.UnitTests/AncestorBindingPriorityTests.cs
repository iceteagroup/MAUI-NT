using System.ComponentModel;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	// A binding to the BindingContext of an ancestor keeps its priority when that context changes (dotnet/maui#42458)
	public class AncestorBindingPriorityTests : BaseTestFixture
	{
		internal class PlayerViewModel : INotifyPropertyChanged
		{
			double _volume;

			public event PropertyChangedEventHandler PropertyChanged;

			public double Volume
			{
				get => _volume;
				set
				{
					_volume = value;
					PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Volume)));
				}
			}
		}

		static BindingBase Volume(bool compiled, BindingMode mode)
		{
			var source = new RelativeBindingSource(RelativeBindingSourceMode.FindAncestorBindingContext, typeof(PlayerViewModel));
			return compiled
				? Binding.Create(static (PlayerViewModel vm) => vm.Volume, mode, source: source)
				: new Binding(nameof(PlayerViewModel.Volume), mode, source: source);
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public void TwoWayBindingInARowFollowsAfterAnEdit(bool compiled)
		{
			var player = new PlayerViewModel { Volume = 10 };
			var slider = new Slider { Maximum = 100 };
			slider.SetBinding(Slider.ValueProperty, Volume(compiled, BindingMode.TwoWay));
			var row = new Grid { slider };
			var page = new ContentPage { Content = new StackLayout { row }, BindingContext = player };
			row.BindingContext = "an item";
			Assert.Equal(10, slider.Value);

			slider.Value = 40;
			Assert.Equal(40, player.Volume);
			player.Volume = 70;

			Assert.Equal(70, slider.Value);
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public void TwoWayBindingFollowsWhenThePageGetsItsContextLast(bool compiled)
		{
			var player = new PlayerViewModel { Volume = 10 };
			var slider = new Slider { Maximum = 100 };
			slider.SetBinding(Slider.ValueProperty, Volume(compiled, BindingMode.TwoWay));
			var page = new ContentPage { Content = slider };
			page.BindingContext = player;

			slider.Value = 40;
			player.Volume = 70;

			Assert.Equal(70, slider.Value);
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public void VisualStateBindingInARowSetsAndResets(bool compiled)
		{
			var player = new PlayerViewModel { Volume = 0.5 };
			var label = new Label();
			var normal = new VisualState { Name = "Normal" };
			var loud = new VisualState { Name = "Loud" };
			loud.Setters.Add(new Setter { Property = VisualElement.OpacityProperty, Value = Volume(compiled, BindingMode.OneWay) });
			VisualStateManager.SetVisualStateGroups(label, new VisualStateGroupList { new VisualStateGroup { Name = "Common", States = { normal, loud } } });
			var row = new Grid { label };
			var page = new ContentPage { Content = new StackLayout { row }, BindingContext = player };

			VisualStateManager.GoToState(label, "Loud");
			row.BindingContext = "an item";
			Assert.Equal(0.5, label.Opacity);

			VisualStateManager.GoToState(label, "Normal");
			Assert.Equal(1, label.Opacity);
		}
	}
}
