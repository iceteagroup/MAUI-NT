using System;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;
using Microsoft.CodeAnalysis.Text;
using Microsoft.Maui.Controls.SourceGen;
using Xunit;

using static Microsoft.Maui.Controls.Xaml.UnitTests.SourceGen.SourceGeneratorDriver;

namespace Microsoft.Maui.Controls.Xaml.UnitTests.SourceGen;

// The debugger's first stop in a XAML class is its own constructor, not generated code (dotnet/maui#42362)
[Collection("XamlHotReloadTests")]
public class Maui42362Tests : SourceGenTestsBase
{
	private record AdditionalXamlFile(string Path, string Content)
		: AdditionalFile(Text: SourceGeneratorDriver.ToAdditionalText(Path, Content), Kind: "Xaml", RelativePath: Path, TargetPath: null, ManifestResourceName: null, TargetFramework: null, NoWarn: null, EnableIncrementalHotReload: true);

	public Maui42362Tests() => XamlHotReloadState.Reset();

	[Fact]
	public void ConstructorStopsOnlyInItsOwnFile()
	{
		const string xaml = """
			<ContentPage xmlns="http://schemas.microsoft.com/dotnet/2021/maui"
			             xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml"
			             x:Class="Test.TestPage">
				<Button x:Name="button" Clicked="OnClicked" />
			</ContentPage>
			""";
		const string code = """
			namespace Test;

			public partial class TestPage : Microsoft.Maui.Controls.ContentPage
			{
				public TestPage()
				{
					InitializeComponent();
				}

				void OnClicked(object sender, System.EventArgs e) { }
			}
			""";

		var compilation = CreateMauiCompilation()
			.WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optimizationLevel: OptimizationLevel.Debug))
			.AddSyntaxTrees(CSharpSyntaxTree.ParseText(SourceText.From(code, System.Text.Encoding.UTF8), path: "TestPage.xaml.cs"));
		var result = RunGenerator<XamlGenerator>(compilation, new AdditionalXamlFile("TestPage.xaml", xaml));
		var trees = result.GeneratedTrees.Select(tree =>
			CSharpSyntaxTree.ParseText(SourceText.From(tree.ToString(), System.Text.Encoding.UTF8), path: tree.FilePath));
		var output = compilation.AddSyntaxTrees(trees);
		Assert.Contains("__GetXamlEventHandlers_", string.Concat(output.SyntaxTrees), StringComparison.Ordinal);

		using var assembly = new MemoryStream();
		using var symbols = new MemoryStream();
		var emitted = output.Emit(assembly, symbols, options: new EmitOptions(debugInformationFormat: DebugInformationFormat.PortablePdb));
		Assert.True(emitted.Success, string.Join(Environment.NewLine, emitted.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));

		assembly.Position = symbols.Position = 0;
		using var peReader = new System.Reflection.PortableExecutable.PEReader(assembly);
		using var pdbProvider = MetadataReaderProvider.FromPortablePdbStream(symbols);
		var metadata = peReader.GetMetadataReader();
		var pdb = pdbProvider.GetMetadataReader();
		var type = metadata.TypeDefinitions.Select(metadata.GetTypeDefinition).Single(t => metadata.GetString(t.Name) == "TestPage");
		var constructor = type.GetMethods().Single(m => metadata.GetString(metadata.GetMethodDefinition(m).Name) == ".ctor");
		var files = pdb.GetMethodDebugInformation(constructor).GetSequencePoints()
			.Where(point => !point.IsHidden)
			.Select(point => pdb.GetString(pdb.GetDocument(point.Document).Name))
			.Distinct();

		Assert.Equal(new[] { "TestPage.xaml.cs" }, files);
	}
}
