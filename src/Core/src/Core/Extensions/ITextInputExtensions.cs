using System;
using System.Collections.Generic;
using System.Text;

namespace Microsoft.Maui
{
	public static class ITextInputExtensions
	{
		public static void UpdateText(this ITextInput textInput, string? text)
		{
			// Even though <null> is technically different to "", it has no
			// functional difference to apps. Thus, hide it.
			var mauiText = textInput.Text ?? string.Empty;
			var platformText = text ?? string.Empty;

			var maxLength = textInput.MaxLength;

			if (maxLength >= 0 && platformText.Length > maxLength)
				platformText = platformText.Substring(0, maxLength);

			if (mauiText != platformText)
				textInput.Text = platformText;
		}


	}
}
