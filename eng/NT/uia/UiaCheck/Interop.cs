// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Runtime.InteropServices;

namespace UiaCheck;

// UI Automation's client interfaces (UIAutomationClient.idl), as far as the check uses them. The methods it doesn't use are
// there by name only: they keep the order.

[StructLayout(LayoutKind.Sequential)]
public record struct Point(int X, int Y);

[StructLayout(LayoutKind.Sequential)]
public record struct Rectangle(int Left, int Top, int Right, int Bottom);

[ComImport, Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IUIAutomation
{
	[return: MarshalAs(UnmanagedType.Bool)]
	bool CompareElements(IUIAutomationElement first, IUIAutomationElement second);
	void CompareRuntimeIds();
	void GetRootElement();
	IUIAutomationElement ElementFromHandle(nint hwnd);
	IUIAutomationElement ElementFromPoint(Point point);
	IUIAutomationElement GetFocusedElement();
	void GetRootElementBuildCache();
	void ElementFromHandleBuildCache();
	void ElementFromPointBuildCache();
	void GetFocusedElementBuildCache();
	void CreateTreeWalker();
	void GetControlViewWalker();
	void GetContentViewWalker();
	IUIAutomationTreeWalker GetRawViewWalker();
	void GetRawViewCondition();
	void GetControlViewCondition();
	void GetContentViewCondition();
	void CreateCacheRequest();
	[return: MarshalAs(UnmanagedType.IUnknown)]
	object CreateTrueCondition();
	void CreateFalseCondition();
	void CreatePropertyCondition();
	void CreatePropertyConditionEx();
	void CreateAndCondition();
	void CreateAndConditionFromArray();
	void CreateAndConditionFromNativeArray();
	void CreateOrCondition();
	void CreateOrConditionFromArray();
	void CreateOrConditionFromNativeArray();
	void CreateNotCondition();
	void AddAutomationEventHandler(int eventId, IUIAutomationElement element, int scope, nint cacheRequest, IUIAutomationEventHandler handler);
	void RemoveAutomationEventHandler();
	void AddPropertyChangedEventHandlerNativeArray();
	void AddPropertyChangedEventHandler(IUIAutomationElement element, int scope, nint cacheRequest, IUIAutomationPropertyChangedEventHandler handler, [MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_I4)] int[] properties);
	void RemovePropertyChangedEventHandler();
	void AddStructureChangedEventHandler(IUIAutomationElement element, int scope, nint cacheRequest, IUIAutomationStructureChangedEventHandler handler);
	void RemoveStructureChangedEventHandler();
	void AddFocusChangedEventHandler(nint cacheRequest, IUIAutomationFocusChangedEventHandler handler);
}

