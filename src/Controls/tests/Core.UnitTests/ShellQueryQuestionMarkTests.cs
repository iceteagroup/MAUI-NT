using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	// Only the first question mark of a URI starts the query (dotnet/maui#42795)
	public class ShellQueryQuestionMarkTests : ShellTestBase
	{
		public class DetailsPage : ContentPage, IQueryAttributable
		{
			public string Value { get; private set; }

			public void ApplyQueryAttributes(IDictionary<string, object> query)
			{
				if (query.TryGetValue("value", out var value))
					Value = (string)value;
			}
		}

		[Theory]
		[InlineData("first?second")]
		[InlineData("https://example.com/products?sort=price")]
		[InlineData("a?b?c")]
		[InlineData("plain")]
		public async Task APageGetsTheWholeValue(string value)
		{
			Routing.RegisterRoute("details", typeof(DetailsPage));
			var shell = new Shell();
			shell.Items.Add(CreateShellItem(shellSectionRoute: "main", shellContentRoute: "start"));

			await shell.GoToAsync($"details?value={value}");

			var stack = shell.Navigation.NavigationStack;
			Assert.Equal(value, Assert.IsType<DetailsPage>(stack[stack.Count - 1]).Value);
		}

		[Theory]
		[InlineData("app://shell/IMPL_shell/path?value=first?second", UriKind.Absolute)]
		[InlineData("//path?value=first?second", UriKind.Relative)]
		[InlineData("path?value=first?second", UriKind.Relative)]
		public void TheStandardFormatKeepsTheWholeQuery(string uri, UriKind kind)
		{
			var result = ShellUriHandler.ConvertToStandardFormat("app", "shell", "IMPL_shell", new Uri(uri, kind));

			Assert.Equal("?value=first?second", result.Query);
			Assert.Equal("/IMPL_shell/path", result.AbsolutePath);
		}
	}
}
