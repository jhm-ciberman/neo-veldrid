namespace NeoVeldrid.SPIRV;

/// <summary>
/// Represents an error in GLSL source code.
/// </summary>
/// <param name="FileName">The name of the source file, or <c>&lt;veldrid-spirv-input&gt;</c> if none was given to the compiler.</param>
/// <param name="Line">The line number, starting at 1, or null if the error has no line.</param>
/// <param name="Message">The error message. It can span several lines.</param>
public readonly record struct GlslCompilationError(string FileName, int? Line, string Message);
