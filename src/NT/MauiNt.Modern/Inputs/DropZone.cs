// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Globalization;
using MauiNt.Automation;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Storage;

namespace MauiNt.Modern;

/// <summary>A file of a <see cref="DropZone"/>.</summary>
/// <param name="Path">Its full path.</param>
/// <param name="Size">Its size in bytes, or -1 when unknown.</param>
public sealed record DropZoneFile(string Path, long Size)
{
	/// <summary>The file's name.</summary>
	public string Name => System.IO.Path.GetFileName(Path);
}

/// <summary>Raised when a <see cref="DropZone"/> refuses a file.</summary>
public sealed class DropZoneRejectedEventArgs(string path, string reason) : EventArgs
{
	/// <summary>The file.</summary>
	public string Path { get; } = path;

	/// <summary>Why ("too large", "type not accepted", "too many files").</summary>
	public string Reason { get; } = reason;
}

/// <summary>
/// A place to drop files: a dashed area that takes files dragged from the system (it lights up
/// while a drag is over it) or picked with Browse (the platform's file picker), and lists them under it with their size
/// and a remove button. <see cref="Accept"/>, <see cref="MaxFileSize"/> and <see cref="MaxFiles"/> refuse files
/// (<see cref="FileRejected"/>, and the reason shows in the area). Palette names <c>DropZone.Border</c>,
/// <c>DropZone.Active</c>.
/// </summary>
[Category("Modern")]
[ToolboxItem(true)]
public partial class DropZone : ModernView, IMgFileDropTarget, IAutomationData
{
	public static readonly BindableProperty TextProperty = Prop<DropZone, string>(nameof(Text), "Drop files here or browse");
	public static readonly BindableProperty HintProperty = Prop<DropZone, string?>(nameof(Hint), null);
	public static readonly BindableProperty MaxFilesProperty = Prop<DropZone, int>(nameof(MaxFiles), 0);
	public static readonly BindableProperty MaxFileSizeProperty = Prop<DropZone, long>(nameof(MaxFileSize), 0L);
	public static readonly BindableProperty AreaHeightProperty = Prop<DropZone, double>(nameof(AreaHeight), 132.0, measure: true);

	bool _dragOver;
	string? _message;

	public DropZone()
	{
		Files.CollectionChanged += (s, e) => { InvalidateMeasure(); Refresh(); };
	}

