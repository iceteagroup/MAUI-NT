Imports Microsoft.Maui.Controls.Xaml

Public Class NewPage1
    Inherits ContentPage

    Public Sub New()
        ' MAUI compiles XAML to C# only: a Visual Basic page loads its XAML (an embedded resource) at run time.
        ' Named elements are found with FindByName(Of T)("Name").
        Me.LoadFromXaml(GetType(NewPage1))
    End Sub

End Class
