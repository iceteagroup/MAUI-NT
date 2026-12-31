// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;

namespace MauiNt.Modern;

/// <summary>What a modern control is as a whole, for a screen reader.</summary>
internal sealed record ModernNodeInfo(MgSemanticRole Role, string? Label = null)
{
	internal string? Value { get; init; }

	internal MgSemanticRange? Range { get; init; }

	/// <summary>Takes a value a screen reader sets; null when the value is only shown.</summary>
	internal Action<double>? SetValue { get; init; }

	internal bool? Checked { get; init; }

	/// <summary>How many of a list's items can be selected.</summary>
	internal MgSemanticSelectionMode Selection { get; init; }
}

/// <summary>Something more that can be done with a part, such as moving a card; with <paramref name="Key"/>, also Ctrl (Command) and that arrow key.</summary>
internal sealed record ModernPartAction(string Label, Action Invoke, string? Key = null);

/// <summary>The drawn parts of a modern control that a screen reader reads one by one, in reading order.</summary>
internal sealed class ModernParts(ModernView owner)
{
	internal sealed record Item(MgVirtualSemantic Semantic, RectF Bounds, Action? Invoke, Action<double>? SetValue)
	{
		/// <summary>What the part shows, to find it again when the parts changed.</summary>
		internal object Key { get; init; } = Semantic.Label;

		internal IReadOnlyList<ModernPartAction> Actions { get; init; } = [];

		/// <summary>Whether the keyboard stops at it.</summary>
		internal bool IsStop => Semantic.Enabled && (Invoke is not null && Semantic.Role is not (MgSemanticRole.Text or MgSemanticRole.Header) || SetValue is not null || Actions.Count > 0);
	}

	internal List<Item> Items { get; } = [];

	/// <summary>Adds a part that drawing registered (<see cref="ModernView.SetPart"/>); activating it is a click on it.</summary>
	internal void Add(MgSemanticRole role, string? label, string part, bool? selected = null, bool? isChecked = null, bool enabled = true, string? hint = null, bool? expanded = null, object? key = null, IReadOnlyList<ModernPartAction>? actions = null)
	{
		if (owner.PartBounds(part) is { } bounds)
			Add(role, label, bounds, () => owner.Click(bounds, part), selected, isChecked, enabled, hint, expanded, key ?? part, actions);
	}

	/// <summary>Adds a part at <paramref name="bounds"/> (the control's coordinates).</summary>
	internal void Add(MgSemanticRole role, string? label, RectF bounds, Action? invoke = null, bool? selected = null, bool? isChecked = null, bool enabled = true, string? hint = null, bool? expanded = null, object? key = null, IReadOnlyList<ModernPartAction>? actions = null)
		=> Add(new MgVirtualSemantic(role, label ?? "", default, selected) { Checked = isChecked, Enabled = enabled, Hint = string.IsNullOrEmpty(hint) ? null : hint, Expanded = expanded }, bounds, invoke, null, key, actions);

	/// <summary>Adds a slider.</summary>
	internal void AddSlider(string label, string value, MgSemanticRange range, RectF bounds, Action<double> set)
		=> Add(new MgVirtualSemantic(MgSemanticRole.Slider, label, default, null) { Value = value, Range = range }, bounds, null, set);

	void Add(MgVirtualSemantic semantic, RectF bounds, Action? invoke, Action<double>? set, object? key = null, IReadOnlyList<ModernPartAction>? actions = null)
	{
		if (!string.IsNullOrWhiteSpace(semantic.Label) && bounds.Width > 0 && bounds.Height > 0)
			Items.Add(new Item(semantic, bounds, invoke, set) { Key = key ?? semantic.Label, Actions = actions ?? [] });
	}
}

// What a screen reader reads of the self-drawn controls (docs/ACCESSIBILITY.md, "The modern controls"): each control says
// what it is and names its parts, in ModernSemantics.Controls.cs; the node passes them to the accessibility tree.
public abstract partial class ModernView : IMgDrawableViewSource
{
	// The size the parts were last drawn for; null when they changed since.
	SizeF? _partsOf;

