#nullable disable
using System;
using System.Collections.Generic;
using Microsoft.Maui.Controls.Compatibility;
using Microsoft.Maui.Handlers;

namespace Microsoft.Maui.Controls
{
	/// <summary>A <see cref="Microsoft.Maui.Controls.View"/> that displays text.</summary>
	public partial class Label
	{
		static Label() => RemapForControls();

		private new static void RemapForControls()
		{
			VisualElement.RemapIfNeeded();

			// Adjust the mappings to preserve Controls.Label legacy behaviors
			// ILabel does not include the TextType property, so we map it here to handle HTML text
			// And we map some of the other property handlers to Controls-specific versions that avoid stepping on HTML text settings

			// these just refresh Text / FormattedText
			LabelHandler.Mapper.ReplaceMapping<Label, ILabelHandler>(nameof(TextType), MapTextType);
			LabelHandler.Mapper.ReplaceMapping<Label, ILabelHandler>(nameof(TextTransform), MapTextTransform);

			// these are really a single property
			LabelHandler.Mapper.ReplaceMapping<Label, ILabelHandler>(nameof(Text), MapText);
			LabelHandler.Mapper.ReplaceMapping<Label, ILabelHandler>(nameof(FormattedText), MapFormattedText);

			LabelHandler.Mapper.ReplaceMapping<Label, ILabelHandler>(nameof(LineBreakMode), MapLineBreakMode);
			LabelHandler.Mapper.ReplaceMapping<Label, ILabelHandler>(nameof(MaxLines), MapMaxLines);



			// platform-specifics
		}


		// Some properties just need to re-evaluate the Text property
		// which then makes a decision about Text vs FormattedText:
		//  - TextType
		//  - TextTransform
		public static void MapTextType(LabelHandler handler, Label label) =>
			MapTextOrFormattedText(handler, label);
		public static void MapTextType(ILabelHandler handler, Label label) =>
			MapTextOrFormattedText(handler, label);
		static void MapTextTransform(ILabelHandler handler, Label label) =>
			MapTextOrFormattedText(handler, label);
		static void MapFormattedText(ILabelHandler handler, Label label)
		{
			if (label.IsConnectingHandler())
				return;

			MapText(handler, label);
		}

		static void MapTextOrFormattedText(ILabelHandler handler, Label label)
		{
			if (label.IsConnectingHandler())
				return;

			if (label.HasFormattedTextSpans)
				handler.UpdateValue(nameof(FormattedText));
			else
				handler.UpdateValue(nameof(Text));
		}



		static bool IsPlainText(Label label)
		{
			if (label.HasFormattedTextSpans)
				return false;

			if (label.TextType != TextType.Text)
				return false;

			return true;
		}

		static bool IsDefaultFont(Label label)
		{
			if (label.IsSet(Label.FontAttributesProperty))
				return false;

			if (label.IsSet(Label.FontFamilyProperty))
				return false;

			if (label.IsSet(Label.FontSizeProperty))
				return false;

			return true;
		}
	}
}
