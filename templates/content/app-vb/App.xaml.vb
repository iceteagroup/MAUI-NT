Public Class App
	Inherits Application

	Public Sub New()
		' MAUI compiles XAML to C# only: a Visual Basic app loads its XAML (an embedded resource) at run time.
		Me.LoadFromXaml(GetType(App))
	End Sub

	Protected Overrides Function CreateWindow(activationState As IActivationState) As Window
		Return New Window(New AppShell()) With {.Title = "Company.MauiApp1"}
	End Function

End Class
