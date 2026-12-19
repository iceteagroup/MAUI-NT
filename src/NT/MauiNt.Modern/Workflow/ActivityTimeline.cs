// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Globalization;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>An event of an <see cref="ActivityTimeline"/>.</summary>
public class TimelineItem
{
	/// <summary>Gets or sets the title.</summary>
	public string Title { get; set; } = "";

	/// <summary>Gets or sets the text under the title.</summary>
	public string? Text { get; set; }

	/// <summary>Gets or sets when it happened.</summary>
	public DateTime Time { get; set; } = DateTime.Now;

	/// <summary>Gets or sets who did it (an avatar shows their initials).</summary>
	public string? Author { get; set; }

	/// <summary>Gets or sets the tone of the marker.</summary>
	public ModernTone Tone { get; set; } = ModernTone.Primary;

	/// <summary>Gets or sets a tag shown as a chip after the title.</summary>
	public string? Tag { get; set; }

	public override string ToString() => Title;
}

/// <summary>How an <see cref="ActivityTimeline"/> groups its items.</summary>
public enum TimelineGrouping
{
	None,
	Day,
}

/// <summary>
/// A feed of events in time order, with markers on a connector line, the author's avatar, a tag chip, the time,
/// and day headers ("Today", "Yesterday", a date). Wisej's <c>Timeline</c> (MAUI NT: <c>ActivityTimeline</c>). Palette
/// names <c>Timeline.Connector</c>, <c>Timeline.Text</c>, <c>Timeline.Muted</c>, <c>Timeline.&lt;Tone&gt;</c>.
/// </summary>
[ContentProperty(nameof(Items))]
[Category("Modern")]
[ToolboxItem(true)]
public partial class ActivityTimeline : ModernView
{
	public static readonly BindableProperty GroupingProperty = Prop<ActivityTimeline, TimelineGrouping>(nameof(Grouping), TimelineGrouping.Day, measure: true);
	public static readonly BindableProperty NewestFirstProperty = Prop<ActivityTimeline, bool>(nameof(NewestFirst), true);

	public ActivityTimeline()
	{
		Items.CollectionChanged += (_, _) => Refresh();
	}

	/// <summary>Gets the events.</summary>
	public ObservableCollection<TimelineItem> Items { get; } = new();

	/// <summary>Gets or sets how items are grouped.</summary>
	public TimelineGrouping Grouping { get => (TimelineGrouping)GetValue(GroupingProperty); set => SetValue(GroupingProperty, value); }

	/// <summary>Gets or sets whether the newest event comes first.</summary>
	public bool NewestFirst { get => (bool)GetValue(NewestFirstProperty); set => SetValue(NewestFirstProperty, value); }

	/// <summary>Raised on a click on an event.</summary>
	public event EventHandler<TimelineItemEventArgs>? ItemClicked;

	const float ItemHeight = 62;
	const float HeaderHeight = 30;

	IEnumerable<(string? Header, TimelineItem? Item)> Rows()
	{
		var ordered = NewestFirst ? Items.OrderByDescending(i => i.Time) : Items.OrderBy(i => i.Time);
		DateTime? day = null;
		foreach (var item in ordered)
		{
			if (Grouping == TimelineGrouping.Day && item.Time.Date != day)
			{
				day = item.Time.Date;
				yield return (DayName(day.Value), null);
			}
			yield return (null, item);
		}
	}

	static string DayName(DateTime day) =>
		day == DateTime.Today ? "Today" : day == DateTime.Today.AddDays(-1) ? "Yesterday" : day.ToString("D", CultureInfo.CurrentCulture);

