using MauiNt.Modern;

namespace MauiNtGallery.Pages;

public partial class WorkflowPage : ContentView
{
	public WorkflowPage()
	{
		InitializeComponent();
		foreach (var stepper in new[] { Stepper1, Stepper2, Stepper3 })
		{
			stepper.Steps.Add(new Step("Account", "Company and contacts"));
			stepper.Steps.Add(new Step("Billing", "Payment method"));
			stepper.Steps.Add(new Step("Delivery", "Choose a date"));
			stepper.Steps.Add(new Step("Review", "Sign and submit"));
		}
		Stepper3.Steps[3].Status = StepStatus.Error;
		var now = DateTime.Now;
		Timeline.Items.Add(new TimelineItem { Title = "Contract signed", Author = "Maria Lopez", Text = "Team lead", Time = now.AddMinutes(-40), Tone = ModernTone.Success, Tag = "Approved" });
		Timeline.Items.Add(new TimelineItem { Title = "Budget review", Author = "Ken Adams", Text = "Finance", Time = now.AddHours(-3), Tone = ModernTone.Warning, Tag = "Pending" });
		Timeline.Items.Add(new TimelineItem { Title = "Request created", Author = "Sofia Rossi", Text = "Director", Time = now.AddDays(-1), Tone = ModernTone.Primary });
		Timeline.Items.Add(new TimelineItem { Title = "Draft saved", Text = "Automatically", Time = now.AddDays(-1).AddHours(-2), Tone = ModernTone.Neutral });
	}

	void OnNext(object? sender, EventArgs e)
	{
		Stepper1.Next();
		Stepper2.Next();
	}

	void OnBack(object? sender, EventArgs e)
	{
		Stepper1.Previous();
		Stepper2.Previous();
	}
}
