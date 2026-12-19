using System;
using PlatformView = System.Object;

namespace Microsoft.Maui
{
	[Obsolete("Use Microsoft.Maui.Accessibility.SemanticScreenReader")]
	public static partial class SemanticExtensions
	{
		public static void SetSemanticFocus(this IView element)
		{
			if (element?.Handler?.PlatformView is not PlatformView platformView)
				throw new NullReferenceException("Can't access view from a null handler");

		}
	}
}
