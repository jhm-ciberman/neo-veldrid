using System.Text;
using Xunit;

namespace NeoVeldrid.SPIRV.Tests;

public class CompilationTests
{
    [Theory]
    [InlineData("instance.vert", "instance.frag", CrossCompileTarget.HLSL)]
    [InlineData("instance.vert", "instance.frag", CrossCompileTarget.GLSL)]
    [InlineData("instance.vert", "instance.frag", CrossCompileTarget.ESSL)]
    [InlineData("instance.vert", "instance.frag", CrossCompileTarget.MSL)]
    [InlineData("instance.vert.spv", "instance.frag.spv", CrossCompileTarget.HLSL)]
    [InlineData("instance.vert.spv", "instance.frag.spv", CrossCompileTarget.GLSL)]
    [InlineData("instance.vert.spv", "instance.frag.spv", CrossCompileTarget.ESSL)]
    [InlineData("instance.vert.spv", "instance.frag.spv", CrossCompileTarget.MSL)]
    [InlineData("instance.vert", "instance.frag.spv", CrossCompileTarget.HLSL)]
    [InlineData("instance.vert", "instance.frag.spv", CrossCompileTarget.GLSL)]
    [InlineData("instance.vert", "instance.frag.spv", CrossCompileTarget.ESSL)]
    [InlineData("instance.vert", "instance.frag.spv", CrossCompileTarget.MSL)]
    [InlineData("instance.vert.spv", "instance.frag", CrossCompileTarget.HLSL)]
    [InlineData("instance.vert.spv", "instance.frag", CrossCompileTarget.GLSL)]
    [InlineData("instance.vert.spv", "instance.frag", CrossCompileTarget.ESSL)]
    [InlineData("instance.vert.spv", "instance.frag", CrossCompileTarget.MSL)]
    [InlineData("planet.vert", "planet.frag", CrossCompileTarget.HLSL)]
    [InlineData("planet.vert", "planet.frag", CrossCompileTarget.GLSL)]
    [InlineData("planet.vert", "planet.frag", CrossCompileTarget.ESSL)]
    [InlineData("planet.vert", "planet.frag", CrossCompileTarget.MSL)]
    [InlineData("planet.vert.spv", "planet.frag.spv", CrossCompileTarget.HLSL)]
    [InlineData("planet.vert.spv", "planet.frag.spv", CrossCompileTarget.GLSL)]
    [InlineData("planet.vert.spv", "planet.frag.spv", CrossCompileTarget.ESSL)]
    [InlineData("planet.vert.spv", "planet.frag.spv", CrossCompileTarget.MSL)]
    [InlineData("starfield.vert", "starfield.frag", CrossCompileTarget.HLSL)]
    [InlineData("starfield.vert", "starfield.frag", CrossCompileTarget.GLSL)]
    [InlineData("starfield.vert", "starfield.frag", CrossCompileTarget.ESSL)]
    [InlineData("starfield.vert", "starfield.frag", CrossCompileTarget.MSL)]
    [InlineData("starfield.vert.spv", "starfield.frag.spv", CrossCompileTarget.HLSL)]
    [InlineData("starfield.vert.spv", "starfield.frag.spv", CrossCompileTarget.GLSL)]
    [InlineData("starfield.vert.spv", "starfield.frag.spv", CrossCompileTarget.ESSL)]
    [InlineData("starfield.vert.spv", "starfield.frag.spv", CrossCompileTarget.MSL)]
    [InlineData("empty.vert.spv", "texel-fetch-no-sampler.frag.spv", CrossCompileTarget.HLSL)]
    [InlineData("empty.vert.spv", "texel-fetch-no-sampler.frag.spv", CrossCompileTarget.GLSL)]
    [InlineData("empty.vert.spv", "texel-fetch-no-sampler.frag.spv", CrossCompileTarget.ESSL)]
    [InlineData("empty.vert.spv", "texel-fetch-no-sampler.frag.spv", CrossCompileTarget.MSL)]
    [InlineData("empty.vert", "texel-fetch-no-sampler.frag", CrossCompileTarget.HLSL)]
    [InlineData("empty.vert", "texel-fetch-no-sampler.frag", CrossCompileTarget.GLSL)]
    [InlineData("empty.vert", "texel-fetch-no-sampler.frag", CrossCompileTarget.ESSL)]
    [InlineData("empty.vert", "texel-fetch-no-sampler.frag", CrossCompileTarget.MSL)]
    [InlineData("uses-point-size.vert", "empty.frag", CrossCompileTarget.HLSL)]
    [InlineData("uses-point-size.vert", "empty.frag", CrossCompileTarget.GLSL)]
    [InlineData("uses-point-size.vert", "empty.frag", CrossCompileTarget.ESSL)]
    [InlineData("uses-point-size.vert", "empty.frag", CrossCompileTarget.MSL)]
    [InlineData("uses-point-size.vert.spv", "empty.frag.spv", CrossCompileTarget.HLSL)]
    [InlineData("uses-point-size.vert.spv", "empty.frag.spv", CrossCompileTarget.GLSL)]
    [InlineData("uses-point-size.vert.spv", "empty.frag.spv", CrossCompileTarget.ESSL)]
    [InlineData("uses-point-size.vert.spv", "empty.frag.spv", CrossCompileTarget.MSL)]
    [InlineData("read-from-buffer.vert", "read-from-buffer.frag", CrossCompileTarget.HLSL)]
    [InlineData("read-from-buffer.vert", "read-from-buffer.frag", CrossCompileTarget.GLSL)]
    [InlineData("read-from-buffer.vert", "read-from-buffer.frag", CrossCompileTarget.ESSL)]
    [InlineData("read-from-buffer.vert", "read-from-buffer.frag", CrossCompileTarget.MSL)]
    [InlineData("read-from-buffer.vert.spv", "read-from-buffer.frag.spv", CrossCompileTarget.GLSL)]
    [InlineData("read-from-buffer.vert.spv", "read-from-buffer.frag.spv", CrossCompileTarget.ESSL)]
    [InlineData("read-from-buffer.vert.spv", "read-from-buffer.frag.spv", CrossCompileTarget.MSL)]
    [InlineData("read-from-buffer.vert.spv", "read-from-buffer.frag.spv", CrossCompileTarget.HLSL)]
    public void VertexFragmentSucceeds(string vs, string fs, CrossCompileTarget target)
    {
        byte[] vsBytes = TestUtil.LoadBytes(vs);
        byte[] fsBytes = TestUtil.LoadBytes(fs);
        SpecializationConstant[] specializations =
        {
            new SpecializationConstant(100, 125u),
            new SpecializationConstant(101, true),
            new SpecializationConstant(102, 0.75f),
        };
        VertexFragmentCompilationResult result = SpirvCompilation.CompileVertexFragment(
            vsBytes,
            fsBytes,
            target,
            new CrossCompileOptions(false, false, specializations));
        Assert.NotNull(result.VertexShader);
        Assert.NotNull(result.FragmentShader);
    }

