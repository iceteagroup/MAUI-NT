Public Module MauiProgram

	Public Function CreateMauiApp() As MauiApp
#If (mcp = "debug")
'-:cnd:noEmit
#If DEBUG Then
		' MCP: an AI agent (maui-nt mcp) can inspect and drive the running app.
		ApplicationMcpExtensions.EnableMcp()
#End If
'+:cnd:noEmit
#ElseIf (mcp = "always")
		' MCP: an AI agent (maui-nt mcp) can inspect and drive the running app.
		ApplicationMcpExtensions.EnableMcp()
#End If
		Dim builder = MauiApp.CreateBuilder()
		builder.UseMauiApp(Of App)()
		Return builder.Build()
	End Function

	''' <summary>
	''' The entry point (MAUI NT generates it for C# apps only): runs CreateMauiApp on the desktop.
	''' </summary>
	Public Sub Main(args As String())
		MauiNt.MauiNtHost.Run(AddressOf CreateMauiApp, args)
	End Sub

End Module
