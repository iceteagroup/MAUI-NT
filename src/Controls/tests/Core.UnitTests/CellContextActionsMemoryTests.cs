using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	// A ContextActions collection that outlives its cell (dotnet/maui#42566)
	public class CellContextActionsMemoryTests : BaseTestFixture
	{
		[MethodImpl(MethodImplOptions.NoInlining)]
		static (WeakReference Cell, IList<MenuItem> Actions) CreateCell()
		{
			var cell = new TextCell();
			return (new WeakReference(cell), cell.ContextActions);
		}

		[Fact, Category(TestCategory.Memory)]
		public async Task TheCollectionDoesNotKeepItsCell()
		{
			var (cell, actions) = CreateCell();

			Assert.False(await cell.WaitForCollect(), "The collection keeps the cell");

			actions.Add(new MenuItem());
			Assert.Single(actions);
		}

		[Fact]
		public async Task TheCellFollowsTheCollectionAfterACollection()
		{
			var cell = new TextCell { BindingContext = "context" };
			var actions = cell.ContextActions;
			var changed = new List<string>();
			cell.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

			await TestHelpers.Collect();
			var item = new MenuItem();
			actions.Add(item);

			Assert.Same(cell, item.Parent);
			Assert.Equal("context", item.BindingContext);
			Assert.True(cell.HasContextActions);
			Assert.Contains(nameof(Cell.HasContextActions), changed);

			actions.Remove(item);
			Assert.Null(item.Parent);
			Assert.False(cell.HasContextActions);
		}
	}
}
