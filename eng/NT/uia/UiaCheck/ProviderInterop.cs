// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Runtime.InteropServices;

namespace UiaCheck;

// UI Automation's provider interfaces (UIAutomationCore.idl), for the check inside the application.

[StructLayout(LayoutKind.Sequential)]
public record struct UiaRect(double Left, double Top, double Width, double Height);

[StructLayout(LayoutKind.Sequential)]
public record struct UiaPoint(double X, double Y);

[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("d6dd68d1-86fd-4332-8666-9abedea2d24c")]
public interface IRawElementProviderSimple
{
	int GetProviderOptions();
	[return: MarshalAs(UnmanagedType.IUnknown)]
	object? GetPatternProvider(int patternId);
	[return: MarshalAs(UnmanagedType.Struct)]
	object? GetPropertyValue(int propertyId);
	[return: MarshalAs(UnmanagedType.IUnknown)]
	object? GetHostRawElementProvider();
}

[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("a0a839a9-8da1-4a82-806a-8e0d44e79f56")]
public interface IRawElementProviderSimple2
{
	int GetProviderOptions();
	[return: MarshalAs(UnmanagedType.IUnknown)]
	object? GetPatternProvider(int patternId);
	[return: MarshalAs(UnmanagedType.Struct)]
	object? GetPropertyValue(int propertyId);
	[return: MarshalAs(UnmanagedType.IUnknown)]
	object? GetHostRawElementProvider();
	void ShowContextMenu();
}

[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("f7063da8-8359-439c-9297-bbc5299a7d87")]
public interface IRawElementProviderFragment
{
	IRawElementProviderFragment? Navigate(int direction);
	[return: MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_I4)]
	int[]? GetRuntimeId();
	UiaRect GetBoundingRectangle();
	nint GetEmbeddedFragmentRoots();
	void SetFocus();
	IRawElementProviderFragmentRoot? GetFragmentRoot();
}

[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("620ce2a5-ab8f-40a9-86cb-de3c75599b58")]
public interface IRawElementProviderFragmentRoot
{
	IRawElementProviderFragment? ElementProviderFromPoint(double x, double y);
	IRawElementProviderFragment? GetFocus();
}

[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("54fcb24b-e18e-47a2-b4d3-eccbe77599a2")]
public interface IInvokeProvider
{
	void Invoke();
}

[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("56d00bd0-c4f4-433c-a836-1a52a57e0892")]
public interface IToggleProvider
{
	void Toggle();
	int GetToggleState();
}

[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("c7935180-6fb3-4201-b174-7df73adbf64a")]
public interface IValueProvider
{
	void SetValue([MarshalAs(UnmanagedType.LPWStr)] string? value);
	[return: MarshalAs(UnmanagedType.BStr)]
	string GetValue();
	[return: MarshalAs(UnmanagedType.Bool)]
	bool GetIsReadOnly();
}

[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("36dc7aef-33e6-4691-afe1-2be7274b3d33")]
public interface IRangeValueProvider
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

[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("d847d3a5-cab0-4a98-8c32-ecb45c59ad24")]
public interface IExpandCollapseProvider
{
	void Expand();
	void Collapse();
	int GetExpandCollapseState();
}

[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("fb8b03af-3bdf-48d4-bd36-1a65793be168")]
public interface ISelectionProvider
{
	[return: MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_UNKNOWN)]
	object[]? GetSelection();
	[return: MarshalAs(UnmanagedType.Bool)]
	bool GetCanSelectMultiple();
	[return: MarshalAs(UnmanagedType.Bool)]
	bool GetIsSelectionRequired();
}

[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("2acad808-b2d4-452d-a407-91ff1ad167b2")]
public interface ISelectionItemProvider
{
	void Select();
	void AddToSelection();
	void RemoveFromSelection();
	[return: MarshalAs(UnmanagedType.Bool)]
	bool GetIsSelected();
	IRawElementProviderSimple? GetSelectionContainer();
}

[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("b17d6187-0907-464b-a168-0ef17a1572b1")]
public interface IGridProvider
{
	IRawElementProviderSimple? GetItem(int row, int column);
	int GetRowCount();
	int GetColumnCount();
}

[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("d02541f1-fb81-4d64-ae32-f520f8a6dbd1")]
public interface IGridItemProvider
{
	int GetRow();
	int GetColumn();
	int GetRowSpan();
	int GetColumnSpan();
	IRawElementProviderSimple? GetContainingGrid();
}

[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("2360c714-4bf1-4b26-ba65-9b21316127eb")]
public interface IScrollItemProvider
{
	void ScrollIntoView();
}

[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("987df77b-db06-4d77-8f8a-86a9c3bb90b9")]
public interface IWindowProvider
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

[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("3589c92c-63f3-4367-99bb-ada653b77cf2")]
public interface ITextProvider
{
	[return: MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_UNKNOWN)]
	object[]? GetSelection();
	[return: MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_UNKNOWN)]
	object[]? GetVisibleRanges();
	ITextRangeProvider? RangeFromChild(nint childElement);
	ITextRangeProvider? RangeFromPoint(UiaPoint point);
	ITextRangeProvider GetDocumentRange();
	int GetSupportedTextSelection();
}

[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("0dc5e6ed-3e16-4bf1-8f9a-a979878bc195")]
public interface ITextProvider2
{
	[return: MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_UNKNOWN)]
	object[]? GetSelection();
	[return: MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_UNKNOWN)]
	object[]? GetVisibleRanges();
	ITextRangeProvider? RangeFromChild(nint childElement);
	ITextRangeProvider? RangeFromPoint(UiaPoint point);
	ITextRangeProvider GetDocumentRange();
	int GetSupportedTextSelection();
	ITextRangeProvider? RangeFromAnnotation(nint annotationElement);
	ITextRangeProvider? GetCaretRange([MarshalAs(UnmanagedType.Bool)] out bool isActive);
}

[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("5347ad7b-c355-46f8-aff5-909033582f63")]
public interface ITextRangeProvider
{
	ITextRangeProvider Clone();
	[return: MarshalAs(UnmanagedType.Bool)]
	bool Compare(ITextRangeProvider? range);
	int CompareEndpoints(int endpoint, ITextRangeProvider? targetRange, int targetEndpoint);
	void ExpandToEnclosingUnit(int unit);
	ITextRangeProvider? FindAttribute(int attributeId, [MarshalAs(UnmanagedType.Struct)] object? value, [MarshalAs(UnmanagedType.Bool)] bool backward);
	ITextRangeProvider? FindText([MarshalAs(UnmanagedType.BStr)] string? text, [MarshalAs(UnmanagedType.Bool)] bool backward, [MarshalAs(UnmanagedType.Bool)] bool ignoreCase);
	[return: MarshalAs(UnmanagedType.Struct)]
	object? GetAttributeValue(int attributeId);
	[return: MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_R8)]
	double[]? GetBoundingRectangles();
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
	[return: MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_UNKNOWN)]
	object[]? GetChildren();
}
