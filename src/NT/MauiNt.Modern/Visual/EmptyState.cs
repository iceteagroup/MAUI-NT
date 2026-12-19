// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Windows.Input;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>What an <see cref="EmptyState"/> stands for (its art).</summary>
public enum EmptyStateKind
{
	Empty,
	NoResults,
	Error,
	Offline,
	NoAccess,
	Success,
}

/// <summary>
/// A placeholder for a list or page without content: a symbol, a title, a description and up to two actions.
/// <see cref="Compact"/> lays it out in one row (for errors in a card). Palette names <c>EmptyState.Art</c>,
/// <c>EmptyState.Title</c>, <c>EmptyState.Muted</c>, <c>EmptyState.Border</c>.
/// </summary>
[Category("Modern")]
[ToolboxItem(true)]
public partial class EmptyState : ModernView
{
	public static readonly BindableProperty KindProperty = Prop<EmptyState, EmptyStateKind>(nameof(Kind), EmptyStateKind.Empty);
	public static readonly BindableProperty TitleProperty = Prop<EmptyState, string?>(nameof(Title), "Nothing here yet", measure: true);
	public static readonly BindableProperty DescriptionProperty = Prop<EmptyState, string?>(nameof(Description), null, measure: true);
	public static readonly BindableProperty ActionTextProperty = Prop<EmptyState, string?>(nameof(ActionText), null, measure: true);
	public static readonly BindableProperty SecondaryActionTextProperty = Prop<EmptyState, string?>(nameof(SecondaryActionText), null, measure: true);
	public static readonly BindableProperty CompactProperty = Prop<EmptyState, bool>(nameof(Compact), false, measure: true);
	public static readonly BindableProperty ShowBorderProperty = Prop<EmptyState, bool>(nameof(ShowBorder), true);
	public static readonly BindableProperty ActionCommandProperty = BindableProperty.Create(nameof(ActionCommand), typeof(ICommand), typeof(EmptyState));

	/// <summary>Gets or sets the kind.</summary>
	public EmptyStateKind Kind { get => (EmptyStateKind)GetValue(KindProperty); set => SetValue(KindProperty, value); }

	/// <summary>Gets or sets the title.</summary>
	public string? Title { get => (string?)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }

	/// <summary>Gets or sets the description.</summary>
	public string? Description { get => (string?)GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }

	/// <summary>Gets or sets the main action's text (null: no button).</summary>
	public string? ActionText { get => (string?)GetValue(ActionTextProperty); set => SetValue(ActionTextProperty, value); }

	/// <summary>Gets or sets the second action's text.</summary>
	public string? SecondaryActionText { get => (string?)GetValue(SecondaryActionTextProperty); set => SetValue(SecondaryActionTextProperty, value); }

	/// <summary>Gets or sets whether it lays out in one row.</summary>
	public bool Compact { get => (bool)GetValue(CompactProperty); set => SetValue(CompactProperty, value); }

	/// <summary>Gets or sets whether a dashed border surrounds it.</summary>
	public bool ShowBorder { get => (bool)GetValue(ShowBorderProperty); set => SetValue(ShowBorderProperty, value); }

	/// <summary>Gets or sets the main action's command.</summary>
	public ICommand? ActionCommand { get => (ICommand?)GetValue(ActionCommandProperty); set => SetValue(ActionCommandProperty, value); }

	/// <summary>Raised on a click on the main action.</summary>
	public event EventHandler? ActionClicked;

	/// <summary>Raised on a click on the second action.</summary>
	public event EventHandler? SecondaryActionClicked;

	protected override Size MeasureContent(double widthConstraint, double heightConstraint) => Compact ? new Size(360, 72) : new Size(320, 200);

	Color ArtTone => Kind switch
	{
		EmptyStateKind.Error => ModernTones.Strong(this, "EmptyState", ModernTone.Danger),
		EmptyStateKind.Success => ModernTones.Strong(this, "EmptyState", ModernTone.Success),
		EmptyStateKind.Offline or EmptyStateKind.NoAccess => ModernTones.Strong(this, "EmptyState", ModernTone.Warning),
		_ => ModernTones.Muted(this, "EmptyState"),
	};

