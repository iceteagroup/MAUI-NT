using System.Globalization;
using MauiNt.Modern;

namespace MauiNtGallery.Pages;

/// <summary>ChatBox: a conversation with formatted text, controls inside it, tools and attachments.</summary>
public sealed class ChatPage : ContentView
{
	const string CopyIcon = "<svg viewBox='0 0 24 24' fill='none' stroke='currentColor' stroke-width='1.8' stroke-linejoin='round'><path d='M9 9h11v11H9zM5 15H4V4h11v1'/></svg>";

	const string Stock = """
		Two products are under their minimum:

		| Product | Stock | Minimum |
		|---|--:|--:|
		| Outback Lager | 15 | 30 |
		| Chang | 17 | 25 |

		```chart
		Mon 42
		Tue 38
		Wed 31
		Thu 22
		Fri 15
		```

		**Outback Lager** needs an order today.
		""";

	public ChatPage()
	{
		var me = new ChatBoxUser("Paul Novak");
		var anna = new ChatBoxUser("Anna Weber");
		var status = new Label { AutomationId = "ChatStatus", Text = "Write a message, attach files, or use a tool under a message.", Opacity = 0.75 };
		var chat = new ChatBox
		{
			AutomationId = "Chat", Title = "Warehouse", Subtitle = "Anna Weber, Paul Novak", User = me, CanAttach = true, HeightRequest = 640,
			Suggestions = { "Thanks!", "Order it now" },
			Tools =
			{
				new ChatBoxTool("Copy message") { Name = "copy", Icon = CopyIcon, Placement = ChatBoxToolPlacement.Message },
				new ChatBoxTool("Urgent") { Kind = ChatBoxToolKind.Toggle },
			},
		};
		chat.BlockTemplates["chart"] = block => StockChart(block.Text);
		chat.PartTemplates["order"] = part => OrderCard((string)part.Data!, status);

		var morning = DateTime.Today.AddHours(9);
		chat.Messages.Add(new ChatBoxMessage(me, "What is short this week?") { Time = morning, Status = ChatBoxMessageStatus.Read });
		chat.Messages.Add(new ChatBoxMessage(anna, Stock)
		{
			Time = morning.AddMinutes(1),
			Parts = { new ChatBoxPart("order", "Outback Lager"), new ChatBoxAttachmentPart("order-2041.pdf") { Length = 84_000 } },
		});

		chat.ToolClick += async (_, e) =>
		{
			if (e.Tool.Name == "copy" && e.Message is { } message)
				await Clipboard.Default.SetTextAsync(chat.GetPlainText(message));
			status.Text = $"{e.Tool.Text}.";
		};
		chat.AttachmentClick += (_, e) => status.Text = $"{e.Attachment.Name} clicked.";
		chat.MessageSent += async (_, e) =>
		{
			status.Text = "Sent.";
			chat.TypingUsers.Add(anna);
			await Task.Delay(900);
			chat.TypingUsers.Clear();

			// The answer grows as its text arrives.
			var answer = chat.Messages.Add(anna);
			foreach (var word in "Got it, I will **check** and write back before noon.".Split(' '))
			{
				answer.AppendText(word + " ");
				await Task.Delay(60);
			}
		};

		Content = new VerticalStackLayout { Spacing = 14, Children = { status, chat } };
	}

	static ChartView StockChart(string text)
	{
		var days = text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Split(' ')).ToArray();
		return new ChartView
		{
			WidthRequest = 420, HeightRequest = 180, HorizontalOptions = LayoutOptions.Start, Categories = days.Select(d => d[0]).ToArray(),
			Series = { new ChartSeries { Name = "Outback Lager", Values = days.Select(d => double.Parse(d[1], CultureInfo.InvariantCulture)).ToArray() } },
		};
	}

	static ActionCard OrderCard(string product, Label status)
	{
		var card = new ActionCard
		{
			Title = $"Order 30 cases of {product}", Description = "Pavlova, Ltd. delivers on Tuesday.", Meta = "Order 2041", WidthRequest = 360,
			HorizontalOptions = LayoutOptions.Start,
			Actions = { new CardAction { Text = "Approve", Primary = true }, new CardAction { Text = "Change" } },
		};
		card.ActionClicked += (_, e) => status.Text = $"{e.Action.Text}: {product}.";
		return card;
	}
}
