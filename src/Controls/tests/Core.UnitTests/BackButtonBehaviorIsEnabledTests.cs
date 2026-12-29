using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	// dotnet/maui#42449
	public class BackButtonBehaviorIsEnabledTests : BaseTestFixture
	{
		class ViewModel : MockViewModel
		{
			bool _isNotBusy;
			public bool IsNotBusy
			{
				get => _isNotBusy;
				set
				{
					_isNotBusy = value;
					OnPropertyChanged();
				}
			}

			public bool CanGoBack { get; set; } = true;
			public Command Command { get; }
			public ViewModel() => Command = new Command(() => { }, () => CanGoBack);
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public void AValueSetByXamlDisablesTheButton(bool commandFirst)
		{
			var behavior = new BackButtonBehavior();
			if (commandFirst)
				behavior.Command = new Command(() => { });
			behavior.SetValue(BackButtonBehavior.IsEnabledProperty, false);
			if (!commandFirst)
				behavior.Command = new Command(() => { });

			Assert.False(behavior.IsEnabled);

			(behavior.Command as Command).ChangeCanExecute();
			Assert.False(behavior.IsEnabled);
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public void ABindingAndTheCommandBothCount(bool commandFirst)
		{
			var viewModel = new ViewModel();
			var behavior = new BackButtonBehavior { BindingContext = viewModel };
			if (commandFirst)
				behavior.SetBinding(BackButtonBehavior.CommandProperty, nameof(ViewModel.Command));
			behavior.SetBinding(BackButtonBehavior.IsEnabledProperty, nameof(ViewModel.IsNotBusy));
			if (!commandFirst)
				behavior.SetBinding(BackButtonBehavior.CommandProperty, nameof(ViewModel.Command));

			Assert.False(behavior.IsEnabled);

			viewModel.IsNotBusy = true;
			Assert.True(behavior.IsEnabled);

			viewModel.CanGoBack = false;
			viewModel.Command.ChangeCanExecute();
			Assert.False(behavior.IsEnabled);

			viewModel.IsNotBusy = false;
			viewModel.CanGoBack = true;
			viewModel.Command.ChangeCanExecute();
			Assert.False(behavior.IsEnabled);

			viewModel.IsNotBusy = true;
			Assert.True(behavior.IsEnabled);
		}

		[Fact]
		public void TheValueComesBackWhenTheCommandCanRun()
		{
			var canExecute = false;
			var command = new Command(() => { }, () => canExecute);
			var behavior = new BackButtonBehavior { Command = command };
			Assert.False(behavior.IsEnabled);

			behavior.IsEnabled = true;
			Assert.False(behavior.IsEnabled);

			canExecute = true;
			command.ChangeCanExecute();
			Assert.True(behavior.IsEnabled);

			behavior.IsEnabled = false;
			Assert.False(behavior.IsEnabled);
			command.ChangeCanExecute();
			Assert.False(behavior.IsEnabled);

			behavior.IsEnabled = true;
			Assert.True(behavior.IsEnabled);

			canExecute = false;
			command.ChangeCanExecute();
			behavior.Command = null;
			Assert.True(behavior.IsEnabled);
		}
	}
}
