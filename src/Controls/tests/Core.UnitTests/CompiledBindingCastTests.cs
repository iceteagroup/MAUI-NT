using System.Collections.Generic;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	// dotnet/maui#42315: a compiled binding whose getter ends in a cast writes back
	public class CompiledBindingCastTests : BaseTestFixture
	{
		internal class Pet
		{
		}

		internal class ViewModel
		{
			public object Any { get; set; } = "before";
			public string Text { get; set; } = "before";
			public object AnyNumber { get; set; } = 1;
			public Pet SelectedPet { get; set; } = new();
			public Dictionary<string, object> Values { get; } = new() { ["name"] = "before" };
			public ViewModel Child { get; set; }
		}

		[Fact]
		public void ACastOfTheMember()
		{
			var viewModel = new ViewModel();
			var entry = new Entry { BindingContext = viewModel };

			entry.SetBinding(Entry.TextProperty, static (ViewModel vm) => (string)vm.Any);
			Assert.Equal("before", entry.Text);

			entry.Text = "after";
			Assert.Equal("after", viewModel.Any);
		}

		[Fact]
		public void AnAsCastOfTheMember()
		{
			var viewModel = new ViewModel { Any = null };
			var entry = new Entry { BindingContext = viewModel };

			entry.SetBinding(Entry.TextProperty, static (ViewModel vm) => vm.Any as string);

			entry.Text = "after";
			Assert.Equal("after", viewModel.Any);
		}

		[Fact]
		public void ACastThatIsNotNeeded()
		{
			var viewModel = new ViewModel();
			var entry = new Entry { BindingContext = viewModel };

			entry.SetBinding(Entry.TextProperty, static (ViewModel vm) => (string)vm.Text);

			entry.Text = "after";
			Assert.Equal("after", viewModel.Text);
		}

		[Fact]
		public void ACastToAValueType()
		{
			var viewModel = new ViewModel();
			var picker = new Picker { ItemsSource = new[] { "a", "b", "c" }, BindingContext = viewModel };

			picker.SetBinding(Picker.SelectedIndexProperty, static (ViewModel vm) => (int)vm.AnyNumber);
			Assert.Equal(1, picker.SelectedIndex);

			picker.SelectedIndex = 2;
			Assert.Equal(2, viewModel.AnyNumber);
		}

		[Fact]
		public void ACastOfAnIndexer()
		{
			var viewModel = new ViewModel();
			var entry = new Entry { BindingContext = viewModel };

			entry.SetBinding(Entry.TextProperty, static (ViewModel vm) => (string)vm.Values["name"]);

			entry.Text = "after";
			Assert.Equal("after", viewModel.Values["name"]);
		}

		[Fact]
		public void ACastAfterAConditionalAccess()
		{
			var viewModel = new ViewModel { Child = new ViewModel() };
			var entry = new Entry { BindingContext = viewModel };

			entry.SetBinding(Entry.TextProperty, static (ViewModel vm) => vm.Child?.Any as string);

			entry.Text = "after";
			Assert.Equal("after", viewModel.Child.Any);
		}

		[Fact]
		public void AnUpcastWritesOnlyWhatTheMemberCanHold()
		{
			var viewModel = new ViewModel();
			var pets = new object[] { viewModel.SelectedPet, new Pet(), "not a pet" };
			var picker = new Picker { ItemsSource = pets, BindingContext = viewModel };

			picker.SetBinding(Picker.SelectedItemProperty, static (ViewModel vm) => (object)vm.SelectedPet);

			picker.SelectedItem = pets[1];
			Assert.Same(pets[1], viewModel.SelectedPet);

			picker.SelectedItem = pets[2];
			Assert.Same(pets[1], viewModel.SelectedPet);
		}
	}
}
