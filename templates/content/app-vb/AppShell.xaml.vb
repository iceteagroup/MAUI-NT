Public Class AppShell
	Inherits Shell

	Public Sub New()
		Me.LoadFromXaml(GetType(AppShell))
	End Sub

End Class
