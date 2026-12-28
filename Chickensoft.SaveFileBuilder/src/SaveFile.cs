namespace Chickensoft.SaveFileBuilder;

using System;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Chickensoft.SaveFileBuilder.Compression;
using Chickensoft.SaveFileBuilder.IO;
using Chickensoft.SaveFileBuilder.Serialization;

#if NET5_0_OR_GREATER
using System.Diagnostics.CodeAnalysis;
#endif

/// <summary>Represents a save file that manages input / output, serialization and compression.</summary>
public interface ISaveFile
{
  /// <summary>Gets a value indicating whether file can save / load using a synchronous operation.</summary>
  /// <remarks>If <see langword="false"/>, attempts to save / load synchronously may not be supported and could result in an exception or undefined behavior. Check this property before invoking synchronous save / load methods to ensure compatibility.</remarks>
  bool CanSaveSynchronously { get; }

  /// <inheritdoc cref="SaveAsync{TData}(TData, CompressionLevel, CancellationToken)" />
  /// <exception cref="SynchronousOperationException" />
  void Save<TData>(TData data, CompressionLevel compressionLevel = default);

  /// <inheritdoc cref="LoadAsync{TData}(CancellationToken)" />
  /// <exception cref="SynchronousOperationException" />
  TData? Load<TData>();

  /// <inheritdoc cref="ExistsAsync(CancellationToken)" />
  /// <exception cref="SynchronousOperationException" />
  bool Exists();

  /// <inheritdoc cref="DeleteAsync(CancellationToken)" />
  /// <exception cref="SynchronousOperationException" />
  void Delete();

  /// <summary>Saves data to the save file.</summary>
  /// <typeparam name="TData">The type of the data to save. This can be any type that the serializer can handle.</typeparam>
  /// <param name="data">The data to save.</param>
  /// <param name="compressionLevel">Compression level whether to emphasize speed or efficiency when compressing.</param>
  /// <param name="cancellationToken">A cancellation token that can be used to cancel the asynchronous save operation.</param>
  /// <exception cref="SaveException" />
  ValueTask SaveAsync<TData>(TData data, CompressionLevel compressionLevel = default, CancellationToken cancellationToken = default);

  /// <summary>Loads data from the save file.</summary>
  /// <typeparam name="TData">The type of the data to load. This can be any type that the serializer can handle.</typeparam>
  /// <param name="cancellationToken">A cancellation token that can be used to cancel the asynchronous load operation.</param>
  /// <returns>The loaded data, or <see langword="null"/> if the save file does not exist or deserialization fails.</returns>
  /// <exception cref="LoadException" />
  ValueTask<TData?> LoadAsync<TData>(CancellationToken cancellationToken = default);

  /// <summary>Determines whether the save file exists.</summary>
  /// <param name="cancellationToken">A cancellation token that can be used to cancel the asynchronous exists operation.</param>
  /// <returns><see langword="true"/> if the save file exists; otherwise, <see langword="false"/>.</returns>
  ValueTask<bool> ExistsAsync(CancellationToken cancellationToken = default);

  /// <summary>Deletes the save file.</summary>
  /// <param name="cancellationToken">A cancellation token that can be used to cancel the asynchronous delete operation.</param>
  /// <returns><see langword="true"/> if the save file was deleted; otherwise, <see langword="false"/>.</returns>
  ValueTask<bool> DeleteAsync(CancellationToken cancellationToken = default);
}

/// <inheritdoc cref="ISaveFile"/>
public partial class SaveFile : ISaveFile
{
  internal static class Suppressions
  {
    public static class IDE0370
    {
      public const string CATEGORY = "Style";
      public const string CHECK_ID = "IDE0370:Remove unnecessary suppression";
      public const string JUSTIFICATION = "Suppression required for compatibility with .net standard 2.1.";
    }
  }

  /// <inheritdoc />
#if NET5_0_OR_GREATER
  [MemberNotNullWhen(true, nameof(_io), nameof(_serializer))]
#endif
  public bool CanSaveSynchronously => _io is not null && _serializer is not null;

