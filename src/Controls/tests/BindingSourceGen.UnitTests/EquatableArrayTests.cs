using Microsoft.Maui.Controls.BindingSourceGen;
using Xunit;

namespace BindingSourceGen.UnitTests;

// dotnet/maui#42802
public class EquatableArrayTests
{
	[Fact]
	public void BoxedArraysAreComparedByTheirItems()
	{
		object one = new EquatableArray<int>([1, 2]);

		// Without the fix this ends the test process with a stack overflow
		Assert.True(one.Equals(new EquatableArray<int>([1, 2])));
		Assert.False(one.Equals(new EquatableArray<int>([1, 3])));
		Assert.False(one.Equals(new EquatableArray<string>(["1", "2"])));
		Assert.False(one.Equals(null));
	}
}
