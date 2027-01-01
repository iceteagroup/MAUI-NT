using System;
using Microsoft.Maui.Devices.Sensors;
using Xunit;

namespace Tests
{
	public class LocationCopy_Tests
	{
		// dotnet/maui#42806
		[Fact]
		public void ACopyKeepsTheTimeOfTheMeasurement()
		{
			var original = new Location(23, 45, DateTimeOffset.UnixEpoch);

			Assert.Equal(DateTimeOffset.UnixEpoch, new Location(original).Timestamp);
		}
	}
}