  private static SynchronousOperationException GetSynchronousOperationException()
    => new($"Synchronous operation is not allowed because either the {nameof(IStreamIO)} or the {nameof(IStreamSerializer)} of the {nameof(SaveFile)} is null.");

  private static SaveException GetSaveException(Exception innerException)
    => new("Something went wrong during saving, the data has not been saved. Check the innerException for cause.", innerException);

  private static LoadException GetLoadException(Exception innerException)
    => new("Something went wrong during loading, the data has not been loaded. Check the innerException for cause.", innerException);

  private readonly IStreamIO? _io;
  private readonly IAsyncStreamIO? _asyncIO;
  private readonly IStreamSerializer? _serializer;
  private readonly IAsyncStreamSerializer? _asyncSerializer;
  private readonly IStreamCompressor? _compressor;

  /// <inheritdoc cref="ISaveFile"/>
  /// <param name="io">Input/output source which the save file reads from and writes to.</param>
  /// <param name="asyncIO">Input/output source which the save file reads from and writes to asynchronously.</param>
  /// <param name="serializer">Serializer which the save file uses to serialize and deserialize data.</param>
  /// <param name="asyncSerializer">Serializer which the save file uses to serialize and deserialize data asynchronously.</param>
  /// <param name="compressor">Compressor which the save file uses to compress and decompress data.</param>
  private SaveFile(
    IStreamIO? io,
    IAsyncStreamIO? asyncIO,
    IStreamSerializer? serializer,
    IAsyncStreamSerializer? asyncSerializer,
    IStreamCompressor? compressor
  )
  {
    _io = io;
    _asyncIO = asyncIO;
    _serializer = serializer;
    _asyncSerializer = asyncSerializer;
    _compressor = compressor;
  }

  /// <inheritdoc cref="SaveFile(IStreamIO?, IAsyncStreamIO?, IStreamSerializer?, IAsyncStreamSerializer?, IStreamCompressor?)" />
  public SaveFile(
    IStreamIO io,
    IStreamSerializer serializer,
    IStreamCompressor? compressor = null
  ) : this(io, io as IAsyncStreamIO, serializer, serializer as IAsyncStreamSerializer, compressor)
  { }

  /// <inheritdoc cref="SaveFile(IStreamIO?, IAsyncStreamIO?, IStreamSerializer?, IAsyncStreamSerializer?, IStreamCompressor?)" />
  public SaveFile(
    IStreamIO io,
    IAsyncStreamSerializer asyncSerializer,
    IStreamCompressor? compressor = null
  ) : this(io, io as IAsyncStreamIO, asyncSerializer as IStreamSerializer, asyncSerializer, compressor)
  { }

  /// <inheritdoc cref="SaveFile(IStreamIO?, IAsyncStreamIO?, IStreamSerializer?, IAsyncStreamSerializer?, IStreamCompressor?)" />
  public SaveFile(
    IAsyncStreamIO asyncIO,
    IStreamSerializer serializer,
    IStreamCompressor? compressor = null
  ) : this(asyncIO as IStreamIO, asyncIO, serializer, serializer as IAsyncStreamSerializer, compressor)
  { }

  /// <inheritdoc cref="SaveFile(IStreamIO?, IAsyncStreamIO?, IStreamSerializer?, IAsyncStreamSerializer?, IStreamCompressor?)" />
  public SaveFile(
    IAsyncStreamIO asyncIO,
    IAsyncStreamSerializer asyncSerializer,
    IStreamCompressor? compressor = null
  ) : this(asyncIO as IStreamIO, asyncIO, asyncSerializer as IStreamSerializer, asyncSerializer, compressor)
  { }

  /// <inheritdoc />
#if NET5_0_OR_GREATER
  [SuppressMessage(Suppressions.IDE0370.CATEGORY, Suppressions.IDE0370.CHECK_ID, Justification = Suppressions.IDE0370.JUSTIFICATION)]
#endif
  public void Save<TData>(TData data, CompressionLevel compressionLevel = default)
  {
    if (!CanSaveSynchronously)
    {
      throw GetSynchronousOperationException();
    }

    try
    {
      // Create a memory stream to hold the serialized and compressed data.
      // If any of the operations fail, the buffer will be disposed of and the underlying I/O source will not be affected.
      using var buffer = new MemoryStream();
      using (var compressionStream = _compressor?.Compress(buffer, compressionLevel, true))
      {
        _serializer!.Serialize(compressionStream ?? buffer, data);
      }
      buffer.Position = 0;

      // Write the buffer to the underlying I/O source.
      _io!.Write(buffer);
    }
    catch (Exception ex)
    {
      throw GetSaveException(ex);
    }
  }

