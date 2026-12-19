Imports Microsoft.Maui.Controls.Xaml
Imports MauiNt.PdfViewer

''' <summary>A page with the PDF viewer: <c>Await Navigation.PushAsync(New PdfViewerPage1("document.pdf"))</c></summary>
Public Class PdfViewerPage1
    Inherits ContentPage

    Private ReadOnly _path As String

    Public Sub New(Optional path As String = Nothing)
        ' MAUI compiles XAML to C# only: a Visual Basic page loads its XAML (an embedded resource) at run time.
        Me.LoadFromXaml(GetType(PdfViewerPage1))
        _path = path
    End Sub

    ''' <summary>The viewer (x:Name="Viewer").</summary>
    Public ReadOnly Property Viewer As PdfViewer
        Get
            Return FindByName(Of PdfViewer)("Viewer")
        End Get
    End Property

    Protected Overrides Async Sub OnAppearing()
        MyBase.OnAppearing()
        If _path IsNot Nothing Then
            Await Viewer.OpenAsync(_path)     ' asks for the password of encrypted files
        End If
    End Sub

End Class
