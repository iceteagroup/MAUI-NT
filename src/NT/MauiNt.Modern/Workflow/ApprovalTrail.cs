// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using MauiNt.Automation;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>The state of an <see cref="ApprovalStep"/>.</summary>
public enum ApprovalState
{
	Approved,
	Pending,
	Waiting,
	Rejected,
	Skipped,
}

/// <summary>A step of an <see cref="ApprovalTrail"/>: who approves, their state, when, and what they said.</summary>
public sealed class ApprovalStep : INotifyPropertyChanged
{
	ApprovalState _state = ApprovalState.Waiting;
	DateTime? _date;
	string? _comment;

	/// <summary>Gets or sets who approves ("Maya Chen").</summary>
	public required string Text { get; set; }

	/// <summary>Gets or sets the role or the step ("Finance").</summary>
	public string? SubText { get; set; }

	/// <summary>Gets or sets the state.</summary>
	public ApprovalState State { get => _state; set => Set(ref _state, value, nameof(State)); }

	/// <summary>Gets or sets when the state was set.</summary>
	public DateTime? Date { get => _date; set => Set(ref _date, value, nameof(Date)); }

	/// <summary>Gets or sets the comment.</summary>
	public string? Comment { get => _comment; set => Set(ref _comment, value, nameof(Comment)); }

	public event PropertyChangedEventHandler? PropertyChanged;

	void Set<T>(ref T field, T value, string name)
	{
		if (EqualityComparer<T>.Default.Equals(field, value))
			return;
		field = value;
		PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
	}

	public override string ToString() => Text;
}

/// <summary>Raised by an <see cref="ApprovalTrail"/> for a step.</summary>
public sealed class ApprovalEventArgs(ApprovalStep step, int index) : EventArgs
{
	/// <summary>The step.</summary>
	public ApprovalStep Step { get; } = step;

	/// <summary>Its index.</summary>
	public int Index { get; } = index;
}

/// <summary>
/// The approvals of a request: one row per approver, top to bottom, with a state circle
/// (a check, a clock, a cross), the approver and their role, the state and date on the right and the comment in a
/// bubble; a line joins the circles, colored up to the last decision. With <see cref="ShowActions"/> the pending step
/// has Approve and Reject buttons: a click sets its state and date, moves the next waiting step to pending, and raises
/// <see cref="Approved"/> or <see cref="Rejected"/>. Palette names <c>Approval.&lt;Tone&gt;</c>, <c>Approval.Line</c>.
/// </summary>
[Category("Modern")]
[ToolboxItem(true)]
public partial class ApprovalTrail : ModernView, IAutomationData
{
	public static readonly BindableProperty ShowActionsProperty = Prop<ApprovalTrail, bool>(nameof(ShowActions), true, measure: true);
	public static readonly BindableProperty ShowCommentsProperty = Prop<ApprovalTrail, bool>(nameof(ShowComments), true, measure: true);

	public ApprovalTrail()
	{
		Steps.CollectionChanged += (s, e) =>
		{
			foreach (var step in e.NewItems?.OfType<ApprovalStep>() ?? [])
				step.PropertyChanged += (_, _) => { InvalidateMeasure(); Refresh(); };
			InvalidateMeasure();
			Refresh();
		};
	}

	/// <summary>The steps, in order.</summary>
	public ObservableCollection<ApprovalStep> Steps { get; } = [];

	/// <summary>Gets or sets whether the pending step shows Approve and Reject.</summary>
	public bool ShowActions { get => (bool)GetValue(ShowActionsProperty); set => SetValue(ShowActionsProperty, value); }

	/// <summary>Gets or sets whether comments show.</summary>
	public bool ShowComments { get => (bool)GetValue(ShowCommentsProperty); set => SetValue(ShowCommentsProperty, value); }

	/// <summary>Gets or sets the text of the approve button.</summary>
	public string ApproveText { get; set; } = "Approve";

	/// <summary>Gets or sets the text of the reject button.</summary>
	public string RejectText { get; set; } = "Reject";

	/// <summary>Raised when the pending step is approved.</summary>
	public event EventHandler<ApprovalEventArgs>? Approved;

	/// <summary>Raised when the pending step is rejected.</summary>
	public event EventHandler<ApprovalEventArgs>? Rejected;

	/// <summary>Raised when a step is clicked.</summary>
	public event EventHandler<ApprovalEventArgs>? StepClicked;

	/// <summary>The step waiting for a decision now, or null.</summary>
	public ApprovalStep? Pending => Steps.FirstOrDefault(s => s.State == ApprovalState.Pending);

	const float Circle = 30, RowGap = 14, CommentPad = 8;

	static string StateText(ApprovalState state) => state switch
	{
		ApprovalState.Approved => "Approved",
		ApprovalState.Pending => "Pending",
		ApprovalState.Rejected => "Rejected",
		ApprovalState.Skipped => "Skipped",
		_ => "Waiting",
	};

	static ModernTone ToneOf(ApprovalState state) => state switch
	{
		ApprovalState.Approved => ModernTone.Success,
		ApprovalState.Pending => ModernTone.Warning,
		ApprovalState.Rejected => ModernTone.Danger,
		ApprovalState.Skipped => ModernTone.Neutral,
		_ => ModernTone.Neutral,
	};

