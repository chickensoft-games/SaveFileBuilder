namespace Chickensoft.SaveFileBuilder.Tests;

using System.IO.Compression;
using Chickensoft.SaveFileBuilder.Compression;
using Chickensoft.SaveFileBuilder.IO;
using Chickensoft.SaveFileBuilder.Serialization;

public class SaveFileAsyncTest
{
  private CancellationToken CancellationToken { get; }

  public Mock<IAsyncStreamIO> MockAsyncIO { get; set; }
  public Mock<IAsyncStreamSerializer> MockAsyncSerializer { get; set; }
  public Mock<IStreamCompressor> MockCompressor { get; set; }

  public SaveFile SaveFile { get; set; }

  public SaveFileAsyncTest(ITestContextAccessor testContextAccessor)
  {
    CancellationToken = testContextAccessor.Current.CancellationToken;

    MockAsyncIO = new Mock<IAsyncStreamIO>();
    MockAsyncSerializer = new Mock<IAsyncStreamSerializer>();
    MockCompressor = new Mock<IStreamCompressor>();

    SaveFile = new SaveFile(MockAsyncIO.Object, MockAsyncSerializer.Object, MockCompressor.Object);
  }

  [Fact]
  public void CanSaveSynchronously_IsFalse() => SaveFile.CanSaveSynchronously.ShouldBeFalse();

  [Fact]
  public void Save_ThrowsSynchronousOperationException() => Should.Throw<SynchronousOperationException>(() => SaveFile.Save("test"));

  [Fact]
  public void Load_ThrowsSynchronousOperationException() => Should.Throw<SynchronousOperationException>(SaveFile.Load<string>);

  [Fact]
  public void Exists_ThrowsSynchronousOperationException() => Should.Throw<SynchronousOperationException>(() => SaveFile.Exists());

  [Fact]
  public void Delete_ThrowsSynchronousOperationException() => Should.Throw<SynchronousOperationException>(SaveFile.Delete);

  [Fact]
  public void Constructor_WithIStreamIOAndIAsyncStreamSerializer_CreatesInstanceSuccessfully()
  {
    // Arrange
    var mockStreamIO = new Mock<IStreamIO>();
    var mockAsyncSerializer = new Mock<IAsyncStreamSerializer>();

    // Act
    var saveFile = new SaveFile(mockStreamIO.Object, mockAsyncSerializer.Object, MockCompressor.Object);

    // Assert
    saveFile.ShouldNotBeNull();
  }

  [Fact]
  public void Constructor_WithIAsyncStreamIOAndIStreamSerializer_CreatesInstanceSuccessfully()
  {
    // Arrange
    var mockAsyncStreamIO = new Mock<IAsyncStreamIO>();
    var mockSerializer = new Mock<IStreamSerializer>();

    // Act
    var saveFile = new SaveFile(mockAsyncStreamIO.Object, mockSerializer.Object, MockCompressor.Object);

    // Assert
    saveFile.ShouldNotBeNull();
  }

  [Fact]
  public async Task SaveAsync_WritesCompressesAndSerializes()
  {
    // Arrange
    MemoryStream? ioStream = null;
    var compressionStream = new MemoryStream();

    MockCompressor.Setup(compressor => compressor.Compress(It.IsAny<MemoryStream>(), It.IsAny<CompressionLevel>(), true)).Callback<Stream, CompressionLevel, bool>((stream, _, _) => ioStream = (MemoryStream)stream).Returns(compressionStream).Verifiable();
    MockAsyncSerializer.Setup(serializer => serializer.SerializeAsync(compressionStream, "test", typeof(string), CancellationToken)).Verifiable();
    MockAsyncIO.Setup(io => io.WriteAsync(It.Is<Stream>(stream => ioStream == stream), CancellationToken)).Verifiable();

    // Act
    await SaveFile.SaveAsync("test", cancellationToken: CancellationToken);

    // Assert
    MockCompressor.Verify();
    MockAsyncSerializer.Verify();
    MockAsyncIO.Verify();
  }

  [Fact]
  public async Task SaveAsync_CompressorIsNull_WritesAndSerializesWithoutCompressing()
  {
    // Arrange
    SaveFile = new SaveFile(MockAsyncIO.Object, MockAsyncSerializer.Object, null);

    MemoryStream? ioStream = null;
    MockAsyncSerializer.Setup(serializer => serializer.SerializeAsync(It.IsAny<MemoryStream>(), "test", typeof(string), CancellationToken)).Callback<Stream, object?, Type, CancellationToken>((stream, _, _, _) => ioStream = (MemoryStream)stream).Returns(Task.CompletedTask).Verifiable();
    MockAsyncIO.Setup(io => io.WriteAsync(It.Is<Stream>(stream => ioStream == stream), CancellationToken)).Verifiable();

    // Act
    await SaveFile.SaveAsync("test", cancellationToken: CancellationToken);

    // Assert
    MockAsyncSerializer.Verify();
    MockAsyncIO.Verify();
  }

