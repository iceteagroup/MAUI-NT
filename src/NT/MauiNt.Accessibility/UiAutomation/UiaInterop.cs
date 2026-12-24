// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

// VARIANTs are passed as they are.
[assembly: DisableRuntimeMarshalling]

namespace MauiNt.Accessibility.UiAutomation;

// UI Automation's provider interfaces (UIAutomationCore.idl), in vtable order. SAFEARRAYs and untyped COM pointers are nint;
// the caller owns the ones that are returned.

[GeneratedComInterface]
[Guid("d6dd68d1-86fd-4332-8666-9abedea2d24c")]
internal partial interface IRawElementProviderSimple
{
	int GetProviderOptions();
	nint GetPatternProvider(int patternId);
	ComVariant GetPropertyValue(int propertyId);
	nint GetHostRawElementProvider();
}

[GeneratedComInterface]
[Guid("a0a839a9-8da1-4a82-806a-8e0d44e79f56")]
internal partial interface IRawElementProviderSimple2 : IRawElementProviderSimple
{
	void ShowContextMenu();
}

[GeneratedComInterface]
[Guid("f7063da8-8359-439c-9297-bbc5299a7d87")]
internal partial interface IRawElementProviderFragment
{
	IRawElementProviderFragment? Navigate(int direction);
	nint GetRuntimeId();
	UiaRect GetBoundingRectangle();
	nint GetEmbeddedFragmentRoots();
	void SetFocus();
	IRawElementProviderFragmentRoot? GetFragmentRoot();
}

[GeneratedComInterface]
[Guid("620ce2a5-ab8f-40a9-86cb-de3c75599b58")]
internal partial interface IRawElementProviderFragmentRoot
{
	IRawElementProviderFragment? ElementProviderFromPoint(double x, double y);
	IRawElementProviderFragment? GetFocus();
}

[GeneratedComInterface]
[Guid("54fcb24b-e18e-47a2-b4d3-eccbe77599a2")]
internal partial interface IInvokeProvider
{
	void Invoke();
}

[GeneratedComInterface]
[Guid("56d00bd0-c4f4-433c-a836-1a52a57e0892")]
internal partial interface IToggleProvider
{
	void Toggle();
	int GetToggleState();
}

[GeneratedComInterface]
[Guid("c7935180-6fb3-4201-b174-7df73adbf64a")]
internal partial interface IValueProvider
{
	void SetValue([MarshalAs(UnmanagedType.LPWStr)] string? value);
	[return: MarshalAs(UnmanagedType.BStr)]
	string GetValue();
	[return: MarshalAs(UnmanagedType.Bool)]
	bool GetIsReadOnly();
}

[GeneratedComInterface]
[Guid("36dc7aef-33e6-4691-afe1-2be7274b3d33")]
internal partial interface IRangeValueProvider
{
	void SetValue(double value);
	double GetValue();
	[return: MarshalAs(UnmanagedType.Bool)]
	bool GetIsReadOnly();
	double GetMaximum();
	double GetMinimum();
	double GetLargeChange();
	double GetSmallChange();
}

[GeneratedComInterface]
[Guid("d847d3a5-cab0-4a98-8c32-ecb45c59ad24")]
internal partial interface IExpandCollapseProvider
{
	void Expand();
	void Collapse();
	int GetExpandCollapseState();
}

[GeneratedComInterface]
[Guid("fb8b03af-3bdf-48d4-bd36-1a65793be168")]
internal partial interface ISelectionProvider
{
	nint GetSelection();
	[return: MarshalAs(UnmanagedType.Bool)]
	bool GetCanSelectMultiple();
	[return: MarshalAs(UnmanagedType.Bool)]
	bool GetIsSelectionRequired();
}

[GeneratedComInterface]
[Guid("2acad808-b2d4-452d-a407-91ff1ad167b2")]
internal partial interface ISelectionItemProvider
{
	void Select();
	void AddToSelection();
	void RemoveFromSelection();
	[return: MarshalAs(UnmanagedType.Bool)]
	bool GetIsSelected();
	IRawElementProviderSimple? GetSelectionContainer();
}