	/// <summary>Gets or sets the text in the area.</summary>
	public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }

	/// <summary>Gets or sets the line under it ("PDF or images, up to 10 MB"); null: made from the limits.</summary>
	public string? Hint { get => (string?)GetValue(HintProperty); set => SetValue(HintProperty, value); }

	/// <summary>Gets or sets the most files (0: any number).</summary>
	public int MaxFiles { get => (int)GetValue(MaxFilesProperty); set => SetValue(MaxFilesProperty, value); }

	/// <summary>Gets or sets the largest file in bytes (0: any size).</summary>
	public long MaxFileSize { get => (long)GetValue(MaxFileSizeProperty); set => SetValue(MaxFileSizeProperty, value); }

	/// <summary>Gets or sets the height of the drop area.</summary>
	public double AreaHeight { get => (double)GetValue(AreaHeightProperty); set => SetValue(AreaHeightProperty, value); }

	/// <summary>Gets or sets the extensions accepted (".pdf", ".png"); empty: any file.</summary>
	public IReadOnlyCollection<string> Accept { get; set; } = [];

	/// <summary>The files taken.</summary>
	public ObservableCollection<DropZoneFile> Files { get; } = [];

	/// <summary>Raised when files were added.</summary>
	public event EventHandler<IReadOnlyList<DropZoneFile>>? FilesAdded;

	/// <summary>Raised when a file was removed.</summary>
	public event EventHandler<DropZoneFile>? FileRemoved;

	/// <summary>Raised when a file was refused.</summary>
	public event EventHandler<DropZoneRejectedEventArgs>? FileRejected;

	const float FileRow = 40;

	protected override Size MeasureContent(double widthConstraint, double heightConstraint) =>
		new(double.IsInfinity(widthConstraint) ? 420 : widthConstraint, AreaHeight + (Files.Count > 0 ? 8 + Files.Count * (FileRow + 6) : 0) + 2);

	string HintText
	{
		get
		{
			if (Hint is not null)
				return Hint;
			var parts = new List<string>();
			if (Accept.Count > 0)
				parts.Add(string.Join(", ", Accept.Select(a => a.TrimStart('.').ToUpperInvariant())));
			if (MaxFileSize > 0)
				parts.Add("up to " + SizeText(MaxFileSize));
			if (MaxFiles > 0)
				parts.Add(MaxFiles == 1 ? "one file" : $"{MaxFiles} files at most");
			return parts.Count == 0 ? "Any file" : string.Join(" · ", parts);
		}
	}

	static string SizeText(long bytes) => bytes switch
	{
		< 0 => "",
		< 1024 => $"{bytes} B",
		< 1024 * 1024 => string.Format(CultureInfo.CurrentCulture, "{0:0.#} KB", bytes / 1024.0),
		_ => string.Format(CultureInfo.CurrentCulture, "{0:0.#} MB", bytes / 1024.0 / 1024.0),
	};

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		ClearParts();
		var accent = ModernTones.Strong(this, "DropZone", ModernTone.Primary);
		var text = ModernTones.Text(this, "DropZone");
		var muted = ModernTones.Muted(this, "DropZone");
		var area = new RectF(bounds.X + 1, bounds.Y + 1, bounds.Width - 2, (float)AreaHeight - 2);
		SetPart("area", area);
		var hot = _dragOver || HoverPart is "area" or "browse";
		canvas.FillColor = _dragOver ? ModernTones.Soft(this, "DropZone", ModernTone.Primary) : hot ? ModernTones.Track(this, "DropZone") : ModernTheme.WithOpacity(ModernTones.Track(this, "DropZone"), 0.5);
		canvas.FillRoundedRectangle(area, 10);
		canvas.StrokeColor = _dragOver ? accent : Palette("DropZone.Border", "#B9C2D3", "#4A5262");
		canvas.StrokeSize = _dragOver ? 2 : 1.5f;
		canvas.StrokeDashPattern = [6, 4];
		canvas.DrawRoundedRectangle(area, 10);
		canvas.StrokeDashPattern = null;

		// The upload arrow.
		var c = new PointF(area.Center.X, area.Y + 34);
		canvas.StrokeColor = _dragOver ? accent : muted;
		canvas.StrokeSize = 2;
		canvas.StrokeLineCap = LineCap.Round;
		canvas.StrokeLineJoin = LineJoin.Round;
		canvas.DrawLine(c.X, c.Y - 10, c.X, c.Y + 6);
		canvas.DrawLine(c.X - 6, c.Y - 4, c.X, c.Y - 10);
		canvas.DrawLine(c.X + 6, c.Y - 4, c.X, c.Y - 10);
		canvas.DrawLine(c.X - 12, c.Y + 6, c.X - 12, c.Y + 12);
		canvas.DrawLine(c.X - 12, c.Y + 12, c.X + 12, c.Y + 12);
		canvas.DrawLine(c.X + 12, c.Y + 12, c.X + 12, c.Y + 6);

		// "Drop files here or browse": "browse" is a link.
		var title = _dragOver ? "Release to add the files" : Text;
		var link = !_dragOver && title.EndsWith("browse", StringComparison.OrdinalIgnoreCase) ? "browse" : null;
		var lead = link is null ? title : title[..^link.Length];
		var width = MeasureText(lead, 14, FontWeights.Medium).Width + (link is null ? 0 : MeasureText(link, 14, FontWeights.SemiBold).Width);
		var x = area.Center.X - width / 2;
		var y = c.Y + 22;
		DrawText(canvas, lead, x, y, 14, text, FontWeights.Medium, height: 20);
		if (link is not null)
		{
			var lx = x + MeasureText(lead, 14, FontWeights.Medium).Width;
			var lw = MeasureText(link, 14, FontWeights.SemiBold).Width;
			SetPart("browse", new RectF(lx - 2, y - 2, lw + 4, 24));
			DrawText(canvas, link, lx, y, 14, accent, FontWeights.SemiBold, height: 20);
			if (HoverPart == "browse")
			{
				canvas.StrokeColor = accent;
				canvas.StrokeSize = 1;
				canvas.DrawLine(lx, y + 19, lx + lw, y + 19);
			}
		}
		var hint = _message ?? HintText;
		DrawText(canvas, hint, area.X + 8, y + 22, 12, _message is null ? muted : ModernTones.Strong(this, "DropZone", ModernTone.Danger), align: HorizontalAlignment.Center, width: area.Width - 16, height: 18);

		// The files.
		y = area.Bottom + 9;
		for (var i = 0; i < Files.Count; i++)
		{
			var file = Files[i];
			var row = new RectF(bounds.X + 1, y, bounds.Width - 2, FileRow);
			canvas.FillColor = ModernTones.Background(this, "DropZone");
			canvas.FillRoundedRectangle(row, 8);
			canvas.StrokeColor = ModernTones.Border(this, "DropZone");
			canvas.StrokeSize = 1;
			canvas.DrawRoundedRectangle(row, 8);
			var ext = System.IO.Path.GetExtension(file.Name).TrimStart('.').ToUpperInvariant();
			var tag = new RectF(row.X + 8, row.Y + 8, 40, 24);
			canvas.FillColor = ModernTones.Soft(this, "DropZone", ext is "PDF" ? ModernTone.Danger : ext is "PNG" or "JPG" or "JPEG" or "GIF" or "SVG" ? ModernTone.Info : ext is "XLSX" or "CSV" ? ModernTone.Success : ModernTone.Neutral);
			canvas.FillRoundedRectangle(tag, 5);
			DrawText(canvas, ext.Length > 4 ? ext[..4] : ext, tag.X, tag.Y, 10, text, FontWeights.Bold, HorizontalAlignment.Center, tag.Width, tag.Height);
			var size = SizeText(file.Size);
			var sizeWidth = MeasureText(size, 12).Width + 8;
			DrawText(canvas, file.Name, tag.Right + 10, row.Y, 13, text, FontWeights.Medium, width: row.Right - tag.Right - 10 - sizeWidth - 40, height: row.Height);
			DrawText(canvas, size, row.Right - 36 - sizeWidth, row.Y, 12, muted, height: row.Height);
			var remove = new RectF(row.Right - 34, row.Y + 7, 26, 26);
			var part = $"remove:{i}";
			SetPart(part, remove);
			if (HoverPart == part)
			{
				canvas.FillColor = ModernTones.Track(this, "DropZone");
				canvas.FillRoundedRectangle(remove, 6);
			}
			canvas.StrokeColor = HoverPart == part ? text : muted;
			canvas.StrokeSize = 1.5f;
			var rc = remove.Center;
			canvas.DrawLine(rc.X - 4, rc.Y - 4, rc.X + 4, rc.Y + 4);
			canvas.DrawLine(rc.X + 4, rc.Y - 4, rc.X - 4, rc.Y + 4);
			y += FileRow + 6;
		}
	}

	protected override void OnClicked(PointF point, string? part)
	{
		if (part is "area" or "browse")
			_ = BrowseAsync();
		else if (part?.StartsWith("remove:", StringComparison.Ordinal) == true && int.TryParse(part.AsSpan(7), out var index) && index < Files.Count)
			Remove(Files[index]);
	}

	/// <summary>Opens the platform's file picker and adds what is picked.</summary>
	public async Task BrowseAsync()
	{
		try
		{
			var picked = await FilePicker.Default.PickMultipleAsync(new PickOptions { PickerTitle = Text });
			AddFiles(picked?.Where(f => f is not null).Select(f => f!.FullPath) ?? []);
		}
		catch (Exception ex) when (ex is NotSupportedException or PermissionException or FeatureNotSupportedException)
		{
			_message = "Picking files is not available here.";
			Refresh();
		}
	}

	/// <summary>Adds files by path (as a drop): those refused raise <see cref="FileRejected"/>. Returns the files added.</summary>
	public IReadOnlyList<DropZoneFile> AddFiles(IEnumerable<string> paths)
	{
		_message = null;
		var added = new List<DropZoneFile>();
		foreach (var path in paths)
		{
			var size = File.Exists(path) ? new FileInfo(path).Length : -1;
			var reason =
				Accept.Count > 0 && !Accept.Any(a => path.EndsWith(a.StartsWith('.') ? a : "." + a, StringComparison.OrdinalIgnoreCase)) ? "type not accepted" :
				MaxFileSize > 0 && size > MaxFileSize ? "too large" :
				MaxFiles > 0 && Files.Count >= MaxFiles ? "too many files" :
				Files.Any(f => string.Equals(f.Path, path, StringComparison.Ordinal)) ? "already added" : null;
			if (reason is not null)
			{
				_message = $"{System.IO.Path.GetFileName(path)}: {reason}";
				FileRejected?.Invoke(this, new DropZoneRejectedEventArgs(path, reason));
				continue;
			}
			var file = new DropZoneFile(path, size);
			Files.Add(file);
			added.Add(file);
		}
		if (added.Count > 0)
			FilesAdded?.Invoke(this, added);
		Refresh();
		return added;
	}

	/// <summary>Removes a file.</summary>
	public void Remove(DropZoneFile file)
	{
		if (Files.Remove(file))
			FileRemoved?.Invoke(this, file);
	}

	bool IMgFileDropTarget.OnFileDragOver(IReadOnlyList<string> files, Point position)
	{
		if (!_dragOver)
		{
			_dragOver = true;
			Refresh();
		}
		return true;
	}

	void IMgFileDropTarget.OnFileDragLeave()
	{
		_dragOver = false;
		Refresh();
	}

	bool IMgFileDropTarget.OnFilesDropped(IReadOnlyList<string> files, string? text, Point position)
	{
		_dragOver = false;
		return AddFiles(files).Count > 0;
	}

	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		yield return Action("add_files", "Adds files by path, as a drop (the limits apply).", Param("paths", typeof(string), "The paths, separated by ';' or new lines."));
		yield return Action("browse", "Opens the file picker.");
		if (Files.Count > 0)
		{
			yield return Action("remove", "Removes a file.", Param("file", typeof(object), "The file's name or index."));
			yield return Action("clear", "Removes every file.");
		}
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		switch (action)
		{
			case "add_files":
				var paths = (Arg<string>(arguments, "paths") ?? "").Split([';', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
				var added = AddFiles(paths);
				return Report(("added", added.Select(f => f.Name).ToList()), ("rejected", _message), ("files", Files.Count));
			case "browse":
				_ = BrowseAsync();
				return Report(("browsing", true));
			case "remove" when Files.Count > 0:
				var file = Files[IndexOf(Files, arguments.GetValueOrDefault("file"), f => f.Name)];
				Remove(file);
				return Report(("removed", file.Name), ("files", Files.Count));
			case "clear":
				foreach (var f in Files.ToList())
					Remove(f);
				return Report(("files", 0));
			default:
				return base.InvokeAutomation(action, arguments);
		}
	}

	AutomationDataPage IAutomationData.GetData(int offset, int limit) =>
		Page("files", ["Name", "Size", "Path"], Files.Select(f => (IReadOnlyList<object?>)[f.Name, f.Size, f.Path]).ToList(), offset, limit);
}
