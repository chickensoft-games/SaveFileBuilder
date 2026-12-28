namespace Chickensoft.SaveFileBuilder;

using System;

/// <summary>The exception that is thrown when a save operation cannot be completed.</summary>
/// <inheritdoc cref="Exception(string?, Exception?)" />
public class SaveException(string? message = null, Exception? innerException = null) : Exception(message, innerException);
