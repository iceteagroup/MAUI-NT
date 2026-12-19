// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Globalization;
using MauiNt.Automation;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;
using IImage = Microsoft.Maui.Graphics.IImage;

namespace MauiNt.Modern;

/// <summary>A latitude and longitude, in degrees.</summary>
public readonly record struct GeoPoint(double Latitude, double Longitude)
{
	public override string ToString() => string.Format(CultureInfo.InvariantCulture, "{0:0.####}, {1:0.####}", Latitude, Longitude);
}

/// <summary>A marker of a <see cref="MapView"/>.</summary>
public sealed class MapMarker
{
	/// <summary>Gets or sets where it is.</summary>
	public GeoPoint Location { get; set; }

	/// <summary>Gets or sets its label (shown on hover and selection).</summary>
	public string? Text { get; set; }

	/// <summary>Gets or sets the short text in the pin ("12").</summary>
	public string? Badge { get; set; }

	/// <summary>Gets or sets its color.</summary>
	public ModernTone Tone { get; set; } = ModernTone.Primary;

	/// <summary>Gets or sets an application value.</summary>
	public object? Tag { get; set; }

	public override string ToString() => Text ?? Location.ToString();
}

/// <summary>Raised when a <see cref="MapView"/> marker is clicked.</summary>
public sealed class MapMarkerEventArgs(MapMarker marker) : EventArgs
{
	/// <summary>The marker.</summary>
	public MapMarker Marker { get; } = marker;
}

/// <summary>
/// A map: raster tiles (OpenStreetMap by default, or any <c>{z}/{x}/{y}</c> URL template),
/// downloaded in the background and cached; pins with a badge; pins closer than a pin's size merge into a cluster
/// that zooms in when clicked. Drag pans, the buttons zoom. Without tiles (offline, or while they load) a grid of
/// latitudes and longitudes shows. The tiles' attribution is drawn in the corner. Palette names <c>Map.Background</c>,
/// <c>Map.Grid</c>.
/// </summary>
[Category("Modern")]
[ToolboxItem(true)]
public partial class MapView : ModernView, IAutomationData
{
	public static readonly BindableProperty CenterProperty = Prop<MapView, GeoPoint>(nameof(Center), new GeoPoint(48, 10));
	public static readonly BindableProperty ZoomProperty = Prop<MapView, double>(nameof(Zoom), 4.0);
	public static readonly BindableProperty TileUrlTemplateProperty = Prop<MapView, string?>(nameof(TileUrlTemplate), "https://tile.openstreetmap.org/{z}/{x}/{y}.png");
	public static readonly BindableProperty AttributionProperty = Prop<MapView, string?>(nameof(Attribution), "© OpenStreetMap contributors");
	public static readonly BindableProperty ClusterMarkersProperty = Prop<MapView, bool>(nameof(ClusterMarkers), true);

	const int TileSize = 256;
	const float PinSize = 30;

	static readonly ConcurrentDictionary<string, IImage?> s_tiles = new();
	static readonly SemaphoreSlim s_downloads = new(6);
	static HttpClient? s_client;
	static event Action? TileLoaded;

	MapMarker? _selected;
	PointF _dragFrom;
	GeoPoint _dragCenter;
	bool _dragged;

	public MapView()
	{
		Markers.CollectionChanged += (s, e) => Refresh();
		Loaded += (s, e) => TileLoaded += OnTileLoaded;
		Unloaded += (s, e) => TileLoaded -= OnTileLoaded;
	}

	void OnTileLoaded() => Dispatcher.Dispatch(Refresh);

	/// <summary>Gets or sets the point in the middle.</summary>
	public GeoPoint Center { get => (GeoPoint)GetValue(CenterProperty); set => SetValue(CenterProperty, value); }

	/// <summary>Gets or sets the zoom: 1 the world, 19 a street.</summary>
	public double Zoom { get => (double)GetValue(ZoomProperty); set => SetValue(ZoomProperty, Math.Clamp(value, 1, 19)); }

	/// <summary>Gets or sets the tiles' URL, with {z}, {x} and {y}; null: no tiles (the grid).</summary>
	public string? TileUrlTemplate { get => (string?)GetValue(TileUrlTemplateProperty); set => SetValue(TileUrlTemplateProperty, value); }

	/// <summary>Gets or sets the tiles' attribution, drawn in the corner.</summary>
	public string? Attribution { get => (string?)GetValue(AttributionProperty); set => SetValue(AttributionProperty, value); }