	void DrawSymbol(ICanvas canvas, PointF c, float s)
	{
		canvas.StrokeColor = ArtTone;
		canvas.FillColor = ArtTone;
		canvas.StrokeSize = Math.Max(1.5f, s * 0.08f);
		canvas.StrokeLineCap = LineCap.Round;
		canvas.StrokeLineJoin = LineJoin.Round;
		var r = s / 2;
		switch (Kind)
		{
			case EmptyStateKind.NoResults:
				canvas.DrawCircle(c.X - r * 0.15f, c.Y - r * 0.15f, r * 0.5f);
				canvas.DrawLine(c.X + r * 0.22f, c.Y + r * 0.22f, c.X + r * 0.65f, c.Y + r * 0.65f);
				break;
			case EmptyStateKind.Error:
				canvas.DrawCircle(c, r * 0.7f);
				canvas.DrawLine(c.X, c.Y - r * 0.35f, c.X, c.Y + r * 0.08f);
				canvas.FillCircle(c.X, c.Y + r * 0.35f, Math.Max(1.2f, s * 0.05f));
				break;
			case EmptyStateKind.Offline:
				for (var i = 1; i <= 3; i++)
					canvas.DrawPath(ArcPath(c.X, c.Y + r * 0.45f, r * 0.28f * i, -50, 100));
				canvas.DrawLine(c.X - r * 0.7f, c.Y - r * 0.6f, c.X + r * 0.7f, c.Y + r * 0.6f);
				break;
			case EmptyStateKind.NoAccess:
				canvas.DrawRoundedRectangle(c.X - r * 0.5f, c.Y - r * 0.1f, r, r * 0.75f, 2);
				canvas.DrawPath(ArcPath(c.X, c.Y - r * 0.1f, r * 0.32f, -90, 180));
				break;
			case EmptyStateKind.Success:
				canvas.DrawCircle(c, r * 0.7f);
				var check = new PathF();
				check.MoveTo(c.X - r * 0.32f, c.Y);
				check.LineTo(c.X - r * 0.08f, c.Y + r * 0.25f);
				check.LineTo(c.X + r * 0.35f, c.Y - r * 0.25f);
				canvas.DrawPath(check);
				break;
			default:
				canvas.DrawCircle(c, r * 0.45f);
				break;
		}
	}

	RectF Button(ICanvas canvas, string text, float x, float y, bool primary, string part)
	{
		var w = MeasureText(text, 12.5f, FontWeights.Medium).Width + 24;
		var r = new RectF(x, y, w, 28);
		SetPart(part, r);
		var hover = HoverPart == part;
		var accent = ModernTones.Strong(this, "EmptyState", ModernTone.Primary);
		if (primary)
		{
			canvas.FillColor = hover ? ModernTheme.Mix(accent, Colors.Black, 0.1) : accent;
			canvas.FillRoundedRectangle(r, 6);
			DrawText(canvas, text, r.X, r.Y, 12.5f, Palette("EmptyState.ActionText", "#FFFFFF", "#FFFFFF", "OnAccent"), FontWeights.Medium, HorizontalAlignment.Center, r.Width, r.Height);
		}
		else
		{
			canvas.FillColor = hover ? ModernTheme.WithOpacity(accent, 0.08) : Colors.Transparent;
			canvas.FillRoundedRectangle(r, 6);
			canvas.StrokeColor = Palette("EmptyState.Border", "#CED4E5", "#4A5263", "ControlBorder");
			canvas.StrokeSize = 1;
			canvas.DrawRoundedRectangle(r, 6);
			DrawText(canvas, text, r.X, r.Y, 12.5f, ModernTones.Text(this, "EmptyState"), FontWeights.Medium, HorizontalAlignment.Center, r.Width, r.Height);
		}
		return r;
	}

