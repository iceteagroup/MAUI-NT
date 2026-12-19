Imports MauiNt.Markup

''' <summary>A reusable view written in fluent markup.</summary>
Public NotInheritable Class NewView1
    Inherits ContentView
    Implements IMarkupView

    Public Sub New()
        Build()
    End Sub

    Public Sub Build() Implements IMarkupView.Build
        ' Layout.Children is a property, which Visual Basic picks over the markup method: LayoutMarkup.Children adds them.
        Content = LayoutMarkup.Children(
            New VerticalStackLayout(),
            New Label With {.Text = "NewView1"})
    End Sub

End Class