	/// <summary>Gets or sets whether close markers merge into clusters.</summary>
	public bool ClusterMarkers { get => (bool)GetValue(ClusterMarkersProperty); set => SetValue(ClusterMarkersProperty, value); }

	/// <summary>The markers.</summary>
	public ObservableCollection<MapMarker> Markers { get; } = [];

	/// <summary>Gets or sets the selected marker (its label shows).</summary>
	public MapMarker? SelectedMarker
	{
		get => _selected;
		set
		{
			_selected = value;
			Refresh();
		}
	}

	/// <summary>Raised when a marker is clicked.</summary>
	public event EventHandler<MapMarkerEventArgs>? MarkerClicked;

	/// <summary>Raised when the view moved or zoomed.</summary>
	public event EventHandler? ViewChanged;

	protected override bool DragsWithoutPart => true;

	protected override Size MeasureContent(double widthConstraint, double heightConstraint) =>
		new(double.IsInfinity(widthConstraint) ? 640 : widthConstraint, double.IsInfinity(heightConstraint) || HeightRequest < 0 ? 360 : heightConstraint);

	// Web Mercator: the world is 256 × 2^zoom pixels.
	static PointF Project(GeoPoint p, double zoom)
	{
		var scale = TileSize * Math.Pow(2, zoom);
		var lat = Math.Clamp(p.Latitude, -85.0511, 85.0511) * Math.PI / 180;
		var x = (p.Longitude + 180) / 360 * scale;
		var y = (1 - Math.Log(Math.Tan(lat) + 1 / Math.Cos(lat)) / Math.PI) / 2 * scale;
		return new PointF((float)x, (float)y);
	}

	static GeoPoint Unproject(PointF p, double zoom)
	{
		var scale = TileSize * Math.Pow(2, zoom);
		var lon = p.X / scale * 360 - 180;
		var n = Math.PI - 2 * Math.PI * p.Y / scale;
		var lat = 180 / Math.PI * Math.Atan(Math.Sinh(n));
		return new GeoPoint(lat, (lon + 540) % 360 - 180);
	}

	/// <summary>Where a point is drawn in the control.</summary>
	public PointF ToScreen(GeoPoint point)
	{
		var center = Project(Center, Zoom);
		var p = Project(point, Zoom);
		return new PointF((float)(p.X - center.X + Width / 2), (float)(p.Y - center.Y + Height / 2));
	}

	/// <summary>The point drawn at a place of the control.</summary>
	public GeoPoint FromScreen(PointF point)
	{
		var center = Project(Center, Zoom);
		return Unproject(new PointF((float)(center.X + point.X - Width / 2), (float)(center.Y + point.Y - Height / 2)), Zoom);
	}

	/// <summary>Centers and zooms so every marker shows.</summary>
	public void ZoomToMarkers(double maxZoom = 12)
	{
		if (Markers.Count == 0 || Width <= 0)
			return;
		var minLat = Markers.Min(m => m.Location.Latitude);
		var maxLat = Markers.Max(m => m.Location.Latitude);
		var minLon = Markers.Min(m => m.Location.Longitude);
		var maxLon = Markers.Max(m => m.Location.Longitude);
		var zoom = maxZoom;
		while (zoom > 1)
		{
			var a = Project(new GeoPoint(maxLat, minLon), zoom);
			var b = Project(new GeoPoint(minLat, maxLon), zoom);
			if (b.X - a.X < Width - 80 && b.Y - a.Y < Height - 80)
				break;
			zoom -= 0.5;
		}
		Center = Unproject(new PointF((Project(new GeoPoint(maxLat, minLon), zoom).X + Project(new GeoPoint(minLat, maxLon), zoom).X) / 2,
			(Project(new GeoPoint(maxLat, minLon), zoom).Y + Project(new GeoPoint(minLat, maxLon), zoom).Y) / 2), zoom);
		Zoom = zoom;
		ViewChanged?.Invoke(this, EventArgs.Empty);
	}

	sealed record Cluster(PointF Position, List<MapMarker> Markers);

