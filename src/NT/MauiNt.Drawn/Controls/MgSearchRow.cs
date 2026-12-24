using Microsoft.Maui.Graphics;

namespace Microsoft.Maui.Platform.MauiGraphics.Controls;

/// <summary>
/// The row with a search box below a navigation bar: the query icon, the text, and a button that clears the text or,
/// while there is none, the application's own one (SearchHandler.ClearPlaceholderIcon).
/// </summary>
public class MgSearchRow : MgView
{
	public const double RowHeight = 52;
	const double BoxHeight = 38;
	const double IconWidth = 40;

	RenderImage? _queryIcon;

	public MgSearchRow()
	{
		Add(TextBox);
		Add(ClearButton);
		Add(PlaceholderButton);
		Semantics.Landmark = MgLandmark.Search;
		TextBox.FocusChanged += (_, _) => Invalidate();
	}

	public MgTextBoxView TextBox { get; } = new() { ShowFrame = false, Padding = new Thickness(0, 4) };
	public MgIconButton ClearButton { get; } = new() { Kind = MgBarButtonKind.Clear, IsVisible = false };
	public MgIconButton PlaceholderButton { get; } = new() { IsVisible = false };

	/// <summary>The bar's color, which the row goes on with.</summary>
	public Color? BarBackgroundColor { get; set; }

	/// <summary>The color of the box; null for the theme's.</summary>
	public Color? BoxColor { get; set; }

	/// <summary>The color of the query icon; null for the theme's, or an image's own.</summary>
	public Color? IconColor { get; set; }

	/// <summary>The application's image in place of the magnifier.</summary>
	public RenderImage? QueryIcon { get => _queryIcon; set => SetRef(ref _queryIcon, value); }

	/// <summary>The box, in the row's coordinates.</summary>
	public Rect BoxBounds { get; private set; }

	protected override bool HitTestSelf(Point point) => true;

	/// <summary>Places the box, clear of the system's UI at the sides.</summary>
	public void LayoutRow(Thickness safe)
	{
		const double margin = 12;
		var box = BoxBounds = new Rect(safe.Left + margin, (Height - BoxHeight) / 2, Math.Max(0, Width - safe.HorizontalThickness - margin * 2), BoxHeight);
		var button = ClearButton.IsVisible || PlaceholderButton.IsVisible ? BoxHeight : 12;
		double Place(double x, double width) => IsRightToLeft ? box.Right - x - width : box.X + x;
		var textWidth = Math.Max(0, box.Width - IconWidth - button);
		TextBox.Frame = new Rect(Place(IconWidth, textWidth), box.Y, textWidth, BoxHeight);
		ClearButton.Frame = PlaceholderButton.Frame = new Rect(Place(box.Width - BoxHeight, BoxHeight), box.Y, BoxHeight, BoxHeight);
	}

	protected override void DrawBackground(MgCanvas canvas)
	{
		var theme = MgTheme.Current;
		canvas.DrawRect(Bounds.ToRenderRect(), new RenderPaint { Color = BarBackgroundColor?.ToRender() ?? theme.Background });
		canvas.DrawRect(0, (float)Height - 1, (float)Width, 1, new RenderPaint { Color = theme.Outline.WithOpacity(0.6) });
	}

	protected override void OnDraw(MgCanvas canvas)
	{
		var theme = MgTheme.Current;
		var opacity = TextBox.IsEffectivelyEnabled ? 1 : theme.DisabledOpacity;
		var paint = new RenderPaint { IsAntialias = true, Color = BoxColor?.ToRender() ?? theme.OnSurface.WithOpacity(0.07) };
		canvas.DrawRoundRect(MgPaints.RoundRect(BoxBounds, BoxHeight / 2), paint);
		if (TextBox.IsFocused)
		{
			paint.Color = theme.Primary;
			paint.Style = RenderPaintStyle.Stroke;
			paint.StrokeWidth = 2;
			canvas.DrawRoundRect(MgPaints.RoundRect(BoxBounds.Inflate(-1, -1), BoxHeight / 2 - 1), paint);
		}

		var center = new RenderPoint((float)(IsRightToLeft ? BoxBounds.Right - 22 : BoxBounds.X + 22), (float)BoxBounds.Center.Y);
		var color = (IconColor?.ToRender() ?? theme.OnSurfaceMuted).WithOpacity(opacity);
		if (_queryIcon is { } icon)
		{
			var image = new RenderPaint { IsAntialias = true };
			if (IconColor is not null)
				image.ColorFilter = RenderColorFilter.CreateBlendMode(color, RenderBlendMode.SrcIn);
			var rect = MgImages.AspectRect(Aspect.AspectFit, new Size(icon.Width, icon.Height), new Rect(center.X - 10, center.Y - 10, 20, 20));
			canvas.DrawImage(icon, rect.ToRenderRect(), new RenderSamplingOptions(RenderFilterMode.Linear, RenderMipmapMode.Linear), image);
		}
		else
		{
			DrawMagnifier(canvas, center, new RenderPaint { IsAntialias = true, Color = color, Style = RenderPaintStyle.Stroke, StrokeWidth = 2, StrokeCap = RenderStrokeCap.Round });
		}
	}

	internal static void DrawMagnifier(MgCanvas canvas, RenderPoint center, RenderPaint stroke)
	{
		canvas.DrawCircle(new RenderPoint(center.X - 1.5f, center.Y - 1.5f), 5.5f, stroke);
		var handle = new RenderPath();
		handle.MoveTo(center.X + 2.5f, center.Y + 2.5f);
		handle.LineTo(center.X + 7, center.Y + 7);
		canvas.DrawPath(handle, stroke);
	}
}

/// <summary>The suggestions of a search box: a raised surface that holds the list. The search box keeps the focus.</summary>
public class MgSearchResults : MgView
{
	const float Radius = 12;

	public MgSearchResults()
	{
		HandlesInput = true;
		KeepsFocus = true;
	}

	protected override void OnPointerPressed(MgPointerEventArgs e) => e.Handled = true;

	protected override void DrawBackground(MgCanvas canvas)
	{
		var theme = MgTheme.Current;
		var paint = new RenderPaint { IsAntialias = true };
		for (var i = 3; i >= 1; i--)
		{
			paint.Color = RenderColors.Black.WithAlpha(10);
			canvas.DrawRoundRect(MgPaints.RoundRect(new Rect(-i * 2, 0, Width + i * 4, Height + i * 3), Radius + i * 2), paint);
		}
		var shape = MgPaints.RoundRect(Bounds, Radius);
		paint.Color = theme.Surface;
		canvas.DrawRoundRect(shape, paint);
		paint.Color = theme.Outline;
		paint.Style = RenderPaintStyle.Stroke;
		paint.StrokeWidth = 1;
		canvas.DrawRoundRect(shape, paint);
	}
}
