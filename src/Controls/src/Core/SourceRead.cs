#nullable disable
namespace Microsoft.Maui.Controls
{
	/// <summary>
	/// What a TwoWay binding read from its source to set its target. The target can end up with something else (a converter,
	/// StringFormat, TargetNullValue, a coerced value), which goes back to the source, but only when it differs from what the
	/// source has, and only while the source still has the value that was read: another source, or a newer value, may have
	/// taken its place while the target was being set (dotnet/maui#42156, dotnet/maui#42275).
	/// </summary>
	internal sealed class SourceRead
	{
		readonly bool _found;
		readonly object _value;

		public SourceRead(BindingBase binding, bool found, object value)
		{
			Binding = binding;
			_found = found;
			_value = value;
			IsSubstitute = !found;
		}

		public BindingBase Binding { get; }

		/// <summary>
		/// Whether the target was set to FallbackValue, TargetNullValue or its default value, because the source has none.
		/// </summary>
		public bool IsSubstitute { get; set; }

		/// <summary>
		/// Whether the target coerced the value to another one that is final. It then goes back even when the target already
		/// had it and nothing changes (dotnet/maui#42276).
		/// </summary>
		public bool IsCoerced { get; set; }

		public bool IsCurrent(bool found, object value) => found == _found && (!found || Equals(value, _value));

		public bool IsSourceValue(object value) => _found && Equals(value, _value);
	}
}
