Imports Microsoft.Maui.Controls.Xaml

Public Class Dictionary1
    Inherits ResourceDictionary

    Public Sub New()
        ' MAUI compiles XAML to C# only: a Visual Basic dictionary loads its XAML (an embedded resource) at run time.
        Me.LoadFromXaml(GetType(Dictionary1))
    End Sub

End Class
