using MauiNt.Modern;

namespace MauiNtGallery.Pages;

public partial class DashboardPage : ContentView
{
	public DashboardPage()
	{
		InitializeComponent();
		Revenue.Values = new[] { 18.0, 19, 18.5, 21, 20, 22, 21.5, 24, 23, 26 };
		Uptime.Values = new[] { 99.7, 99.8, 99.9, 99.8, 99.9, 99.9, 100, 99.9, 99.9, 99.95 };
		var now = DateTime.Now;
		Activity.Items.Add(new TimelineItem { Title = "Deployed release 4.2", Author = "Maya Chen", Text = "Production, 3 services", Time = now.AddMinutes(-25), Tone = ModernTone.Success, Tag = "Done" });
		Activity.Items.Add(new TimelineItem { Title = "Incident opened", Author = "Ken Adams", Text = "Checkout latency over 2 s", Time = now.AddHours(-2), Tone = ModernTone.Danger, Tag = "P1" });
		Activity.Items.Add(new TimelineItem { Title = "Budget approved", Author = "Sofia Rossi", Text = "Q1 infrastructure", Time = now.AddDays(-1).AddHours(-3), Tone = ModernTone.Primary });
		Activity.Items.Add(new TimelineItem { Title = "New customer", Text = "Northwind Labs signed the annual plan", Time = now.AddDays(-1).AddHours(-6), Tone = ModernTone.Info, Tag = "Sales" });
	}
}