	List<string> CommentLines(ApprovalStep step, float width) =>
		ShowComments && !string.IsNullOrEmpty(step.Comment) ? WrapText(step.Comment, 13, Math.Max(60, width - Circle - 14 - CommentPad * 2), maxLines: 4) : [];

	float RowHeight(ApprovalStep step, float width)
	{
		var height = 40f;
		var comment = CommentLines(step, width);
		if (comment.Count > 0)
			height += 6 + comment.Count * 18 + CommentPad * 2;
		if (ShowActions && step == Pending)
			height += 42;
		return height;
	}

	protected override Size MeasureContent(double widthConstraint, double heightConstraint)
	{
		var width = double.IsInfinity(widthConstraint) ? 480 : (float)widthConstraint;
		return new Size(width, Steps.Sum(s => RowHeight(s, width) + RowGap) + 2);
	}

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		ClearParts();
		var text = ModernTones.Text(this, "Approval");
		var muted = ModernTones.Muted(this, "Approval");
		var line = Palette("Approval.Line", "#DDE3EF", "#353B48", "Border");
		var lastDecided = -1;
		for (var i = 0; i < Steps.Count; i++)
		{
			if (Steps[i].State is ApprovalState.Approved or ApprovalState.Rejected or ApprovalState.Skipped)
				lastDecided = i;
		}

		var y = bounds.Y + 1;
		var centers = new List<float>();
		var rows = new List<(ApprovalStep Step, float Top, float Height)>();
		foreach (var step in Steps)
		{
			var height = RowHeight(step, bounds.Width);
			rows.Add((step, y, height));
			centers.Add(y + Circle / 2 + 2);
			y += height + RowGap;
		}

		// The line through the circles: colored up to the last decision.
		var cx = bounds.X + Circle / 2 + 1;
		for (var i = 0; i + 1 < centers.Count; i++)
		{
			canvas.StrokeColor = i < lastDecided ? ModernTones.Strong(this, "Approval", ToneOf(Steps[i + 1].State == ApprovalState.Rejected ? ApprovalState.Rejected : ApprovalState.Approved)) : line;
			canvas.StrokeSize = 2;
			canvas.DrawLine(cx, centers[i] + Circle / 2, cx, centers[i + 1] - Circle / 2);
		}