	float ButtonsWidth => (string.IsNullOrEmpty(ActionText) ? 0 : MeasureText(ActionText, 12.5f, FontWeights.Medium).Width + 24)
		+ (string.IsNullOrEmpty(SecondaryActionText) ? 0 : MeasureText(SecondaryActionText, 12.5f, FontWeights.Medium).Width + 32);

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		ClearParts();
		var box = bounds.Inflate(-0.5f, -0.5f);
		if (ShowBorder)
		{
			canvas.StrokeColor = Palette("EmptyState.Border", "#CED4E5", "#4A5263", "Border");
			canvas.StrokeSize = 1;
			canvas.StrokeDashPattern = [4, 3];
			canvas.DrawRoundedRectangle(box, 8);
			canvas.StrokeDashPattern = null;
		}
		var title = Palette("EmptyState.Title", "#14213A", "#E6EAF2", "WindowForeground");
		var muted = Palette("EmptyState.Muted", "#8994AA", "#97A2B6", "MutedForeground");
		var art = Palette("EmptyState.Art", "#EDF0F6", "#2C313C", "ViewAlternate");
		if (Compact)
		{
			var s = 36f;
			var a = new RectF(box.X + 14, box.Center.Y - s / 2, s, s);
			canvas.FillColor = art;
			canvas.FillRoundedRectangle(a, 8);
			DrawSymbol(canvas, a.Center, s * 0.8f);
			var x = a.Right + 14;
			var bw = ButtonsWidth;
			var w = box.Right - 14 - bw - (bw > 0 ? 12 : 0) - x;
			DrawText(canvas, Title, x, box.Center.Y - 18, 13, title, FontWeights.SemiBold, width: w, height: 18);
			DrawText(canvas, Description, x, box.Center.Y + 1, 12, muted, width: w, height: 17);
			var bx = box.Right - 14 - bw;
			if (!string.IsNullOrEmpty(ActionText))
				bx = Button(canvas, ActionText, bx, box.Center.Y - 14, false, "action").Right + 8;
			if (!string.IsNullOrEmpty(SecondaryActionText))
				Button(canvas, SecondaryActionText, bx, box.Center.Y - 14, false, "secondary");
			return;
		}
		var size = 52f;
		var hasButtons = ButtonsWidth > 0;
		var total = size + 14 + 22 + (string.IsNullOrEmpty(Description) ? 0 : 20) + (hasButtons ? 44 : 0);
		var y = box.Center.Y - total / 2;
		var artRect = new RectF(box.Center.X - size / 2, y, size, size);
		canvas.FillColor = art;
		canvas.FillRoundedRectangle(artRect, 12);
		DrawSymbol(canvas, artRect.Center, size * 0.62f);
		y += size + 14;
		DrawText(canvas, Title, box.X + 12, y, 14.5f, title, FontWeights.SemiBold, HorizontalAlignment.Center, box.Width - 24, 22);
		y += 22;
		if (!string.IsNullOrEmpty(Description))
		{
			DrawText(canvas, Description, box.X + 12, y, 12.5f, muted, align: HorizontalAlignment.Center, width: box.Width - 24, height: 20);
			y += 20;
		}
		if (hasButtons)
		{
			var bx = box.Center.X - ButtonsWidth / 2;
			if (!string.IsNullOrEmpty(ActionText))
				bx = Button(canvas, ActionText, bx, y + 14, true, "action").Right + 8;
			if (!string.IsNullOrEmpty(SecondaryActionText))
				Button(canvas, SecondaryActionText, bx, y + 14, false, "secondary");
		}
	}

	protected override void OnClicked(PointF point, string? part)
	{
		if (part == "action")
		{
			ActionClicked?.Invoke(this, EventArgs.Empty);
			if (ActionCommand?.CanExecute(null) == true)
				ActionCommand.Execute(null);
		}
		else if (part == "secondary")
		{
			SecondaryActionClicked?.Invoke(this, EventArgs.Empty);
		}
	}
}
