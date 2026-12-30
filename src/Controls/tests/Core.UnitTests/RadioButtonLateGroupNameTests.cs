using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	// The group name comes after the buttons, for example from a binding (dotnet/maui#42441)
	public class RadioButtonLateGroupNameTests : BaseTestFixture
	{
		class ViewModel : BindableObject
		{
			public static readonly BindableProperty SelectionProperty = BindableProperty.Create(nameof(Selection), typeof(object), typeof(ViewModel));

			public string GroupName { get; set; } = "animals";

			public object Selection { get => GetValue(SelectionProperty); set => SetValue(SelectionProperty, value); }
		}

		[Fact]
		public void CheckedButtonBecomesTheSelectedValue()
		{
			var layout = new VerticalStackLayout { new RadioButton { Value = "Cat" }, new RadioButton { Value = "Dog", IsChecked = true } };

			RadioButtonGroup.SetGroupName(layout, "animals");

			Assert.Equal("Dog", RadioButtonGroup.GetSelectedValue(layout));
		}

		[Fact]
		public void SelectedValueChecksItsButton()
		{
			var cat = new RadioButton { Value = "Cat" };
			var dog = new RadioButton { Value = "Dog" };
			var layout = new VerticalStackLayout();
			RadioButtonGroup.SetSelectedValue(layout, "Dog");
			layout.Add(cat);
			layout.Add(new Grid { dog });

			layout.SetBinding(RadioButtonGroup.GroupNameProperty, nameof(ViewModel.GroupName));
			layout.BindingContext = new ViewModel();

			Assert.True(dog.IsChecked);
			Assert.False(cat.IsChecked);
			Assert.Equal("Dog", RadioButtonGroup.GetSelectedValue(layout));
		}

		[Theory]
		[InlineData(true, null)]
		[InlineData(true, "Cat")]
		[InlineData(false, null)]
		[InlineData(false, "Cat")]
		public void PageAndViewModelAgree(bool nameFirst, string selection)
		{
			var cat = new RadioButton { Value = "Cat" };
			var dog = new RadioButton { Value = "Dog", IsChecked = true };
			var layout = new VerticalStackLayout { cat, dog };
			if (nameFirst)
				layout.SetBinding(RadioButtonGroup.GroupNameProperty, nameof(ViewModel.GroupName));
			layout.SetBinding(RadioButtonGroup.SelectedValueProperty, nameof(ViewModel.Selection));
			if (!nameFirst)
				layout.SetBinding(RadioButtonGroup.GroupNameProperty, nameof(ViewModel.GroupName));

			var viewModel = new ViewModel { Selection = selection };
			layout.BindingContext = viewModel;

			var isChecked = cat.IsChecked ? "Cat" : dog.IsChecked ? "Dog" : null;
			Assert.False(cat.IsChecked && dog.IsChecked);
			Assert.Equal(isChecked, viewModel.Selection);
			Assert.Equal(isChecked, RadioButtonGroup.GetSelectedValue(layout));
		}

		[Fact]
		public void ButtonsOfAnotherGroupStayOut()
		{
			var layout = new VerticalStackLayout { new RadioButton { Value = "Red", GroupName = "colors", IsChecked = true }, new RadioButton { Value = "Dog" } };

			RadioButtonGroup.SetGroupName(layout, "animals");

			Assert.Null(RadioButtonGroup.GetSelectedValue(layout));
		}
	}
}
