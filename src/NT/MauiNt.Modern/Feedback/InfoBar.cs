// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Windows.Input;
using MauiNt.Automation;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Modern;

/// <summary>The severity of an <see cref="InfoBar"/>.</summary>
public enum InfoBarSeverity
{
	Informational,
	Success,
	Warning,
	Error,
}

/// <summary>
/// An inline message bar (as WinUI's <c>InfoBar</c>): a severity icon, a bold title over the message, an optional
/// action button and a close button, on a tinted background with a colored edge. The message wraps. Closing hides it
/// (<see cref="IsOpen"/>) and raises <see cref="Closed"/>. Palette names <c>InfoBar.&lt;Tone&gt;</c>,
/// <c>InfoBar.&lt;Tone&gt;Soft</c>, <c>InfoBar.Text</c>.
/// </summary>
[Category("Modern")]
[ToolboxItem(true)]
public partial class InfoBar : ModernView
{
	public static readonly BindableProperty TitleProperty = Prop<InfoBar, string?>(nameof(Title), null, measure: true);
	public static readonly BindableProperty MessageProperty = Prop<InfoBar, string?>(nameof(Message), null, measure: true);
	public static readonly BindableProperty SeverityProperty = Prop<InfoBar, InfoBarSeverity>(nameof(Severity), InfoBarSeverity.Informational);
	public static readonly BindableProperty ActionTextProperty = Prop<InfoBar, string?>(nameof(ActionText), null, measure: true);
	public static readonly BindableProperty ActionCommandProperty = Prop<InfoBar, ICommand?>(nameof(ActionCommand), null);
	public static readonly BindableProperty IsClosableProperty = Prop<InfoBar, bool>(nameof(IsClosable), true, measure: true);
	public static readonly BindableProperty IsOpenProperty = Prop<InfoBar, bool>(nameof(IsOpen), true, measure: true, mode: BindingMode.TwoWay,
		changed: (bar, _, open) => bar.IsVisible = open);

	public InfoBar()
	{
		// A text that changes while the bar shows is spoken; the application can turn that off or up.
		MgSemanticProperties.SetLiveSetting(this, MgLiveSetting.Polite);
	}

	/// <summary>Gets or sets the bold title before the message.</summary>
	public string? Title { get => (string?)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }

	/// <summary>Gets or sets the message.</summary>
	public string? Message { get => (string?)GetValue(MessageProperty); set => SetValue(MessageProperty, value); }

	/// <summary>Gets or sets the severity (icon and colors).</summary>
	public InfoBarSeverity Severity { get => (InfoBarSeverity)GetValue(SeverityProperty); set => SetValue(SeverityProperty, value); }

	/// <summary>Gets or sets the text of the action button; null: no button.</summary>
	public string? ActionText { get => (string?)GetValue(ActionTextProperty); set => SetValue(ActionTextProperty, value); }

	/// <summary>Gets or sets the command of the action button.</summary>
	public ICommand? ActionCommand { get => (ICommand?)GetValue(ActionCommandProperty); set => SetValue(ActionCommandProperty, value); }

	/// <summary>Gets or sets whether a close button shows.</summary>
	public bool IsClosable { get => (bool)GetValue(IsClosableProperty); set => SetValue(IsClosableProperty, value); }

	/// <summary>Gets or sets whether the bar shows.</summary>
	public bool IsOpen { get => (bool)GetValue(IsOpenProperty); set => SetValue(IsOpenProperty, value); }

	/// <summary>Raised on a click on the action button.</summary>
	public event EventHandler? ActionClicked;

	/// <summary>Raised when the close button closed the bar.</summary>
	public event EventHandler? Closed;

	const float Pad = 14;
	const float IconSize = 20;
	const float TextSize = 13.5f;
	const float LineHeight = 19;

	ModernTone Tone => Severity switch
	{
		InfoBarSeverity.Success => ModernTone.Success,
		InfoBarSeverity.Warning => ModernTone.Warning,
		InfoBarSeverity.Error => ModernTone.Danger,
		_ => ModernTone.Info,
	};

	float ActionWidth => string.IsNullOrEmpty(ActionText) ? 0 : MeasureText(ActionText, 13, FontWeights.SemiBold).Width + 24;

	float TrailingWidth => ActionWidth + (ActionWidth > 0 ? 8 : 0) + (IsClosable ? 32 : 0);

	// The title (bold), then the message, each wrapped into lines of the available width.
	List<(string Text, bool Bold)> Lines(float width)
	{
		var lines = new List<(string, bool)>();
		Wrap(Title, true);
		Wrap(Message, false);
		return lines;

		void Wrap(string? text, bool bold)
		{
			if (string.IsNullOrEmpty(text))
				return;
			var weight = bold ? FontWeights.SemiBold : FontWeights.Regular;
			var line = "";
			foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
			{
				var candidate = line.Length == 0 ? word : line + " " + word;
				if (line.Length > 0 && MeasureText(candidate, TextSize, weight).Width > width)
				{
					lines.Add((line, bold));
					line = word;
				}
				else
				{
					line = candidate;
				}
			}
			if (line.Length > 0)
				lines.Add((line, bold));
		}
	}