[GeneratedComInterface]
[Guid("b17d6187-0907-464b-a168-0ef17a1572b1")]
internal partial interface IGridProvider
{
	IRawElementProviderSimple? GetItem(int row, int column);
	int GetRowCount();
	int GetColumnCount();
}

[GeneratedComInterface]
[Guid("d02541f1-fb81-4d64-ae32-f520f8a6dbd1")]
internal partial interface IGridItemProvider
{
	int GetRow();
	int GetColumn();
	int GetRowSpan();
	int GetColumnSpan();
	IRawElementProviderSimple? GetContainingGrid();
}

[GeneratedComInterface]
[Guid("2360c714-4bf1-4b26-ba65-9b21316127eb")]
internal partial interface IScrollItemProvider
{
	void ScrollIntoView();
}

[GeneratedComInterface]
[Guid("987df77b-db06-4d77-8f8a-86a9c3bb90b9")]
internal partial interface IWindowProvider
{
	void SetVisualState(int state);
	void Close();
	[return: MarshalAs(UnmanagedType.Bool)]
	bool WaitForInputIdle(int milliseconds);
	[return: MarshalAs(UnmanagedType.Bool)]
	bool GetCanMaximize();
	[return: MarshalAs(UnmanagedType.Bool)]
	bool GetCanMinimize();
	[return: MarshalAs(UnmanagedType.Bool)]
	bool GetIsModal();
	int GetWindowVisualState();
	int GetWindowInteractionState();
	[return: MarshalAs(UnmanagedType.Bool)]
	bool GetIsTopmost();
}

[GeneratedComInterface]
[Guid("3589c92c-63f3-4367-99bb-ada653b77cf2")]
internal partial interface ITextProvider
{
	nint GetSelection();
	nint GetVisibleRanges();
	ITextRangeProvider? RangeFromChild(nint childElement);
	ITextRangeProvider? RangeFromPoint(UiaPoint point);
	ITextRangeProvider GetDocumentRange();
	int GetSupportedTextSelection();
}

[GeneratedComInterface]
[Guid("0dc5e6ed-3e16-4bf1-8f9a-a979878bc195")]
internal partial interface ITextProvider2 : ITextProvider
{
	ITextRangeProvider? RangeFromAnnotation(nint annotationElement);
	ITextRangeProvider? GetCaretRange([MarshalAs(UnmanagedType.Bool)] out bool isActive);
}

[GeneratedComInterface]
[Guid("5347ad7b-c355-46f8-aff5-909033582f63")]
internal partial interface ITextRangeProvider
{
	ITextRangeProvider Clone();
	[return: MarshalAs(UnmanagedType.Bool)]
	bool Compare(ITextRangeProvider? range);
	int CompareEndpoints(int endpoint, ITextRangeProvider? targetRange, int targetEndpoint);
	void ExpandToEnclosingUnit(int unit);
	ITextRangeProvider? FindAttribute(int attributeId, ComVariant value, [MarshalAs(UnmanagedType.Bool)] bool backward);
	ITextRangeProvider? FindText([MarshalAs(UnmanagedType.BStr)] string? text, [MarshalAs(UnmanagedType.Bool)] bool backward, [MarshalAs(UnmanagedType.Bool)] bool ignoreCase);
	ComVariant GetAttributeValue(int attributeId);
	nint GetBoundingRectangles();
	IRawElementProviderSimple GetEnclosingElement();
	[return: MarshalAs(UnmanagedType.BStr)]
	string GetText(int maxLength);
	int Move(int unit, int count);
	int MoveEndpointByUnit(int endpoint, int unit, int count);
	void MoveEndpointByRange(int endpoint, ITextRangeProvider? targetRange, int targetEndpoint);
	void Select();
	void AddToSelection();
	void RemoveFromSelection();
	void ScrollIntoView([MarshalAs(UnmanagedType.Bool)] bool alignToTop);
	nint GetChildren();
}

