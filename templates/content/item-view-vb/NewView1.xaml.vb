Imports Microsoft.Maui.Controls.Xaml

Public Class NewView1
    Inherits ContentView

    Public Sub New()
        ' MAUI compiles XAML to C# only: a Visual Basic view loads its XAML (an embedded resource) at run time.
        ' Named elements are found with FindByName(Of T)("Name").
        Me.LoadFromXaml(GetType(NewView1))
    End Sub

End Class
