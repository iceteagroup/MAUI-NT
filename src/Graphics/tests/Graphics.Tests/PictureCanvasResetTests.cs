using System.Collections.Generic;
using System.Reflection;
using Xunit;

namespace Microsoft.Maui.Graphics.Tests;

// dotnet/maui#42748
public class PictureCanvasResetTests
{
	[Fact]
	public void AResetIsPartOfThePicture()
	{
		using var recorder = new PictureCanvas(0, 0, 100, 100);
		recorder.SaveState();
		recorder.Translate(50, 50);
		recorder.ResetState();
		recorder.FillRectangle(0, 0, 10, 10);

		var canvas = DispatchProxy.Create<ICanvas, CallLog>();
		recorder.Picture.Draw(canvas);

		Assert.Equal(["SaveState", "Translate", "ResetState", "FillRectangle"], ((CallLog)(object)canvas).Calls);
	}

	public class CallLog : DispatchProxy
	{
		public List<string> Calls { get; } = [];

		protected override object Invoke(MethodInfo targetMethod, object[] args)
		{
			Calls.Add(targetMethod.Name);
			return null;
		}
	}
}
