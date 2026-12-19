using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Microsoft.Maui.Controls
{
	/// <summary>
	/// Represents a MenuFlyoutItem.
	/// </summary>
	[System.ComponentModel.ToolboxItem(true)]
	[System.ComponentModel.Category("Page")]
	[System.ComponentModel.ToolboxItemFilter("Microsoft.Maui.Controls.Page", System.ComponentModel.ToolboxItemFilterType.Require)]
	public partial class MenuFlyoutItem : MenuItem, IMenuFlyoutItem
	{
		/// <summary>
		/// Initializes a new MenuFlyoutItem instance.
		/// </summary>
		public MenuFlyoutItem()
		{
			var collection = new ObservableCollection<KeyboardAccelerator>();
			collection.CollectionChanged += (sender, e) => OnPropertyChanged(nameof(KeyboardAccelerators));
			KeyboardAccelerators = collection;
		}

		/// <summary>
		/// Gets the list of KeyboardAccelerators for the MenuFlyoutItem.
		/// </summary>
		public IList<KeyboardAccelerator> KeyboardAccelerators { get; }

		IReadOnlyList<IKeyboardAccelerator>? IMenuFlyoutItem.KeyboardAccelerators => new List<IKeyboardAccelerator>(KeyboardAccelerators);
	}
}