	List<Cluster> Clusters()
	{
		var clusters = new List<Cluster>();
		foreach (var marker in Markers)
		{
			var p = ToScreen(marker.Location);
			var near = ClusterMarkers ? clusters.FirstOrDefault(c => Math.Abs(c.Position.X - p.X) < PinSize && Math.Abs(c.Position.Y - p.Y) < PinSize) : null;
			if (near is null)
				clusters.Add(new Cluster(p, [marker]));
			else
				near.Markers.Add(marker);
		}
		return clusters;
	}

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		ClearParts();
		canvas.SaveState();
		canvas.ClipRectangle(bounds);
		canvas.FillColor = Palette("Map.Background", "#E8EDF3", "#1D232C");
		canvas.FillRectangle(bounds);

		var z = (int)Math.Floor(Zoom);
		var tileScale = (float)Math.Pow(2, Zoom - z);
		var size = TileSize * tileScale;
		var center = Project(Center, Zoom);
		var left = center.X - bounds.Width / 2;
		var top = center.Y - bounds.Height / 2;
		var count = 1 << z;
		var drewTiles = false;
		if (!string.IsNullOrEmpty(TileUrlTemplate))
		{
			for (var ty = (int)Math.Floor(top / size); ty <= (int)Math.Floor((top + bounds.Height) / size); ty++)
			{
				if (ty < 0 || ty >= count)
					continue;
				for (var tx = (int)Math.Floor(left / size); tx <= (int)Math.Floor((left + bounds.Width) / size); tx++)
				{
					var wrapped = ((tx % count) + count) % count;
					if (Tile(z, wrapped, ty) is { } image)
					{
						canvas.DrawImage(image, tx * size - left, ty * size - top, size + 0.5f, size + 0.5f);
						drewTiles = true;
					}
				}
			}
		}
		if (!drewTiles)
			DrawGrid(canvas, bounds);

		// The markers.
		var text = ModernTones.Text(this, "Map");
		foreach (var (cluster, index) in Clusters().Select((c, i) => (c, i)))
		{
			var p = cluster.Position;
			if (p.X < -PinSize || p.Y < -PinSize || p.X > bounds.Width + PinSize || p.Y > bounds.Height + PinSize)
				continue;
			if (cluster.Markers.Count > 1)
			{
				var radius = 16 + Math.Min(10, cluster.Markers.Count);
				var r = new RectF(p.X - radius, p.Y - radius, radius * 2, radius * 2);
				SetPart($"cluster:{index}", r);
				var color = ModernTones.Strong(this, "Map", ModernTone.Primary);
				canvas.FillColor = ModernTheme.WithOpacity(color, 0.25);
				canvas.FillEllipse(r.Inflate(4, 4));
				canvas.FillColor = color;
				canvas.FillEllipse(r);
				DrawText(canvas, cluster.Markers.Count.ToString(CultureInfo.CurrentCulture), r.X, r.Y, 13, ModernTheme.OnColor(color), FontWeights.Bold, HorizontalAlignment.Center, r.Width, r.Height);
				continue;
			}
			var marker = cluster.Markers[0];
			var pin = new RectF(p.X - PinSize / 2, p.Y - PinSize - 6, PinSize, PinSize);
			SetPart($"marker:{Markers.IndexOf(marker)}", new RectF(pin.X, pin.Y, pin.Width, pin.Height + 6));
			var strong = ModernTones.Strong(this, "Map", marker.Tone);
			var path = new PathF();
			path.MoveTo(p.X, p.Y);
			path.LineTo(p.X - 6, pin.Bottom - 3);
			path.LineTo(p.X + 6, pin.Bottom - 3);
			path.Close();
			canvas.SetShadow(new SizeF(0, 2), 4, Colors.Black.WithAlpha(0.3f));
			canvas.FillColor = strong;
			canvas.FillPath(path);
			canvas.FillEllipse(pin);
			canvas.SetShadow(SizeF.Zero, 0, null);
			canvas.StrokeColor = Colors.White;
			canvas.StrokeSize = 2;
			canvas.DrawEllipse(pin.Inflate(-1, -1));
			if (!string.IsNullOrEmpty(marker.Badge))
				DrawText(canvas, marker.Badge, pin.X, pin.Y, marker.Badge.Length > 2 ? 10 : 12, ModernTheme.OnColor(strong), FontWeights.Bold, HorizontalAlignment.Center, pin.Width, pin.Height);
			else
			{
				canvas.FillColor = Colors.White;
				canvas.FillCircle(pin.Center.X, pin.Center.Y, 4);
			}
			var part = $"marker:{Markers.IndexOf(marker)}";
			if ((marker == _selected || HoverPart == part) && !string.IsNullOrEmpty(marker.Text))
			{
				var w = MeasureText(marker.Text, 13, FontWeights.Medium).Width + 16;
				var label = new RectF(p.X - w / 2, pin.Y - 32, w, 26);
				canvas.SetShadow(new SizeF(0, 2), 6, Colors.Black.WithAlpha(0.2f));
				canvas.FillColor = ModernTones.Background(this, "Map");
				canvas.FillRoundedRectangle(label, 6);
				canvas.SetShadow(SizeF.Zero, 0, null);
				DrawText(canvas, marker.Text, label.X, label.Y, 13, text, FontWeights.Medium, HorizontalAlignment.Center, label.Width, label.Height);
			}
		}

