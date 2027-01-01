// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt;
using MauiNt.Platform;
using MauiNt.Platform.Headless;
using MauiNt.Platform.Windowing;
using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;
using MauiGraphicsButton = Microsoft.Maui.Platform.MauiGraphics.Controls.MgWindowButton;

namespace FluentMarkup;

/// <summary>
/// The desktop window's own checks (part of <c>--headless-test</c>): a close that is called off, a title bar that is a view of the page, text
/// that is selected in labels, and the Tab key of a web page (docs/NATIVE-UI.md, "The desktop window", "Selectable text" and the web view).
/// </summary>
static class WindowChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		Closing(app, check);
		TitleBar(app, check);
		StandardTitleBar(app, check);
		Selection(app, check);
		ChatSelection(app, check);
		CodeColorsAndTags(app, check);
		PageKeys(app, check);
		AltShortcutInAField(app, check);
		PageUnderOverlays(app, check);
		TooltipOfARemovedView(app, check);
	}

	static HeadlessWindow Newest() => ((HeadlessWindowing)PlatformServices.Current.Windowing!).Windows.Last(w => w.Kind == PlatformWindowKind.TopLevel);

	static void Closing(HeadlessApp app, Action<string, bool> check)
	{
		var window = app.Show(new ContentPage());
		var native = Newest();
		var (asked, hold, destroyed) = (0, true, false);
		window.Closing += (_, e) => { asked++; e.Cancel = hold; };
		window.Destroying += (_, _) => destroyed = true;
		check("a close that is called off keeps the window", !native.RequestClose() && asked == 1 && !destroyed && app.Windows.Contains(window));
		check("NtWindow.RequestClose asks as the close button does", !NtWindow.RequestClose(window) && asked == 2 && !destroyed);
		hold = false;
		check("a close that is let through closes it", native.RequestClose() && asked == 3 && destroyed && !app.Windows.Contains(window));

		var other = app.Show(new ContentPage());
		other.Closing += (_, e) => e.Cancel = true;
		app.Application.CloseWindow(other);
		app.DoEvents();
		check("Application.CloseWindow isn't asked about", !app.Windows.Contains(other));
	}

	// The system enters a letter for Option with a key on macOS, after the key was told of: a shortcut that used the key keeps it out of the field
	static void AltShortcutInAField(HeadlessApp app, Action<string, bool> check)
	{
		var field = new Entry();
		var window = app.Show(new ContentPage { Content = field });
		field.Focus();
		app.DoEvents();
		IPlatformWindowClient client = Newest().Client;
		void Shortcut(object? sender, MgKeyEventArgs e) => e.Handled = e.Key.Equals("a", StringComparison.OrdinalIgnoreCase) && e.Modifiers == MgKeyModifiers.Alt;
		void Press(int key, KeyModifiers modifiers, string text)
		{
			client.OnKey(new KeyEvent(true, key, 0, false, modifiers, Environment.TickCount));
			client.OnTextInput(text);
			client.OnKey(new KeyEvent(false, key, 0, false, modifiers, Environment.TickCount));
			app.DoEvents();
		}

		MgRoot.PreviewKeyDown += Shortcut;
		try
		{
			Press('A', KeyModifiers.Alt, "\u00e5");
			check("a shortcut with Alt leaves no letter in the field", string.IsNullOrEmpty(field.Text));
			Press('E', KeyModifiers.Alt, "\u20ac");
			check("Alt with a key that is no shortcut enters its letter", field.Text == "\u20ac");
			Press('A', KeyModifiers.None, "a");
			check("the key alone enters its letter", field.Text == "\u20aca");
		}
		finally
		{
			MgRoot.PreviewKeyDown -= Shortcut;
			app.Application.CloseWindow(window);
			app.DoEvents();
		}
	}

	static void TitleBar(HeadlessApp app, Action<string, bool> check)
	{
		var pressed = 0;
		var button = new Button { Text = "File", WidthRequest = 80, HeightRequest = 30, HorizontalOptions = LayoutOptions.Start };
		button.Clicked += (_, _) => pressed++;
		var maximize = new Button { Text = "Max", WidthRequest = 60, HeightRequest = 30, HorizontalOptions = LayoutOptions.End, Margin = new Thickness(0, 0, 10, 0) };
		var bar = new Grid { HeightRequest = 40, BackgroundColor = Colors.Gray, Children = { button, maximize } };
		var page = new ContentPage { Content = new Grid { RowDefinitions = { new(GridLength.Auto), new(GridLength.Star) }, Children = { bar, new Entry().Row(1).Top() } } };
		var window = app.Show(page);
		var native = Newest();
		check("a window has the system's title bar at first", native.Chrome is null && !NtWindow.GetHasTitleBar(window) && native.HitTest(300, 20) == PlatformHitTest.Client);

		NtWindow.SetTitleBarView(window, bar);
		NtWindow.SetMaximizeButton(window, maximize);
		app.DoEvents();
		var (width, height) = (native.ClientSize.Width / native.Scale, native.ClientSize.Height / native.Scale);
		PlatformHitTest At(double x, double y) => native.HitTest(x * native.Scale, y * native.Scale);
		check("the title bar is the page's view", NtWindow.GetHasTitleBar(window) && native.Chrome is { CaptionHeight: 40 });
		check("the bar is the caption", At(width / 2, 20) == PlatformHitTest.Caption);
		check("a button in it takes its press", At(40, 20) == PlatformHitTest.Client);
		check("the maximize button is told apart", At(width - 40, 20) == PlatformHitTest.MaximizeButton);
		check("the page under it is the page", At(width / 2, 120) == PlatformHitTest.Client);
		app.Click(button);
		check("the button in the bar is pressed", pressed == 1);
		if (!OperatingSystem.IsMacOS())
			check("the window's top edge resizes it", At(width / 2, 1) == PlatformHitTest.Top && At(1, 1) == PlatformHitTest.TopLeft);
		if (OperatingSystem.IsLinux())
			check("so do the other edges where the frame is gone", At(1, height / 2) == PlatformHitTest.Left && At(width - 1, height - 1) == PlatformHitTest.BottomRight);

		// a window that has it from the start: its page is told, whatever it was built before
		var other = new Window(new ContentPage { Content = new Grid { HeightRequest = 40, VerticalOptions = LayoutOptions.Start } });
		var told = 0;
		other.PropertyChanged += (_, e) => told += e.PropertyName == "HasTitleBar" ? 1 : 0;
		NtWindow.SetTitleBarView(other, ((ContentPage)other.Page!).Content);
		app.Application.OpenWindow(other);
		app.DoEvents();
		check("a new window says that it has the title bar", NtWindow.GetHasTitleBar(other) && told == 1);
		app.Application.CloseWindow(other);

		var changes = 0;
		window.PropertyChanged += (_, e) => changes += e.PropertyName == "State" ? 1 : 0;
		native.UserSetState(PlatformWindowState.Maximized, new PixelRect(0, 0, 1200, 800));
		app.DoEvents();
		check("NtWindow.State follows the user", NtWindow.GetState(window) == PlatformWindowState.Maximized && changes == 1);
		check("a maximized window has no edges to resize", At(600, 1) == PlatformHitTest.Caption);
		NtWindow.SetState(window, PlatformWindowState.Minimized);
		app.Application.ActivateWindow(window);
		check("ActivateWindow restores a minimized window", NtWindow.GetState(window) == PlatformWindowState.Normal);
		NtWindow.Hide(window);
		var hidden = !native.IsVisible;
		NtWindow.Show(window);
		check("a window is hidden and shown again", hidden && native.IsVisible && app.Windows.Contains(window));

		NtWindow.SetTitleBarView(window, null);
		check("the system's title bar comes back", native.Chrome is null && !NtWindow.GetHasTitleBar(window));
	}

	// .NET MAUI's own Window.TitleBar.
	static void StandardTitleBar(HeadlessApp app, Action<string, bool> check)
	{
		var pressed = 0;
		var go = new Button { AutomationId = "TitleGo", Text = "Go", HeightRequest = 30 };
		go.Clicked += (_, _) => pressed++;
		var search = new Entry { WidthRequest = 160, HorizontalOptions = LayoutOptions.Center };
		var own = new Label { Text = "own", WidthRequest = 40, BackgroundColor = Colors.Olive };
		var bar = new TitleBar { Title = "My app", Subtitle = "Orders", HeightRequest = 48, BackgroundColor = Colors.Navy, ForegroundColor = Colors.White, LeadingContent = go, Content = search, TrailingContent = own };
		var page = new ContentPage { Content = new Grid { BackgroundColor = Colors.Beige } };
		page.MenuBarItems.Add(new MenuBarItem { Text = "File" });
		var window = app.Show(page);
		var native = Newest();
		var root = ((MgView)page.Handler!.PlatformView!).Root!;
		void Settle()
		{
			app.DoEvents();
			root.UpdateLayout(); // (the next frame's)
			app.DoEvents();
		}
		double Top(VisualElement element) => ((MgView)element.Handler!.PlatformView!).BoundsInRoot().Top;
		Point Middle(VisualElement element) => ((MgView)element.Handler!.PlatformView!).BoundsInRoot().Center;
		PlatformHitTest At(double x, double y) => native.HitTest(x * native.Scale, y * native.Scale);
		void Press(MauiGraphicsButton button)
		{
			var frame = root.WindowButtons.Frame;
			var (x, y) = ((frame.X + 23 + 46 * (int)button) * native.Scale, 20 * native.Scale);
			native.MouseMove(x, y);
			native.MouseDown(x, y);
			native.MouseUp(x, y);
			app.DoEvents();
		}

		window.TitleBar = bar;
		Settle();
		var width = native.ClientSize.Width / native.Scale;
		check("Window.TitleBar takes the system's title bar away", native.Chrome is { CaptionHeight: 48 } && root.ShowsTitleBar && !NtWindow.GetHasTitleBar(window));
		check("it is above the menu bar and the page", Top(bar) == 0 && root.TitleBarHeight == 48 && root.MenuBar.Frame.Top == 48 && Top(page) == 80);
		var title = Middle(go).X + go.Width / 2 + 30;
		check("its title is the caption", At(title, 24) == PlatformHitTest.Caption);
		check("the empty part of its content is the caption", At(Middle(search).X - 120, 24) == PlatformHitTest.Caption);
		check("a field in it takes its press", At(Middle(search).X, 24) == PlatformHitTest.Client);
		app.Click("TitleGo");
		check("a button in it is found and pressed", pressed == 1);
		check("a label in it drags the window, until the application says it doesn't", At(Middle(own).X, 24) == PlatformHitTest.Caption);
		bar.PassthroughElements.Add(own);
		check("PassthroughElements take their press", At(Middle(own).X, 24) == PlatformHitTest.Client);
		check("the page under it is the page", At(title, 200) == PlatformHitTest.Client);
		if (!OperatingSystem.IsMacOS())
		{
			check("the window has its buttons", root.WindowButtons.IsVisible && root.WindowButtons.Frame.Right == width && At(width - 69, 24) == PlatformHitTest.MaximizeButton && At(width - 23, 24) == PlatformHitTest.Client);
			Press(MauiGraphicsButton.Maximize);
			check("maximize maximizes", NtWindow.GetState(window) == PlatformWindowState.Maximized && root.WindowButtons.IsMaximized);
			Press(MauiGraphicsButton.Maximize);
			check("and restores", NtWindow.GetState(window) == PlatformWindowState.Normal && !root.WindowButtons.IsMaximized);
			window.IsMaximizable = false;
			Press(MauiGraphicsButton.Maximize);
			check("a window that isn't maximizable has it disabled", NtWindow.GetState(window) == PlatformWindowState.Normal && At(width - 69, 24) == PlatformHitTest.Client);
			window.IsMaximizable = true;
			Press(MauiGraphicsButton.Minimize);
			check("minimize minimizes", NtWindow.GetState(window) == PlatformWindowState.Minimized);
			app.Application.ActivateWindow(window);
		}

		var modal = new ContentPage { Content = new Label { Text = "Modal" } };
		_ = window.Navigation.PushModalAsync(modal, false);
		Settle();
		check("a modal page is under it", Top(modal) == 48 && At(title, 24) == PlatformHitTest.Caption);
		_ = window.Navigation.PopModalAsync(false);
		Settle();

		page.MenuBarItems.Clear();
		bar.HeightRequest = -1;
		Settle();
		check("it is 32 units high at least", root.TitleBarHeight >= 32 && Top(page) == root.TitleBarHeight && native.Chrome is { } chrome && chrome.CaptionHeight == root.TitleBarHeight);
		bar.IsVisible = false;
		Settle();
		check("hidden, the page has its place and its top is the caption", Top(page) == 0 && native.Chrome is not null && At(title, 16) == PlatformHitTest.Caption && At(title, 60) == PlatformHitTest.Client);
		bar.IsVisible = true;
		Settle();
		check("shown again, it is back", Top(page) >= 32);

		window.TitleBar = null;
		Settle();
		check("without it the system's title bar comes back", native.Chrome is null && !root.ShowsTitleBar && !root.WindowButtons.IsVisible && Top(page) == 0);

		var closing = 0;
		var other = new Window(new ContentPage()) { TitleBar = new TitleBar { Title = "Other" } };
		other.Closing += (_, _) => closing++;
		app.Application.OpenWindow(other);
		app.DoEvents();
		native = Newest();
		root = ((MgView)other.Page!.Handler!.PlatformView!).Root!;
		Settle();
		check("a window can have it from the start", native.Chrome is not null && root.TitleBarHeight == 32);
		if (!OperatingSystem.IsMacOS())
		{
			Press(MauiGraphicsButton.Close);
			check("close closes the window, and asks first", closing == 1 && !app.Windows.Contains(other));
		}
		else
			app.Application.CloseWindow(other);
	}

	static void Selection(HeadlessApp app, Action<string, bool> check)
	{
		static Label Selectable(string text)
		{
			var label = new Label { Text = text, LineBreakMode = LineBreakMode.NoWrap, HorizontalOptions = LayoutOptions.Start };
			MgText.SetIsSelectable(label, true);
			return label;
		}

		var first = Selectable("The kettle is on.");
		var spans = Selectable("");
		spans.FormattedText = new FormattedString { Spans = { new Span { Text = "Two " }, new Span { Text = "styles", FontAttributes = FontAttributes.Bold, BackgroundColor = Colors.Yellow } } };
		var plain = new Label { Text = "not selectable" };
		var tapped = 0;
		var link = Selectable("A link");
		link.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(() => tapped++) });
		var field = new Editor { HeightRequest = 80 };
		var stack = new VerticalStackLayout { Spacing = 8, Padding = 20, Children = { first, plain, spans, link, field } };
		MgText.SetIsSelectionScope(stack, true);
		app.Show(new ContentPage { Content = stack });
		var native = Newest();
		(double X, double Y) At(Label label, double across) => ((stack.X + label.X + label.Width * across) * native.Scale, (stack.Y + label.Y + label.Height / 2) * native.Scale);
		void Drag((double X, double Y) from, (double X, double Y) to)
		{
			native.MouseMove(from.X, from.Y);
			native.MouseDown(from.X, from.Y);
			native.MouseMove((from.X + to.X) / 2, (from.Y + to.Y) / 2);
			native.MouseMove(to.X, to.Y);
			native.MouseUp(to.X, to.Y);
			app.DoEvents();
		}
		string Selected() => ((MgView)first.Handler!.PlatformView!).Root!.SelectedText;

		Drag(At(first, 0), At(first, 1.2));
		check("a drag selects a label's text", Selected() == "The kettle is on.");
		Drag(At(first, 0), At(spans, 1.2));
		check("a drag runs over several labels, spans and all, and leaves out the one that is not selectable", Selected() == "The kettle is on.\nTwo styles");
		Drag(At(spans, 0.99), At(first, 0));
		check("and upwards", Selected() == "The kettle is on.\nTwo styles");
		Thread.Sleep(600); // (the next press is not the third of a triple click)
		app.DoubleClick(first);
		check("a double click selects a word", Selected().Trim() is "kettle" or "is");
		app.Press(CommandKey.Name + "+A");
		check("Ctrl+A selects the scope", Selected() == "The kettle is on.\nTwo styles\nA link");
		app.DoEvents();
		// (the last pixels of the span, over its yellow: no letter reaches them)
		var (atX, atY) = ((int)((stack.X + spans.X + spans.Width - 1) * native.Scale) - 1, (int)((stack.Y + spans.Y + 2) * native.Scale));
		((MauiNt.Platform.Windowing.IPlatformWindowClient)native.Client).RenderNow();
		var frame = native.GetFrame()!.Value;
		var pixel = frame.Pixels.AsSpan((atY * frame.Width + atX) * 4, 4).ToArray();
		check("the selection is seen over a span's own background (" + string.Join(",", pixel) + ")", pixel[2] < 250 && pixel[1] < 250);
		app.Press(CommandKey.Name + "+C");
		app.Click(field);
		app.Press(CommandKey.Name + "+V");
		check("Ctrl+C copies it", field.Text == "The kettle is on.\nTwo styles\nA link");
		check("a press elsewhere lets go", Selected() == "");
		Thread.Sleep(600);
		app.DoubleClick(first);
		first.Text += " Tea soon.";
		check("text that is written on keeps the selection", Selected().Trim() is "kettle" or "is");
		first.Text = "Another text";
		check("another text lets go of it", Selected() == "");
		Thread.Sleep(600);
		app.Click(link);
		check("a click on a selectable link still taps it", tapped == 1);
		Thread.Sleep(600);
		Drag(At(link, 0), At(link, 1.5));
		check("a drag on it selects and doesn't tap", tapped == 1 && Selected() == "A link");
		app.Press("Escape");
		check("Escape lets go", Selected() == "");
	}

	// The application colors code and shows its own tags in a text (docs/MODERN.md, "CodeHighlighter" and "TagHandlers").
	static void CodeColorsAndTags(HeadlessApp app, Action<string, bool> check)
	{
		var (calls, made) = (new List<string>(), new List<MarkupBlock>());
		var button = default(Button);
		var view = new MarkdownView { Text = "Hi <mention id=\"5\">Ann</mention>, <pick id=\"7\"/> now\n\n```cs\nvar x;\n```", WidthRequest = 500, HeightRequest = 300, HorizontalOptions = LayoutOptions.Start };
		view.CodeHighlighter = (language, code) =>
		{
			calls.Add(language + ":" + code);
			return [new MarkupHighlight(0, 3, Colors.Red) { IsBold = true }];
		};
		view.TagHandlers["mention"] = tag => MarkupTagContent.FromText("@" + tag.Text + tag.Attributes["id"], "color: teal");
		view.TagHandlers["pick"] = tag => MarkupTagContent.FromObject(tag.Attributes["id"]);
		view.BlockTemplates["pick"] = block =>
		{
			made.Add(block);
			return button = new Button { Text = (string?)block.Data, WidthRequest = 60, HeightRequest = 30, HorizontalOptions = LayoutOptions.Start };
		};
		app.Show(new ContentPage { Content = view });
		app.DoEvents();
		view.SelectAll();
		check("a tag handler gives the text of a tag (" + view.SelectedText.ReplaceLineEndings("|") + ")", view.SelectedText.StartsWith("Hi @Ann5,  now") && view.SelectedText.Contains("var x;"));
		check("the highlighter gets the language and the code", calls.Count > 0 && calls.All(c => c == "cs:var x;"));
		check("a tag shows the control of its template, with the data of the handler", made.Count == 1 && button is { Text: "7" } && Math.Abs(button.Width - 60) < 1 && button.X > 40);
		view.TagHandlers.Clear();
		app.DoEvents();
		view.SelectAll();
		check("without a handler a tag is text", view.SelectedText.Contains("<mention id=\"5\">Ann</mention>"));
	}

	// A conversation is one text to whoever reads it: what is selected goes from one message into the next (docs/MODERN.md, "Selection").
	static void ChatSelection(HeadlessApp app, Action<string, bool> check)
	{
		var (me, anna) = (new ChatBoxUser("Me", "me"), new ChatBoxUser("Anna", "anna"));
		var chat = new ChatBox { User = me, ShowAvatars = false, ShowDays = false, HeightRequest = 400, WidthRequest = 700, HorizontalOptions = LayoutOptions.Start };
		var question = chat.Messages.Add(me, "Is it on");
		var answer = chat.Messages.Add(anna, "The kettle is **hot**.");
		chat.Messages.Add(anna, "Pour the tea.");
		var field = new Editor { HeightRequest = 80 };
		var page = new ContentPage { Content = new VerticalStackLayout { Children = { chat, field } } };
		app.Show(page);
		var native = Newest();
		void Drag((double X, double Y) from, (double X, double Y) to)
		{
			native.MouseMove(from.X * native.Scale, from.Y * native.Scale);
			native.MouseDown(from.X * native.Scale, from.Y * native.Scale);
			native.MouseMove((from.X + to.X) / 2 * native.Scale, (from.Y + to.Y) / 2 * native.Scale);
			native.MouseMove(to.X * native.Scale, to.Y * native.Scale);
			native.MouseUp(to.X * native.Scale, to.Y * native.Scale);
			app.DoEvents();
		}

		// Where a line is: a drag along it selects its text. A press beside the texts selects nothing, so it begins at the text's own edge.
		double LineOf(string text, double x)
		{
			for (var y = 12d; y < 300; y += 9)
			{
				Drag((x, y), (x + 60, y));
				if (chat.SelectedText.Length > 0 && text.Contains(chat.SelectedText))
					return y + 3;
			}
			return double.NaN;
		}

		var (kettle, tea) = (LineOf("The kettle is hot.", 20), LineOf("Pour the tea.", 20));
		check("the lines of the messages are found (" + kettle + ", " + tea + ")", kettle < tea);
		Thread.Sleep(600);
		Drag((17, kettle), (680, tea));
		check("a drag goes from one message into the next: " + chat.SelectedText, chat.SelectedText == "The kettle is hot.\nPour the tea.");
		Thread.Sleep(600);
		Drag((60, tea), (17, kettle));
		check("and upwards: " + chat.SelectedText, chat.SelectedText.StartsWith("The kettle is hot.\nPour") && !chat.SelectedText.EndsWith("tea."));
		app.Press(CommandKey.Name + "+A");
		check("Ctrl+A selects the conversation: " + chat.SelectedText, chat.SelectedText == "Is it on\nThe kettle is hot.\nPour the tea.");
		app.Press(CommandKey.Name + "+C");
		app.Click(field);
		app.Press(CommandKey.Name + "+V");
		check("Ctrl+C copies it, and a text box pastes it: " + field.Text, field.Text == "Is it on\nThe kettle is hot.\nPour the tea.");
		chat.Messages[^1].AppendText(" Now.");
		app.DoEvents();
		check("a message that is written on keeps the selection", chat.SelectedText == "Is it on\nThe kettle is hot.\nPour the tea.");
		Thread.Sleep(600);
		Drag((17, kettle), (17, kettle));
		app.Press(CommandKey.Name + "+A");
		app.Press("Escape");
		check("Escape lets go of all of it", chat.SelectedText == "");

		Thread.Sleep(600);
		Drag((17, kettle), (17, kettle));
		app.Press("Shift+End");
		check("Shift+End selects to the end of the line: " + chat.SelectedText, chat.SelectedText == "The kettle is hot.");
		app.Press("Shift+ArrowRight");
		app.Press("Shift+ArrowRight");
		check("Shift and the arrow keys go on in the next message: " + chat.SelectedText, chat.SelectedText == "The kettle is hot.\nP");
		app.Press("Shift+ArrowLeft");
		app.Press("Shift+ArrowLeft");
		check("and back: " + chat.SelectedText, chat.SelectedText == "The kettle is hot.");

		app.Press(CommandKey.Name + "+A");
		chat.Messages.Remove(question);
		app.DoEvents();
		check("a message that is removed leaves the selection: " + chat.SelectedText, !chat.SelectedText.Contains("Is it on"));
		app.Press(CommandKey.Name + "+A");
		answer.Text = "Cold.";
		app.DoEvents();
		// (the text is read when it is drawn next)
		((MauiNt.Platform.Windowing.IPlatformWindowClient)native.Client).RenderNow();
		check("another text in a message lets go: " + chat.SelectedText, chat.SelectedText == "");
		app.Press(CommandKey.Name + "+A");
		check("and all is selected again: " + chat.SelectedText, chat.SelectedText == "Cold.\nPour the tea. Now.");

		chat.MaxMessageWidth = 300;
		app.DoEvents();
		Thread.Sleep(600);
		Drag((17, kettle), (60, kettle));
		check("a narrower column is in the middle: nothing is at the left edge any more", chat.SelectedText == "");
	}

	static void PageKeys(HeadlessApp app, Action<string, bool> check)
	{
		var web = new WebView { HeightRequest = 200 };
		var after = new Entry();
		app.Show(new ContentPage { Content = new VerticalStackLayout { Children = { web, after } } });
		var page = new Page();
		var host = (MgNativeViewHost)web.Handler!.PlatformView!;
		host.Native = page;
		app.DoEvents();

		app.Click(web);
		app.Press("Tab");
		check("Tab moves on from a page that is drawn into the window", page.Keys.Count == 0 && after.IsFocused);
		host.AcceptsTab = true;
		app.Click(web);
		app.Press("Tab");
		app.Press("Shift+Tab");
		check("a page that takes Tab gets it, and keeps the focus (" + string.Join(" ", page.Keys) + ")", page.Keys.Count(key => key == "Tab") == 2 && !after.IsFocused);
	}

	/// <summary>
	/// What is shown over the window leaves a page in its place: one that is drawn into the window stays, and one of the system's own is told to make
	/// way for what lies over it, which a tooltip beside it does not.
	/// </summary>
	static void PageUnderOverlays(HeadlessApp app, Action<string, bool> check)
	{
		var web = new WebView { HeightRequest = 200 };
		app.Show(new ContentPage { Content = new VerticalStackLayout { Children = { web, new Entry() } } });
		var host = (MgNativeViewHost)web.Handler!.PlatformView!;
		var root = host.Root!;
		void Draw()
		{
			app.DoEvents();
			app.Screenshot();
		}
		foreach (var drawn in new[] { true, false })
		{
			var kind = drawn ? "a page that is drawn into the window" : "a page of the system's own";
			var page = new Page { DrawsFrames = drawn };
			host.Native = page;
			Draw();
			check(kind + " is shown", page is { Visible: true, Covered: false });

			var beside = new MgToolTip("Beside the page", new Point(10, host.BoundsInRoot().Bottom + 40));
			root.ShowOverlay(beside);
			Draw();
			check(kind + " stays for a tooltip beside it", page is { Visible: true, Covered: false });
			root.HideOverlay(beside);

			var over = new MgToolTip("Over the page", new Point(20, host.BoundsInRoot().Top + 20));
			root.ShowOverlay(over);
			Draw();
			check(kind + (drawn ? " stays under a tooltip" : " makes way for a tooltip over it"), page.Visible && page.Covered == !drawn);
			root.HideOverlay(over);
			Draw();
			check(kind + " is itself again when the tooltip is gone", page is { Visible: true, Covered: false });

			host.MakesWay = true;
			Draw();
			check(kind + (drawn ? " stays under a layer of the application's" : " makes way for a layer of the application's"), page.Visible && page.Covered == !drawn);
			host.MakesWay = false;
			Draw();
			check(kind + " is itself again when the layer is gone", page is { Visible: true, Covered: false });
		}
	}

	/// <summary>A view that is taken out of the window while its tooltip is shown takes the tooltip with it.</summary>
	static void TooltipOfARemovedView(HeadlessApp app, Action<string, bool> check)
	{
		var button = new Button { Text = "Build", HorizontalOptions = LayoutOptions.Start };
		ToolTipProperties.SetText(button, "Builds the solution");
		var stack = new VerticalStackLayout { Children = { button, new Entry() } };
		app.Show(new ContentPage { Content = stack });
		app.DoEvents();
		var node = (MgView)button.Handler!.PlatformView!;
		var root = node.Root!;
		root.OnPointerMoved(0, node.BoundsInRoot().Center, MgPointerDevice.Mouse, MgPointerButtons.None, MgKeyModifiers.None);
		var end = DateTime.UtcNow.AddSeconds(5);
		app.WaitUntil(() => root.Overlays.OfType<MgToolTip>().Any() || DateTime.UtcNow >= end);
		check("a tooltip is shown after a while", root.Overlays.OfType<MgToolTip>().Count() == 1);
		stack.Children.Remove(button);
		app.DoEvents();
		check("the tooltip of a view that was removed goes with it", !root.Overlays.OfType<MgToolTip>().Any());
	}

	/// <summary>A page as an engine shows it: it only writes down the keys it gets, and what it is told of its place.</summary>
	sealed class Page : IMgFramedNativeView
	{
		public List<string> Keys { get; } = [];
		public bool DrawsFrames { get; init; } = true;
		public bool Visible { get; private set; }
		public bool Covered { get; private set; }
		public void SetCovered(bool covered) => Covered = covered;
		public MgNativeViewHost? Host { get; set; }
		public Microsoft.Maui.Platform.MauiGraphics.RenderImage? Frame => null;
		public MgCursor Cursor => MgCursor.Default;
		public event EventHandler? Changed { add { } remove { } }
		public void OnPointer(MgNativePointerKind kind, MgPointerEventArgs e, Point position) { }
		public void OnKey(MgKeyEventArgs e, bool down) { if (down) Keys.Add(e.Key); }
		public void OnText(string text) { }
		public void OnFocusChanged(bool focused) { }
		public void Place(Rect bounds, Rect clip, bool visible) => Visible = visible;
		public void Dispose() { }
	}
}
