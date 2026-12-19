' The headless platform is one per process: run the UI tests one at a time.
<Assembly: CollectionBehavior(DisableTestParallelization:=True)>

Public Class UITests

    ' The app under test goes here (MauiProgram.CreateMauiApp of a referenced app); this one is built in place.
    Private Shared Function CreateApp() As MauiApp
        Return MauiApp.CreateBuilder().UseMauiApp(Of TestApp)().Build()
    End Function

    <Fact>
    Public Sub ClickUpdatesTheLabel()
        Using app = HeadlessApp.Start(AddressOf CreateApp)   ' starts the app once, later calls join it

            Dim status As New Label With {.AutomationId = "Status", .Text = "Waiting"}
            Dim button As New Button With {.AutomationId = "OkButton", .Text = "OK"}
            AddHandler button.Clicked, Sub(sender, e) status.Text = "Clicked"
            Dim layout As New VerticalStackLayout()
            layout.Children.Add(button)
            layout.Children.Add(status)
            app.Show(New ContentPage With {.Content = layout})

            app.Click("OkButton")                            ' x:Name or AutomationId

            Assert.Equal("Clicked", app.Find(Of Label)("Status").Text)
            File.WriteAllBytes(Path.Combine(AppContext.BaseDirectory, "ui-test.png"), app.Screenshot())
        End Using
    End Sub

    Private NotInheritable Class TestApp
        Inherits Application

        Protected Overrides Function CreateWindow(activationState As IActivationState) As Window
            Return New Window(New ContentPage())
        End Function
    End Class

End Class
