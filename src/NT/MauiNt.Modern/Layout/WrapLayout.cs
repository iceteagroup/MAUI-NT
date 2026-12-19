// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Layouts;

namespace MauiNt.Modern;

/// <summary>
/// Lays its children out in a row at their natural width and wraps to a new line when the row is full:
/// chips, tags, buttons and option groups that must fit a phone as well as a desktop. Each line is as tall
/// as its tallest child; children are centered in their line. <see cref="Spacing"/> separates the children of a line,
/// <see cref="LineSpacing"/> the lines.
/// </summary>
[Category("Modern")]
[ToolboxItem(true)]
public class WrapLayout : Layout
{
	/// <summary>Bindable property for <see cref="Spacing"/>.</summary>
	public static readonly BindableProperty SpacingProperty = BindableProperty.Create(nameof(Spacing), typeof(double), typeof(WrapLayout), 8.0,
		propertyChanged: (b, _, _) => ((WrapLayout)b).InvalidateMeasure());

	/// <summary>Bindable property for <see cref="LineSpacing"/>.</summary>
	public static readonly BindableProperty LineSpacingProperty = BindableProperty.Create(nameof(LineSpacing), typeof(double), typeof(WrapLayout), 8.0,
		propertyChanged: (b, _, _) => ((WrapLayout)b).InvalidateMeasure());

	/// <summary>Gets or sets the space between the children of a line.</summary>
	public double Spacing
	{
		get => (double)GetValue(SpacingProperty);
		set => SetValue(SpacingProperty, value);
	}

	/// <summary>Gets or sets the space between lines.</summary>
	public double LineSpacing
	{
		get => (double)GetValue(LineSpacingProperty);
		set => SetValue(LineSpacingProperty, value);
	}

	/// <inheritdoc/>
	protected override ILayoutManager CreateLayoutManager() => new WrapLayoutManager(this);

	sealed class WrapLayoutManager(WrapLayout layout) : LayoutManager(layout)
	{
		public override Size Measure(double widthConstraint, double heightConstraint)
		{
			var padding = layout.Padding;
			var available = widthConstraint - padding.HorizontalThickness;
			var size = Flow(available, arrange: null);
			var width = double.IsInfinity(widthConstraint) ? size.Width + padding.HorizontalThickness : widthConstraint;
			return new Size(width, size.Height + padding.VerticalThickness);
		}

		public override Size ArrangeChildren(Rect bounds)
		{
			var padding = layout.Padding;
			var origin = new Point(bounds.X + padding.Left, bounds.Y + padding.Top);
			Flow(bounds.Width - padding.HorizontalThickness, origin);
			return bounds.Size;
		}

		// Measures the children at their natural width (or the available width when wider) and places them in lines;
		// arranges them when an origin is given. Returns the size of the content.
		Size Flow(double available, Point? arrange)
		{
			double spacing = layout.Spacing, lineSpacing = layout.LineSpacing;
			double x = 0, y = 0, lineHeight = 0, widest = 0;
			int lineStart = 0;
			var children = layout.Children;
			var sizes = new Size[children.Count];
			for (var i = 0; i < children.Count; i++)
			{
				var child = children[i];
				if (child.Visibility == Visibility.Collapsed)
					continue;
				var natural = child.Measure(double.PositiveInfinity, double.PositiveInfinity);
				if (!double.IsInfinity(available) && natural.Width > available)
					natural = child.Measure(available, double.PositiveInfinity);
				var width = double.IsInfinity(available) ? natural.Width : Math.Min(natural.Width, available);
				sizes[i] = new Size(width, natural.Height);
				if (x > 0 && x + width > available)
				{
					ArrangeLine(lineStart, i, y, lineHeight);
					y += lineHeight + lineSpacing;
					x = 0;
					lineHeight = 0;
					lineStart = i;
				}
				x += width + spacing;
				widest = Math.Max(widest, x - spacing);
				lineHeight = Math.Max(lineHeight, natural.Height);
			}
			ArrangeLine(lineStart, children.Count, y, lineHeight);
			return new Size(widest, children.Count == 0 ? 0 : y + lineHeight);

			void ArrangeLine(int from, int to, double top, double height)
			{
				if (arrange is not { } origin)
					return;
				double left = 0;
				for (var j = from; j < to; j++)
				{
					var child = children[j];
					if (child.Visibility == Visibility.Collapsed)
						continue;
					var s = sizes[j];
					child.Arrange(new Rect(origin.X + left, origin.Y + top + (height - s.Height) / 2, s.Width, s.Height));
					left += s.Width + spacing;
				}
			}
		}
	}
}