[ComImport, Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IUIAutomationElement
{
	void SetFocus();
	void GetRuntimeId();
	void FindFirst();
	IUIAutomationElementArray? FindAll(int scope, [MarshalAs(UnmanagedType.IUnknown)] object condition);
	void FindFirstBuildCache();
	void FindAllBuildCache();
	void BuildUpdatedCache();
	void GetCurrentPropertyValue();
	[return: MarshalAs(UnmanagedType.Struct)]
	object? GetCurrentPropertyValueEx(int property, [MarshalAs(UnmanagedType.Bool)] bool ignoreDefault);
	void GetCachedPropertyValue();
	void GetCachedPropertyValueEx();
	void GetCurrentPatternAs();
	void GetCachedPatternAs();
	[return: MarshalAs(UnmanagedType.IUnknown)]
	object? GetCurrentPattern(int pattern);
	void GetCachedPattern();
	void GetCachedParent();
	void GetCachedChildren();
	void GetProcessId();
	void GetControlType();
	void GetLocalizedControlType();
	void GetName();
	void GetAcceleratorKey();
	void GetAccessKey();
	void GetHasKeyboardFocus();
	void GetIsKeyboardFocusable();
	void GetIsEnabled();
	void GetAutomationId();
	void GetClassName();
	void GetHelpText();
	void GetCulture();
	void GetIsControlElement();
	void GetIsContentElement();
	void GetIsPassword();
	void GetNativeWindowHandle();
	void GetItemType();
	void GetIsOffscreen();
	void GetOrientation();
	void GetFrameworkId();
	void GetIsRequiredForForm();
	void GetItemStatus();
	Rectangle GetBoundingRectangle();
}

[ComImport, Guid("4042c624-389c-4afc-a630-9df854a541fc"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IUIAutomationTreeWalker
{
	IUIAutomationElement? GetParentElement(IUIAutomationElement element);
	IUIAutomationElement? GetFirstChildElement(IUIAutomationElement element);
	IUIAutomationElement? GetLastChildElement(IUIAutomationElement element);
	IUIAutomationElement? GetNextSiblingElement(IUIAutomationElement element);
	IUIAutomationElement? GetPreviousSiblingElement(IUIAutomationElement element);
}

[ComImport, Guid("a543cc6a-f4ae-494b-8239-c814481187a8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IUIAutomationTextRange
{
	IUIAutomationTextRange Clone();
	void Compare();
	void CompareEndpoints();
	void ExpandToEnclosingUnit(int unit);
	void FindAttribute();
	IUIAutomationTextRange? FindText([MarshalAs(UnmanagedType.BStr)] string text, [MarshalAs(UnmanagedType.Bool)] bool backward, [MarshalAs(UnmanagedType.Bool)] bool ignoreCase);
	void GetAttributeValue();
	[return: MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_R8)]
	double[] GetBoundingRectangles();
	void GetEnclosingElement();
	[return: MarshalAs(UnmanagedType.BStr)]
	string GetText(int maxLength);
	int Move(int unit, int count);
	int MoveEndpointByUnit(int endpoint, int unit, int count);
	void MoveEndpointByRange();
	void Select();
}

[ComImport, Guid("ce4ae76a-e717-4c98-81ea-47371d028eb6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IUIAutomationTextRangeArray
{
	int GetLength();
	IUIAutomationTextRange GetElement(int index);
}

[ComImport, Guid("32eba289-3583-42c9-9c59-3b6d9a1e9b6a"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IUIAutomationTextPattern
{
	void RangeFromPoint();
	void RangeFromChild();
	IUIAutomationTextRangeArray GetSelection();
	void GetVisibleRanges();
	IUIAutomationTextRange GetDocumentRange();
}

[ComImport, Guid("fb377fbe-8ea6-46d5-9c73-6499642d3059"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IUIAutomationInvokePattern
{
	void Invoke();
}

[ComImport, Guid("94cf8058-9b8d-4ab9-8bfd-4cd0a33c8c70"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IUIAutomationTogglePattern
{
	void Toggle();
}

[ComImport, Guid("a94cd8b1-0844-4cd6-9d2d-640537ab39e9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IUIAutomationValuePattern
{
	void SetValue([MarshalAs(UnmanagedType.BStr)] string value);
}

[ComImport, Guid("59213f4f-7346-49e5-b120-80555987a148"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IUIAutomationRangeValuePattern
{
	void SetValue(double value);
	void GetValue();
	void GetIsReadOnly();
	double GetMaximum();
}

[ComImport, Guid("a8efa66a-0fda-421a-9194-38021f3578ea"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IUIAutomationSelectionItemPattern
{
	void Select();
}

[ComImport, Guid("c270f6b5-5c69-4290-9745-7a7f97169468"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IUIAutomationFocusChangedEventHandler
{
	void HandleFocusChangedEvent(IUIAutomationElement sender);
}

[ComImport, Guid("146c3c17-f12e-4e22-8c27-f894b9b79c69"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IUIAutomationEventHandler
{
	void HandleAutomationEvent(IUIAutomationElement sender, int eventId);
}

[ComImport, Guid("40cd37d4-c756-4b0c-8c6f-bddfeeb13b50"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IUIAutomationPropertyChangedEventHandler
{
	void HandlePropertyChangedEvent(IUIAutomationElement sender, int property, [MarshalAs(UnmanagedType.Struct)] object? value);
}

[ComImport, Guid("e81d1b4e-11c5-42f8-9754-e7036c79f054"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IUIAutomationStructureChangedEventHandler
{
	void HandleStructureChangedEvent(IUIAutomationElement sender, int type, nint runtimeId);
}

[ComImport, Guid("14314595-b4bc-4055-95f2-58f2e42c9855"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IUIAutomationElementArray
{
	int GetLength();
	IUIAutomationElement GetElement(int index);
}