    [Theory]
    [InlineData("simple.comp", CrossCompileTarget.HLSL)]
    [InlineData("simple.comp", CrossCompileTarget.GLSL)]
    [InlineData("simple.comp", CrossCompileTarget.ESSL)]
    [InlineData("simple.comp", CrossCompileTarget.MSL)]
    [InlineData("simple.comp.spv", CrossCompileTarget.HLSL)]
    [InlineData("simple.comp.spv", CrossCompileTarget.GLSL)]
    [InlineData("simple.comp.spv", CrossCompileTarget.ESSL)]
    [InlineData("simple.comp.spv", CrossCompileTarget.MSL)]
    [InlineData("vertex-gen.comp", CrossCompileTarget.HLSL)]
    [InlineData("vertex-gen.comp", CrossCompileTarget.GLSL)]
    [InlineData("vertex-gen.comp", CrossCompileTarget.ESSL)]
    [InlineData("vertex-gen.comp", CrossCompileTarget.MSL)]
    public void ComputeSucceeds(string cs, CrossCompileTarget target)
    {
        byte[] csBytes = TestUtil.LoadBytes(cs);
        ComputeCompilationResult result = SpirvCompilation.CompileCompute(csBytes, target);
        Assert.NotNull(result.ComputeShader);
    }

    [Theory]
    [InlineData("overlapping-resources.vert.spv", "overlapping-resources.frag.spv", CrossCompileTarget.HLSL)]
    [InlineData("overlapping-resources.vert", "overlapping-resources.frag.spv", CrossCompileTarget.HLSL)]
    [InlineData("overlapping-resources.vert.spv", "overlapping-resources.frag", CrossCompileTarget.HLSL)]
    [InlineData("overlapping-resources.vert", "overlapping-resources.frag", CrossCompileTarget.HLSL)]
    public void CompilationFails(string vs, string fs, CrossCompileTarget target)
    {
        byte[] vsBytes = TestUtil.LoadBytes(vs);
        byte[] fsBytes = TestUtil.LoadBytes(fs);
        Assert.Throws<SpirvCompilationException>(() =>
           SpirvCompilation.CompileVertexFragment(
               vsBytes,
               fsBytes,
               target,
               new CrossCompileOptions(false, false)));
    }

