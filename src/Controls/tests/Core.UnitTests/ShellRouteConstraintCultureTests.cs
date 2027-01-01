using System.Globalization;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	// Numbers in a route don't depend on the culture (dotnet/maui#42807)
	public class ShellRouteConstraintCultureTests : ShellTestBase
	{
		[Theory]
		[InlineData("int")]
		[InlineData("long")]
		public void ANegativeNumberMatchesInEveryCulture(string constraint)
		{
			var culture = CultureInfo.CurrentCulture;
			try
			{
				// The sign of fa-IR and of some other cultures isn't the hyphen. Set here, so that the test doesn't need ICU data
				var other = (CultureInfo)CultureInfo.InvariantCulture.Clone();
				other.NumberFormat.NegativeSign = "\u200e\u2212";
				foreach (var tested in new[] { CultureInfo.InvariantCulture, other, new CultureInfo("fa-IR") })
				{
					CultureInfo.CurrentCulture = tested;
					Assert.True(RouteTemplate.SatisfiesConstraint(constraint, "-7"), tested.Name);
					Assert.True(RouteTemplate.SatisfiesConstraint(constraint, "7"));
					Assert.False(RouteTemplate.SatisfiesConstraint(constraint, "7.5"));
					Assert.False(RouteTemplate.SatisfiesConstraint(constraint, "seven"));
				}
			}
			finally
			{
				CultureInfo.CurrentCulture = culture;
			}
		}
	}
}
