// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Reactor;
using NT.Reactor;

namespace ReactorSample;

public sealed class MainState
{
    public int Count { get; set; }
    public string Name { get; set; } = "";
    public bool Agree { get; set; }
    public double Volume { get; set; } = 30;
    public List<string> Items { get; set; } = ["Apple", "Banana", "Cherry"];
}

/// <summary>A counter, a form, a list rendered from state, a child component with its own state and navigation to a
/// page that gets properties.</summary>
public sealed class MainPage : ReactorComponent<MainState>
{
    public override VisualNode Render() =>
        NavigationPage().Children(
            ContentPage().Title("NT Reactor on MAUI NT").Content(
                ScrollView().Content(
                    VerticalStackLayout().Spacing(8).Padding(new Thickness(20)).Children(
                        Label().Text("NT Reactor on MAUI NT").FontSize(24).AutomationId("Title"),
                        Label().Text($"Counter: {State.Count}").AutomationId("CounterLabel"),
                        Badge().Caption("Stars").Count(State.Count).AutomationId("Stars"),
                        HorizontalStackLayout().Spacing(8).Children(
                            Button().Text("Increment").AutomationId("Inc").OnClicked(_ => SetState(s => s.Count++)),
                            Button().Text("Reset").AutomationId("Reset").OnClicked(_ => SetState(s => s.Count = 0))),
                        Entry().Placeholder("Your name").Text(State.Name).AutomationId("NameBox")
                            .OnTextChanged((_, e) => SetState(s => s.Name = e.NewTextValue)),
                        Label().Text(State.Name.Length == 0 ? "Hello, stranger" : $"Hello, {State.Name}").AutomationId("Greeting"),
                        HorizontalStackLayout().Spacing(8).Children(
                            CheckBox().IsChecked(State.Agree).AutomationId("Agree")
                                .OnCheckedChanged((_, e) => SetState(s => s.Agree = e.Value)),
                            Label().Text(State.Agree ? "Agreed" : "Not agreed").AutomationId("AgreeLabel")),
                        Slider().Minimum(0).Maximum(100).Value(State.Volume).AutomationId("Volume")
                            .OnValueChanged((_, e) => SetState(s => s.Volume = e.NewValue)),
                        Label().Text($"Volume: {State.Volume:0}").AutomationId("VolumeLabel"),
                        Button().Text("Add item").AutomationId("Add").OnClicked(_ => SetState(s => s.Items = [.. s.Items, $"Item {s.Items.Count + 1}"])),
                        Label().Text($"Items: {State.Items.Count}").AutomationId("ItemCount"),
                        CollectionView().HeightRequest(160).AutomationId("List")
                            .ItemsSource(State.Items, item => Label().Text(item).Padding(new Thickness(4))),
                        new ChildCounter { Title = "Child component" },
                        Button().Text("Open details").AutomationId("Open")
                            .OnClicked(async _ => await Navigator.PushAsync(new DetailsPage { Props = { Count = State.Count } }))))));
}

public sealed class ChildState
{
    public int Clicks { get; set; }
}

/// <summary>A component with its own state, kept across the parent's renders.</summary>
public sealed class ChildCounter : ReactorComponent<ChildState>
{
    public string Title { get; init; } = "";

    public override VisualNode Render() =>
        Border().Stroke(Colors.Gray).Padding(new Thickness(10)).Content(
            VerticalStackLayout().Children(
                Label().Text($"{Title}: {State.Clicks}").AutomationId("ChildLabel"),
                Button().Text("Child +1").AutomationId("ChildInc").OnClicked(_ => SetState(s => s.Clicks++))));
}

public sealed class DetailsProps
{
    public int Count { get; set; }
}

public sealed class DetailsState
{
    public bool On { get; set; }
}

/// <summary>A pushed page: properties from the page that pushed it, state of its own.</summary>
public sealed class DetailsPage : ReactorComponent<DetailsState, DetailsProps>
{
    public override VisualNode Render() =>
        ContentPage().Title("Details").Content(
            Grid().Rows("Auto, Auto, Auto").Columns("*, *").Padding(new Thickness(20)).RowSpacing(10).Children(
                Label().Text($"Counter passed in: {Props.Count}").AutomationId("Passed").Cell(0, 0, columnSpan: 2),
                Switch().IsToggled(State.On).AutomationId("Toggle").OnToggled((_, e) => SetState(s => s.On = e.Value)).Cell(1, 0),
                Label().Text(State.On ? "On" : "Off").AutomationId("ToggleLabel").Cell(1, 1),
                Button().Text("Back").AutomationId("Back").OnClicked(async _ => await Navigator.PopAsync()).Cell(2, 0)));
}