  [Fact]
  public async Task SaveAsync_CompressionLevel_UsedByCompressor()
  {
    // Arrange
    MockCompressor.Setup(compressor => compressor.Compress(It.IsAny<Stream>(), CompressionLevel.Fastest, true)).Verifiable();

    // Act
    await SaveFile.SaveAsync("test", CompressionLevel.Fastest, CancellationToken);

    // Assert
    MockCompressor.Verify();
  }

  [Fact]
  public async Task SaveAsync_WhenSerializationFails_WriteIsNeverCalled()
  {
    // Arrange
    MockAsyncSerializer.Setup(serializer => serializer.SerializeAsync(It.IsAny<Stream>(), It.IsAny<object>(), It.IsAny<Type>(), CancellationToken))
      .Throws<InvalidOperationException>();

    // Act
    await Should.ThrowAsync<SaveException>(
      () => SaveFile.SaveAsync("test", cancellationToken: CancellationToken).AsTask()
    );

    // Assert
    MockAsyncIO.Verify(io => io.WriteAsync(It.IsAny<Stream>()), Times.Never);
  }

  [Fact]
  public async Task LoadAsync_ReadsDecompressesAndDeserializes()
  {
    // Arrange
    var ioStream = new MemoryStream();
    var decompressionStream = new MemoryStream();

    MockAsyncIO.Setup(io => io.ReadAsync(CancellationToken)).ReturnsAsync(ioStream).Verifiable();
    MockCompressor.Setup(compressor => compressor.Decompress(ioStream, false)).Returns(decompressionStream).Verifiable();
    MockAsyncSerializer.Setup(serializer => serializer.DeserializeAsync(decompressionStream, typeof(string), CancellationToken)).ReturnsAsync("test").Verifiable();

    // Act
    var data = await SaveFile.LoadAsync<string>(CancellationToken);

    // Assert
    MockAsyncIO.Verify();
    MockCompressor.Verify();
    MockAsyncSerializer.Verify();
    data.ShouldBe("test");
  }

  [Fact]
  public async Task LoadAsync_CompressorIsNull_ReadsAndDeserializesWithoutDecompressing()
  {
    // Arrange
    SaveFile = new SaveFile(MockAsyncIO.Object, MockAsyncSerializer.Object, null);

    var ioStream = new MemoryStream();
    MockAsyncIO.Setup(io => io.ReadAsync(CancellationToken)).ReturnsAsync(ioStream).Verifiable();
    MockAsyncSerializer.Setup(serializer => serializer.DeserializeAsync(ioStream, typeof(string), CancellationToken)).ReturnsAsync("test").Verifiable();

    // Act
    var data = await SaveFile.LoadAsync<string>(CancellationToken);

    // Assert
    MockAsyncIO.Verify();
    MockAsyncSerializer.Verify();
    data.ShouldBe("test");
  }

  [Fact]
  public async Task LoadAsync_DataIsNull_DoesNotSetChunkData()
  {
    // Arrange
    MockAsyncSerializer.Setup(serializer => serializer.DeserializeAsync(It.IsAny<Stream>(), It.IsAny<Type>(), CancellationToken)).ReturnsAsync((string?)null).Verifiable();

    // Act
    var data = await SaveFile.LoadAsync<string>(CancellationToken);

    // Assert
    MockAsyncSerializer.Verify();
    data.ShouldBeNull();
  }

  [Fact]
  public void LoadAsync_WhenExceptionIsThrown_ThrowsLoadException()
  {
    MockAsyncIO.Setup(io => io.ReadAsync(CancellationToken)).Throws<Exception>();
    Should.Throw<LoadException>(() => SaveFile.LoadAsync<string>(cancellationToken: CancellationToken).AsTask());
  }

  [Fact]
  public async Task ExistsAsync_ReturnsIOStreamExistsAsyncResult()
  {
    // Arrange
    MockAsyncIO.Setup(io => io.ExistsAsync(CancellationToken)).ReturnsAsync(true).Verifiable();

    // Act
    var result = await SaveFile.ExistsAsync(cancellationToken: CancellationToken);

    // Assert
    MockAsyncIO.Verify();
    result.ShouldBeTrue();
  }

  [Fact]
  public async Task DeleteAsync_CallsIOStreamDeleteAsync()
  {
    // Arrange
    MockAsyncIO.Setup(io => io.DeleteAsync(CancellationToken)).ReturnsAsync(true).Verifiable();

    // Act
    var result = await SaveFile.DeleteAsync(cancellationToken: CancellationToken);

    // Assert
    MockAsyncIO.Verify();
    result.ShouldBeTrue();
  }
}