	protected override Size MeasureContent(double widthConstraint, double heightConstraint)
	{
		var width = double.IsInfinity(widthConstraint) ? 560 : (float)widthConstraint;
		var textWidth = Math.Max(80, width - Pad * 2 - IconSize - 12 - TrailingWidth);
		var lines = Math.Max(1, Lines(textWidth).Count);
		return new Size(width, Math.Max(48, Pad * 2 + lines * LineHeight - 4));
	}

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		ClearParts();
		var strong = ModernTones.Strong(this, "InfoBar", Tone);
		var soft = ModernTones.Soft(this, "InfoBar", Tone);
		var text = ModernTones.Text(this, "InfoBar");
		canvas.FillColor = soft;
		canvas.FillRoundedRectangle(bounds, 8);
		canvas.StrokeColor = ModernTheme.WithOpacity(strong, 0.35);
		canvas.StrokeSize = 1;
		canvas.DrawRoundedRectangle(bounds.Inflate(-0.5f, -0.5f), 8);
		canvas.FillColor = strong;
		canvas.FillRoundedRectangle(new RectF(bounds.X, bounds.Y, 4, bounds.Height), 2);

		// The icon: a disc with the severity's glyph.
		var icon = new RectF(bounds.X + Pad, bounds.Y + Pad - 1, IconSize, IconSize);
		canvas.FillColor = strong;
		canvas.FillCircle(icon.Center.X, icon.Center.Y, IconSize / 2);
		canvas.StrokeColor = Colors.White;
		canvas.StrokeSize = 2;
		canvas.StrokeLineCap = LineCap.Round;
		var c = icon.Center;
		switch (Severity)
		{
			case InfoBarSeverity.Success:
				canvas.DrawLine(c.X - 4.5f, c.Y, c.X - 1.5f, c.Y + 3);
				canvas.DrawLine(c.X - 1.5f, c.Y + 3, c.X + 4.5f, c.Y - 3.5f);
				break;
			case InfoBarSeverity.Error:
				canvas.DrawLine(c.X - 3.5f, c.Y - 3.5f, c.X + 3.5f, c.Y + 3.5f);
				canvas.DrawLine(c.X + 3.5f, c.Y - 3.5f, c.X - 3.5f, c.Y + 3.5f);
				break;
			case InfoBarSeverity.Warning:
				canvas.DrawLine(c.X, c.Y - 5, c.X, c.Y + 1);
				canvas.FillColor = Colors.White;
				canvas.FillCircle(c.X, c.Y + 4.5f, 1.3f);
				break;
			default:
				canvas.DrawLine(c.X, c.Y - 1, c.X, c.Y + 5);
				canvas.FillColor = Colors.White;
				canvas.FillCircle(c.X, c.Y - 4.5f, 1.3f);
				break;
		}

		var x = icon.Right + 12;
		var textWidth = Math.Max(80, bounds.Right - Pad - TrailingWidth - x);
		var y = bounds.Y + Pad - 1;
		foreach (var (line, bold) in Lines(textWidth))
		{
			DrawText(canvas, line, x, y, TextSize, text, bold ? FontWeights.SemiBold : FontWeights.Regular, width: textWidth, height: LineHeight - 1);
			y += LineHeight;
		}

		var right = bounds.Right - Pad + 4;
		if (IsClosable)
		{
			var close = new RectF(right - 28, bounds.Y + Pad - 5, 28, 28);
			SetPart("close", close);
			if (HoverPart == "close")
			{
				canvas.FillColor = ModernTheme.WithOpacity(text, 0.08);
				canvas.FillRoundedRectangle(close, 6);
			}
			canvas.StrokeColor = ModernTones.Muted(this, "InfoBar");
			canvas.StrokeSize = 1.5f;
			canvas.DrawLine(close.Center.X - 4.5f, close.Center.Y - 4.5f, close.Center.X + 4.5f, close.Center.Y + 4.5f);
			canvas.DrawLine(close.Center.X + 4.5f, close.Center.Y - 4.5f, close.Center.X - 4.5f, close.Center.Y + 4.5f);
			right = close.X - 8;
		}
		if (ActionWidth > 0)
		{
			var button = new RectF(right - ActionWidth, bounds.Y + Pad - 6, ActionWidth, 30);
			SetPart("action", button);
			canvas.FillColor = HoverPart == "action" ? ModernTheme.WithOpacity(strong, 0.18) : ModernTones.Background(this, "InfoBar");
			canvas.FillRoundedRectangle(button, 6);
			canvas.StrokeColor = ModernTheme.WithOpacity(strong, 0.5);
			canvas.StrokeSize = 1;
			canvas.DrawRoundedRectangle(button.Inflate(-0.5f, -0.5f), 6);
			DrawText(canvas, ActionText, button.X, button.Y, 13, strong, FontWeights.SemiBold, HorizontalAlignment.Center, button.Width, button.Height);
		}
	}

	protected override void OnClicked(PointF point, string? part)
	{
		switch (part)
		{
			case "close":
				IsOpen = false;
				Closed?.Invoke(this, EventArgs.Empty);
				break;
			case "action":
				ActionClicked?.Invoke(this, EventArgs.Empty);
				if (ActionCommand?.CanExecute(null) == true)
					ActionCommand.Execute(null);
				break;
		}
	}

	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		if (!string.IsNullOrEmpty(ActionText))
			yield return Action("click_action", $"Clicks the action button ({ActionText}).");
		if (IsClosable)
			yield return Action("close", "Closes the bar (Closed).");
		yield return Action("open", "Shows the bar again.");
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		switch (action)
		{
			case "click_action" when !string.IsNullOrEmpty(ActionText):
				OnClicked(default, "action");
				return Report(("clicked", ActionText));
			case "close" when IsClosable:
				OnClicked(default, "close");
				return Report(("open", IsOpen));
			case "open":
				IsOpen = true;
				return Report(("open", IsOpen));
			default:
				return base.InvokeAutomation(action, arguments);
		}
	}
}
