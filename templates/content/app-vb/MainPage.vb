''' <summary>
''' The main page, written in fluent markup: the layout, the bindings and the event handlers in one expression.
''' Build() runs again after a code change under hot reload (dotnet watch). Visual Basic picks a property over an
''' extension method of the same name, so the properties are set in With { } and the markup methods are chained after it.
''' </summary>
Public NotInheritable Class MainPage
	Inherits ContentPage
	Implements IMarkupView

	Private _count As Integer

	Public Sub New()
		Build()
	End Sub

	Public Sub Build() Implements IMarkupView.Build
		Dim status As New Label With {.Text = "Not clicked yet", .VerticalOptions = LayoutOptions.Center}
		' Layout.Children is a property, which Visual Basic picks over the markup method: LayoutMarkup.Children adds them.
		Content = LayoutMarkup.Children(
			New VerticalStackLayout With {.Padding = New Thickness(24), .Spacing = 16},
			New Label With {.Text = "Hello, MAUI NT", .FontSize = 28, .FontAttributes = FontAttributes.Bold},
			New Label With {.Text = "Drawn MAUI controls on Windows, macOS and Linux."},
			LayoutMarkup.Children(
				New HorizontalStackLayout With {.Spacing = 12},
				New Button With {.Text = "Click me"} _
					.OnClicked(Sub(b)
								   _count += 1
								   status.Text = $"Clicked {_count} time{If(_count = 1, "", "s")}"
							   End Sub),
				status))
	End Sub

End Class