	protected override Size MeasureContent(double widthConstraint, double heightConstraint) =>
		new(360, Rows().Sum(r => r.Item is null ? HeaderHeight : ItemHeight));

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		ClearParts();
		var text = ModernTones.Text(this, "Timeline");
		var muted = ModernTones.Muted(this, "Timeline");
		var connector = Palette("Timeline.Connector", "#E2E6EF", "#353B48", "Border");
		var rows = Rows().ToList();
		var y = bounds.Y;
		var lineX = bounds.X + 16;
		for (var r = 0; r < rows.Count; r++)
		{
			var (header, item) = rows[r];
			if (item is null)
			{
				DrawText(canvas, header?.ToUpperInvariant(), bounds.X, y + 8, 10.5f, muted, FontWeights.SemiBold, width: bounds.Width, height: 16, monospace: true);
				y += HeaderHeight;
				continue;
			}
			var next = r + 1 < rows.Count && rows[r + 1].Item is not null;
			if (next)
			{
				canvas.StrokeColor = connector;
				canvas.StrokeSize = 2;
				canvas.DrawLine(lineX, y + 34, lineX, y + ItemHeight + 2);
			}
			var part = $"item:{Items.IndexOf(item)}";
			var row = new RectF(bounds.X, y, bounds.Width, ItemHeight - 4);
			SetPart(part, row);
			if (HoverPart == part)
			{
				canvas.FillColor = ModernTheme.WithOpacity(text, 0.04);
				canvas.FillRoundedRectangle(row.X + 36, row.Y, row.Width - 36, row.Height, 6);
			}
			var tone = ModernTones.Strong(this, "Timeline", item.Tone);
			if (!string.IsNullOrEmpty(item.Author))
			{
				Avatar.DrawDisc(canvas, this, new RectF(lineX - 14, y + 4, 28, 28), item.Author, null, -1, AvatarShape.Circle, AvatarPresence.None, ModernTones.Background(this, "Timeline"));
				canvas.FillColor = ModernTones.Background(this, "Timeline");
				canvas.FillCircle(lineX + 11, y + 29, 5.5f);
				canvas.FillColor = tone;
				canvas.FillCircle(lineX + 11, y + 29, 4f);
			}
			else
			{
				canvas.FillColor = ModernTones.Soft(this, "Timeline", item.Tone);
				canvas.FillCircle(lineX, y + 18, 11);
				canvas.FillColor = tone;
				canvas.FillCircle(lineX, y + 18, 4.5f);
			}
			var x = bounds.X + 46;
			var timeText = item.Time.ToString("t", CultureInfo.CurrentCulture);
			var timeWidth = MeasureText(timeText, 11, monospace: true).Width + 4;
			var titleWidth = Math.Min(MeasureText(item.Title, 13.5f, FontWeights.Medium).Width + 2, bounds.Right - x - timeWidth - 80);
			DrawText(canvas, item.Title, x, y + 4, 13.5f, text, FontWeights.Medium, width: titleWidth, height: 20);
			if (!string.IsNullOrEmpty(item.Tag))
			{
				var tw = MeasureText(item.Tag, 11, FontWeights.Medium).Width + 14;
				var chip = new RectF(x + titleWidth + 8, y + 6, tw, 18);
				canvas.FillColor = ModernTones.Soft(this, "Timeline", item.Tone);
				canvas.FillRoundedRectangle(chip, 9);
				DrawText(canvas, item.Tag, chip.X, chip.Y, 11, tone, FontWeights.Medium, HorizontalAlignment.Center, chip.Width, chip.Height);
			}
			DrawText(canvas, timeText, bounds.Right - timeWidth, y + 6, 11, muted, width: timeWidth, height: 16, monospace: true);
			var sub = item.Author is null ? item.Text : string.IsNullOrEmpty(item.Text) ? item.Author : $"{item.Author} · {item.Text}";
			DrawText(canvas, sub, x, y + 25, 12.5f, muted, width: bounds.Right - x, height: 18);
			y += ItemHeight;
		}
	}

	protected override void OnClicked(PointF point, string? part)
	{
		if (part is not null && int.TryParse(part.AsSpan(5), out var index) && index < Items.Count)
			ItemClicked?.Invoke(this, new TimelineItemEventArgs(Items[index]));
	}
}

/// <summary>An event of an <see cref="ActivityTimeline"/>.</summary>
public sealed class TimelineItemEventArgs(TimelineItem item) : EventArgs
{
	public TimelineItem Item { get; } = item;
}