    [Theory]
    [InlineData(CrossCompileTarget.HLSL, "register(b13")]
    [InlineData(CrossCompileTarget.GLSL, "uniform _PushConstants")]
    [InlineData(CrossCompileTarget.ESSL, "uniform _PushConstants")]
    public void PushConstants_UseReservedNameOrRegister(CrossCompileTarget target, string expected)
    {
        VertexFragmentCompilationResult result = CompilePushConstants("mat4 Transform; vec4 Color;", target);
        Assert.Contains(expected, result.FragmentShader);
    }

    [Theory]
    [InlineData(CrossCompileTarget.HLSL)]
    [InlineData(CrossCompileTarget.GLSL)]
    [InlineData(CrossCompileTarget.ESSL)]
    public void PushConstants_LargerThan128Bytes_Fails(CrossCompileTarget target)
    {
        Assert.Throws<SpirvCompilationException>(() =>
            CompilePushConstants("mat4 A; mat4 B; vec4 Color;", target));
    }

    [Theory]
    [InlineData(CrossCompileTarget.HLSL, "register(b13")]
    [InlineData(CrossCompileTarget.GLSL, "uniform _PushConstants")]
    [InlineData(CrossCompileTarget.ESSL, "uniform _PushConstants")]
    public void ComputePushConstants_UseReservedNameOrRegister(CrossCompileTarget target, string expected)
    {
        byte[] code = Encoding.ASCII.GetBytes(@"
#version 450
layout(push_constant) uniform DispatchInfo { vec4 Value; } Dispatch;
layout(set = 0, binding = 0) buffer Output { vec4 Result; };
void main() { Result = Dispatch.Value; }
");
        ComputeCompilationResult result = SpirvCompilation.CompileCompute(code, target);
        Assert.Contains(expected, result.ComputeShader);
    }

    private static VertexFragmentCompilationResult CompilePushConstants(string members, CrossCompileTarget target)
    {
        string fragmentCode = $@"
#version 450
layout(push_constant) uniform DrawInfo {{ {members} }} Draw;
layout(location = 0) out vec4 OutColor;
void main() {{ OutColor = Draw.Color; }}
";
        return SpirvCompilation.CompileVertexFragment(
            TestUtil.LoadBytes("empty.vert"),
            Encoding.ASCII.GetBytes(fragmentCode),
            target,
            new CrossCompileOptions(false, false));
    }

    [Theory]
    [InlineData("instance.vert", ShaderStages.Vertex)]
    [InlineData("instance.frag", ShaderStages.Fragment)]
    [InlineData("planet.vert", ShaderStages.Vertex)]
    [InlineData("planet.frag", ShaderStages.Fragment)]
    [InlineData("starfield.vert", ShaderStages.Vertex)]
    [InlineData("starfield.frag", ShaderStages.Fragment)]
    [InlineData("texel-fetch-no-sampler.frag", ShaderStages.Fragment)]
    [InlineData("simple.comp", ShaderStages.Compute)]
    public void GlslToSpirv_Succeeds(string name, ShaderStages stage)
    {
        SpirvCompilationResult result = SpirvCompilation.CompileGlslToSpirv(
            TestUtil.LoadShaderText(name),
            name,
            stage,
            new GlslCompileOptions(
                false,
                new MacroDefinition("Name0", "Value0"),
                new MacroDefinition("Name1", "Value1"),
                new MacroDefinition("Name2")));

        Assert.NotNull(result.SpirvBytes);
        Assert.True(result.SpirvBytes.Length > 4);
        Assert.True(result.SpirvBytes.Length % 4 == 0);
    }

    [Fact]
    public void GlslErrors_ReportsEachError()
    {
        SpirvCompilationException ex = CompileInvalidGlsl(
            "#version 450\nvoid main()\n{\n    float a = x;\n    float b = y;\n}\n");

        Assert.Equal(
            new[]
            {
                new GlslCompilationError("Vertex", 4, "'x' : undeclared identifier"),
                new GlslCompilationError("Vertex", 5, "'y' : undeclared identifier"),
            },
            ex.Errors);
    }

    [Fact]
    public void GlslErrors_WithoutLine_HasNullLine()
    {
        SpirvCompilationException ex = CompileInvalidGlsl("#version 450\nvoid foo() { }\n");

        GlslCompilationError error = Assert.Single(ex.Errors);
        Assert.Equal("Vertex", error.FileName);
        Assert.Null(error.Line);
        Assert.Contains("Missing entry point", error.Message);
    }

    [Fact]
    public void GlslErrors_ExcludesWarnings()
    {
        SpirvCompilationException ex = CompileInvalidGlsl(
            "#version 450\n#extension GL_FAKE_extension : warn\nvoid main() { float a = x; }\n");

        Assert.Contains("warning", ex.Message);
        GlslCompilationError error = Assert.Single(ex.Errors);
        Assert.Equal(new GlslCompilationError("Vertex", 3, "'x' : undeclared identifier"), error);
    }

    [Fact]
    public void GlslErrors_SpanningSeveralLines_IsOneError()
    {
        SpirvCompilationException ex = CompileInvalidGlsl("#version 450\nvoid f();\nvoid main() { f(); }\n");

        GlslCompilationError error = Assert.Single(ex.Errors);
        Assert.Null(error.Line);
        Assert.Matches(@"No function definition \(body\) found:\n\s+f\($", error.Message);
    }

    [Theory]
    [InlineData(@"C:\shaders\a.vert", @"C:\shaders\a.vert")]
    [InlineData("shaders/my shader.vert", "shaders/my shader.vert")]
    [InlineData("shaders/José.vert", "shaders/José.vert")]
    [InlineData(null, null)]
    [InlineData("", null)]
    public void GlslErrors_ReportsFileName(string? fileName, string? expected)
    {
        SpirvCompilationException ex = CompileInvalidGlsl("#version 450\nvoid main() { float a = x; }\n", fileName);

        Assert.Equal(new GlslCompilationError(expected, 2, "'x' : undeclared identifier"), Assert.Single(ex.Errors));
    }

    [Fact]
    public void GlslErrors_WithoutFileName_SpanningSeveralLines_IsOneError()
    {
        SpirvCompilationException ex = CompileInvalidGlsl("#version 450\nvoid f();\nvoid main() { f(); }\n", null);

        GlslCompilationError error = Assert.Single(ex.Errors);
        Assert.Null(error.FileName);
        Assert.DoesNotContain("veldrid-spirv-input", error.Message);
    }

    [Fact]
    public void GlslErrors_FollowsLineDirective()
    {
        SpirvCompilationException ex = CompileInvalidGlsl("#version 450\n#line 100\nvoid main() { float a = x; }\n");

        Assert.Equal(100, Assert.Single(ex.Errors).Line);
    }

    [Fact]
    public void GlslErrors_WithAnotherCause_IsEmpty()
    {
        SpirvCompilationException ex = Assert.Throws<SpirvCompilationException>(() =>
            SpirvCompilation.CompileGlslToSpirv("", "Vertex", ShaderStages.None, new GlslCompileOptions()));

        Assert.Empty(ex.Errors);
        Assert.Empty(new SpirvCompilationException("message").Errors);
    }

    private static SpirvCompilationException CompileInvalidGlsl(string source, string? fileName = "Vertex")
    {
        return Assert.Throws<SpirvCompilationException>(() =>
            SpirvCompilation.CompileGlslToSpirv(source, fileName, ShaderStages.Vertex, new GlslCompileOptions()));
    }
}