  /// <inheritdoc />
#if NET5_0_OR_GREATER
  [SuppressMessage(Suppressions.IDE0370.CATEGORY, Suppressions.IDE0370.CHECK_ID, Justification = Suppressions.IDE0370.JUSTIFICATION)]
#endif
  public TData? Load<TData>()
  {
    if (!CanSaveSynchronously)
    {
      throw GetSynchronousOperationException();
    }

    try
    {
      using var ioStream = _io!.Read();
      using var decompressionStream = _compressor?.Decompress(ioStream);
      return _serializer!.Deserialize<TData>(decompressionStream ?? ioStream);
    }
    catch (Exception ex)
    {
      throw GetLoadException(ex);
    }
  }

  /// <inheritdoc />
  public bool Exists() => _io is not null ? _io.Exists() : throw GetSynchronousOperationException();

  /// <inheritdoc />
  public void Delete()
  {
    if (_io is null)
    {
      throw GetSynchronousOperationException();
    }

    _io.Delete();
  }

  /// <inheritdoc />
  public async ValueTask SaveAsync<TData>(TData data, CompressionLevel compressionLevel = default, CancellationToken cancellationToken = default)
  {
    try
    {

      // Create a memory stream to hold the serialized and compressed data.
      // If any of the operations fail, the buffer will be disposed of and the underlying I/O source will not be affected.
      await using var buffer = new MemoryStream();
      await using (var compressionStream = _compressor?.Compress(buffer, compressionLevel, true))
      {
        if (_asyncSerializer is not null)
        {
          await _asyncSerializer.SerializeAsync(compressionStream ?? buffer, data, cancellationToken);
        }
        else
        {
          _serializer!.Serialize(compressionStream ?? buffer, data);
        }
      }
      buffer.Position = 0;

      // Write the buffer to the underlying I/O source, either synchronously or asynchronously based on the availability of _asyncIO.
      if (_asyncIO is not null)
      {
        await _asyncIO.WriteAsync(buffer, cancellationToken);
      }
      else
      {
        _io!.Write(buffer);
      }
    }
    catch (Exception ex)
    when (ex is not OperationCanceledException)
    {
      throw GetSaveException(ex);
    }
  }

  /// <inheritdoc />
  public async ValueTask<TData?> LoadAsync<TData>(CancellationToken cancellationToken = default)
  {
    try
    {
      TData? data;

      // The streams are scoped to an inner block, so no code path falls through the end of the using scope without a result.
      {
        await using var ioStream = _asyncIO is not null
          ? await _asyncIO.ReadAsync(cancellationToken)
          : _io!.Read();

        await using var decompressionStream = _compressor?.Decompress(ioStream);

        data = _asyncSerializer is not null
          ? await _asyncSerializer.DeserializeAsync<TData>(decompressionStream ?? ioStream, cancellationToken)
          : _serializer!.Deserialize<TData>(decompressionStream ?? ioStream);
      }

      return data;
    }
    catch (Exception ex)
    when (ex is not OperationCanceledException)
    {
      throw GetLoadException(ex);
    }
  }

  /// <inheritdoc />
  public async ValueTask<bool> ExistsAsync(CancellationToken cancellationToken = default)
  {
    if (_asyncIO is not null)
    {
      return await _asyncIO.ExistsAsync(cancellationToken);
    }

    return _io!.Exists();
  }

  /// <inheritdoc />
  public async ValueTask<bool> DeleteAsync(CancellationToken cancellationToken = default)
  {
    if (_asyncIO is not null)
    {
      return await _asyncIO.DeleteAsync(cancellationToken);
    }

    _io!.Delete();
    return true;
  }
}
