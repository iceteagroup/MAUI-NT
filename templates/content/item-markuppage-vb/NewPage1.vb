Imports MauiNt.Markup

''' <summary>
''' A page written in fluent markup. Build() runs again after a code change under hot reload (dotnet watch).
''' Visual Basic picks a property over an extension method of the same name, so the properties are set in With { }
''' and the markup methods (layout, events) are chained after it.
''' </summary>
Public NotInheritable Class NewPage1
    Inherits ContentPage
    Implements IMarkupView

    Public Sub New()
        Title = "NewPage1"
        Build()
    End Sub

    Public Sub Build() Implements IMarkupView.Build
        ' Layout.Children is a property, which Visual Basic picks over the markup method: LayoutMarkup.Children adds them.
        Content = LayoutMarkup.Children(
            New VerticalStackLayout With {.Padding = New Thickness(24), .Spacing = 12},
            New Label With {.Text = "NewPage1", .FontSize = 22, .FontAttributes = FontAttributes.Bold},
            New Entry With {.Placeholder = "Name"},
            New Button With {.Text = "OK"}.Start().OnClicked(Sub(b)
                                                              End Sub))
    End Sub

End Class