	MgDrawableView IMgDrawableViewSource.CreateDrawableView() => new ModernNode(this);

	/// <summary>What the control is; null (an application's own drawing) leaves it to SemanticProperties.</summary>
	private protected virtual ModernNodeInfo? Describe() => null;

	/// <summary>Adds the parts that read on their own.</summary>
	private protected virtual void DescribeParts(ModernParts parts)
	{
	}

	/// <summary>Whether the Tab key stops at the control: something in it reacts to a click.</summary>
	private protected virtual bool HasStops => false;

	// Where the pointer clicked last: the keyboard goes on from that part.
	PointF? _clickedAt;

	internal RectF? PartBounds(string part) => _parts.TryGetValue(part, out var bounds) ? bounds : null;

	/// <summary>A click on a part, as the pointer gives it.</summary>
	internal void Click(RectF bounds, string part)
	{
		OnClicked(bounds.Center, part);
		Invalidate();
	}

	ModernParts ReadParts()
	{
		var parts = new ModernParts(this);
		var bounds = new RectF(0, 0, (float)Width, (float)Height);
		if (bounds.Width <= 0 || bounds.Height <= 0)
			return parts;
		// Drawing places the parts. What is scrolled out of view was not drawn yet: draw it to nowhere.
		if (_partsOf != bounds.Size)
		{
			using var picture = new PictureCanvas(0, 0, bounds.Width, bounds.Height);
			Draw(picture, bounds);
			_partsOf = bounds.Size;
		}
		DescribeParts(parts);
		return parts;
	}

