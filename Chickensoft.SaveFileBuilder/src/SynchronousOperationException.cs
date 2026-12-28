namespace Chickensoft.SaveFileBuilder;

using System;

/// <summary>The exception that is thrown when a method call is attempted- but unable to run synchronously.</summary>
/// <inheritdoc cref="InvalidOperationException(string?, Exception?)" />
public class SynchronousOperationException(string? message = null, Exception? innerException = null) : InvalidOperationException(message, innerException);