/// <summary>A rectangle of the screen (device pixels).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct UiaRect
{
	public double Left;
	public double Top;
	public double Width;
	public double Height;
}

[StructLayout(LayoutKind.Sequential)]
internal struct UiaPoint
{
	public double X;
	public double Y;
}

internal static class UiaPattern
{
	public const int Invoke = 10000;
	public const int Selection = 10001;
	public const int Value = 10002;
	public const int RangeValue = 10003;
	public const int ExpandCollapse = 10005;
	public const int Grid = 10006;
	public const int GridItem = 10007;
	public const int Window = 10009;
	public const int SelectionItem = 10010;
	public const int Text = 10014;
	public const int Toggle = 10015;
	public const int ScrollItem = 10017;
	public const int Text2 = 10024;
}

internal static class UiaEvent
{
	public const int MenuOpened = 20003;
	public const int FocusChanged = 20005;
	public const int MenuClosed = 20007;
	public const int ElementAddedToSelection = 20010;
	public const int ElementRemovedFromSelection = 20011;
	public const int ElementSelected = 20012;
	public const int TextSelectionChanged = 20014;
	public const int TextChanged = 20015;
	public const int WindowOpened = 20016;
	public const int WindowClosed = 20017;
	public const int LiveRegionChanged = 20024;
}

internal static class UiaProperty
{
	public const int ControlType = 30003;
	public const int Name = 30005;
	public const int HasKeyboardFocus = 30008;
	public const int IsKeyboardFocusable = 30009;
	public const int IsEnabled = 30010;
	public const int AutomationId = 30011;
	public const int HelpText = 30013;
	public const int Culture = 30015;
	public const int IsControlElement = 30016;
	public const int IsContentElement = 30017;
	public const int LabeledBy = 30018;
	public const int IsPassword = 30019;
	public const int IsOffscreen = 30022;
	public const int FrameworkId = 30024;
	public const int IsRequiredForForm = 30025;
	public const int ValueValue = 30045;
	public const int ValueIsReadOnly = 30046;
	public const int RangeValueValue = 30047;
	public const int ExpandCollapseState = 30070;
	public const int SelectionItemIsSelected = 30079;
	public const int ToggleState = 30086;
	public const int IsDataValidForForm = 30103;
	public const int LiveSetting = 30135;
	public const int PositionInSet = 30152;
	public const int SizeOfSet = 30153;
	public const int LandmarkType = 30157;
	public const int LocalizedLandmarkType = 30158;
	public const int HeadingLevel = 30173;
	public const int IsDialog = 30174;
}

internal static class UiaControlType
{
	public const int Button = 50000;
	public const int CheckBox = 50002;
	public const int ComboBox = 50003;
	public const int Edit = 50004;
	public const int Hyperlink = 50005;
	public const int Image = 50006;
	public const int ListItem = 50007;
	public const int List = 50008;
	public const int Menu = 50009;
	public const int MenuBar = 50010;
	public const int MenuItem = 50011;
	public const int ProgressBar = 50012;
	public const int RadioButton = 50013;
	public const int Slider = 50015;
	public const int Spinner = 50016;
	public const int Tab = 50018;
	public const int TabItem = 50019;
	public const int Text = 50020;
	public const int ToolBar = 50021;
	public const int Custom = 50025;
	public const int Group = 50026;
	public const int DataGrid = 50028;
	public const int DataItem = 50029;
	public const int Window = 50032;
	public const int Pane = 50033;
}

/// <summary>UIAutomationCore.dll and SAFEARRAYs.</summary>
internal static unsafe partial class UiaNative
{
	/// <summary>ProviderOptions_ServerSideProvider: called on UI Automation's own threads, which the snapshots allow. With
	/// ProviderOptions_ClientSideProvider (1) Windows reads the providers too, but drops their events without an error.</summary>
	public const int ServerSideProvider = 2;

	/// <summary>The first number of a runtime id that UI Automation completes with the window's.</summary>
	public const int AppendRuntimeId = 3;

