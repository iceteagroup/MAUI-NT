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
		}

		public BindingBase Binding { get; }

		public bool IsCurrent(bool found, object value) => found == _found && (!found || Equals(value, _value));

		public bool IsSourceValue(object value) => _found && Equals(value, _value);
	}
}
