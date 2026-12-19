// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Text;
using System.Windows.Input;
using Microsoft.Maui.Controls;

namespace MauiNt.Markup;

// Typed bindings: the path written as a lambda, checked by the compiler and renamed with its property, instead of a
// string. .Bind((Customer c) => c.Name) is .Bind("Name"); .Bind((Order o) => o.Customer.City) is .Bind("Customer.City").
// The lambda is never called: the C# compiler passes its text ([CallerArgumentExpression]) and the path is read from
// it, so there is no expression tree, no reflection and nothing for the trimmer or Native AOT to keep. WinForms-NT and
// WPF NT have the same methods.

public static partial class MarkupExtensions
{
	/// <summary>
	/// Binds the default property of the element (see <see cref="DefaultBindingProperty(Type)"/>) to the property the
	/// lambda reads: <c>.Bind((Customer c) => c.Name)</c>, <c>.Bind((Order o) => o.Customer.City)</c>. The lambda must be
	/// written in the call; it is never invoked.
	/// </summary>
	public static T Bind<T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TSource>(this T element, Func<TSource, object?> path, Func<object?, object?>? convert = null,
		Func<object?, object?>? convertBack = null, object? source = null, string? format = null,
		BindingMode mode = BindingMode.Default, IValueConverter? converter = null, object? converterParameter = null,
		[CallerArgumentExpression(nameof(path))] string pathExpression = "") where T : BindableObject
	{
		ArgumentNullException.ThrowIfNull(path);
		return element.Bind(BindingPath.FromLambda(pathExpression, nameof(path)), convert, convertBack, source, format, mode, converter, converterParameter);
	}

	/// <summary>
	/// Binds <paramref name="property"/> of the element to the property the lambda reads:
	/// <c>.Bind(Label.TextColorProperty, (Customer c) => c.StatusColor)</c>.
	/// </summary>
	public static T Bind<T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TSource>(this T element, BindableProperty property, Func<TSource, object?> path, object? source = null,
		Func<object?, object?>? convert = null, Func<object?, object?>? convertBack = null, string? format = null,
		BindingMode mode = BindingMode.Default, IValueConverter? converter = null, object? converterParameter = null,
		object? fallbackValue = null, [CallerArgumentExpression(nameof(path))] string pathExpression = "") where T : BindableObject
	{
		ArgumentNullException.ThrowIfNull(path);
		return element.Bind(property, BindingPath.FromLambda(pathExpression, nameof(path)), source, convert, convertBack, format, mode,
			converter, converterParameter, fallbackValue);
	}

	/// <summary>
	/// Binds the command of the element to the command the lambda reads: <c>.BindCommand((CustomerViewModel vm) => vm.Save)</c>
	/// (an <see cref="ICommand"/>, such as a CommunityToolkit.Mvvm <c>IRelayCommand</c>).
	/// </summary>
	public static T BindCommand<T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TSource>(this T element, Func<TSource, ICommand?> command, object? parameter = null, object? source = null,
		[CallerArgumentExpression(nameof(command))] string commandExpression = "") where T : BindableObject
	{
		ArgumentNullException.ThrowIfNull(command);
		return element.BindCommand(BindingPath.FromLambda(commandExpression, nameof(command)), parameter, source);
	}
}

/// <summary>Reads a binding path from the text of a lambda (the typed bindings of the markup layer).</summary>
public static class BindingPath
{
	/// <summary>
	/// Returns the property path a lambda reads: <c>"c => c.Name"</c> → <c>"Name"</c>, <c>"(Order o) => o.Customer!.City"</c>
	/// → <c>"Customer.City"</c>, <c>"x => x"</c> → <c>"."</c> (the source itself).
	/// </summary>
	/// <param name="lambda">The text of the lambda.</param>
	/// <param name="parameterName">The name of the parameter that passed it, for the exception.</param>
	/// <exception cref="ArgumentException">The text is not a lambda that reads a chain of properties from its parameter.</exception>
	public static string FromLambda(string lambda, string parameterName = "path")
	{
		int arrow = lambda.IndexOf("=>", StringComparison.Ordinal);
		if (arrow < 0)
			throw new ArgumentException($"Write the path as a lambda in the call, such as (Customer c) => c.Name; '{lambda}' is not one.", parameterName);

		string head = lambda[..arrow].Trim().TrimStart('(').TrimEnd(')').Trim();
		string[] words = head.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
		string parameter = words.Length > 0 ? words[^1] : string.Empty;
		var body = new StringBuilder();
		foreach (char ch in lambda.AsSpan(arrow + 2))
		{
			if (!char.IsWhiteSpace(ch) && ch != '!' && ch != '?')
				body.Append(ch);
		}

		string text = body.ToString();
		if (parameter.Length > 0 && text == parameter)
			return ".";

		if (parameter.Length == 0 || !text.StartsWith(parameter + ".", StringComparison.Ordinal))
			throw new ArgumentException($"The lambda '{lambda}' must read properties of its parameter, such as (Customer c) => c.Name.", parameterName);

		string path = text[(parameter.Length + 1)..];
		foreach (string segment in path.Split('.'))
		{
			if (segment.Length == 0 || !(char.IsLetter(segment[0]) || segment[0] == '_') || !segment.All(c => char.IsLetterOrDigit(c) || c == '_'))
				throw new ArgumentException($"The lambda '{lambda}' must be a chain of properties (no calls, casts or indexers).", parameterName);
		}

		return path;
	}
}