	public const int ChildrenInvalidated = 2;

	public const int ElementNotEnabled = unchecked((int)0x80040200);
	public const int ElementNotAvailable = unchecked((int)0x80040201);

	[LibraryImport("UIAutomationCore.dll")]
	public static partial nint UiaReturnRawElementProvider(nint hwnd, nint wParam, nint lParam, IRawElementProviderSimple? provider);

	[LibraryImport("UIAutomationCore.dll")]
	public static partial int UiaHostProviderFromHwnd(nint hwnd, out nint provider);

	[LibraryImport("UIAutomationCore.dll")]
	public static partial int UiaDisconnectProvider(IRawElementProviderSimple provider);

	[LibraryImport("UIAutomationCore.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static partial bool UiaClientsAreListening();

	[LibraryImport("UIAutomationCore.dll")]
	public static partial int UiaGetReservedNotSupportedValue(out nint value);

	[LibraryImport("UIAutomationCore.dll")]
	public static partial int UiaRaiseAutomationEvent(IRawElementProviderSimple provider, int eventId);

	[LibraryImport("UIAutomationCore.dll")]
	public static partial int UiaRaiseAutomationPropertyChangedEvent(IRawElementProviderSimple provider, int propertyId, ComVariant before, ComVariant after);

	[LibraryImport("UIAutomationCore.dll")]
	public static partial int UiaRaiseStructureChangedEvent(IRawElementProviderSimple provider, int type, int* runtimeId, int length);

	/// <summary>Since Windows 10, version 1709.</summary>
	[LibraryImport("UIAutomationCore.dll")]
	public static partial int UiaRaiseNotificationEvent(IRawElementProviderSimple provider, int kind, int processing,
		[MarshalAs(UnmanagedType.BStr)] string text, [MarshalAs(UnmanagedType.BStr)] string activityId);

	[LibraryImport("oleaut32.dll")]
	private static partial nint SafeArrayCreateVector(ushort type, int lowerBound, uint count);

	[LibraryImport("oleaut32.dll")]
	private static partial int SafeArrayAccessData(nint array, out nint data);

	[LibraryImport("oleaut32.dll")]
	private static partial int SafeArrayUnaccessData(nint array);

	public static nint ArrayOf(ReadOnlySpan<int> values) => ArrayOf(VarEnum.VT_I4, values);

	public static nint ArrayOf(ReadOnlySpan<double> values) => ArrayOf(VarEnum.VT_R8, values);

	/// <summary>An array of COM objects (their IUnknown).</summary>
	public static nint ArrayOf(IEnumerable<object> objects) => ArrayOf<nint>(VarEnum.VT_UNKNOWN, objects.Select(UnknownOf).ToArray());

	static nint ArrayOf<T>(VarEnum type, ReadOnlySpan<T> values) where T : unmanaged
	{
		var array = SafeArrayCreateVector((ushort)type, 0, (uint)values.Length);
		if (array == 0)
			throw new OutOfMemoryException();
		if (values.Length > 0)
		{
			Marshal.ThrowExceptionForHR(SafeArrayAccessData(array, out var data));
			values.CopyTo(new Span<T>((void*)data, values.Length));
			Marshal.ThrowExceptionForHR(SafeArrayUnaccessData(array));
		}
		return array;
	}

	/// <summary>The IUnknown of an object of ours, with a reference for the caller.</summary>
	public static nint UnknownOf(object value) => (nint)ComInterfaceMarshaller<object>.ConvertToUnmanaged(value);

	/// <summary>A value as a VARIANT; null is VT_EMPTY, which means that the provider doesn't have the property.</summary>
	public static ComVariant VariantOf(object? value) => value switch
	{
		null => default,
		string text => ComVariant.Create(text),
		bool flag => ComVariant.Create(flag),
		int number => ComVariant.Create(number),
		double number => ComVariant.Create(number),
		_ => ComVariant.CreateRaw(VarEnum.VT_UNKNOWN, UnknownOf(value)),
	};
}