	/// <summary>The texts that aren't empty, as one.</summary>
	private protected static string Said(params string?[] texts) => string.Join(", ", texts.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t!.Trim()));

	/// <summary>A part that only informs, or an item that reacts to a click.</summary>
	private protected static MgSemanticRole ItemRole(bool clickable) => clickable ? MgSemanticRole.ListItem : MgSemanticRole.Text;

	/// <summary>The node of a modern control in the window's drawn tree.</summary>
	sealed class ModernNode : MgDrawableView
	{
		readonly ModernView _owner;

		internal ModernNode(ModernView owner)
		{
			_owner = owner;
			UpdateRole();
			KeyDown += (_, e) =>
			{
				if (IsEffectivelyEnabled && _owner.Describe() is not null && OnKey(e))
					e.Handled = true;
			};
			FocusChanged += (_, _) => Invalidate();
		}

		bool _isStop;

		// The part the keyboard is on: its key, and its place for when it is gone.
		object? _currentKey;
		int _currentIndex;

		ModernParts.Item? Current(List<ModernParts.Item> parts)
		{
			var stops = parts.Where(p => p.IsStop).ToList();
			if (stops.Count == 0)
				return null;
			if (_owner._clickedAt is { } at)
			{
				_owner._clickedAt = null;
				if (stops.FindLast(p => p.Bounds.Contains(at)) is { } clicked)
					SetCurrent(clicked, stops);
			}
			if (_currentKey is null)
				return stops.Find(p => p.Semantic.Checked == true && p.Semantic.Role == MgSemanticRole.RadioButton) ?? stops.Find(p => p.Semantic.Selected == true) ?? stops[0];
			return stops.Find(p => p.Key.Equals(_currentKey)) ?? stops[Math.Min(_currentIndex, stops.Count - 1)];
		}

		void SetCurrent(ModernParts.Item item, List<ModernParts.Item> stops) => (_currentKey, _currentIndex) = (item.Key, stops.IndexOf(item));

		bool OnKey(MgKeyEventArgs e)
		{
			var info = _owner.Describe()!;
			var activates = e.Key is "Enter" or " " && e.Modifiers == MgKeyModifiers.None;
			var arrow = e.Key is "ArrowLeft" or "ArrowRight" or "ArrowUp" or "ArrowDown";
			var forward = e.Key == "ArrowDown" || e.Key == (IsRightToLeft ? "ArrowLeft" : "ArrowRight");
			if (info is { Range: { } range, SetValue: { } set })
				return Adjust(range, set, sideways: false);
			var parts = _owner.ReadParts().Items;
			if (Current(parts) is not { } current)
			{
				if (!activates || info.Role != MgSemanticRole.Button)
					return false;
				if (!e.IsRepeat)
				{
					var middle = new PointF((float)Width / 2, (float)Height / 2);
					_owner.OnClicked(middle, _owner.HitTest(middle));
				}
				return true;
			}
			var stops = parts.Where(p => p.IsStop).ToList();
			if (activates)
			{
				SetCurrent(current, stops);
				if (!e.IsRepeat)
					current.Invoke?.Invoke();
				return current.Invoke is not null;
			}
			if (e.Command && arrow)
			{
				if (current.Actions.FirstOrDefault(a => a.Key == e.Key) is not { } action)
					return false;
				Run(current, action, stops);
				return true;
			}
			if (e.Modifiers != MgKeyModifiers.None)
				return false;
			if (current is { SetValue: { } setPart, Semantic.Range: { } partRange } && Adjust(partRange, setPart, sideways: true))
				return true;
			var next = e.Key switch
			{
				"Home" => stops[0],
				"End" => stops[^1],
				_ when arrow => Toward(current, stops, e.Key) ?? stops.ElementAtOrDefault(stops.IndexOf(current) + (forward ? 1 : -1)),
				_ => null,
			};
			if (next is null)
				return false;
			SetCurrent(next, stops);
			// The arrow keys choose among radio buttons.
			if (next.Semantic.Role == MgSemanticRole.RadioButton && next.Semantic.Checked != true)
				next.Invoke?.Invoke();
			Reveal(next.Bounds);
			Invalidate();
			return true;

			bool Adjust(MgSemanticRange of, Action<double> to, bool sideways)
			{
				if (e.Modifiers != MgKeyModifiers.None || !arrow || (sideways && e.Key is "ArrowUp" or "ArrowDown"))
					return false;
				var up = e.Key == "ArrowUp" || (forward && e.Key != "ArrowDown");
				if (MgAccessibility.Stepped(of, up ? 1 : -1) is { } value)
					to(value);
				return true;
			}
		}

		void Run(ModernParts.Item item, ModernPartAction action, List<ModernParts.Item> stops)
		{
			SetCurrent(item, stops);
			action.Invoke();
			_owner.Refresh();
			if (_owner.ReadParts().Items.Find(p => p.Key.Equals(item.Key)) is { } moved)
				Reveal(moved.Bounds);
		}

		/// <summary>The nearest part in the direction of an arrow key, those straight ahead first.</summary>
		static ModernParts.Item? Toward(ModernParts.Item from, List<ModernParts.Item> stops, string key)
		{
			var (x, y) = key switch { "ArrowLeft" => (-1, 0), "ArrowRight" => (1, 0), "ArrowUp" => (0, -1), _ => (0, 1) };
			var a = from.Bounds;
			return stops.Where(p => p != from)
				.Select(p => (Part: p, Ahead: (p.Bounds.Center.X - a.Center.X) * x + (p.Bounds.Center.Y - a.Center.Y) * y,
					Beside: x != 0 ? Gap(a.Top, a.Bottom, p.Bounds.Top, p.Bounds.Bottom) : Gap(a.Left, a.Right, p.Bounds.Left, p.Bounds.Right)))
				.Where(p => p.Ahead > 1 && p.Beside <= 0)
				.OrderBy(p => p.Ahead)
				.Select(p => p.Part)
				.FirstOrDefault();

			static float Gap(float a1, float a2, float b1, float b2) => Math.Max(a1, b1) - Math.Min(a2, b2) + 1;
		}

		void Reveal(RectF bounds)
		{
			for (var v = Parent; v is not null; v = v.Parent)
			{
				if (v is MgScrollView scroll)
					scroll.RevealRootRect(RootBounds(bounds), 8);
			}
		}

		Rect RootBounds(RectF bounds)
		{
			var (a, b) = (ToRoot(new Point(bounds.X, bounds.Y)), ToRoot(new Point(bounds.Right, bounds.Bottom)));
			return new Rect(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y));
		}

		protected internal override bool DrawsDefaultFocusRing => !_owner.ReadParts().Items.Exists(p => p.IsStop);

		// The role follows the control's properties and events (a card is a button once something handles its click).
		void UpdateRole()
		{
			var role = _owner.Describe()?.Role ?? MgSemanticRole.None;
			// A text the application made tappable reads as a button, as any other tappable view.
			Semantics.Role = role == MgSemanticRole.Text && Semantics.ActivatesOnTap ? MgSemanticRole.None : role;
			// Only its own changes: a tap gesture of the application makes the view a stop as well.
			var stop = _owner.HasStops || role is MgSemanticRole.Button or MgSemanticRole.Slider;
			if (stop != _isStop)
				IsFocusable = _isStop = stop;
		}

		protected override void OnDraw(MgCanvas canvas)
		{
			UpdateRole();
			base.OnDraw(canvas);
			if (IsFocused && Root?.ShowFocusRings == true && Current(_owner.ReadParts().Items) is { } current)
				MgControlChrome.DrawFocusRing(canvas, new Rect(current.Bounds.X, current.Bounds.Y, current.Bounds.Width, current.Bounds.Height), 6);
		}

		protected internal override string? SemanticText => _owner.Describe()?.Label;

		protected internal override string? SemanticValue => _owner.Describe()?.Value;

		protected internal override bool? SemanticChecked => _owner.Describe()?.Checked;

		protected internal override MgSemanticRange? SemanticRange => _owner.Describe()?.Range;

		protected internal override bool SemanticSetValue(double value)
		{
			if (_owner.Describe()?.SetValue is not { } set)
				return false;
			set(value);
			return true;
		}

		protected internal override MgSemanticCollection? SemanticCollection
		{
			get
			{
				if (_owner.Describe() is not { Role: MgSemanticRole.List } info)
					return null;
				var count = _owner.ReadParts().Items.Count(IsItem);
				return new(count, count, 1, info.Selection);
			}
		}

		static bool IsItem(ModernParts.Item item) => item.Semantic.Role == MgSemanticRole.ListItem;

		protected internal override void AddVirtualSemantics(List<MgVirtualSemantic> items)
		{
			var parts = _owner.ReadParts().Items;
			var (count, index) = (parts.Count(IsItem), 0);
			var current = IsFocused ? Current(parts) : null;
			foreach (var part in parts)
			{
				items.Add(part.Semantic with
				{
					Bounds = RootBounds(part.Bounds),
					IsFocused = part == current,
					CustomActions = part.Actions.Count == 0 ? null : [.. part.Actions.Select((a, i) => new MgSemanticCustomAction(i, a.Label))],
					CollectionItem = IsItem(part) ? new MgSemanticCollectionItem(index++, count) : null,
				});
			}
		}

		// The part is clicked itself, not the point in its middle: another part can lie over it.
		protected internal override bool OnVirtualSemanticAction(int index, MgSemanticAction action)
		{
			var parts = _owner.ReadParts().Items;
			if (index >= parts.Count || parts[index] is not { Invoke: { } invoke, Semantic: { Enabled: true } part })
				return false;
			var wanted = action switch
			{
				MgSemanticAction.Activate => true,
				MgSemanticAction.Expand => part.Expanded == false,
				MgSemanticAction.Collapse => part.Expanded == true,
				_ => false,
			};
			if (wanted)
				invoke();
			return wanted;
		}

		protected internal override bool OnVirtualSemanticCustomAction(int index, int id)
		{
			var parts = _owner.ReadParts().Items;
			if (index >= parts.Count || id < 0 || id >= parts[index].Actions.Count || !parts[index].Semantic.Enabled)
				return false;
			Run(parts[index], parts[index].Actions[id], parts.Where(p => p.IsStop).ToList());
			return true;
		}

		protected internal override bool OnVirtualSemanticSetValue(int index, double value)
		{
			var parts = _owner.ReadParts().Items;
			if (index >= parts.Count || parts[index].SetValue is not { } set)
				return false;
			set(value);
			return true;
		}
	}
}
