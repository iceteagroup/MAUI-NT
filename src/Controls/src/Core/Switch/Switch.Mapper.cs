#nullable enable
using Microsoft.Maui.Handlers;

namespace Microsoft.Maui.Controls
{
	public partial class Switch
	{
		static Switch() => RemapForControls();

		private new static void RemapForControls()
		{
			VisualElement.RemapIfNeeded();

		}

	}
}
