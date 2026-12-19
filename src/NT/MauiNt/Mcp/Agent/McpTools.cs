// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

#nullable enable

using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using MauiNt.Automation;
using MauiNt.Theming;
using Microsoft.Maui.Platform.MauiGraphics;
using MauiNt.Mcp;
using KeyModifiers = MauiNt.Platform.Windowing.KeyModifiers;
using MauiWindow = Microsoft.Maui.Controls.Window;
using PointerButton = MauiNt.Platform.Windowing.PointerButton;
using Switch = Microsoft.Maui.Controls.Switch;

namespace MauiNt.Mcp;

/// <summary>
/// The application's tools (docs/MCP.md, "Tools"; the table is <see cref="McpCatalog"/>, shared by the NT frameworks and the
/// runner): inspection, actions, input, pictures, displays and waiting, on the UI thread.
/// </summary>
internal static class McpTools
{
	/// <summary>
	/// Runs a tool through the application's hooks (<see cref="McpHooks"/>) and returns its result; new exceptions of the
	/// application are added to it.
	/// </summary>
	internal static Task<JsonObject> CallAsync(string name, JsonObject args)
		=> McpHooks.RunAsync(McpCatalog.Find(name)?.Name ?? name, args, a => CallCoreAsync(name, a));

	static async Task<JsonObject> CallCoreAsync(string name, JsonObject args)
	{
		var tool = McpCatalog.Find(name) ?? throw new McpToolException($"unknown tool '{name}'", McpWire.MethodNotFound);
		if (tool.Scope != McpToolScope.Application)
			throw new McpToolException($"'{tool.Name}' is a tool of the runner (maui-nt mcp), not of the application", McpWire.MethodNotFound);
		if (tool.Changes && McpAgent.ReadOnly)
			throw new McpToolException($"the application is read-only (MAUINT_MCP_READONLY): '{tool.Name}' is not allowed", McpWire.ReadOnly);

		var before = McpDiagnostics.Sequence;

		// What an action changes on screen is part of its answer: a dialog, a modal page, a page navigated to, a window.
		var shown = tool.Name is "invoke" or "mouse" or "keyboard" or "props_set"
			? await McpUi.RunAsync(McpEngine.Snapshot).ConfigureAwait(false)
			: null;
		if (tool.Name == "screenshot")
			await McpUi.WaitIdleAsync(TimeSpan.FromSeconds(2), TimeSpan.FromMilliseconds(30)).ConfigureAwait(false);

		var result = tool.Name switch
		{
			"wait" => await WaitAsync(args).ConfigureAwait(false),
			"run" => await McpScript.RunToolAsync(args).ConfigureAwait(false),
			"exceptions" => new JsonObject { ["exceptions"] = McpDiagnostics.Exceptions(Int(args, "since") ?? 0, Bool(args, "clear") ?? false) },
			"logs" => new JsonObject { ["lines"] = McpDiagnostics.Lines(Int(args, "lines") ?? 200, Bool(args, "clear") ?? false) },
			_ when tool.Changes => await McpUi.RunActionAsync(() => Run(tool.Name, args)).ConfigureAwait(false),
			_ => await McpUi.RunAsync(() => Run(tool.Name, args)).ConfigureAwait(false),
		};

		if (shown is not null && McpUi.Loop is not null)
		{
			// Let what the action started settle in (a page pushed after an await, a layout, an animation's start).
			await McpUi.WaitIdleAsync(TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(50)).ConfigureAwait(false);
			await McpUi.RunAsync(() =>
			{
				McpEngine.DescribeChanges(shown, McpEngine.Snapshot(), result);
				// The dialog an action opened is its "modal": not listed again among what opened.
				if (result["modal"]?["id"]?.ToString() is { } modal && result["opened"] is JsonArray opened)
				{
					foreach (var same in opened.Where(o => o?["id"]?.ToString() == modal).ToList())
						opened.Remove(same);
					if (opened.Count == 0)
						result.Remove("opened");
				}
				return 0;
			}).ConfigureAwait(false);
		}

		if (tool.Name != "exceptions" && McpDiagnostics.Sequence > before)
			result["new_exceptions"] = McpDiagnostics.Exceptions(before);
		return result;
	}

