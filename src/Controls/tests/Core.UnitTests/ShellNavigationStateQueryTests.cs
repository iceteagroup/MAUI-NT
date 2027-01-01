using System;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	// Trimming the generated routes keeps the query and the fragment (dotnet/maui#42800)
	public class ShellNavigationStateQueryTests : ShellTestBase
	{
		[Theory]
		[InlineData("//test/IMPL_TEST/D_FAULT_TEST?x=1", "//test?x=1")]
		[InlineData("//test/IMPL_TEST/D_FAULT_TEST/?x=1", "//test?x=1")]
		[InlineData("//test/IMPL_TEST/D_FAULT_TEST#part", "//test#part")]
		[InlineData("//test/IMPL_TEST/D_FAULT_TEST?x=1#part", "//test?x=1#part")]
		[InlineData("//test/IMPL_TEST/D_FAULT_TEST?url=a/IMPL_b/c/", "//test?url=a/IMPL_b/c/")]
		[InlineData("//test/IMPL_TEST/D_FAULT_TEST/page?x=1", "//test/page?x=1")]
		[InlineData("//test?x=1", "//test?x=1")]
		[InlineData("//test/IMPL_TEST/D_FAULT_TEST", "//test")]
		[InlineData("page?x=1", "page?x=1")]
		public void LocationKeepsTheQuery(string uri, string location)
		{
			Assert.Equal(location, new ShellNavigationState(uri).Location.OriginalString);
			Assert.Equal(location, new ShellNavigationState(new Uri(uri, UriKind.Relative)).Location.OriginalString);
		}
	}
}
