Public Class MainPage
	Inherits ContentPage

	Private _count As Integer

	Public Sub New()
		' MAUI compiles XAML to C# only: a Visual Basic page loads its XAML (an embedded resource) at run time,
		' and finds its named elements with FindByName.
		Me.LoadFromXaml(GetType(MainPage))
	End Sub

	Private ReadOnly Property StatusLabel As Label
		Get
			Return FindByName(Of Label)("StatusLabel")
		End Get
	End Property

	Private Sub OnCounterClicked(sender As Object, e As EventArgs)
		_count += 1
		StatusLabel.Text = $"Clicked {_count} time{If(_count = 1, "", "s")}"
	End Sub

End Class
