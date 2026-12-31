using System;
using System.Collections.Generic;

namespace NeoVeldrid.SPIRV;

/// <summary>
/// Represents errors that occur in the NeoVeldrid.SPIRV library.
/// </summary>
public class SpirvCompilationException : Exception
{
    /// <summary>
    /// Gets the errors that the GLSL compiler reported. Empty if the exception has another cause.
    /// </summary>
    public IReadOnlyList<GlslCompilationError> Errors { get; } = Array.Empty<GlslCompilationError>();

    /// <summary>
    /// Constructs a new <see cref="SpirvCompilationException"/>.
    /// </summary>
    public SpirvCompilationException() { }

    /// <summary>
    /// Constructs a new <see cref="SpirvCompilationException"/> with the given message.
    /// </summary>
    public SpirvCompilationException(string? message) : base(message) { }

    /// <summary>
    /// Constructs a new <see cref="SpirvCompilationException"/> with the given message and inner exception.
    /// </summary>
    public SpirvCompilationException(string? message, Exception? innerException) : base(message, innerException) { }

    internal SpirvCompilationException(string message, IReadOnlyList<GlslCompilationError> errors) : base(message)
    {
        Errors = errors;
    }
}
