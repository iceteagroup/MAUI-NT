using PlatformView = System.Object;

namespace Microsoft.Maui.Handlers
{
	/// <summary>
	/// Represents the view handler for the abstract <see cref="IDatePicker"/> view and its platform-specific implementation.
	/// </summary>
	/// <seealso href="https://learn.microsoft.com/dotnet/maui/user-interface/handlers/">Conceptual documentation on handlers</seealso>
	public partial class DatePickerHandler : IDatePickerHandler
	{
		public static IPropertyMapper<IDatePicker, IDatePickerHandler> Mapper = new PropertyMapper<IDatePicker, IDatePickerHandler>(ViewHandler.ViewMapper)
		{
			[nameof(IDatePicker.CharacterSpacing)] = MapCharacterSpacing,
			[nameof(IDatePicker.Date)] = MapDate,
			[nameof(IDatePicker.Font)] = MapFont,
			[nameof(IDatePicker.Format)] = MapFormat,
			[nameof(IDatePicker.MaximumDate)] = MapMaximumDate,
			[nameof(IDatePicker.MinimumDate)] = MapMinimumDate,
			[nameof(IDatePicker.TextColor)] = MapTextColor,
			[nameof(IDatePicker.IsOpen)] = MapIsOpen,
		};

		public static CommandMapper<IPicker, IDatePickerHandler> CommandMapper = new(ViewCommandMapper)
		{
		};

		public DatePickerHandler() : base(Mapper, CommandMapper)
		{
		}

		public DatePickerHandler(IPropertyMapper? mapper)
			: base(mapper ?? Mapper, CommandMapper)
		{
		}

		public DatePickerHandler(IPropertyMapper? mapper, CommandMapper? commandMapper)
			: base(mapper ?? Mapper, commandMapper ?? CommandMapper)
		{
		}

		IDatePicker IDatePickerHandler.VirtualView => VirtualView;

		PlatformView IDatePickerHandler.PlatformView => PlatformView;



		/// <summary>
		/// Maps the abstract <see cref="IDatePicker.Format"/> property to the platform-specific implementations.
		/// </summary>
		/// <param name="handler">The associated handler.</param>
		/// <param name="datePicker">The associated <see cref="IDatePicker"/> instance.</param>
		public static partial void MapFormat(IDatePickerHandler handler, IDatePicker datePicker);

		/// <summary>
		/// Maps the abstract <see cref="IDatePicker.Date"/> property to the platform-specific implementations.
		/// </summary>
		/// <param name="handler">The associated handler.</param>
		/// <param name="datePicker">The associated <see cref="IDatePicker"/> instance.</param>
		public static partial void MapDate(IDatePickerHandler handler, IDatePicker datePicker);

		/// <summary>
		/// Maps the abstract <see cref="IDatePicker.MinimumDate"/> property to the platform-specific implementations.
		/// </summary>
		/// <param name="handler">The associated handler.</param>
		/// <param name="datePicker">The associated <see cref="IDatePicker"/> instance.</param>
		public static partial void MapMinimumDate(IDatePickerHandler handler, IDatePicker datePicker);

		/// <summary>
		/// Maps the abstract <see cref="IDatePicker.MaximumDate"/> property to the platform-specific implementations.
		/// </summary>
		/// <param name="handler">The associated handler.</param>
		/// <param name="datePicker">The associated <see cref="IDatePicker"/> instance.</param>
		public static partial void MapMaximumDate(IDatePickerHandler handler, IDatePicker datePicker);

		/// <summary>
		/// Maps the abstract <see cref="ITextStyle.CharacterSpacing"/> property to the platform-specific implementations.
		/// </summary>
		/// <param name="handler">The associated handler.</param>
		/// <param name="datePicker">The associated <see cref="IDatePicker"/> instance.</param>
		public static partial void MapCharacterSpacing(IDatePickerHandler handler, IDatePicker datePicker);

		/// <summary>
		/// Maps the abstract <see cref="ITextStyle.Font"/> property to the platform-specific implementations.
		/// </summary>
		/// <param name="handler">The associated handler.</param>
		/// <param name="datePicker">The associated <see cref="IDatePicker"/> instance.</param>
		public static partial void MapFont(IDatePickerHandler handler, IDatePicker datePicker);

		/// <summary>
		/// Maps the abstract <see cref="ITextStyle.TextColor"/> property to the platform-specific implementations.
		/// </summary>
		/// <param name="handler">The associated handler.</param>
		/// <param name="datePicker">The associated <see cref="IDatePicker"/> instance.</param>
		public static partial void MapTextColor(IDatePickerHandler handler, IDatePicker datePicker);

		/// <summary>
		/// Maps the abstract <see cref="IDatePicker.IsOpen"/> property to the platform-specific implementations.
		/// </summary>
		/// <param name="handler">The associated handler that controls platform behavior.</param>
		/// <param name="datePicker">The <see cref="IDatePicker"/> instance that determines whether the date picker dropdown is open.</param>
		/// <remarks>
		/// This method is responsible for ensuring that opening and closing the date picker is correctly handled across different platforms.
		/// </remarks>
		internal static partial void MapIsOpen(IDatePickerHandler handler, IDatePicker datePicker);
	}
}