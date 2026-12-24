using System;
using System.Collections.Generic;
using System.Reflection;

namespace Microsoft.Maui.Controls.Xaml
{
	class HydrationContext
	{
		public HydrationContext()
		{
			Values = new Dictionary<INode, object>();
			Types = new Dictionary<ElementNode, Type>();
		}

		public Dictionary<INode, object> Values { get; }
		public Dictionary<ElementNode, Type> Types { get; }
		public HydrationContext ParentContext { get; set; }
		public Action<Exception> ExceptionHandler { get; set; }
		public object RootElement { get; set; }
		public Assembly RootAssembly { get; internal set; }

		/// <summary>
		/// MAUI NT, visual inheritance: the class that the XAML belongs to, when it is the type of the root element or a
		/// base class of it. Event handlers are looked up from here.
		/// </summary>
		public Type RootClass { get; set; }

		/// <summary>MAUI NT, visual inheritance: the elements of the base classes that the XAML changes, by name.</summary>
		public Dictionary<string, object> InheritedElements { get; } = [];
	}
}