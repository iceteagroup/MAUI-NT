using System;
using System.Collections.Generic;
using System.Text;

namespace Microsoft.Maui.Controls
{
	public partial class VisualElement
	{
		/// <summary>Raises Loaded or Unloaded when the window was opened again or closed.</summary>
		internal void UpdateLoaded() => HandlePlatformUnloadedLoaded();

		partial void HandlePlatformUnloadedLoaded()
		{
			// The elements of a closed window keep their Window
			if (this.IsLoaded && Window is not { IsDestroyed: true })
			{
				SendLoaded(false);
			}
			else
			{
				SendUnloaded(false);
			}
		}
	}
}
