using System;
using System.Numerics;
using Microsoft.Maui.Graphics;
using System.Threading.Tasks;
using Microsoft.Maui.Media;
using System.IO;
using System.Collections.Generic;

using IPlatformViewHandler = Microsoft.Maui.IViewHandler;
using PlatformView = System.Object;
using ParentView = System.Object;

namespace Microsoft.Maui.Platform
{
	/// <summary>
	/// Extension methods for <see cref="IView"/>s, providing animatable scaling, rotation, and layout functions.
	/// </summary>
	public static partial class ViewExtensions
	{
		internal static Vector3 ExtractPosition(this Matrix4x4 matrix) => matrix.Translation;

		internal static Vector3 ExtractScale(this Matrix4x4 matrix) => new Vector3(matrix.M11, matrix.M22, matrix.M33);

		internal static double ExtractAngleInRadians(this Matrix4x4 matrix) => Math.Atan2(matrix.M21, matrix.M11);

		internal static double ExtractAngleInDegrees(this Matrix4x4 matrix) => ExtractAngleInRadians(matrix) * 180 / Math.PI;


		/// <summary>
		/// Gets the platform-specific view handler for the specified view.
		/// </summary>
		/// <param name="view">The view to get the handler for.</param>
		/// <param name="context">The Maui context used to create the handler.</param>
		/// <returns>The platform-specific view handler.</returns>
		public static IPlatformViewHandler ToHandler(this IView view, IMauiContext context) =>
			(IPlatformViewHandler)ElementExtensions.ToHandler(view, context);

		internal static T? GetParentOfType<T>(this ParentView? view)
			where T : class
		{
			if (view is T t)
				return t;

			while (view != null)
			{
				T? parent = view?.GetParent() as T;
				if (parent != null)
					return parent;

				view = view?.GetParent() as ParentView;
			}

			return default;
		}

		// Only Windows and Android have different types for the Parent type
		internal
		static ParentView? FindParent(this ParentView? view, Func<ParentView?, bool> searchExpression)
		{
			while (view != null)
			{
				var parent = view?.GetParent() as ParentView;
				if (searchExpression(parent))
					return parent;

				view = view?.GetParent() as ParentView;
			}

			return default;
		}


		internal static bool IsThisMyPlatformView(this IElement? element, PlatformView platformView)
		{
			if (element is not null &&
				element.Handler is IPlatformViewHandler pvh)
			{
				return pvh.PlatformView == platformView || pvh.ContainerView == platformView;
			}

			return false;
		}

		internal static IDisposable OnUnloaded(this IElement element, Action action)
		{
			throw new NotImplementedException();
		}

		internal static IDisposable OnLoaded(this IElement element, Action action)
		{
			throw new NotImplementedException();
		}

		internal static bool IsLoadedOnPlatform(this IElement element)
		{
			if (element.Handler is not IPlatformViewHandler pvh)
				return false;

			return true;

		}


	}
}
