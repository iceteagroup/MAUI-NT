using System;
using System.Collections.Generic;
using System.Globalization;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	// dotnet/maui#42265: a binding writes and reads text in the same culture
	public class BindingTextCultureTests : BaseTestFixture
	{
		internal class ViewModel
		{
			public decimal Price { get; set; } = 2.75m;
			public decimal? Discount { get; set; } = 1.5m;
			public DateTime Due { get; set; } = new DateTime(2026, 3, 5);
		}

		static readonly (string Culture, string UICulture)[] Cultures =
		{
			("de-DE", "en-US"),
			("en-GB", "en-US"),
			("en-US", "de-DE"),
			("fr-FR", "en-US"),
			("de-DE", "de-DE"),
		};

		public static IEnumerable<object[]> Cases()
		{
			foreach (var (culture, uiCulture) in Cultures)
			{
				yield return new object[] { culture, uiCulture, false };
				yield return new object[] { culture, uiCulture, true };
			}
		}

		static (Entry Price, Entry Discount, Entry Due) Bind(ViewModel viewModel, bool compiled)
		{
			var (price, discount, due) = (new Entry(), new Entry(), new Entry());
			if (compiled)
			{
				price.SetBinding(Entry.TextProperty, static (ViewModel vm) => vm.Price);
				discount.SetBinding(Entry.TextProperty, static (ViewModel vm) => vm.Discount);
				due.SetBinding(Entry.TextProperty, static (ViewModel vm) => vm.Due);
			}
			else
			{
				price.SetBinding(Entry.TextProperty, nameof(ViewModel.Price));
				discount.SetBinding(Entry.TextProperty, nameof(ViewModel.Discount));
				due.SetBinding(Entry.TextProperty, nameof(ViewModel.Due));
			}

			price.BindingContext = discount.BindingContext = due.BindingContext = viewModel;
			return (price, discount, due);
		}

		static void SetCultures(string culture, string uiCulture)
		{
			// The test fixture restores them
			System.Threading.Thread.CurrentThread.CurrentCulture = new CultureInfo(culture);
			System.Threading.Thread.CurrentThread.CurrentUICulture = new CultureInfo(uiCulture);
		}

		[Theory]
		[MemberData(nameof(Cases))]
		public void TheTextHasTheFormatOfTheRegion(string culture, string uiCulture, bool compiled)
		{
			SetCultures(culture, uiCulture);
			var viewModel = new ViewModel();

			var (price, discount, due) = Bind(viewModel, compiled);

			Assert.Equal(viewModel.Price.ToString(new CultureInfo(culture)), price.Text);
			Assert.Equal(viewModel.Discount.Value.ToString(new CultureInfo(culture)), discount.Text);
			Assert.Equal(viewModel.Due.ToString(new CultureInfo(culture)), due.Text);
		}

		[Theory]
		[MemberData(nameof(Cases))]
		public void AnEditThatIsUndoneKeepsTheValue(string culture, string uiCulture, bool compiled)
		{
			SetCultures(culture, uiCulture);
			var viewModel = new ViewModel();
			var (price, discount, due) = Bind(viewModel, compiled);

			foreach (var entry in new[] { price, discount, due })
			{
				var text = entry.Text;
				entry.Text = "";
				entry.Text = text;
			}

			Assert.Equal(2.75m, viewModel.Price);
			Assert.Equal(1.5m, viewModel.Discount);
			Assert.Equal(new DateTime(2026, 3, 5), viewModel.Due);
		}
	}
}
