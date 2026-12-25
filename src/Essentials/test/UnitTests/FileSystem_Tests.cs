using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Maui.Storage;
using Xunit;

namespace Tests
{
	public class FileSystem_Tests
	{
		[Fact]
		public void AppDataDirectory_Is_An_Existing_Folder()
		{
			// MAUI NT implements IFileSystem without a native platform (FileSystem.netstandard.cs).
			var path = FileSystem.AppDataDirectory;

			Assert.True(Path.IsPathRooted(path), path);
			Assert.True(Directory.Exists(path), path);
		}

		[Fact]
		public async Task OpenAppPackageFileAsync_Opens_A_File_Next_To_The_App()
		{
			var name = $"{Guid.NewGuid():N}.txt";
			var path = Path.Combine(AppContext.BaseDirectory, name);
			File.WriteAllText(path, "packaged");
			try
			{
				using var reader = new StreamReader(await FileSystem.OpenAppPackageFileAsync(name));
				Assert.Equal("packaged", await reader.ReadToEndAsync());
			}
			finally
			{
				File.Delete(path);
			}
		}

		[Fact]
		public async Task OpenAppPackageFileAsync_Throws_When_The_File_Is_Missing()
		{
			await Assert.ThrowsAsync<FileNotFoundException>(() => FileSystem.OpenAppPackageFileAsync("missing.txt"));
		}

		[Theory]
		[InlineData(null, "")]
		[InlineData("", "")]
		[InlineData(".", ".")]
		[InlineData(".txt", ".txt")]
		[InlineData("*.txt", ".txt")]
		[InlineData("*.*", ".*")]
		[InlineData("txt", ".txt")]
		[InlineData("test.txt", ".test.txt")]
		[InlineData("test.", ".test.")]
		[InlineData("....txt", ".txt")]
		[InlineData("******txt", ".txt")]
		[InlineData("******.txt", ".txt")]
		[InlineData("******.......txt", ".txt")]
		public void Extensions_Clean_Correctly_Cleans_Extensions(string input, string output)
		{
			var cleaned = FileExtensions.Clean(input);

			Assert.Equal(output, cleaned);
		}
	}
}
