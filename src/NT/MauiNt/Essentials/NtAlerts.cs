using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Internals;
using Microsoft.Maui.Platform.MauiGraphics;
using MauiNt.Platform;
using MauiNt.Platform.Dialogs;

namespace MauiNt.Essentials;

/// <summary>
/// DisplayAlert with the system's alert (<see cref="NativeUI.Dialogs"/> set to <see cref="NativeUIMode.Native"/>, the
/// default): <c>NSAlert</c> on macOS, <c>AlertDialog</c> on Android, <c>UIAlertController</c> on iOS, with the alert's own
/// button texts. Windows keeps MAUI NT's drawn dialog (as .NET MAUI's in-window ContentDialog: Win32's message box has
/// no custom button texts), and so do the platforms without one (Linux, the browser, remote) and an application driven
/// by an MCP agent.
/// </summary>
static class NtAlerts
{
	internal static Task<bool?>? Show(Page page, AlertArguments alert)
	{
		IPlatform platform = NtEssentials.Platform;
		if (NtFileDialogs.UseDrawnDialogs || NtRemoteWindow.Current is not null || string.Equals(platform.Name, "Windows", StringComparison.Ordinal)
			|| PlatformDialogs.For(platform) is not { } dialogs)
			return null;

		bool hasAccept = !string.IsNullOrEmpty(alert.Accept);
		bool hasCancel = !string.IsNullOrEmpty(alert.Cancel);
		var request = new PlatformMessageBoxRequest
		{
			Title = alert.Title ?? string.Empty,
			Text = alert.Message ?? string.Empty,
			Buttons = hasAccept && hasCancel ? PlatformMessageBoxButtons.OKCancel : PlatformMessageBoxButtons.OK,
			ButtonLabels = hasAccept && hasCancel ? [alert.Accept, alert.Cancel] : [hasAccept ? alert.Accept : hasCancel ? alert.Cancel : "OK"],
			DefaultButton = PlatformMessageBoxButton.OK,
			RightToLeft = alert.FlowDirection == FlowDirection.RightToLeft,
		};
		if (NtEssentials.Application?.WindowHosts.LastOrDefault(h => !h.IsClosed) is { } host)
			request.Owner = host.PlatformWindow;

		return Answer(dialogs, request, accepts: hasAccept);
	}

	static async Task<bool?> Answer(IPlatformDialogs dialogs, PlatformMessageBoxRequest request, bool accepts)
	{
		PlatformMessageBoxResult result;
		try
		{
			result = await dialogs.ShowMessageBoxAsync(request).ConfigureAwait(true);
		}
		catch (Exception e) when (e is not OperationCanceledException)
		{
			return null;
		}

		if (result.Status == PlatformDialogStatus.Unavailable)
			return null;

		// OK is the Accept button (a lone button is Accept only in an alert without Cancel); Cancel, or dismissing, is false.
		return accepts && result.Button == PlatformMessageBoxButton.OK;
	}
}