	/// <summary>A tool that runs at once on the UI thread (all but wait, run, exceptions and logs).</summary>
	internal static JsonObject Run(string name, JsonObject args)
	{
		try
		{
			return name switch
			{
				"app_info" => AppInfo(),
				"windows_list" => WindowsList(),
				"tree" => Tree(args),
				"audit" => Audit(args),
				"find" => FindTool(args),
				"props_list" => new JsonObject { ["target"] = McpEngine.Describe(Target(args)!), ["properties"] = McpEngine.ListProperties(Target(args)!) },
				"props_get" => PropsGet(args),
				"props_set" => PropsSet(args),
				"invoke" => Invoke(args),
				"data" => McpData.Read(Target(args)!, args),
				"actions" => McpActions.List(Target(args)!),
				"mouse" => Mouse(args),
				"keyboard" => Keyboard(args),
				"screenshot" => Screenshot(args),
				"display" => Display(args),
				_ => throw new McpToolException($"'{name}' does not run on the UI thread directly", McpWire.MethodNotFound),
			};
		}
		catch (McpToolException)
		{
			throw;
		}
		catch (AutomationException ex)
		{
			// What a control's automation cannot do (an item out of range): the tool's error, not the application's.
			throw new McpToolException(ex.Message);
		}
		catch (Exception ex) when (ex is not OutOfMemoryException)
		{
			// An exception of the application's own code (a handler run by the input or the action): recorded, and
			// reported as the reason the tool failed.
			var cause = ex is TargetInvocationException { InnerException: { } inner } ? inner : ex;
			McpDiagnostics.Record(cause, "tool:" + name);
			throw new McpToolException($"{cause.GetType().Name}: {cause.Message}");
		}
	}

	// ---------------------------------------------------------------------------------------------------------
	// Arguments
	// ---------------------------------------------------------------------------------------------------------

	internal static string? Str(JsonObject args, string name) => args[name] switch
	{
		null => null,
		JsonValue value when value.GetValueKind() == JsonValueKind.String => value.GetValue<string>(),
		JsonNode node => node.ToJsonString(),
	};

