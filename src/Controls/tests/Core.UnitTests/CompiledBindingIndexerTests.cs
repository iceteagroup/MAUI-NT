using System.Collections.Generic;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	// dotnet/maui#42378: a compiled binding reads and writes through an indexer with any constant key
	public class CompiledBindingIndexerTests : BaseTestFixture
	{
		internal enum Key
		{
			A,
			B,
		}

		internal class ViewModel
		{
			public Dictionary<char, string> Chars { get; } = new() { ['a'] = "before" };
			public Dictionary<long, string> Longs { get; } = new() { [5L] = "before" };
			public Dictionary<bool, string> Bools { get; } = new() { [true] = "before" };
			public Dictionary<double, string> Doubles { get; } = new() { [1.5] = "before" };
			public Dictionary<Key, string> Enums { get; } = new() { [Key.B] = "before" };
			public Dictionary<string, string> Strings { get; } = new() { ["a\"b\\c"] = "before" };
			public Dictionary<object, string> Objects { get; } = new() { [2.0] = "before" };
		}

		readonly ViewModel _viewModel = new();
		readonly Entry _entry;

		public CompiledBindingIndexerTests() => _entry = new Entry { BindingContext = _viewModel };

		void Edit()
		{
			Assert.Equal("before", _entry.Text);
			_entry.Text = "after";
		}

		[Fact]
		public void ACharKey()
		{
			_entry.SetBinding(Entry.TextProperty, static (ViewModel vm) => vm.Chars['a']);
			Edit();
			Assert.Equal("after", _viewModel.Chars['a']);
		}

		[Fact]
		public void ALongKey()
		{
			_entry.SetBinding(Entry.TextProperty, static (ViewModel vm) => vm.Longs[5L]);
			Edit();
			Assert.Equal("after", _viewModel.Longs[5L]);
		}

		[Fact]
		public void ABoolKey()
		{
			_entry.SetBinding(Entry.TextProperty, static (ViewModel vm) => vm.Bools[true]);
			Edit();
			Assert.Equal("after", _viewModel.Bools[true]);
		}

		[Fact]
		public void ADoubleKey()
		{
			_entry.SetBinding(Entry.TextProperty, static (ViewModel vm) => vm.Doubles[1.5]);
			Edit();
			Assert.Equal("after", _viewModel.Doubles[1.5]);
		}

		[Fact]
		public void AnEnumKey()
		{
			_entry.SetBinding(Entry.TextProperty, static (ViewModel vm) => vm.Enums[Key.B]);
			Edit();
			Assert.Equal("after", _viewModel.Enums[Key.B]);
		}

		internal class Node : System.ComponentModel.INotifyPropertyChanged
		{
			string _text = "before";

			public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;

			public string this[Key key]
			{
				get => key == Key.B ? _text : "";
				set
				{
					_text = value;
					PropertyChanged?.Invoke(this, new($"Item[{key}]"));
				}
			}
		}

		// dotnet/maui#42780
		[Fact]
		public void AnEnumKeyFollowsItsChangeNotification()
		{
			var node = new Node();
			var compiled = new Label { BindingContext = node };
			compiled.SetBinding(Label.TextProperty, static (Node source) => source[Key.B]);
			var reflected = new Label { BindingContext = node };
			reflected.SetBinding(Label.TextProperty, "[B]");
			Assert.Equal("before", compiled.Text);

			node[Key.B] = "after";

			Assert.Equal("after", compiled.Text);
			Assert.Equal("after", reflected.Text);
		}

		[Fact]
		public void AStringKeyWithAQuotationMark()
		{
			_entry.SetBinding(Entry.TextProperty, static (ViewModel vm) => vm.Strings["a\"b\\c"]);
			Edit();
			Assert.Equal("after", _viewModel.Strings["a\"b\\c"]);
		}

		[Fact]
		public void ADoubleKeyOfAnObjectIndexer()
		{
			_entry.SetBinding(Entry.TextProperty, static (ViewModel vm) => vm.Objects[2.0]);
			Edit();
			Assert.Equal("after", Assert.Single(_viewModel.Objects).Value);
		}
	}
}
