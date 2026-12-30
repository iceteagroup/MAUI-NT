using System;
using System.IO;
using System.Threading.Tasks;
using Xunit;

namespace Microsoft.Maui.Graphics.Tests;

// A picture is read from where the stream is, as from any other stream (dotnet/maui#42404)
public class PictureReaderStreamTests
{
	class Reader : IPictureReader
	{
		public byte[] Bytes { get; private set; }

		public IPicture Read(byte[] data)
		{
			Bytes = data;
			return null;
		}
	}

	class OtherStream(byte[] data) : MemoryStreamWrapper(data);

	static Stream Open(bool memory, int position)
	{
		Stream stream = memory ? new MemoryStream([1, 2, 3, 4]) : new OtherStream([1, 2, 3, 4]);
		stream.Position = position;
		return stream;
	}

	[Theory]
	[InlineData(true, 0, new byte[] { 1, 2, 3, 4 })]
	[InlineData(true, 2, new byte[] { 3, 4 })]
	[InlineData(true, 4, new byte[0])]
	[InlineData(false, 0, new byte[] { 1, 2, 3, 4 })]
	[InlineData(false, 2, new byte[] { 3, 4 })]
	public async Task ReadsTheRest(bool memory, int position, byte[] expected)
	{
		var reader = new Reader();

		using var stream = Open(memory, position);
		reader.Read(stream);
		Assert.Equal(expected, reader.Bytes);
		Assert.Equal(4, stream.Position);

		using var asyncStream = Open(memory, position);
		await reader.ReadAsync(asyncStream);
		Assert.Equal(expected, reader.Bytes);
		Assert.Equal(4, asyncStream.Position);
		Assert.True(asyncStream.CanRead);
	}

	[Fact]
	public async Task ChecksItsArguments()
	{
		Assert.Throws<ArgumentNullException>(() => new Reader().Read((Stream)null));
		Assert.Throws<ArgumentNullException>(() => ((IPictureReader)null).Read(new MemoryStream()));
		await Assert.ThrowsAsync<ArgumentNullException>(() => new Reader().ReadAsync(null));
		await Assert.ThrowsAsync<ArgumentNullException>(() => ((IPictureReader)null).ReadAsync(new MemoryStream()));
	}

	// A stream that isn't a MemoryStream
	class MemoryStreamWrapper(byte[] data) : Stream
	{
		readonly MemoryStream _inner = new(data);
		public override bool CanRead => true;
		public override bool CanSeek => true;
		public override bool CanWrite => false;
		public override long Length => _inner.Length;
		public override long Position { get => _inner.Position; set => _inner.Position = value; }
		public override void Flush() { }
		public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);
		public override long Seek(long offset, SeekOrigin origin) => _inner.Seek(offset, origin);
		public override void SetLength(long value) => throw new NotSupportedException();
		public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
	}
}
