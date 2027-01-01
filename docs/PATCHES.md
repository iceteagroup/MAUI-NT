# Changes to upstream dotnet/maui files

MAUI NT keeps the dotnet/maui sources (imported at tag `11.0.20`, commit `85a476d`, 24 November 2026) and changes
them as little as possible, so upstream releases can be merged. Every edit of an upstream file is listed here. New
MAUI NT files are not listed: `eng/NT/`, `src/NT/`, `samples/`, `docs/` and `build.sh`.

## Import

The first commit of the tree is the upstream tag, unchanged, except for the native UI test suites, which were never
imported: `src/Controls/tests/TestCases.*` (the UI test host app and its Android, iOS, Mac and WinUI suites),
`src/Controls/tests/ManualTests` and `src/Controls/tests/DeviceTests` (830 MB, mostly screenshots of the native
renderers).

## Native platform code (removed)

MAUI NT draws every control itself, so the native handlers, renderers and platform projects are deleted. The removal
is mechanical; to repeat it on a newer upstream tag:

1. Delete these directories: `src/Compatibility` (the Xamarin.Forms renderers), `src/BlazorWebView`,
   `src/Templates`, `src/Workload` (except `src/Workload/Microsoft.Maui.Sdk/Sdk`, the MSBuild SDK that in-tree
   projects import), `src/SingleProject` (Resizetizer: per-platform image, icon and splash generation),
   `src/ProfiledAot`, `src/Provisioning`, `src/DotNet` (the local workload install), `src/Core/AndroidNative`,
   `src/Core/AppleNative`, `src/Controls/Foldable`, `src/Graphics/src/Graphics.Win2D`,
   `src/Graphics/src/Graphics.Skia`, `src/Graphics/src/Graphics.Skia.WPF`, the native samples
   (`src/Controls/samples`, `src/Essentials/samples`, `src/Graphics/samples`, `src/TestUtils/samples`), the device
   and UI test infrastructure (`src/Core/tests/DeviceTests`, `src/Core/tests/DeviceTests.Shared`,
   `src/Core/tests/Benchmarks.Droid`, `src/Essentials/test/DeviceTests`, `src/Graphics/tests/DeviceTests`,
   `src/TestUtils/src/DeviceTests*`, `src/TestUtils/src/UITest.*`, `src/TestUtils/src/VisualTestUtils*`,
   `src/TestUtils/src/Microsoft.Maui.IntegrationTests`, `src/TestUtils/tests/*`) and the Windows designer assemblies
   (`src/Controls/src/Core.Design`, `src/Controls/src/Xaml.Design`, `src/Controls/tests/Core.Design.UnitTests`).
2. Delete every directory named `Android`, `iOS`, `Windows`, `Tizen`, `MacCatalyst`, `Mac`, `MaciOS` or `Platforms`
   under `src` (not `src/Graphics/tests/Graphics.Tests/TestImages`), and every file whose name has a platform part:
   `*.Android.cs`, `*.iOS.cs`, `*.MacCatalyst.cs`, `*.Windows.cs`, `*.Tizen.cs`, `*.Mac.cs`, `*.MaciOS.cs`, `*.uwp.cs`,
   `*.macos.cs`, `*.tvos.cs`, `*.watchos.cs`, `*.Windows.xaml(.cs)` and their combinations (`Foo.ios.tvos.cs`),
   except Essentials' `*.netstandard.*.cs`, which are the implementations without a platform.
3. Remove the platform branches of `#if` in every C# file with `eng/NT/tools/ppstrip.py`, with these symbols
   undefined: `ANDROID`, `__ANDROID__`, `MONOANDROID`, `IOS`, `__IOS__`, `MACCATALYST`, `__MACCATALYST__`, `WINDOWS`,
   `WINDOWS_UWP`, `TIZEN`, `__TIZEN__`, `MACOS`, `__MACOS__`, `TVOS`, `__TVOS__`, `WATCHOS`, `__WATCHOS__`,
   `PLATFORM`, `__MOBILE__`, `UAP`, `NETFX_CORE`, `__UNIFIED__`. Conditions it cannot decide (other symbols) are
   kept. At 11.0.20 this changed 237 files and removed 8,400 lines.