	internal static int? Int(JsonObject args, string name) => args[name] switch
	{
		null => null,
		JsonValue value when value.GetValueKind() == JsonValueKind.Number => (int)McpWire.Number(value),
		JsonValue value when value.GetValueKind() == JsonValueKind.String && int.TryParse(value.GetValue<string>(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) => parsed,
		_ => throw new McpToolException($"'{name}' must be a number"),
	};

	internal static double? Number(JsonObject args, string name) => args[name] switch
	{
		null => null,
		JsonValue value when value.GetValueKind() == JsonValueKind.Number => McpWire.Number(value),
		JsonValue value when value.GetValueKind() == JsonValueKind.String && double.TryParse(value.GetValue<string>(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) => parsed,
		_ => throw new McpToolException($"'{name}' must be a number"),
	};

	internal static bool? Bool(JsonObject args, string name) => args[name] switch
	{
		null => null,
		JsonValue value when value.GetValueKind() is JsonValueKind.True => true,
		JsonValue value when value.GetValueKind() is JsonValueKind.False => false,
		JsonValue value when value.GetValueKind() == JsonValueKind.String => value.GetValue<string>() is "true" or "1" or "yes",
		_ => throw new McpToolException($"'{name}' must be true or false"),
	};

	static object? Target(JsonObject args, bool required = true)
	{
		var spec = Str(args, "target");
		if (string.IsNullOrWhiteSpace(spec))
			return required ? throw new McpToolException("a target is needed") : null;
		// A window by its title is a target too (a dialog's caption).
		var found = McpEngine.FindAll(spec, firstOnly: true).FirstOrDefault();
		return found ?? McpEngine.FindWindow(spec)?.Root ?? throw new McpToolException(McpEngine.NotFound(spec));
	}

	// ---------------------------------------------------------------------------------------------------------
	// Inspection
	// ---------------------------------------------------------------------------------------------------------

	static JsonObject AppInfo()
	{
		var screens = new JsonArray();
		foreach (var screen in MauiNt.Platform.PlatformServices.Current.Screens.All)
		{
			screens.Add(new JsonObject
			{
				["bounds"] = McpEngine.PixelBounds(screen.Bounds),
				["working_area"] = McpEngine.PixelBounds(screen.WorkArea),
				["primary"] = screen.IsPrimary,
				["scale"] = screen.Scale,
			});
		}

		var application = Microsoft.Maui.Controls.Application.Current;
		return new JsonObject
		{
			["name"] = McpAgent.Name,
			["id"] = McpAgent.Id,
			["pid"] = Environment.ProcessId,
			["platform"] = McpAgent.PlatformName,
			["framework"] = "maui-nt",
			["readonly"] = McpAgent.ReadOnly,
			["screens"] = screens,
			["window_scale"] = McpEngine.Hosts().FirstOrDefault()?.Scale,
			["theme"] = NtTheme.Mode,
			["dark"] = NtTheme.IsDark,
			["app_theme"] = application?.RequestedTheme.ToString(),
			["culture"] = CultureInfo.CurrentCulture.Name,
			["ui_culture"] = CultureInfo.CurrentUICulture.Name,
			["windows"] = new JsonArray([.. McpEngine.ShownWindows().Select(w => (JsonNode)WindowSummary(w))]),
			["main_window"] = McpEngine.FirstShownWindow() is { } main ? McpEngine.Describe(main.Root) : null,
			["focused"] = McpEngine.Focused() is { } focused ? McpEngine.Describe(focused) : null,
			["modal_depth"] = McpUi.ModalDepth,
			["idle"] = McpUi.IsIdle(),
			["executable"] = Environment.ProcessPath,
			["entry_assembly"] = Assembly.GetEntryAssembly()?.Location,
			["runtime"] = Environment.Version.ToString(),
			["os"] = RuntimeInformation.OSDescription,
		};
	}

	static JsonObject WindowSummary(McpWindow window)
	{
		var node = McpEngine.DescribeWindow(window);
		node["bounds"] = McpEngine.Bounds(McpEngine.ScreenBounds(window.Root));
		return node;
	}

	static JsonObject WindowsList()
	{
		var windows = new JsonArray();
		var all = McpEngine.ShownWindows();
		for (var i = 0; i < all.Count; i++)
		{
			var window = all[i];
			var node = WindowSummary(window);
			node["scale"] = window.Host.Scale;
			node["z"] = all.Count - 1 - i;
			if (window.Kind != "window" && window.Host.Root?.VirtualWindow is MauiWindow owner)
				node["owner"] = McpEngine.IdOf(owner);
			windows.Add(node);
		}
		return new JsonObject { ["windows"] = windows };
	}

	static JsonObject Audit(JsonObject args)
	{
		var root = Target(args, required: false);
		var roots = root is null ? McpEngine.Roots() : [root];
		var rules = new HashSet<AccessibilityRule>(Enum.GetValues<AccessibilityRule>());
		if (args["rules"] is JsonArray list)
		{
			rules.Clear();
			foreach (var item in list)
			{
				var name = (McpWire.Text(item) ?? "").Replace("_", "", StringComparison.Ordinal);
				if (!Enum.TryParse(name, ignoreCase: true, out AccessibilityRule rule))
					throw new McpToolException($"audit: unknown rule '{McpWire.Text(item)}'");
				rules.Add(rule);
			}
		}

		var options = new AccessibilityAuditOptions { Rules = rules, MinimumContrast = Number(args, "min_contrast") ?? 4.5 };
		var issues = new JsonArray();
		var errors = 0;
		foreach (var r in roots)
		{
			// A window's page and modal pages; a drawn overlay has no elements to audit.
			IEnumerable<Element> elements = r switch
			{
				MauiWindow window => McpEngine.Children(window, visual: false).OfType<Element>(),
				Element element => [element],
				_ => [],
			};
			foreach (var element in elements)
			{
				foreach (var issue in AccessibilityAudit.Run(element, options))
				{
					errors += issue.Severity == AccessibilitySeverity.Error ? 1 : 0;
					issues.Add(new JsonObject
					{
						["rule"] = string.Concat(issue.Rule.ToString().Select((c, i) => i > 0 && char.IsUpper(c) ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString())),
						["severity"] = issue.Severity == AccessibilitySeverity.Error ? "error" : "warning",
						["target"] = McpEngine.Describe(issue.Element),
						["path"] = issue.Path,
						["message"] = issue.Message,
					});
				}
			}
		}

		return new JsonObject { ["errors"] = errors, ["warnings"] = issues.Count - errors, ["issues"] = issues };
	}

	static JsonObject Tree(JsonObject args)
	{
		var depth = Int(args, "depth") ?? 12;
		var visibleOnly = Bool(args, "visible_only") ?? false;
		var visual = Bool(args, "visual") ?? false;
		string[] extra = args["properties"] is JsonArray list ? [.. list.Select(p => McpWire.Text(p) ?? "").Where(p => p.Length > 0)] : [];
		var root = Target(args, required: false);
		var roots = root is null ? McpEngine.Roots() : [root];
		return new JsonObject { ["tree"] = new JsonArray([.. roots.Select(r => (JsonNode?)Node(r, depth))]) };

		JsonObject Node(object target, int remaining)
		{
			var node = McpEngine.Describe(target);
			if (McpEngine.Bounds(McpEngine.ScreenBounds(target)) is { } bounds)
				node["bounds"] = bounds;
			node["visible"] = McpEngine.IsShown(target);
			switch (target)
			{
				case VisualElement element:
					node["enabled"] = element.IsEnabled;
					if (element.IsFocused)
						node["focused"] = true;
					break;
				case McpPart part when part.Node is { } semantic:
					node["enabled"] = semantic.Enabled;
					if (semantic.Selected is { } selected)
						node["selected"] = selected;
					if (semantic.Checked is { } isChecked)
						node["checked"] = isChecked;
					break;
				case MgView view:
					node["enabled"] = view.IsEffectivelyEnabled;
					break;
			}
			switch (target)
			{
				case CheckBox box:
					node["checked"] = box.IsChecked;
					break;
				case Switch toggle:
					node["checked"] = toggle.IsToggled;
					break;
				case RadioButton radio:
					node["checked"] = radio.IsChecked;
					break;
			}
			if (target is BindableObject bindable && SemanticProperties.GetDescription(bindable) is { Length: > 0 } accessible)
				node["accessible_name"] = accessible;
			if (McpActions.Publishes(target))
				node["actions"] = "published";
			if (McpData.Publishes(target))
				node["data"] = "published";
			foreach (var property in extra)
			{
				try
				{
					node[property] = McpEngine.ToJson(McpEngine.GetProperty(target, property));
				}
				catch (McpToolException)
				{
					// Not a property of this node.
				}
			}

			List<object> children = [.. McpEngine.Children(target, visual)];
			if (remaining > 0)
			{
				var nodes = new JsonArray();
				foreach (var child in children)
				{
					if (!visibleOnly || McpEngine.IsShown(child))
						nodes.Add(Node(child, remaining - 1));
				}
				if (nodes.Count > 0)
					node["children"] = nodes;
			}
			else if (children.Count > 0)
			{
				node["children_omitted"] = children.Count;
			}
			return node;
		}
	}

	static JsonObject FindTool(JsonObject args)
	{
		var selector = Str(args, "selector") ?? throw new McpToolException("a selector is needed");
		var found = McpEngine.FindAll(selector, firstOnly: !(Bool(args, "all") ?? false));
		var matches = new JsonArray();
		foreach (var target in found)
		{
			var node = McpEngine.Describe(target);
			node["bounds"] = McpEngine.Bounds(McpEngine.ScreenBounds(target));
			node["visible"] = McpEngine.IsShown(target);
			if (McpEngine.WindowOf(target) is { } window && !ReferenceEquals(window.Root, target))
				node["window"] = McpEngine.IdOf(window.Root);
			matches.Add(node);
		}
		return new JsonObject { ["matches"] = matches, ["count"] = matches.Count };
	}

	static JsonObject PropsGet(JsonObject args)
	{
		var target = Target(args)!;
		var paths = new List<string>();
		if (Str(args, "path") is { } path)
			paths.Add(path);
		if (args["paths"] is JsonArray list)
			paths.AddRange(list.Select(p => McpWire.Text(p) ?? "").Where(p => p.Length > 0));
		if (paths.Count == 0)
			paths.Add(target is MauiWindow or Page ? "Title" : target is McpPart ? "Text" : McpEngine.FindProperty(target.GetType(), "Text") is not null ? "Text" : "Content");

		var values = new JsonObject();
		foreach (var p in paths)
		{
			var value = McpEngine.GetProperty(target, p);
			values[p] = new JsonObject { ["value"] = McpEngine.ToJson(value), ["text"] = McpEngine.Text(value), ["type"] = value?.GetType().Name };
		}
		return new JsonObject { ["target"] = McpEngine.Describe(target), ["values"] = values };
	}

	static JsonObject PropsSet(JsonObject args)
	{
		var target = Target(args)!;
		var path = Str(args, "path") ?? throw new McpToolException("a property path is needed");
		if (!args.ContainsKey("value"))
			throw new McpToolException("a value is needed");
		McpEngine.SetProperty(target, path, args["value"]);
		var now = McpEngine.GetProperty(target, path);
		return new JsonObject { ["target"] = McpEngine.Describe(target), ["path"] = path, ["value"] = McpEngine.ToJson(now) };
	}

	// ---------------------------------------------------------------------------------------------------------
	// Actions and input
	// ---------------------------------------------------------------------------------------------------------

	static JsonObject Invoke(JsonObject args)
	{
		var action = (Str(args, "action") ?? throw new McpToolException("an action is needed")).Trim();
		var value = Str(args, "value");
		var normalized = action.ToLowerInvariant().Replace("-", "_", StringComparison.Ordinal);
		if (normalized == "menu")
		{
			McpEngine.Menu(value ?? Str(args, "target") ?? throw new McpToolException("menu needs the path of the item: File > Open"));
			return new JsonObject { ["done"] = action };
		}

		var target = Target(args) ?? throw new McpToolException("a target is needed");

		// In the order "actions" lists them: published by the application, then the control's own, then input.
		if (McpActions.TryRun(target, action, args, out var done))
			return done;

		switch (normalized)
		{
			case "click":
				Click(target, doubleClick: false);
				break;
			case "double_click" or "doubleclick":
				Click(target, doubleClick: true);
				break;
			case "right_click":
				McpInput.Click(McpInput.At(target), PointerButton.Right);
				break;
			case "long_press":
				LongPress(target);
				break;
			case "invoke":
				if (!InvokeWithoutInput(target))
					throw new McpToolException($"{target.GetType().Name} cannot be invoked: it is no button, menu item or part of a drawn view");
				break;
			case "default_action":
				DefaultAction(target);
				break;
			case "focus":
				if (!(target is VisualElement element && element.Focus()))
					throw new McpToolException("the target cannot take the focus (hidden, disabled, or not focusable)");
				break;
			case "scroll_into_view":
				McpInput.ScrollIntoView(target);
				break;
			case "close":
				(target switch
				{
					MauiWindow or MgOverlay => McpEngine.ShownWindows().FirstOrDefault(w => ReferenceEquals(w.Root, target)),
					Page page => McpEngine.ShownWindows().FirstOrDefault(w => ReferenceEquals(w.Root, page)),
					_ => McpEngine.WindowOf(target),
				} ?? throw new McpToolException("the target is not in a window")).Close();
				break;
			case "command":
				ExecuteCommand(target);
				break;
			default:
				if (McpActions.PublishedOnly)
					throw new McpToolException($"'{action}' is no action of {target.GetType().Name} (actions lists them), and other public methods are not allowed (PublishedActionsOnly)");
				return CallMethod(target, action, args["args"] as JsonArray);
		}

		return new JsonObject { ["done"] = action, ["target"] = McpEngine.Describe(target) };
	}

	/// <summary>A button's, menu item's, gesture's or part's click without input; false when the target has none.</summary>
	static bool InvokeWithoutInput(object target)
	{
		switch (target)
		{
			case VisualElement { IsEnabled: false }:
				throw new McpToolException($"the {target.GetType().Name} is disabled");
			case Button button:
				button.SendClicked();
				return true;
			case ImageButton image:
				((IButtonController)image).SendClicked();
				return true;
			case IButtonController controller:
				controller.SendClicked();
				return true;
			case MenuItem { IsEnabled: false }:
				throw new McpToolException("the menu item is disabled");
			case MenuItem item:
				((IMenuItemController)item).Activate();
				return true;
			case McpPart part when part.Node is { } node && part.Owner.Root is { } root:
				return MgSemanticActions.Activate(root, node);
			case View view when view.GestureRecognizers.OfType<TapGestureRecognizer>().FirstOrDefault() is { } tap:
				tap.SendTapped(view);
				return true;
			default:
				return false;
		}
	}

	/// <summary>The element's default action, as an accessibility client does it: click, toggle, select.</summary>
	static void DefaultAction(object target)
	{
		if (InvokeWithoutInput(target))
			return;
		if (McpControls.ActionsOf(target) is { } actions && actions.GetActions().FirstOrDefault(a => a.Name is "toggle" or "check") is { } toggle)
		{
			actions.Invoke(toggle.Name, new Dictionary<string, object?>());
			return;
		}
		if (McpEngine.IsShown(target))
		{
			Click(target, doubleClick: false);
			return;
		}
		throw new McpToolException($"{target.GetType().Name} has no default action");
	}

	/// <summary>Executes the element's Command with its CommandParameter.</summary>
	static void ExecuteCommand(object target)
	{
		if (McpEngine.FindProperty(target.GetType(), "Command")?.GetValue(target) is not System.Windows.Input.ICommand command)
			throw new McpToolException($"{target.GetType().Name} has no Command");
		var parameter = McpEngine.FindProperty(target.GetType(), "CommandParameter")?.GetValue(target);
		if (!command.CanExecute(parameter))
			throw new McpToolException("the command cannot execute now");
		command.Execute(parameter);
	}

	/// <summary>
	/// A click, as the scripts do it: a real press and release in the middle of the element (the click goes to whatever
	/// is there); an element that is not shown: its click without input (a button's Clicked, a toggle).
	/// </summary>
	internal static void Click(object target, bool doubleClick)
	{
		if (target is McpWindow window)
			target = window.Root;
		McpInput.ScrollIntoView(target);
		if (McpEngine.IsShown(target))
		{
			var point = McpInput.At(target);
			if (doubleClick)
				McpInput.DoubleClick(point);
			else
				McpInput.Click(point);
			return;
		}
		if (!doubleClick && InvokeWithoutInput(target))
			return;
		if (!doubleClick && McpControls.ActionsOf(target) is { } actions && actions.GetActions().FirstOrDefault(a => a.Name == "toggle") is not null)
		{
			actions.Invoke("toggle", new Dictionary<string, object?>());
			return;
		}
		throw new McpToolException($"{target.GetType().Name} is not shown and cannot be invoked");
	}

	static void LongPress(object target)
	{
		if (target is McpPart part && part.Node is { } node && part.Owner.Root is { } root)
		{
			MgSemanticActions.LongPress(root, node);
			return;
		}
		if (McpEngine.ViewOf(target)?.Root is not { } window || McpEngine.ClientBounds(target, out _) is not { } bounds)
			throw new McpToolException($"{target.GetType().Name} is not shown");
		MgSemanticActions.LongPress(window, new MgSemanticNode("mcp", MgSemanticRole.None, "", null, null, null, null, 0, true, null, bounds));
	}

	/// <summary>A public instance method of the target, its arguments converted to the parameters' types.</summary>
	static JsonObject CallMethod(object target, string name, JsonArray? arguments)
	{
		var count = arguments?.Count ?? 0;
		MethodInfo[] candidates = [.. target.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public)
			.Where(m => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && !m.IsGenericMethodDefinition && m.GetParameters().Length == count)];
		if (candidates.Length == 0)
		{
			throw new McpToolException($"unknown action '{name}': not one of the actions of {target.GetType().Name} (actions lists them), "
				+ $"nor a public method of it with {count} arguments");
		}

		McpToolException? last = null;
		foreach (var method in candidates)
		{
			object?[] values;
			try
			{
				var parameters = method.GetParameters();
				values = new object?[count];
				for (var i = 0; i < count; i++)
					values[i] = McpEngine.ConvertTo(arguments![i], parameters[i].ParameterType);
			}
			catch (McpToolException ex)
			{
				last = ex;
				continue;
			}
			var result = method.Invoke(target, values);
			return new JsonObject { ["done"] = method.Name, ["target"] = McpEngine.Describe(target), ["result"] = McpEngine.ToJson(result) };
		}
		throw last!;
	}

	static JsonObject Mouse(JsonObject args)
	{
		var action = (Str(args, "action") ?? "click").ToLowerInvariant().Replace("-", "_", StringComparison.Ordinal);
		var button = McpInput.Button(Str(args, "button"));
		var modifiers = Str(args, "modifiers") is { Length: > 0 } names ? McpInput.ParseKeys(names + "+A").Modifiers : KeyModifiers.None;
		var x = Number(args, "x");
		var y = Number(args, "y");
		var point = Bool(args, "screen") == true
			? McpInput.AtScreen(new Point(x ?? throw new McpToolException("screen coordinates need x and y"), y ?? throw new McpToolException("screen coordinates need x and y")))
			: Target(args, required: false) is { } target
				? McpInput.At(target, x, y)
				: McpInput.AtActiveWindow(x ?? throw new McpToolException("without a target, x and y are needed (client coordinates of the active window)"), y ?? throw new McpToolException("without a target, x and y are needed"));

		McpInput.WithModifiers(modifiers, () =>
		{
			switch (action)
			{
				case "move":
					McpInput.Move(point);
					break;
				case "down":
					McpInput.Down(point, button);
					break;
				case "up":
					McpInput.Up(point, button);
					break;
				case "click":
					McpInput.Click(point, button);
					break;
				case "double_click":
					McpInput.DoubleClick(point, button);
					break;
				case "wheel":
					McpInput.Wheel(point, Int(args, "delta") ?? -120, Int(args, "delta_x") ?? 0);
					break;
				case "drag":
				{
					Point end;
					if (Str(args, "to_target") is { Length: > 0 } toSpec)
					{
						end = McpInput.At(McpEngine.Find(toSpec), Number(args, "to_x"), Number(args, "to_y")).Screen;
					}
					else if (Number(args, "to_x") is { } toX && Number(args, "to_y") is { } toY)
					{
						// In the coordinates of the start: the target, the screen, or the window.
						end = Bool(args, "screen") == true
							? new Point(toX, toY)
							: Target(args, required: false) is { } origin ? McpInput.At(origin, toX, toY).Screen
							: new McpInput.WindowPoint(point.Host, new Point(toX, toY)).Screen;
					}
					else
					{
						throw new McpToolException("drag needs to_target, or to_x and to_y");
					}
					McpInput.Drag(point, end, button, Int(args, "steps") ?? 8);
					break;
				}
				default:
					throw new McpToolException($"unknown mouse action '{action}'");
			}
		});

		return new JsonObject
		{
			["done"] = action,
			["window"] = point.Host.Root?.VirtualWindow is MauiWindow window ? McpEngine.IdOf(window) : null,
			["at"] = new JsonObject { ["x"] = McpEngine.Round(point.Location.X), ["y"] = McpEngine.Round(point.Location.Y) },
			["screen"] = new JsonObject { ["x"] = McpEngine.Round(point.Screen.X), ["y"] = McpEngine.Round(point.Screen.Y) },
		};
	}

	static JsonObject Keyboard(JsonObject args)
	{
		if (Target(args, required: false) is { } target)
		{
			if (!(target is VisualElement element && element.Focus()))
				throw new McpToolException("the target cannot take the focus");
		}

		var host = McpInput.ActiveHost();
		var action = (Str(args, "action") ?? "press").ToLowerInvariant();
		var done = new JsonArray();
		if (Str(args, "keys") is { Length: > 0 } sequence)
		{
			foreach (var part in sequence.Split(' ', StringSplitOptions.RemoveEmptyEntries))
			{
				var stroke = McpInput.ParseKeys(part);
				switch (action)
				{
					case "down":
						McpInput.KeyDown(host, stroke);
						break;
					case "up":
						McpInput.KeyUp(host, stroke);
						break;
					default:
						McpInput.Press(host, stroke);
						break;
				}
				done.Add(stroke.ToString());
				// A key that opened a window: the next goes there.
				host = McpInput.ActiveHost();
			}
		}

		if (Str(args, "text") is { Length: > 0 } text)
		{
			McpInput.Type(host, text);
			done.Add(text);
		}

		if (done.Count == 0)
			throw new McpToolException("keyboard needs keys or text");
		return new JsonObject { ["done"] = done, ["focused"] = McpEngine.Focused() is { } focused ? McpEngine.Describe(focused) : null };
	}

	// ---------------------------------------------------------------------------------------------------------
	// Pictures and displays
	// ---------------------------------------------------------------------------------------------------------

	static JsonObject Screenshot(JsonObject args)
	{
		var source = Str(args, "source") ?? "surface";
		var target = Target(args, required: false);
		McpEngine.Picture picture;
		var windows = 1;
		if (source == "screen")
			picture = McpEngine.CaptureScreen() ?? throw new McpToolException($"the {McpAgent.PlatformName} backend cannot read the screen back: use source 'surface'");
		else
			picture = target is null ? McpEngine.CaptureWindows(out windows) : McpEngine.CaptureTarget(target);

		picture = McpEngine.Fit(picture, Int(args, "max_size") ?? 0);
		var png = McpEngine.Png(picture);
		var result = new JsonObject { ["width"] = picture.Width, ["height"] = picture.Height, ["source"] = source, ["windows"] = windows };
		if (Str(args, "path") is { Length: > 0 } path)
		{
			var full = Path.GetFullPath(path);
			Directory.CreateDirectory(Path.GetDirectoryName(full)!);
			File.WriteAllBytes(full, png);
			result["path"] = full;
		}
		else
		{
			result["image"] = new JsonObject { ["mime"] = "image/png", ["data"] = Convert.ToBase64String(png) };
		}
		return result;
	}

	static JsonObject Display(JsonObject args)
	{
		var changed = new JsonArray();
		var headless = MauiNt.Platform.PlatformServices.Current as MauiNt.Platform.Headless.HeadlessPlatform;
		var needsHeadless = args["screens"] is not null || args["scale"] is not null || args["width"] is not null || args["height"] is not null;
		if (needsHeadless && headless is null)
		{
			throw new McpToolException($"virtual screens and run-time DPI changes need the headless platform (this is {McpAgent.PlatformName}); "
				+ "on a display, the system's screens and scale are used");
		}

		if (headless is not null && args["scale"] is not null)
		{
			var scale = Number(args, "scale")!.Value;
			if (scale is < 0.5 or > 8)
				throw new McpToolException("the scale is between 0.5 and 8");
			// The screens follow (their logical size stays), then the windows change scale as on a move to another monitor.
			headless.SetScreens([.. headless.Screens.All.Select(s => Rescale(s, scale))]);
			headless.HeadlessWindows.Scale = scale;
			foreach (var window in headless.HeadlessWindows.Windows.ToList())
			{
				if (Math.Abs(window.Scale - scale) > 1e-9)
					window.ChangeScale(scale);
			}
			changed.Add("scale");
		}

		if (headless is not null && args["screens"] is JsonArray screens)
		{
			var list = new List<MauiNt.Platform.Screen>();
			var fallbackScale = headless.HeadlessWindows.Scale;
			for (var i = 0; i < screens.Count; i++)
			{
				var screen = screens[i] as JsonObject ?? throw new McpToolException("each screen is {x, y, width, height, scale, primary}");
				var scale = Number(screen, "scale") ?? fallbackScale;
				var bounds = new MauiNt.Platform.PixelRect(Int(screen, "x") ?? 0, Int(screen, "y") ?? 0,
					Int(screen, "width") ?? throw new McpToolException("a screen needs a width"), Int(screen, "height") ?? throw new McpToolException("a screen needs a height"));
				list.Add(new MauiNt.Platform.Screen(bounds, bounds, scale, Bool(screen, "primary") ?? i == 0));
			}
			if (list.Count == 0)
				throw new McpToolException("at least one screen is needed");
			headless.SetScreens([.. list]);
			changed.Add("screens");
		}

		if (headless is not null && (args["width"] is not null || args["height"] is not null))
		{
			var primary = headless.Screens.All[0];
			var width = (int)Math.Round((Number(args, "width") ?? (primary.Bounds.Width / primary.Scale)) * primary.Scale);
			var height = (int)Math.Round((Number(args, "height") ?? (primary.Bounds.Height / primary.Scale)) * primary.Scale);
			var bounds = new MauiNt.Platform.PixelRect(primary.Bounds.X, primary.Bounds.Y, width, height);
			var work = new MauiNt.Platform.PixelRect(primary.Bounds.X, primary.Bounds.Y, width, Math.Max(1, height - (int)Math.Round(40 * primary.Scale)));
			headless.SetScreens([primary with { Bounds = bounds, WorkArea = work }, .. headless.Screens.All.Skip(1)]);
			changed.Add("size");
		}

		if (Str(args, "theme") is { Length: > 0 } theme)
		{
			SetTheme(theme);
			changed.Add("theme");
		}

		if (Str(args, "color_mode") is { Length: > 0 } mode)
		{
			var application = Microsoft.Maui.Controls.Application.Current ?? throw new McpToolException("the application has not started");
			application.UserAppTheme = mode.ToLowerInvariant() switch
			{
				"light" => AppTheme.Light,
				"dark" => AppTheme.Dark,
				"system" => AppTheme.Unspecified,
				_ => throw new McpToolException("color_mode is light, dark or system"),
			};
			changed.Add("color_mode");
		}

		var info = AppInfo();
		return new JsonObject
		{
			["changed"] = changed,
			["screens"] = info["screens"]?.DeepClone(),
			["window_scale"] = info["window_scale"]?.DeepClone(),
			["theme"] = info["theme"]?.DeepClone(),
			["dark"] = info["dark"]?.DeepClone(),
		};
	}

	static MauiNt.Platform.Screen Rescale(MauiNt.Platform.Screen screen, double scale)
	{
		var ratio = scale / (screen.Scale <= 0 ? 1 : screen.Scale);
		MauiNt.Platform.PixelRect Scaled(MauiNt.Platform.PixelRect r)
			=> new((int)Math.Round(r.X * ratio), (int)Math.Round(r.Y * ratio), (int)Math.Round(r.Width * ratio), (int)Math.Round(r.Height * ratio));
		return screen with { Bounds = Scaled(screen.Bounds), WorkArea = Scaled(screen.WorkArea), Scale = scale };
	}

	/// <summary>
	/// The application's NT theme: a family (Fluent, Material, iOS, Bootstrap, Breeze, Aero2 or a registered one) that
	/// follows the color mode, Family.Light or Family.Dark, Native, or Light / Dark / System (the color mode of the
	/// current family).
	/// </summary>
	internal static void SetTheme(string theme)
	{
		var application = Microsoft.Maui.Controls.Application.Current ?? throw new McpToolException("the application has not started");
		switch (theme.ToLowerInvariant())
		{
			case "light" or "dark" or "system":
				application.UserAppTheme = theme.ToLowerInvariant() switch { "light" => AppTheme.Light, "dark" => AppTheme.Dark, _ => AppTheme.Unspecified };
				return;
		}
		try
		{
			NtTheme.ApplyThemeMode(theme, application);
			application.ThemeMode = theme;
		}
		catch (Exception ex) when (ex is ArgumentException or IOException or FormatException or System.Text.Json.JsonException)
		{
			throw new McpToolException($"unknown theme '{theme}': {ex.Message} (themes: {string.Join(", ", ThemeFamilies.Names)}, Native; a family also with .Light or .Dark)");
		}
	}

	// ---------------------------------------------------------------------------------------------------------
	// Waiting
	// ---------------------------------------------------------------------------------------------------------

	static async Task<JsonObject> WaitAsync(JsonObject args)
	{
		var condition = (Str(args, "for") ?? "ready").ToLowerInvariant();
		var timeout = TimeSpan.FromMilliseconds(Int(args, "timeout") ?? 15000);
		var watch = Stopwatch.StartNew();
		var spec = Str(args, "target");
		switch (condition)
		{
			case "idle":
				if (!await McpUi.WaitIdleAsync(timeout).ConfigureAwait(false))
					throw new McpToolException($"the UI was not idle within {timeout.TotalMilliseconds:0} ms");
				break;
			case "ready":
				await McpUi.WaitForUIThreadAsync(timeout).ConfigureAwait(false);
				await Until(() => McpEngine.FirstShownWindow() is not null, "no window was shown").ConfigureAwait(false);
				if (!await McpUi.WaitIdleAsync(timeout - watch.Elapsed).ConfigureAwait(false))
					throw new McpToolException($"a window is shown but the UI was not idle within {timeout.TotalMilliseconds:0} ms");
				break;
			case "window" or "form":
				await Until(() => McpEngine.FindWindow(spec ?? throw new McpToolException($"{condition} needs a target (its name, class or title)")) is not null,
					$"no window '{spec}'").ConfigureAwait(false);
				break;
			case "no_window" or "no_form":
				await Until(() => McpEngine.FindWindow(spec ?? throw new McpToolException($"{condition} needs a target")) is null, $"the window '{spec}' is still shown").ConfigureAwait(false);
				break;
			case "property":
			{
				var path = Str(args, "path") ?? throw new McpToolException("property needs a path");
				var expected = args["value"] is JsonValue v && v.GetValueKind() == JsonValueKind.String ? v.GetValue<string>() : args["value"]?.ToJsonString() ?? "";
				var actual = "";
				await Until(() =>
				{
					try
					{
						actual = McpEngine.Text(McpEngine.GetProperty(McpEngine.Find(spec ?? throw new McpToolException("property needs a target")), path));
					}
					catch (McpToolException ex)
					{
						// The target may not exist yet (a page that is still to open).
						actual = "(" + ex.Message + ")";
					}
					return string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
				}, $"{spec}.{path} is '{McpEngine.Shorten(actual, 120)}', expected '{expected}'").ConfigureAwait(false);
				break;
			}
			case "exit":
				throw new McpToolException("wait for exit is answered by the runner (the application cannot wait for its own end)");
			default:
				throw new McpToolException($"unknown condition '{condition}' (ready, idle, window, no_window, property, exit)");
		}

		return new JsonObject { ["condition"] = condition, ["elapsed_ms"] = watch.ElapsedMilliseconds };

		async Task Until(Func<bool> check, string failure)
		{
			while (true)
			{
				if (await McpUi.RunAsync(check, timeout).ConfigureAwait(false))
					return;
				if (watch.Elapsed > timeout)
					throw new McpToolException($"{failure} after {timeout.TotalMilliseconds:0} ms");
				await Task.Delay(100).ConfigureAwait(false);
			}
		}
	}
}