		// The zoom buttons and the attribution.
		foreach (var (name, y, glyph) in new[] { ("zoom_in", 12f, "+"), ("zoom_out", 48f, "−") })
		{
			var r = new RectF(bounds.Right - 44, bounds.Y + y, 32, 32);
			SetPart(name, r);
			canvas.SetShadow(new SizeF(0, 1), 4, Colors.Black.WithAlpha(0.25f));
			canvas.FillColor = HoverPart == name ? ModernTones.Track(this, "Map") : ModernTones.Background(this, "Map");
			canvas.FillRoundedRectangle(r, 6);
			canvas.SetShadow(SizeF.Zero, 0, null);
			DrawText(canvas, glyph, r.X, r.Y, 18, text, FontWeights.SemiBold, HorizontalAlignment.Center, r.Width, r.Height);
		}
		if (drewTiles && !string.IsNullOrEmpty(Attribution))
		{
			var w = MeasureText(Attribution, 10).Width + 10;
			var r = new RectF(bounds.Right - w, bounds.Bottom - 16, w, 16);
			canvas.FillColor = ModernTheme.WithOpacity(ModernTones.Background(this, "Map"), 0.8);
			canvas.FillRectangle(r);
			DrawText(canvas, Attribution, r.X + 5, r.Y, 10, ModernTones.Muted(this, "Map"), height: r.Height);
		}
		canvas.RestoreState();
	}

	void DrawGrid(ICanvas canvas, RectF bounds)
	{
		var step = Zoom < 3 ? 30.0 : Zoom < 5 ? 10.0 : Zoom < 7 ? 5.0 : Zoom < 9 ? 1.0 : Zoom < 12 ? 0.25 : 0.05;
		var topLeft = FromScreen(new PointF(0, 0));
		var bottomRight = FromScreen(new PointF(bounds.Width, bounds.Height));
		canvas.StrokeColor = Palette("Map.Grid", "#C9D2DE", "#2E3642");
		canvas.StrokeSize = 1;
		var muted = ModernTones.Muted(this, "Map");
		for (var lon = Math.Floor(topLeft.Longitude / step) * step; lon <= bottomRight.Longitude; lon += step)
		{
			var x = ToScreen(new GeoPoint(Center.Latitude, lon)).X;
			canvas.DrawLine(x, 0, x, bounds.Height);
			DrawText(canvas, string.Format(CultureInfo.InvariantCulture, "{0:0.##}°", lon), x + 3, bounds.Height - 16, 10, muted, height: 14);
		}
		for (var lat = Math.Floor(bottomRight.Latitude / step) * step; lat <= topLeft.Latitude; lat += step)
		{
			var y = ToScreen(new GeoPoint(lat, Center.Longitude)).Y;
			canvas.DrawLine(0, y, bounds.Width, y);
			DrawText(canvas, string.Format(CultureInfo.InvariantCulture, "{0:0.##}°", lat), 3, y - 15, 10, muted, height: 14);
		}
	}

	IImage? Tile(int z, int x, int y)
	{
		var url = TileUrlTemplate!.Replace("{z}", z.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
			.Replace("{x}", x.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
			.Replace("{y}", y.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
		if (s_tiles.TryGetValue(url, out var image))
			return image;
		if (s_tiles.TryAdd(url, null))
			_ = Download(url);
		return null;
	}

	static async Task Download(string url)
	{
		await s_downloads.WaitAsync().ConfigureAwait(false);
		try
		{
			s_client ??= CreateClient();
			var bytes = await s_client.GetByteArrayAsync(new Uri(url)).ConfigureAwait(false);
			s_tiles[url] = new MgImageLoadingService().FromStream(new MemoryStream(bytes));
			TileLoaded?.Invoke();
		}
		catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException or IOException)
		{
			// Offline or refused: the grid shows; the tile is not asked for again this session.
		}
		finally
		{
			s_downloads.Release();
		}
	}

	static HttpClient CreateClient()
	{
		var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
		// Tile servers (OpenStreetMap's usage policy) want an application name.
		client.DefaultRequestHeaders.UserAgent.ParseAdd("MAUI-NT-MapView/1.0");
		return client;
	}

	protected override void OnPressed(PointF point, string? part)
	{
		_dragFrom = point;
		_dragCenter = Center;
		_dragged = false;
	}

	protected override void OnDragged(PointF point, string? pressedPart)
	{
		if (!_dragged && Math.Abs(point.X - _dragFrom.X) + Math.Abs(point.Y - _dragFrom.Y) < 4)
			return;
		_dragged = true;
		var center = Project(_dragCenter, Zoom);
		Center = Unproject(new PointF(center.X - (point.X - _dragFrom.X), center.Y - (point.Y - _dragFrom.Y)), Zoom);
		Refresh();
	}

	protected override bool OnReleased(PointF point, string? pressedPart, string? part)
	{
		if (!_dragged)
			return false;
		_dragged = false;
		ViewChanged?.Invoke(this, EventArgs.Empty);
		return true;
	}

	protected override void OnClicked(PointF point, string? part)
	{
		switch (part)
		{
			case "zoom_in":
				ZoomBy(1);
				break;
			case "zoom_out":
				ZoomBy(-1);
				break;
			case not null when part.StartsWith("marker:", StringComparison.Ordinal) && int.TryParse(part.AsSpan(7), out var index) && index < Markers.Count:
				ClickMarker(Markers[index]);
				break;
			case not null when part.StartsWith("cluster:", StringComparison.Ordinal) && int.TryParse(part.AsSpan(8), out var c) && Clusters() is { } clusters && c < clusters.Count:
				Center = FromScreen(clusters[c].Position);
				ZoomBy(2);
				break;
		}
	}

	/// <summary>Zooms in (positive) or out by whole steps.</summary>
	public void ZoomBy(double steps)
	{
		Zoom = Math.Round(Zoom + steps);
		Refresh();
		ViewChanged?.Invoke(this, EventArgs.Empty);
	}

	void ClickMarker(MapMarker marker)
	{
		SelectedMarker = marker;
		MarkerClicked?.Invoke(this, new MapMarkerEventArgs(marker));
	}

	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		yield return Action("set_view", "Centers the map and zooms.", Param("latitude", typeof(double), "Latitude."), Param("longitude", typeof(double), "Longitude."), Param("zoom", typeof(double), "Zoom, 1 to 19.", required: false));
		yield return Action("zoom", "Zooms in (positive) or out by steps.", Param("steps", typeof(double), "Steps."));
		yield return Action("fit_markers", "Centers and zooms so every marker shows.");
		if (Markers.Count > 0)
			yield return Action("click_marker", "Clicks a marker (MarkerClicked).", Param("marker", typeof(object), "The marker's text or index."));
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		double Number(string name, double fallback) => arguments.GetValueOrDefault(name) is { } v ? Convert.ToDouble(v, CultureInfo.InvariantCulture) : fallback;
		switch (action)
		{
			case "set_view":
				Center = new GeoPoint(Number("latitude", Center.Latitude), Number("longitude", Center.Longitude));
				Zoom = Number("zoom", Zoom);
				ViewChanged?.Invoke(this, EventArgs.Empty);
				break;
			case "zoom":
				ZoomBy(Number("steps", 1));
				break;
			case "fit_markers":
				ZoomToMarkers();
				break;
			case "click_marker":
				var marker = Markers[IndexOf(Markers, arguments.GetValueOrDefault("marker"), m => m.Text ?? "")];
				ClickMarker(marker);
				return Report(("clicked", marker.Text), ("location", marker.Location.ToString()));
			default:
				return base.InvokeAutomation(action, arguments);
		}
		return Report(("center", Center.ToString()), ("zoom", Zoom));
	}

	AutomationDataPage IAutomationData.GetData(int offset, int limit) =>
		Page("markers", ["Text", "Latitude", "Longitude", "Badge"], Markers.Select(m => (IReadOnlyList<object?>)[m.Text, m.Location.Latitude, m.Location.Longitude, m.Badge]).ToList(), offset, limit,
			new() { ["center"] = Center.ToString(), ["zoom"] = Zoom, ["selected"] = _selected?.Text });
}