4. Delete the upstream repository infrastructure that only builds, tests or ships the native platforms or runs on
   Microsoft's systems: `.azuredevops`, `.github` (replaced by MAUI NT's), `.vscode`, `AGENTS.md`, `grounding`,
   `es-metadata.yml`, `helix.*`, the Cake build (`build.cake`, `build.ps1`, `build.cmd`, `build.sh`, `eng/cake`),
   `loc`, `docs` (replaced by MAUI NT's), `coverage.runsettings`, the solutions and solution filters (replaced by
   `MAUI-NT.slnx`), and in `eng`: `pipelines`, `automation`, `devices`, `provisioning`, `Localize`, `helix*`,
   `*.slnf`, `AndroidX.targets`, `init.gradle`, `ingest-maven-deps.sh`, `release-rollover.json`,
   `test-configuration.json`, `optimizationData.targets` (Android MIBC profiles).

## Edited upstream files

| File | Change | Reason |
|---|---|---|
| `README.md`, `LICENSE.txt`, `THIRD-PARTY-NOTICES.TXT` | replaced | MAUI NT project files; dotnet/maui's license and notices are kept in `THIRD-PARTY-NOTICES.TXT` |
| `src/Controls/src/Core/Window/Window.cs` (`Destroying`, `UpdateLoaded`), `src/Controls/src/Core/VisualElement/VisualElement.Standard.cs` | closing a window unloads and disconnects its page and modal pages | dotnet/maui#40928; upstream does it for the page in a Windows branch |
| `Directory.Build.props` | `Include{Windows,MacOS,Android,MacCatalyst,Ios}TargetFrameworks` are false | no platform target frameworks |
| `Directory.Build.props` | `_MauiDotNetVersionMajor` 10, `_MauiDotNetTfms`: `$(_MauiDotNetTfm)` (`net10.0`) | the libraries, NT projects and desktop samples build for .NET 10 only, like WPF-NT and WinForms-NT |
| `src/Controls/src/Core/BindingExpression.cs` (`ArrayGetValue`, `ArraySetValue`) | array elements are read and written with `Array.GetValue` and `SetValue` | dotnet/maui#15933: a trimmed application doesn't have the indexer of `IList<T>` for every element type |
| `global.json`, `eng/common`, `eng/Versions.props`, `eng/Version.Details.xml` | the .NET 10 SDK (10.0.112) and Arcade 10 (10.0.0-beta.26506.126, `eng/common` from WPF-NT); `Microsoft.Extensions.*`, ASP.NET Core and EF Core packages at 10.0.16; `MajorVersion`/`AssemblyVersion` stay 11 (the dotnet/maui source version) | the repository builds with the .NET 10 SDK, in Visual Studio 2022 17.14 or later |
| `Directory.Build.targets` | no `eng/AndroidX.targets` | Android removed |
| `src/Controls/src/SourceGen/SetPropertyHelpers.cs` (`CanSetDynamicResource`) | `DynamicResource` on a property whose `BindableProperty` another generator adds | dotnet/maui#35926; upstream has a general solution after 11.0.20 (dotnet/maui#40760) |
| `src/{Graphics/src/Graphics,Essentials/src,Core/src,Core/maps/src,Controls/src/Core,Controls/src/Xaml,Controls/src/NuGet,Controls/Maps/src}/*.csproj`, `src/Core/tests/ExternalBackend/Core.ExternalBackend.csproj` | target frameworks `netstandard2.0;$(_MauiDotNetTfms)`, that is `netstandard2.0;net10.0` (no `netstandard2.1`, no platform frameworks); the platform item and property groups removed; no `Workload/Shared/LibraryPacks.targets` | no native platforms; `netstandard2.0` stays for the XAML compiler (`Controls.Build.Tasks`), which runs in every MSBuild |
| `src/Controls/src/Core/Controls.Core.csproj`, `src/Controls/src/Xaml/Controls.Xaml.csproj` | no `ProjectReference` to `Controls.Core.Design` and `Controls.Xaml.Design` | the Windows designer assemblies are removed; the references caused warning MSB9008 on Windows |
| `src/Core/src/Core.csproj` | no `AppleBindings.targets` | Apple native bindings removed |
| `src/Core/src/Layouts/LayoutExtensions.cs` | the maximum size of a view that fills its space doesn't include the margin | dotnet/maui#42268 |
| `src/Core/src/Layouts/Flex.cs` (`Item.Remove`) | a removed item has no parent | dotnet/maui#42318: `List<Item>.Remove` left it set, so a `FlexLayout` with a nested one threw when it was added again |
| `src/Controls/tests/Core.UnitTests/Controls.Core.UnitTests.csproj`, `src/Controls/tests/ExternalGestureBackend/Controls.Tests.ExternalGestureBackend.csproj`, `src/Core/tests/UnitTests/Core.UnitTests.csproj`, `src/Controls/tests/CustomAttributes/Controls.CustomAttributes.csproj` | target frameworks `$(_MauiDotNetTfms)` (`CustomAttributes`: `netstandard2.0;$(_MauiDotNetTfms)`) | the unit tests run on .NET 10 |
| `src/Controls/src/Core/AppThemeBinding.cs` | public from `NET10_0_OR_GREATER` (upstream: `NET11_0_OR_GREATER`) | the API is public on .NET 10; MAUI NT's drawn handlers use it |
| `src/Controls/src/Core/AppThemeBinding.cs` (`Apply`, `Unapply`) | a target that is not an `Element` follows `Application.RequestedThemeChanged` | dotnet/maui#24444: a behavior kept the first theme |
| `src/Core/src/Primitives/GridLength.cs` | the `string` implicit operator from `NET10_0_OR_GREATER` (upstream: `NET11_0_OR_GREATER`) | the API is public on .NET 10 |
| `src/Graphics/src/Graphics/GradientPaint.cs` | `GetColorAt` blends the nearest stop on each side | dotnet/maui#42279: it compared a distance with an offset |
| `src/Graphics/src/Graphics/PathBuilder.cs` | an exponent stays with its number, and `+` starts a number | dotnet/maui#42412 |
| `src/Controls/src/Build.Tasks/Controls.Build.Tasks.csproj`, `src/Graphics/src/Text.Markdig/Graphics.Text.Markdig.csproj` | no `LibraryPacks.targets`, no MIBC optimization data | workload packs and Android profiles removed |
| `src/Core/src/Core.csproj`, `src/Core/src/HybridWebViewSourceGen/Core.HybridWebViewSourceGen.csproj`, `src/Controls/src/BindingSourceGen/Controls.BindingSourceGen.csproj`, `src/Controls/src/SourceGen/Controls.SourceGen.csproj`, `src/Controls/src/Build.Tasks/Controls.Build.Tasks.csproj` | the copy to `.buildtasks` skips unchanged files; `Microsoft.Maui.Core.BundledVersions.targets` (generated per target framework) is copied only when its text differs | every build of an in-tree project rewrote the build-task targets all in-tree projects import, so a build running beside another build or a design-time evaluation (the designer's) made it fail with an import "not found" |
| `src/MultiTargeting.targets` | the platform-only property and item groups removed | no native platforms |
| `src/Graphics/src/Graphics/{LinearGradientPaint,RadialGradientPaint}.cs` | the copy constructors keep the points, or the center and radius | dotnet/maui#42286: they were left at zero |
| `src/Graphics/src/Graphics/PathArcExtensions.cs` (`SVGArcTo`) | a line for an arc with a zero radius | dotnet/maui#42414: the segment was missing |
| `src/Graphics/src/Graphics/{Point,PointF,Size,SizeF,Rect,RectF}.cs` | `TryParse` allows exponents | dotnet/maui#42734: `1E-05` was rejected |
| `src/Maui.InTree.props`, `src/Maui.InTree.targets` | no Resizetizer; no platform-specific build task paths; the error names `build.sh`'s first step | Resizetizer removed |
| `src/Controls/src/Build.Tasks/nuget/buildTransitive/netstandard2.0/Microsoft.Maui.Controls.Common.targets` | a project with `IsTrimmable`, `IsAotCompatible` or `EnableTrimAnalyzer` keeps the trim analyzer | dotnet/maui#41228, as in dotnet/maui#41648 |
| `src/Controls/src/Xaml/XamlLoader.Design.cs` (new), `src/Controls/src/Xaml/PublicAPI/{net,netstandard}/PublicAPI.Unshipped.txt` | `Microsoft.Maui.Controls.Xaml.Design.DesignXamlLoader`: loads XAML into a root with the design-time properties, collects every problem instead of stopping, and returns the object created for each element with its line and position; sets `DesignMode.IsDesignModeEnabled` | the MAUI-NT Designer (iceteagroup/MAUI-NT-Designer) needs the object of each XAML element; `XamlLoader` is internal |
| `src/Controls/src/Xaml/{CreateValuesVisitor,ApplyPropertiesVisitor,XamlServiceProvider}.cs` | an element's type is resolved against `XamlLoader.AssemblyFor(rootElement)` instead of `rootElement.GetType().Assembly`: the designer's root assembly for a root `DesignXamlLoader` loaded (kept with the root in a `ConditionalWeakTable`, so a DataTemplate or ControlTemplate inflated later, when its items are realized, resolves the same way), else the root's own assembly as upstream; an application pays one volatile read. With an exception handler (the designer's), a template whose root element could not be created makes null instead of throwing `KeyNotFoundException` from `LoadTemplate` (without a handler the load throws first, as upstream) | the designer loads a page into its MAUI base type, while its unqualified `clr-namespace:` names refer to the project's assembly; a template that fails when its items are realized must not make the document's every layout throw |
| `src/Controls/src/Core/{BindingBase,Binding,TypedBinding,MultiBinding}.cs` (`StringFormatCulture`) | `StringFormat` uses the binding's `ConverterCulture` when it is set | dotnet/maui#41246: it always used the current culture |
| `src/Controls/src/Xaml/{XamlNode,XmlName,XamlParser,XamlLoader,HydrationContext,CreateValuesVisitor,RegisterXNamesVisitor,ApplyPropertiesVisitor,FillResourceDictionariesVisitor}.cs`, `src/Controls/src/Xaml/{InheritedElementsPass,VisualInheritance,XamlLoader.Inheritance}.cs` (new), `src/Controls/src/Xaml/PublicAPI/*/PublicAPI.Unshipped.txt` | visual inheritance ([VISUAL-INHERITANCE.md](VISUAL-INHERITANCE.md)): elements with the name of an element of a base class use the existing object, `x:ChildIndex`; event handlers are looked up from the class of the XAML instead of the type of the object | a XAML class can derive from a XAML class |
| `src/Controls/src/SourceGen/{XamlGenerator,GeneratorHelpers,CodeBehindCodeWriter,InitializeComponentCodeWriter,Descriptors,TrackingNames}.cs`, `src/Controls/src/SourceGen/Visitors/{CreateValuesVisitor,SetFieldsForXNamesVisitor,SetNamescopesAndRegisterNames,SetPropertiesVisitor,SetResourcesVisitor}.cs`, `src/Controls/src/SourceGen/InheritedMarkup.cs` (new), `Controls.SourceGen.csproj`, `AnalyzerReleases.Unshipped.md` | the same in the source generator: no field for an inherited name; errors MAUIX2024 to MAUIX2026 | visual inheritance |
| `src/Controls/src/SourceGen/CodeBehindCodeWriter.cs` | the table of the hot reload event handlers has no initializer | dotnet/maui#42362: the debugger stopped there before the class's own constructor |
| `src/Controls/src/Build.Tasks/{XamlCTask,CreateObjectVisitor,SetNamescopesAndRegisterNamesVisitor,SetPropertiesVisitor,SetResourcesVisitor,BuildException}.cs`, `ErrorMessages.resx`, `InheritedElements.cs` (new) | the same in XamlC; errors XC0068 to XC0070 | visual inheritance |
| `src/Core/src/Layouts/GridLayoutManager.cs`, `src/Controls/src/Core/Layout/Layout.cs` (`LayoutManager` internal) | the last arrange keeps its `GridStructure` and origin (two field writes); internal `ArrangedColumnEdges` and `ArrangedRowEdges` compute the column and row edges from them when asked; `DesignXamlLoader.TryGetGridEdges` reads them | the designer draws a Grid's rails where the last arrange put its tracks; an application allocates nothing for it |
| `src/Core/tests/UnitTests/Core.UnitTests.csproj` | no embedded iOS compatibility string resources and external-backend project files | their tests are removed |
| `src/Controls/src/Core/Layout/FlexLayout.cs`, `src/Core/src/Layouts/FlexLayoutManager.cs` (`IFlexLayoutItemBounds`) | the margin of an item with an explicit size counts once | dotnet/maui#41968; upstream has its own version after 11.0.20 (dotnet/maui#41969) |
| `src/Controls/src/Core/Layout/FlexLayout.cs` (`MeasureNestedLayouts`) | a nested `FlexLayout` is measured | dotnet/maui#42320: with a size of its own it was arranged as 0 x 0, in the wrong place and without its background |
| `src/Core/tests/UnitTests/{LocalizationTests.cs,Handlers/ExternalBackendTargetFrameworkTests.cs}` | deleted | they test the iOS renderers' localized strings and the native target frameworks |
| `src/Graphics/src/Graphics/PathF.cs` (`Equals`) | false for an object that is not a `PathF` | dotnet/maui#42290 |
| `src/Graphics/src/Graphics/PathF.cs` (`Reverse`) | reverses figure by figure and segment by segment | dotnet/maui#42416: arcs and open figures came out wrong |
| `src/Graphics/src/Graphics/PathF.cs` (`InsertLineTo`) | starts an empty path | dotnet/maui#42752: an `ArgumentOutOfRangeException` |
| `src/Controls/tests/SourceGen.UnitTests/{SourceGen.UnitTests.csproj,SourceGeneratorDriver.cs}` | no BlazorWebView reference | BlazorWebView removed |
| `src/Controls/tests/SourceGen.UnitTests/InitializeComponent/UnresolvedType.cs` (`UnresolvedWithClrNamespace`), `XamlHotReloadCrossProjectIsolationTests.cs` (`BlazorPatchDoesNotLeakIntoPlainProjectWithSameAssemblyName`) | test removed | they compile BlazorWebView pages |
| `src/Controls/src/Core/BindableLayout/BindableLayout.cs` | `EmptyViewTemplate` can be a `DataTemplateSelector` | dotnet/maui#40807; upstream has it after 11.0.20 (dotnet/maui#40877) |
| `src/Controls/src/Core/Layout/FlexLayout.cs` (`InitLayoutProperties`) | the `Position` of a nested layout counts when it is set before the layout has a parent | dotnet/maui#42256; upstream has the same fix after 11.0.20 (dotnet/maui#42263) |
| `src/Controls/tests/Xaml.Benchmarks` | deleted | does not build without the upstream SDK's preview features |
| `src/Graphics/src/Graphics/PathF.cs` (`Separate`) | an arc can start a figure | dotnet/maui#42281: a `NullReferenceException` |
| `src/Graphics/src/Graphics/PathF.cs` (`GetBoundsByFlattening`) | only `Bounds` is cached | dotnet/maui#42482: every flatness got the result of the first call |
| `src/Graphics/tests/Graphics.Tests/{Graphics.Tests.csproj,SkiaCanvasTests.cs,SkiaSharpScenarioTests.cs,ImageAssert.cs,TestImages}` | no SkiaSharp; the Skia canvas tests deleted | Graphics.Skia removed (MAUI NT draws with System.Drawing.Managed) |
| `src/Essentials/src/AssemblyInfo/AssemblyInfo.shared.cs` | `InternalsVisibleTo("MauiNt")` | MAUI NT's host sets the Essentials implementations (`SetDefault`, `SetCurrent`, docs/DEVICE.md) |
| `src/Graphics/src/Graphics/AbstractCanvas.cs` | the dashes are prepared again when the stroke size or the dash offset changes | dotnet/maui#42408, dotnet/maui#42484: a line kept the dashes of the one before |
| `src/Graphics/src/Graphics/PictureCanvas.cs` (`ResetState`) | is recorded | dotnet/maui#42748: a picture ignored it |
| `src/Controls/src/Core/Toolbar/Toolbar.cs` | a collected toolbar unsubscribes from its `BarBackground` brush | dotnet/maui#42118: a shared brush kept a handler for each; upstream has it after 11.0.20 (dotnet/maui#42152) |
| `src/Essentials/src/FileSystem/FileSystem.netstandard.cs` | managed folders (XDG data and cache, the user's local application data), packaged files next to the application, content types from the extension, `FileBase` read from its path | the implementation without a native platform is MAUI NT's; `FileResult.OpenReadAsync` threw |
| `src/Graphics/src/Graphics/Text/AttributedTextExtensions.cs` | `CreateParagraphs` counts the characters of a line ending; `CreateParagraphRun` cuts each run to the range | dotnet/maui#42288, dotnet/maui#42296: styles on the wrong characters |
| `src/Graphics/src/Graphics/Text/AttributedTextRunExtensions.cs` (`CalculatedIntersections`) | the shared part of two runs ends where the first of them ends | dotnet/maui#42406: styles on the wrong characters, negative lengths |
| `src/Graphics/src/Graphics/Text/AttributedTextRunExtensions.cs` (`Optimize`) | a run is cut at both ends of the text | dotnet/maui#42728: styles on the wrong characters |
| `src/Essentials/src/Permissions/Permissions.netstandard.cs` | `Permissions.NtStatus` hook; granted without one, `EnsureDeclared` does nothing, no rationale | the platform's permissions (Android, iOS, the browser), a desktop's otherwise |
| `src/Essentials/src/FilePicker/FilePicker.netstandard.watchos.tvos.cs` | the standard file types are extensions | the static file types threw when the type loaded |
| `src/Graphics/src/Graphics/Text/{XmlAttributedTextReader,XmlAttributedTextWriter}.cs` | each result has its own runs; text with a `\r` is written encoded | dotnet/maui#42284, dotnet/maui#42294 |
| `src/Essentials/src/FilePicker/FilePicker.shared.cs` | `GetPlatformFileType` falls back to the WinUI, Mac, Linux and Browser entries, then any | one drawn platform for every operating system: an application's types for other platforms still apply |
| `src/Essentials/src/Types/Location.shared.cs` | the copy constructor copies `Timestamp` | dotnet/maui#42806: a copy got the current time |
| `src/Controls/tests/Xaml.UnitTests/{MockSourceGenerator.cs,AssemblyInfoTests.cs}`, `src/Core/tests/UnitTests/Core.UnitTests.csproj` | the repository root is found by `MAUI-NT.slnx` instead of `Microsoft.Maui.sln` | solution replaced |
| `src/Graphics/src/Graphics/Text/TextAttributesExtensions.cs` | numbers are read in the invariant culture, in which they are written | dotnet/maui#42292: 12.5 became 125 in German |
| `src/Controls/src/Xaml/XamlParser.cs`, `src/Controls/src/Build.Tasks/XmlTypeExtensions.cs` (`ValidateProtectedXmlns`) | MAUI NT's assemblies, by exact simple name (of the assembly's display name; `MauiNt`, `MauiNt.Drawn`, `MauiNt.Modern`, `MauiNt.Themes`, `MauiNt.Sdm`, `MauiNt.Automation`; not any `MauiNt.*`), may map types into MAUI's protected XML namespace | MauiNt.Modern's controls are in MAUI's default namespace (docs/MODERN.md); the source generator accepted them, the runtime XAML parser (the designer's loader) and XamlC refused them |
| `src/Core/src/Hosting/MauiAppBuilder.cs` (and `PublicAPI.Unshipped.txt`), `src/Controls/src/Core/Hosting/AppHostBuilderExtensions.cs` | a static `AppConfigured` event, raised once per builder by `UseMauiApp` after Controls remaps its handler mappers (or by `Build()` if `UseMauiApp` wasn't called) | the NT backend registers itself in an app configured with `UseMauiApp<App>()` alone, as native MAUI's platform heads do |
| `src/Controls/src/Build.Tasks/CompiledMarkupExtensions/StaticResourceExtension.cs` (`TryConvert`) | a string resource converted to a value type is stored unboxed | dotnet/maui#15774: the compiled code was invalid and crashed |
| `src/Controls/src/Core/Shell/ShellUriHandler.cs` (`ConvertToStandardFormat`) | the URI is split at the first `?` only | dotnet/maui#42795: a query value was cut off at a `?` |
| `src/Controls/src/Core/Application/Application.cs` (and `PublicAPI.Unshipped.txt`) | `Application.ThemeMode`, a bindable string, and an internal static hook raised when it changes | the theme is chosen on the application, in App.xaml or at run time, as WPF NT's `Application.ThemeMode` and WinForms NT's `Application.SetTheme`; the NT host applies it |
| `src/Controls/src/Core/Shell/ShellNavigationManager.cs` | `GoToAsync` from another thread is dispatched to the UI thread | dotnet/maui#13538 |
| `src/Controls/src/Core/Shell/Shell.cs` (`OnCurrentItemChanging`) | returns for an item without a current section | dotnet/maui#42450: a `NullReferenceException` |
| `src/Controls/src/Core/Shell/ShellNavigationState.cs` | the query and the fragment stay when generated routes are trimmed | dotnet/maui#42800: they went with the last route |
| `src/Controls/src/Core/Picker/Picker.cs`, `src/Controls/src/Core/BindableObject.cs` (`IsApplyingBindingContext`) | when the `BindingContext` changes, the items and the selection are matched once all the bindings have moved to it | dotnet/maui#41308: the Picker wrote a wrong selection into the old or the new view model |
| `src/Controls/src/Core/Shell/BackButtonBehavior.cs` | `IsEnabled` is coerced with the command's state | dotnet/maui#42449: the command replaced a value from XAML or a binding |
| `src/Controls/src/Core/{Slider/Slider,Stepper/Stepper,BindableObject}.cs` (`IsApplyingBinding`) | the limited value that a view model sends back while the binding writes it doesn't replace the requested one | dotnet/maui#42334: a `Value` bound before `Maximum` was lost |
| `src/Controls/src/Core/Shell/RouteTemplate.cs` (`Parse`) | a colon after the `=` belongs to the default value | dotnet/maui#42803: it was read as a constraint |
| `src/Controls/src/Core/BindableProperty.cs` | a binding turns a value into text in `CurrentCulture` (upstream: `CurrentUICulture`) | dotnet/maui#42265: the text is read back in `CurrentCulture`, so 2.75 became 275 |
| `src/Controls/src/Core/Window/Window.cs` (and `PublicAPI.Unshipped.txt`) | the `Window.Closing` event, which can cancel, and the internal `SendClosing` the host calls | .NET MAUI has no way to keep a window open: unsaved work was lost when the window was closed |
| `src/Controls/src/Core/TitleBar/TitleBar.cs` (`BuildDefaultTemplate`) | the space for the window buttons is on the left on macOS, found at run time | upstream chooses it with `#if MACCATALYST`; MAUI NT has one build for every desktop |
| `src/Controls/src/Core/Shell/RouteTemplate.cs` (`SatisfiesConstraint`) | `int` and `long` are parsed in the invariant culture | dotnet/maui#42807: `-7` did not match in Persian |
| `src/Controls/src/Core/Window/Window.cs`, `src/Controls/src/Core/Page/Page.cs` (`FlushPendingActions`) | the dialogs that the first pages of a window ask for in their constructor or `OnAppearing` are shown when the window's page gets its handler | dotnet/maui#12970: they were never shown |
| `src/Controls/src/BindingSourceGen/{Setter,PathPart,PathParser}.cs` | the setter of a getter that ends in a cast assigns to the member before it | dotnet/maui#42315: it assigned a local variable, and the edit was lost |
| `src/Controls/src/BindingSourceGen/{AccessExpressionBuilder,Setter,PathParser,PathPart,BindingCodeWriter}.cs` (`IndexLiteral`), `src/Controls/src/SourceGen/CompiledBindingMarkup.cs` | the constant key of an indexer is written as C# of its own type, also in the name of the property that is watched; for an enum that name has its member (`Item[Child]`) | dotnet/maui#42378: keys other than `int` and simple strings failed; dotnet/maui#42780: a binding with an enum key didn't follow the source |
| `src/Controls/src/BindingSourceGen/EquatableArray.cs` | `Equals(object)` calls the typed `Equals` | dotnet/maui#42802: a stack overflow |
| `src/Controls/src/Core/HybridWebView/HybridWebView.cs` (and `PublicAPI.Unshipped.txt`), `src/Controls/src/Core/Properties/AssemblyInfo.cs` | `HybridWebView.AddUserScript`, `RemoveUserScript`, `Navigate`, `SetZoom` and `SetBackgroundColor`, sent to the handler as commands; what was set before the handler connected is kept for it (`InternalsVisibleTo("MauiNt.Drawn")`) | applications reached these operations by reflection on MAUI NT's internal web view, which Native AOT trims |
| `src/Controls/src/Core/WebView/WebView.cs`, `src/Controls/src/Core/HybridWebView/HybridWebView.cs` (and `PublicAPI.Unshipped.txt`), `src/Controls/src/Core/WebView/WebViewPermissionRequestedEventArgs.cs` (new) | the `PermissionRequested` event of both views, and the internal `SendPermissionRequested` the handlers call | .NET MAUI gives an application no say when a page asks for the clipboard, the microphone or the camera |
| `src/Controls/src/Core/Shapes/Shape.cs` (`TransformPathForBounds`, `MeasureOverride`) | upstream's `#if PLATFORM` code that scales a path to its bounds is kept; `Uniform` is measured with the requested size | dotnet/maui#7118; for the measurement compare dotnet/maui#42205 |
| `src/Controls/src/Core/{BindableObject,Binding,BindingBase,BindingExpression,TypedBinding}.cs`, `src/Controls/src/Core/SourceRead.cs` (new), `src/Controls/tests/Xaml.UnitTests/BindingDiagnosticsInvalidTwoWayBinding.xaml.cs` (`TestSourceGen` expects the missing setter reported at the first change) | a value that a TwoWay binding set on its target goes back to the source only when it differs from what the source has (converted, formatted, coerced), and never to another source | dotnet/maui#42156, dotnet/maui#42275 |
| `src/Controls/src/Core/{BindableObject,BindableProperty,SourceRead,DatePicker/DatePicker,Menu/MenuItem,Picker/Picker,RefreshView/RefreshView,VisualElement/VisualElement}.cs` | a value that the target of a TwoWay binding coerces goes back to the source also when the target already had it. Not for the properties marked with `KeepSourceValue`, whose coerced value depends on the control's state (`Picker.SelectedIndex`, `IsEnabled`, `InputTransparent`, `IsRefreshing`, `IsRefreshEnabled`) or drops the time (`DatePicker.Date`); Microsoft's dotnet/maui#42395 writes those back too | dotnet/maui#42276 |
| `src/Core/src/RuntimeFeature.cs`, `src/Controls/src/Build.Tasks/nuget/buildTransitive/netstandard2.0/Microsoft.Maui.Controls.targets` | `RuntimeFeature.AreMobileContextFlyoutsEnabled` (the `MauiEnableMobileContextFlyouts` MSBuild property) and `RuntimeFeature.IsAndroidContextFlyoutKeyTrackingEnabled`, as dotnet/maui main has them (#40482, #41332) | MAUI NT's context flyouts (`MgContextFlyouts`) honor the same switches as .NET MAUI's |
| `src/Controls/src/Core/Element/Element.cs` | the properties whose handler update is pending are kept per thread, not in a `HashSet` per element | dotnet/maui#37441: setting properties from several threads corrupted it |
| `src/Controls/src/Core/Platform/ModalNavigationManager/ModalNavigationManager.cs` | a modal page pushed or popped while another one is being popped waits until that pop has finished | dotnet/maui#41256: the platform dismissed the wrong page |
| `src/Controls/src/Core/VisualElement/VisualElement.cs` (`UpdateEffectiveVisibility`, `KeepsShown`) | a view can stay shown, and in the layout, after its `IsVisible` became false | Motion's exit animations (docs/MODERN.md) |

## Designer hooks in MAUI NT's own files

MAUI NT's own files (`src/NT/`) are not upstream files, but the hooks the MAUI-NT Designer needs are listed here so
they are kept when those files change.

| File | Change | Reason |
|---|---|---|
| `src/NT/MauiNt.Drawn/Platform/IMgTextBaseline.cs` (new), `src/NT/MauiNt.Drawn/Controls/{MgLabelView,MgTextBoxView,MgButtonView,MgPickers}.cs` | `IMgTextBaseline.FirstBaseline`: the baseline of the first line of text a Label, Entry, Editor, Button or picker field draws, in its own coordinates, from the same text layout it draws | the designer's baseline snaplines align text the way MAUI NT draws it |
| `src/NT/MauiNt/Essentials/NtDeviceState.cs` (`NtDeviceInfo.Idiom`) | `MAUINT_DEVICE_IDIOM` overrides the idiom, as `MAUINT_DEVICE_PLATFORM` overrides the platform | the designer previews a page as a phone, a tablet or a desktop (OnIdiom, `DeviceInfo.Idiom`) |
| `src/NT/MauiNt.Drawn/Controls/{MgTabBar,MgMenuBar,MgNavigationBar}.cs`, `src/NT/MauiNt.Drawn/Handlers/ShellHandler.cs` (`MgShellFlyoutList`) | `MgTabBar.TabBounds(index)`, `MgMenuBarView.TitleBounds(index)`, `MgNavigationBar.ToolbarItemView(item)` and `TitleView`, `MgShellFlyoutList.RowBounds(element)`: where a tab, a menu title, a toolbar item's button and a flyout row are drawn, in the view's own coordinates (read-only) | the designer lays out Shell's items, sections and contents, a TabbedPage's pages, toolbar and menu bar items at the chrome MAUI NT draws for them, so they are selected there (page roots) |
| `src/NT/MauiNt.Drawn/Handlers/NavigationPageHandler.cs` (`MgTransitions`) | `SlideIn` and `FadeIn` put the page where it ends at once under `MgAccessibilitySettings.ReduceMotion`, as the settings' documentation says the drawn transitions do | the designer sets ReduceMotion and draws no animation frames: a Shell or TabbedPage tab it switches to stayed at opacity 0 |
| `src/NT/MauiNt.Drawn/Platform/MgRoot.cs` | `MgRoot.PaintsBackground` (true by default): when false, `RecordFrame` and `RecordViewport` leave the window transparent instead of drawing the theme's background | the designer draws extension adorners (a design assembly's `AdornerProvider`) in a window of their own and sends them as a transparent layer above the document |
| `src/NT/MauiNt.Sdm/{SdmShadow,SdmCanvas,SdmPlatform}.cs` | a drop shadow's blur is clamped (sigma 100) and its working buffers are pooled; a shadow larger than 16M pixels with its margins is blurred at 1/2, 1/3... of the resolution and drawn scaled up (bilinear) instead of not at all; only a caster over 64M pixels has no shadow. Shadows of normal size take the same path as before | the designer renders a whole page at once (a large artboard, a high zoom): a wide blur over it allocated without bound, and a cap that skipped the shadow made it vanish |
| `src/NT/MauiNt/MauiNt.csproj` | `InternalsVisibleTo("MauiNT.Designer.SurfaceHost")` | the designer's surface host runs MAUI NT itself: a `NtMauiApplication` of its own on the headless platform, a `NtWindowHost` per document (its `MgRoot` is what the designer renders and hit-tests), posts to `NtUiLoop`. Apps don't see the host classes; only the designer's host does (by simple name: the assemblies are not strong-named) |
| `src/Core/src/Properties/AssemblyInfo.cs` | `InternalsVisibleTo("MauiNt.Suite")` | the controls of IceTeaGroup.MAUI-NT.Suite name their handler themselves (`ElementHandlerAttribute`, internal upstream), so that an application registers nothing (docs/SUITE.md) |
