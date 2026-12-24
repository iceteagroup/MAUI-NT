namespace Microsoft.Maui.Controls.BindingSourceGen;

using static Microsoft.Maui.Controls.BindingSourceGen.UnsafeAccessorsMethodName;

public sealed record Setter(
	string[] PatternMatchingExpressions,
	string AssignmentStatement,
	string[] CopyBackStatements)
{
	public static Setter From(
		IEnumerable<IPathPart> path,
		string sourceVariableName = "source",
		string assignedValueExpression = "value")
	{
		string accessAccumulator = sourceVariableName;
		List<string> patternMatchingExpressions = new();
		List<string> copyBackStatements = new();
		bool skipNextConditionalAccess = false;

		void AddPatternMatchingExpression(string pattern)
		{
			var tmpVariableName = $"p{patternMatchingExpressions.Count}";
			patternMatchingExpressions.Add($"{accessAccumulator} is {pattern} {tmpVariableName}");
			accessAccumulator = tmpVariableName;
		}

		var parts = path as IReadOnlyList<IPathPart> ?? path.ToArray();
		var typeCheck = RemoveCastsAtTheEnd(ref parts, ref assignedValueExpression);

		for (int i = 0; i < parts.Count; i++)
		{
			var part = parts[i];
			var skipConditionalAccess = skipNextConditionalAccess;
			skipNextConditionalAccess = false;
			bool isLastPart = i == parts.Count - 1;

			if (part is Cast { TargetType: var targetType })
			{
				AddPatternMatchingExpression(targetType.GlobalName);

				// the current `is T` expression makes sure that the value is not null
				// so if a conditional access to a member/indexer follows, we can skip the next null check
				skipNextConditionalAccess = true;
			}
			else if (part is ConditionalAccess { Part: var innerPart })
			{
				if (!skipConditionalAccess)
				{
					AddPatternMatchingExpression("{}");
				}

				var copyBackTarget = accessAccumulator;
				accessAccumulator = AccessExpressionBuilder.ExtendExpression(accessAccumulator, innerPart);

				// A value-type member/indexer result accessed mid-path through a possibly-null receiver
				// is an rvalue, so a following inline member/index assignment would fail with CS1612
				// ("cannot modify the return value ... because it is not a variable"). Capture it into a
				// local first. If the next part is itself a conditional access, it introduces its own
				// local, so no extra capture is needed.
				if (!isLastPart
					&& parts[i + 1] is not ConditionalAccess
					&& NeedsValueTypeCapture(innerPart))
				{
					AddPatternMatchingExpression("{}");
					copyBackStatements.Add(BuildAssignmentStatement(copyBackTarget, innerPart, accessAccumulator));
				}
			}
			else if (!isLastPart
				&& parts[i + 1] is not ConditionalAccess
				&& NeedsValueTypeCapture(part))
			{
				var copyBackTarget = accessAccumulator;
				accessAccumulator = AccessExpressionBuilder.ExtendExpression(accessAccumulator, part);
				AddPatternMatchingExpression("{}");
				copyBackStatements.Add(BuildAssignmentStatement(copyBackTarget, part, accessAccumulator));
			}
			else if (!isLastPart)
			{
				// For non-last parts, extend the expression using the getter path
				accessAccumulator = AccessExpressionBuilder.ExtendExpression(accessAccumulator, part);
			}
			// For the last part, we don't extend the expression here
			// The assignment is handled by BuildAssignmentStatement
		}

		if (typeCheck is not null)
		{
			patternMatchingExpressions.Add(typeCheck);
		}

		return new Setter(
			patternMatchingExpressions.ToArray(),
			AssignmentStatement: BuildAssignmentStatement(accessAccumulator, parts.Count > 0 ? parts[parts.Count - 1] : null, assignedValueExpression),
			CopyBackStatements: copyBackStatements.AsEnumerable().Reverse().ToArray());

		// Whether the value produced by this part is an rvalue that has to be captured into a local
		// before a member of it can be assigned. Fields and array elements are variables (lvalues),
		// so they can be assigned through directly; properties and indexers return a copy.
		static bool NeedsValueTypeCapture(IPathPart part) => part switch
		{
			MemberAccess { IsValueType: true, Kind: not AccessorKind.Field } => true,
			IndexAccess { IsValueType: true, IsArrayElement: false } => true,
			_ => false,
		};
	}

	// A cast at the end of the path converts the value that the getter read. The setter assigns to the member
	// before it, so the value has to be converted to the type of that member instead.
	// Returns the condition for the assignment, when the member can't hold every value of the type of the cast.
	private static string? RemoveCastsAtTheEnd(ref IReadOnlyList<IPathPart> parts, ref string assignedValueExpression)
	{
		var count = parts.Count;
		while (count > 0 && parts[count - 1] is Cast)
		{
			count--;
		}

		// Nothing can be assigned to the source itself
		if (count == parts.Count || count == 0)
		{
			return null;
		}

		var lastCast = (Cast)parts[parts.Count - 1];
		parts = parts.Take(count).ToArray();

		var assignedPart = parts[count - 1] is ConditionalAccess { Part: var innerPart } ? innerPart : parts[count - 1];
		var memberType = assignedPart switch
		{
			MemberAccess memberAccess => memberAccess.MemberType,
			IndexAccess indexAccess => indexAccess.ElementType,
			_ => null,
		};

		if (memberType is null)
		{
			return null;
		}

		string? typeCheck = null;
		var value = assignedValueExpression;

		// After an upcast, such as (object)vm.Pet, the target can hold a value of another type
		if (!lastCast.TargetType.IsValueType && memberType.GlobalName is not ("object" or "dynamic"))
		{
			var nullPattern = memberType is { IsValueType: true, IsNullable: false } ? "" : "null or ";
			typeCheck = $"(object?){value} is {nullPattern}{memberType.GlobalName}";
			value += "!";
		}

		assignedValueExpression = $"({memberType}){value}";
		return typeCheck;
	}

	public static string BuildAssignmentStatement(string accessAccumulator, IPathPart? lastPart, string assignedValueExpression = "value") =>
		lastPart switch
		{
			MemberAccess { Kind: AccessorKind.Field, IsSetterAccessible: false } memberAccess => $"{CreateUnsafeFieldAccessorMethodName(memberAccess.MemberName)}({accessAccumulator}) = {assignedValueExpression};",
			MemberAccess { Kind: AccessorKind.Property, IsSetterAccessible: false } memberAccess => $"{CreateUnsafePropertyAccessorSetMethodName(memberAccess.MemberName)}({accessAccumulator}, {assignedValueExpression});",
			MemberAccess memberAccess => $"{accessAccumulator}.{memberAccess.MemberName} = {assignedValueExpression};",
			IndexAccess indexAccess => indexAccess.Index switch
			{
				int numericIndex => $"{accessAccumulator}[{numericIndex}] = {assignedValueExpression};",
				EnumIndex enumIndex => $"{accessAccumulator}[{enumIndex.FullyQualifiedEnumValue}] = {assignedValueExpression};",
				string stringIndex => $"{accessAccumulator}[\"{stringIndex}\"] = {assignedValueExpression};",
				_ => throw new NotSupportedException($"Unsupported index type: {indexAccess.Index.GetType()}"),
			},
			_ => $"{accessAccumulator} = {assignedValueExpression};",
		};
}
