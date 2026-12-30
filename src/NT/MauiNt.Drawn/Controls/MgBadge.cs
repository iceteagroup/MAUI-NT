using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics.Text;

namespace Microsoft.Maui.Platform.MauiGraphics.Controls;

/// <summary>The badge of a tab or a toolbar item: null hides it, an empty string shows a dot, anything else is the text.</summary>
static class MgBadge
{
	const double Height = 16;
	const double Dot = 8;

	/// <summary>Draws the badge from <paramref name="at"/> to the right: its left edge, and the middle of its height.</summary>
	public static void Draw(MgCanvas canvas, string? badge, Color? color, Color? textColor, Point at)
	{
		if (badge is null)
			return;
		var paint = Paint(color);
		if (badge.Length == 0)
		{
			canvas.DrawCircle((float)(at.X + Dot / 2), (float)at.Y - 2, (float)(Dot / 2), paint);
			return;
		}
		var text = Layout(badge, textColor);
		Draw(canvas, text, new Rect(at.X, at.Y - Height / 2, Width(text), Height), paint);
	}

	/// <summary>
	/// Draws the badge over a button <paramref name="size"/> large: it starts at <paramref name="start"/> from the leading edge, or
	/// further back when it would not fit, and is cut off when it is wider than the button.
	/// </summary>
	public static void DrawOver(MgCanvas canvas, string? badge, Color? color, Color? textColor, Size size, double start, double middle, bool rightToLeft)
	{
		if (badge is null)
			return;
		var text = badge.Length == 0 ? null : Layout(badge, textColor, size.Width - 8);
		var width = text is null ? Dot : Width(text);
		var x = Math.Max(0, Math.Min(start, size.Width - width));
		if (rightToLeft)
			x = size.Width - x - width;
		var paint = Paint(color);
		if (text is null)
			canvas.DrawCircle((float)(x + Dot / 2), (float)middle, (float)(Dot / 2), paint);
		else
			Draw(canvas, text, new Rect(x, middle - Height / 2, width, Height), paint);
	}

	/// <summary>What a screen reader says: the name with the badge's text.</summary>
	public static string? Describe(string? name, string? badge)
		=> string.IsNullOrEmpty(badge) ? name : string.IsNullOrEmpty(name) ? badge : $"{name}, {badge}";

	static RenderPaint Paint(Color? color) => new() { IsAntialias = true, Color = color?.ToRender() ?? MgTheme.Current.Error };

	static TextLayout Layout(string badge, Color? textColor, double maximum = double.PositiveInfinity)
	{
		var style = new TextStyle { FontSize = 10, FontWeight = 700, Color = textColor?.ToRender() ?? RenderColors.White };
		var text = new TextLayout(badge, style, new TextLayoutOptions());
		return text.Size.Width <= maximum ? text : new TextLayout(badge, style, new TextLayoutOptions { MaxWidth = (float)maximum, LineBreakMode = LineBreakMode.TailTruncation });
	}

	static double Width(TextLayout text) => Math.Max(Height, text.Size.Width + 8);

	static void Draw(MgCanvas canvas, TextLayout text, Rect rect, RenderPaint paint)
	{
		canvas.DrawRoundRect(MgPaints.RoundRect(rect, Height / 2), paint);
		text.Draw(canvas, (float)(rect.X + (rect.Width - text.Size.Width) / 2), (float)(rect.Y + (Height - text.Size.Height) / 2), (float)text.Size.Width);
	}
}
