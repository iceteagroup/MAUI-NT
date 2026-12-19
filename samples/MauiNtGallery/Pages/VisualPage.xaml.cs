using System.Collections.ObjectModel;
using MauiNt.Modern;

namespace MauiNtGallery.Pages;

public partial class VisualPage : ContentView
{
	public VisualPage()
	{
		InitializeComponent();
		var filters = new ObservableCollection<string> { "Open (3)", "Assigned (10)", "In review (17)", "Blocked (24)", "Done (31)", "Archived (38)" };
		Filters.ItemsSource = filters;
		Filters.SelectedItems.Add(filters[0]);
		Filters.SelectedItems.Add(filters[2]);
		foreach (var (name, presence) in new[] { ("Freya Lindqvist", AvatarPresence.Online), ("Casimir Al-Rashid", AvatarPresence.Online), ("Teodor Costa", AvatarPresence.Busy), ("Amara Visser", AvatarPresence.Online), ("Jonas Berg", AvatarPresence.Away), ("Mila Novak", AvatarPresence.None), ("Ada Park", AvatarPresence.None) })
			Team.Items.Add(new AvatarItem(name, presence));
		Storage.Thresholds.Add(new MeterThreshold { Value = 80, Tone = ModernTone.Warning });
		Storage.Thresholds.Add(new MeterThreshold { Value = 95, Tone = ModernTone.Danger });
		Allocation.Segments.Add(new MeterSegment(40, ModernTone.Primary, "Engineering"));
		Allocation.Segments.Add(new MeterSegment(26, ModernTone.Success, "Design"));
		Allocation.Segments.Add(new MeterSegment(18, ModernTone.Warning, "Support"));
		Spark1.Values = new[] { 12.0, 14, 13, 17, 16, 19, 18, 22, 21, 25, 24, 28 };
		Spark2.Values = new[] { 30.0, 32, 31, 35, 33, 38, 36, 40, 39, 41, 43, 47 };
		Spark3.Values = new[] { 5.0, 7, 6, 9, 8, 10, 8, 11, 9, 12, 10, 14 };
		Spark4.Values = new[] { 1.0, -1, 1, 1, -1, 1, -1, -1, 1, 1, 1, -1, 1, 1 };
		var random = new Random(7);
		var data = new Dictionary<DateTime, double>();
		for (var d = DateTime.Today.AddDays(-7 * 22); d <= DateTime.Today; d = d.AddDays(1))
			data[d] = random.NextDouble() < 0.18 ? 0 : random.Next(1, 12);
		Heatmap.StartDate = DateTime.Today.AddDays(-7 * 22);
		Heatmap.Data = data;
	}
}