		for (var i = 0; i < rows.Count; i++)
		{
			var (step, top, height) = rows[i];
			var tone = ToneOf(step.State);
			var strong = ModernTones.Strong(this, "Approval", tone);
			var circle = new RectF(bounds.X + 1, centers[i] - Circle / 2, Circle, Circle);
			SetPart($"step:{i}", new RectF(bounds.X, top, bounds.Width, 40));
			if (step.State is ApprovalState.Waiting)
			{
				canvas.FillColor = ModernTones.Background(this, "Approval");
				canvas.FillEllipse(circle);
				canvas.StrokeColor = line;
				canvas.StrokeSize = 2;
				canvas.DrawEllipse(circle);
			}
			else
			{
				canvas.FillColor = step.State == ApprovalState.Pending ? ModernTones.Soft(this, "Approval", tone) : strong;
				canvas.FillEllipse(circle);
				if (step.State == ApprovalState.Pending)
				{
					canvas.StrokeColor = strong;
					canvas.StrokeSize = 2;
					canvas.DrawEllipse(circle);
				}
			}
			DrawGlyph(canvas, step.State, circle, step.State == ApprovalState.Pending ? strong : step.State == ApprovalState.Waiting ? muted : ModernTheme.OnColor(strong));

			var x = circle.Right + 14;
			var stateText = StateText(step.State) + (step.Date is { } date ? " · " + date.ToString("d MMM, HH:mm", CultureInfo.CurrentCulture) : "");
			var stateWidth = MeasureText(stateText, 12).Width + 4;
			DrawText(canvas, step.Text, x, top, 14, text, FontWeights.SemiBold, width: bounds.Right - x - stateWidth - 8, height: 20);
			DrawText(canvas, step.SubText, x, top + 20, 12, muted, width: bounds.Right - x - stateWidth - 8, height: 18);
			DrawText(canvas, stateText, bounds.Right - stateWidth, top, 12, step.State == ApprovalState.Waiting ? muted : strong, FontWeights.Medium, height: 20);

			var cy = top + 40;
			var comment = CommentLines(step, bounds.Width);
			if (comment.Count > 0)
			{
				var bubble = new RectF(x, cy + 6, bounds.Right - x, comment.Count * 18 + CommentPad * 2);
				canvas.FillColor = ModernTones.Track(this, "Approval");
				canvas.FillRoundedRectangle(bubble, 8);
				var ly = bubble.Y + CommentPad;
				foreach (var l in comment)
				{
					DrawText(canvas, l, bubble.X + CommentPad, ly, 13, text, width: bubble.Width - CommentPad * 2, height: 18);
					ly += 18;
				}
				cy = bubble.Bottom;
			}
			if (ShowActions && step == Pending)
			{
				var bx = x;
				foreach (var (part, label, good) in new[] { ("approve", ApproveText, true), ("reject", RejectText, false) })
				{
					var button = new RectF(bx, cy + 8, MeasureText(label, 13, FontWeights.SemiBold).Width + 28, 32);
					SetPart(part, button);
					var color = ModernTones.Strong(this, "Approval", good ? ModernTone.Success : ModernTone.Danger);
					if (good)
					{
						canvas.FillColor = HoverPart == part ? ModernTheme.Mix(color, Colors.Black, 0.12) : color;
						canvas.FillRoundedRectangle(button, 6);
						DrawText(canvas, label, button.X, button.Y, 13, ModernTheme.OnColor(color), FontWeights.SemiBold, HorizontalAlignment.Center, button.Width, button.Height);
					}
					else
					{
						canvas.FillColor = HoverPart == part ? ModernTones.Soft(this, "Approval", ModernTone.Danger) : Colors.Transparent;
						canvas.FillRoundedRectangle(button, 6);
						canvas.StrokeColor = color;
						canvas.StrokeSize = 1;
						canvas.DrawRoundedRectangle(button, 6);
						DrawText(canvas, label, button.X, button.Y, 13, color, FontWeights.SemiBold, HorizontalAlignment.Center, button.Width, button.Height);
					}
					bx = button.Right + 8;
				}
			}
		}
	}

	static void DrawGlyph(ICanvas canvas, ApprovalState state, RectF r, Color color)
	{
		var c = r.Center;
		canvas.StrokeColor = color;
		canvas.StrokeSize = 2;
		canvas.StrokeLineCap = LineCap.Round;
		canvas.StrokeLineJoin = LineJoin.Round;
		switch (state)
		{
			case ApprovalState.Approved:
				var check = new PathF();
				check.MoveTo(c.X - 6, c.Y);
				check.LineTo(c.X - 2, c.Y + 4);
				check.LineTo(c.X + 6, c.Y - 5);
				canvas.DrawPath(check);
				break;
			case ApprovalState.Rejected:
				canvas.DrawLine(c.X - 5, c.Y - 5, c.X + 5, c.Y + 5);
				canvas.DrawLine(c.X + 5, c.Y - 5, c.X - 5, c.Y + 5);
				break;
			case ApprovalState.Pending:
				canvas.DrawCircle(c.X, c.Y, 7);
				canvas.DrawLine(c.X, c.Y - 4, c.X, c.Y);
				canvas.DrawLine(c.X, c.Y, c.X + 3, c.Y + 2);
				break;
			case ApprovalState.Skipped:
				canvas.DrawLine(c.X - 5, c.Y, c.X + 5, c.Y);
				break;
			default:
				canvas.FillColor = color;
				canvas.FillCircle(c.X, c.Y, 3);
				break;
		}
	}

	protected override void OnClicked(PointF point, string? part)
	{
		switch (part)
		{
			case "approve":
				Decide(true, null);
				break;
			case "reject":
				Decide(false, null);
				break;
			case not null when part.StartsWith("step:", StringComparison.Ordinal) && int.TryParse(part.AsSpan(5), out var index):
				StepClicked?.Invoke(this, new ApprovalEventArgs(Steps[index], index));
				break;
		}
	}

	/// <summary>Approves or rejects the pending step (with a comment); the next waiting step becomes pending after an approval.</summary>
	public void Decide(bool approve, string? comment)
	{
		if (Pending is not { } step)
			throw new InvalidOperationException("No step is pending.");
		var index = Steps.IndexOf(step);
		step.State = approve ? ApprovalState.Approved : ApprovalState.Rejected;
		step.Date = DateTime.Now;
		if (!string.IsNullOrEmpty(comment))
			step.Comment = comment;
		if (approve && Steps.Skip(index + 1).FirstOrDefault(s => s.State == ApprovalState.Waiting) is { } next)
			next.State = ApprovalState.Pending;
		(approve ? Approved : Rejected)?.Invoke(this, new ApprovalEventArgs(step, index));
	}

	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		if (Pending is { } pending)
		{
			yield return Action("approve", $"Approves the pending step ({pending.Text}).", Param("comment", typeof(string), "A comment.", required: false));
			yield return Action("reject", $"Rejects the pending step ({pending.Text}).", Param("comment", typeof(string), "A comment.", required: false));
		}
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		if (action is "approve" or "reject" && Pending is { } step)
		{
			Decide(action == "approve", Arg<string>(arguments, "comment"));
			return Report(("step", step.Text), ("state", step.State.ToString()), ("pending", Pending?.Text));
		}
		return base.InvokeAutomation(action, arguments);
	}

	AutomationDataPage IAutomationData.GetData(int offset, int limit) =>
		Page("approvals", ["Approver", "Role", "State", "Date", "Comment"],
			Steps.Select(s => (IReadOnlyList<object?>)[s.Text, s.SubText, s.State.ToString(), s.Date?.ToString("s", CultureInfo.InvariantCulture), s.Comment]).ToList(), offset, limit,
			new() { ["pending"] = Pending?.Text });
}
