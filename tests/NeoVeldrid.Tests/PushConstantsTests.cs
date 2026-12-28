using System;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using NeoVeldrid.SPIRV;
using Xunit;

namespace NeoVeldrid.Tests;

[StructLayout(LayoutKind.Sequential)]
internal struct TestPushConstants
{
    public Matrix4x4 Transform;
    public Vector4 Color;
}

[StructLayout(LayoutKind.Sequential)]
internal struct TwoVectors
{
    public Vector4 First;
    public Vector4 Second;
}

public abstract class PushConstantsTests<T> : GraphicsDeviceTestBase<T> where T : GraphicsDeviceCreator
{
    private const string VertexCode = @"
#version 450
layout(push_constant) uniform DrawInfo
{
    mat4 Transform;
    vec4 Color;
} Draw;
void main()
{
    vec2 position = vec2((gl_VertexIndex << 1) & 2, gl_VertexIndex & 2) * 2 - 1;
    gl_Position = Draw.Transform * vec4(position, 0, 1);
}
";

    private const string FragmentCode = @"
#version 450
layout(push_constant) uniform DrawInfo
{
    mat4 Transform;
    vec4 Color;
} Draw;
layout(location = 0) out vec4 OutColor;
void main()
{
    OutColor = Draw.Color;
}
";

    private const string TintedFragmentCode = @"
#version 450
layout(push_constant) uniform DrawInfo
{
    mat4 Transform;
    vec4 Color;
} Draw;
layout(set = 0, binding = 0) uniform TintBuffer
{
    vec4 Tint;
};
layout(location = 0) out vec4 OutColor;
void main()
{
    OutColor = Draw.Color * Tint;
}
";

    [Fact]
    public void EachDraw_UsesItsOwnPushConstants()
    {
        Texture target = CreateTarget();
        Framebuffer framebuffer = RF.CreateFramebuffer(new FramebufferDescription(null, target));
        Pipeline pipeline = CreatePipeline(framebuffer, CreateShaders(VertexCode, FragmentCode));

        CommandList cl = RF.CreateCommandList();

        // The second recording checks that nothing depends on the state left by the first one.
        for (int i = 0; i < 2; i++)
        {
            TestPushConstants first = new TestPushConstants { Transform = Matrix4x4.Identity, Color = new Vector4(1 + i, 2, 3, 4) };
            TestPushConstants second = new TestPushConstants { Transform = Matrix4x4.Identity, Color = new Vector4(5 + i, 6, 7, 8) };
            // Moves the triangle off the screen, so this draw must not write any pixels.
            TestPushConstants third = new TestPushConstants { Transform = Matrix4x4.CreateTranslation(10, 0, 0), Color = Vector4.One };

            cl.Begin();
            cl.SetFramebuffer(framebuffer);
            cl.ClearColorTarget(0, RgbaFloat.Clear);
            cl.SetPipeline(pipeline);
            cl.SetViewport(0, new Viewport(0, 0, 1, 1, 0, 1));
            cl.SetGraphicsPushConstants(ref first);
            cl.Draw(3);
            cl.SetViewport(0, new Viewport(1, 0, 1, 1, 0, 1));
            cl.SetGraphicsPushConstants(ref second);
            cl.Draw(3);
            cl.SetGraphicsPushConstants(ref third);
            cl.Draw(3);
            cl.End();
            GD.SubmitCommands(cl);
            GD.WaitForIdle();

            AssertPixels(target, new RgbaFloat(first.Color), new RgbaFloat(second.Color));
        }
    }

    [Fact]
    public unsafe void AllOverloads_SetTheSameData()
    {
        string fragmentCode = @"
#version 450
layout(push_constant, std140) uniform DrawInfo { vec4 Values[2]; } Draw;
layout(location = 0) out vec4 OutColor;
void main() { OutColor = Draw.Values[0] + Draw.Values[1]; }
";
        string vertexCode = @"
#version 450
void main() { gl_Position = vec4(vec2((gl_VertexIndex << 1) & 2, gl_VertexIndex & 2) * 2 - 1, 0, 1); }
";
        Texture target = CreateTarget();
        Framebuffer framebuffer = RF.CreateFramebuffer(new FramebufferDescription(null, target));
        Pipeline pipeline = CreatePipeline(framebuffer, CreateShaders(vertexCode, fragmentCode));
        CommandList cl = RF.CreateCommandList();

        Action<float[]>[] overloads =
        {
            data => cl.SetGraphicsPushConstants(MemoryMarshal.Read<TwoVectors>(MemoryMarshal.AsBytes<float>(data))),
            data => cl.SetGraphicsPushConstants(ref MemoryMarshal.AsRef<TwoVectors>(MemoryMarshal.AsBytes<float>(data.AsSpan()))),
            data => cl.SetGraphicsPushConstants(data),
            data => cl.SetGraphicsPushConstants(data.AsSpan()),
            data => cl.SetGraphicsPushConstants((ReadOnlySpan<float>)data),
            data => { fixed (float* ptr = data) { cl.SetGraphicsPushConstants((IntPtr)ptr, 32); } }
        };

        for (int i = 0; i < overloads.Length; i++)
        {
            // Different values for each overload, so none of them can pass with the data of another one.
            float[] data = { i, 1, 2, 3, 4, 5, 6, 7 };
            cl.Begin();
            cl.SetFramebuffer(framebuffer);
            cl.ClearColorTarget(0, RgbaFloat.Clear);
            cl.SetPipeline(pipeline);
            overloads[i](data);
            cl.Draw(3);
            cl.End();
            GD.SubmitCommands(cl);
            GD.WaitForIdle();

            RgbaFloat expected = new RgbaFloat(i + 4, 6, 8, 10);
            AssertPixels(target, expected, expected);
        }
    }

    [Fact]
    public void PushConstants_WorkWithResourceSets()
    {
        Texture target = CreateTarget();
        Framebuffer framebuffer = RF.CreateFramebuffer(new FramebufferDescription(null, target));

        ResourceLayout tintLayout = RF.CreateResourceLayout(new ResourceLayoutDescription(
            new ResourceLayoutElementDescription("TintBuffer", ResourceKind.UniformBuffer, ShaderStages.Fragment)));
        DeviceBuffer tintBuffer = RF.CreateBuffer(new BufferDescription(16, BufferUsage.UniformBuffer));
        GD.UpdateBuffer(tintBuffer, 0, new Vector4(2, 2, 2, 2));
        ResourceSet tintSet = RF.CreateResourceSet(new ResourceSetDescription(tintLayout, tintBuffer));

        Pipeline plainPipeline = CreatePipeline(framebuffer, CreateShaders(VertexCode, FragmentCode));
        Pipeline tintedPipeline = CreatePipeline(framebuffer, CreateShaders(VertexCode, TintedFragmentCode), tintLayout);

        TestPushConstants plain = new TestPushConstants { Transform = Matrix4x4.Identity, Color = new Vector4(1, 2, 3, 4) };
        TestPushConstants tinted = new TestPushConstants { Transform = Matrix4x4.Identity, Color = new Vector4(5, 6, 7, 8) };

        CommandList cl = RF.CreateCommandList();
        cl.Begin();
        cl.SetFramebuffer(framebuffer);
        cl.SetPipeline(tintedPipeline);
        cl.SetViewport(0, new Viewport(1, 0, 1, 1, 0, 1));
        cl.SetGraphicsPushConstants(ref tinted);
        cl.SetGraphicsResourceSet(0, tintSet);
        cl.Draw(3);
        cl.SetPipeline(plainPipeline);
        cl.SetViewport(0, new Viewport(0, 0, 1, 1, 0, 1));
        cl.SetGraphicsPushConstants(ref plain);
        cl.Draw(3);
        cl.End();
        GD.SubmitCommands(cl);
        GD.WaitForIdle();

        AssertPixels(target, new RgbaFloat(plain.Color), new RgbaFloat(tinted.Color * 2));
    }

    [Fact]
    public void PushConstants_SurviveComputeDispatch()
    {
        Assert.SkipUnless(GD.Features.ComputeShader, "Compute shaders are not supported");

        string computeCode = @"
#version 450
layout(set = 0, binding = 0) uniform InputA { vec4 A; };
layout(set = 0, binding = 1) uniform InputB { vec4 B; };
layout(set = 0, binding = 2) buffer Output { vec4 Result; };
layout(local_size_x = 1, local_size_y = 1, local_size_z = 1) in;
void main()
{
    Result = A + B;
}
";
        Shader computeShader = RF.CreateFromSpirv(new ShaderDescription(ShaderStages.Compute, Encoding.ASCII.GetBytes(computeCode), "main"));
        ResourceLayout computeLayout = RF.CreateResourceLayout(new ResourceLayoutDescription(
            new ResourceLayoutElementDescription("InputA", ResourceKind.UniformBuffer, ShaderStages.Compute),
            new ResourceLayoutElementDescription("InputB", ResourceKind.UniformBuffer, ShaderStages.Compute),
            new ResourceLayoutElementDescription("Output", ResourceKind.StructuredBufferReadWrite, ShaderStages.Compute)));
        DeviceBuffer inputBuffer = RF.CreateBuffer(new BufferDescription(128, BufferUsage.UniformBuffer));
        DeviceBuffer outputBuffer = RF.CreateBuffer(new BufferDescription(16, BufferUsage.StructuredBufferReadWrite, 16));
        ResourceSet computeSet = RF.CreateResourceSet(new ResourceSetDescription(computeLayout, inputBuffer, inputBuffer, outputBuffer));
        Pipeline computePipeline = RF.CreateComputePipeline(new ComputePipelineDescription(computeShader, computeLayout, 1, 1, 1));

        Texture target = CreateTarget();
        Framebuffer framebuffer = RF.CreateFramebuffer(new FramebufferDescription(null, target));
        Pipeline pipeline = CreatePipeline(framebuffer, CreateShaders(VertexCode, FragmentCode));
        TestPushConstants pushConstants = new TestPushConstants { Transform = Matrix4x4.Identity, Color = new Vector4(1, 2, 3, 4) };

        CommandList cl = RF.CreateCommandList();
        cl.Begin();
        cl.SetFramebuffer(framebuffer);
        cl.SetPipeline(pipeline);
        cl.SetGraphicsPushConstants(ref pushConstants);
        cl.SetPipeline(computePipeline);
        cl.SetComputeResourceSet(0, computeSet);
        cl.Dispatch(1, 1, 1);
        cl.Draw(3);
        cl.End();
        GD.SubmitCommands(cl);
        GD.WaitForIdle();

        AssertPixels(target, new RgbaFloat(pushConstants.Color), new RgbaFloat(pushConstants.Color));
    }

    [Fact]
    public unsafe void Std140Block_HasSameLayoutOnAllBackends()
    {
        string vertexCode = @"
#version 450
void main()
{
    gl_Position = vec4(vec2((gl_VertexIndex << 1) & 2, gl_VertexIndex & 2) * 2 - 1, 0, 1);
}
";
        string fragmentCode = @"
#version 450
struct Item
{
    float Value;
};
layout(push_constant, std140) uniform DrawInfo
{
    float Weights[2];
    mat2 Matrix;
    float Scale;
    Item Nested;
} Draw;
layout(location = 0) out vec4 OutColor;
void main()
{
    OutColor = vec4(Draw.Weights[1], Draw.Matrix[1].y, Draw.Scale, Draw.Nested.Value);
}
";
        Texture target = CreateTarget();
        Framebuffer framebuffer = RF.CreateFramebuffer(new FramebufferDescription(null, target));
        Pipeline pipeline = CreatePipeline(framebuffer, CreateShaders(vertexCode, fragmentCode));

        // Every array element, matrix column and struct starts at a multiple of 16 bytes.
        float* data = stackalloc float[24];
        for (int i = 0; i < 24; i++) { data[i] = i; }

        CommandList cl = RF.CreateCommandList();
        cl.Begin();
        cl.SetFramebuffer(framebuffer);
        cl.SetPipeline(pipeline);
        cl.SetGraphicsPushConstants((IntPtr)data, 24 * sizeof(float));
        cl.Draw(3);
        cl.End();
        GD.SubmitCommands(cl);
        GD.WaitForIdle();

        RgbaFloat expected = new RgbaFloat(4, 13, 16, 20);
        AssertPixels(target, expected, expected);
    }

    [Fact]
    public void PushConstants_WorkWith13UniformBuffers()
    {
        Assert.SkipWhen(
            GD.BackendType == GraphicsBackend.Vulkan,
            "Intermittent Vulkan bug: a draw with many uniform buffers can be lost, with or without push constants");

        const int BufferCount = 13;
        StringBuilder declarations = new StringBuilder();
        StringBuilder sum = new StringBuilder("Draw.Color");
        ResourceLayoutElementDescription[] elements = new ResourceLayoutElementDescription[BufferCount];
        BindableResource[] buffers = new BindableResource[BufferCount];
        for (int i = 0; i < BufferCount; i++)
        {
            declarations.AppendLine($"layout(set = 0, binding = {i}) uniform Buffer{i} {{ vec4 Value{i}; }};");
            sum.Append($" + Value{i}");
            elements[i] = new ResourceLayoutElementDescription($"Buffer{i}", ResourceKind.UniformBuffer, ShaderStages.Fragment);
            DeviceBuffer buffer = RF.CreateBuffer(new BufferDescription(16, BufferUsage.UniformBuffer));
            GD.UpdateBuffer(buffer, 0, Vector4.One);
            buffers[i] = buffer;
        }

        string fragmentCode = $@"
#version 450
layout(push_constant) uniform DrawInfo
{{
    mat4 Transform;
    vec4 Color;
}} Draw;
{declarations}
layout(location = 0) out vec4 OutColor;
void main()
{{
    OutColor = {sum};
}}
";
        Texture target = CreateTarget();
        Framebuffer framebuffer = RF.CreateFramebuffer(new FramebufferDescription(null, target));
        ResourceLayout layout = RF.CreateResourceLayout(new ResourceLayoutDescription(elements));
        ResourceSet set = RF.CreateResourceSet(new ResourceSetDescription(layout, buffers));
        Pipeline pipeline = CreatePipeline(framebuffer, CreateShaders(VertexCode, fragmentCode), layout);
        TestPushConstants pushConstants = new TestPushConstants { Transform = Matrix4x4.Identity, Color = new Vector4(1, 2, 3, 4) };

        CommandList cl = RF.CreateCommandList();
        cl.Begin();
        cl.SetFramebuffer(framebuffer);
        cl.SetPipeline(pipeline);
        cl.SetGraphicsPushConstants(ref pushConstants);
        cl.SetGraphicsResourceSet(0, set);
        cl.Draw(3);
        cl.End();
        GD.SubmitCommands(cl);
        GD.WaitForIdle();

        RgbaFloat expected = new RgbaFloat(pushConstants.Color + new Vector4(BufferCount));
        AssertPixels(target, expected, expected);
    }

    [Fact]
    public void UniformBufferNamedPushConstants_IsBoundFromResourceSet()
    {
        string vertexCode = @"
#version 450
void main()
{
    gl_Position = vec4(vec2((gl_VertexIndex << 1) & 2, gl_VertexIndex & 2) * 2 - 1, 0, 1);
}
";
        string fragmentCode = @"
#version 450
layout(set = 0, binding = 0) uniform _PushConstants
{
    vec4 Colors[16];
};
layout(location = 0) out vec4 OutColor;
void main()
{
    OutColor = Colors[15];
}
";
        Texture target = CreateTarget();
        Framebuffer framebuffer = RF.CreateFramebuffer(new FramebufferDescription(null, target));
        ResourceLayout layout = RF.CreateResourceLayout(new ResourceLayoutDescription(
            new ResourceLayoutElementDescription("_PushConstants", ResourceKind.UniformBuffer, ShaderStages.Fragment)));
        DeviceBuffer buffer = RF.CreateBuffer(new BufferDescription(256, BufferUsage.UniformBuffer));
        Vector4 color = new Vector4(1, 2, 3, 4);
        GD.UpdateBuffer(buffer, 240, color);
        ResourceSet set = RF.CreateResourceSet(new ResourceSetDescription(layout, buffer));
        Pipeline pipeline = CreatePipeline(framebuffer, CreateShaders(vertexCode, fragmentCode), layout);

        // The shaders don't use push constants, so setting them must not change the uniform buffer.
        Vector4 pushConstants = Vector4.Zero;

        CommandList cl = RF.CreateCommandList();
        cl.Begin();
        cl.SetFramebuffer(framebuffer);
        cl.SetPipeline(pipeline);
        cl.SetGraphicsResourceSet(0, set);
        cl.SetGraphicsPushConstants(ref pushConstants);
        cl.Draw(3);
        cl.End();
        GD.SubmitCommands(cl);
        GD.WaitForIdle();

        AssertPixels(target, new RgbaFloat(color), new RgbaFloat(color));
    }

    [Fact]
    public void NativeShaders_CanUsePushConstants()
    {
        Assert.SkipWhen(GD.BackendType == GraphicsBackend.Vulkan, "The Vulkan backend only accepts SPIR-V.");

        Shader[] shaders;
        if (GD.BackendType == GraphicsBackend.Direct3D11)
        {
            byte[] hlsl = Encoding.ASCII.GetBytes(@"
cbuffer DrawInfo : register(b13) { float4 Color; };
float4 VS(uint id : SV_VertexID) : SV_Position { return float4(float2((id << 1) & 2, id & 2) * 2 - 1, 0, 1); }
float4 FS() : SV_Target0 { return Color; }
");
            shaders = new[]
            {
                RF.CreateShader(new ShaderDescription(ShaderStages.Vertex, hlsl, "VS")),
                RF.CreateShader(new ShaderDescription(ShaderStages.Fragment, hlsl, "FS"))
            };
        }
        else
        {
            string header = GD.BackendType == GraphicsBackend.OpenGLES
                ? "#version 300 es\nprecision highp float;\n"
                : "#version 330 core\n";
            shaders = new[]
            {
                RF.CreateShader(new ShaderDescription(ShaderStages.Vertex, Encoding.ASCII.GetBytes(header + @"
void main() { gl_Position = vec4(vec2((gl_VertexID << 1) & 2, gl_VertexID & 2) * 2.0 - 1.0, 0.0, 1.0); }
"), "main")),
                RF.CreateShader(new ShaderDescription(ShaderStages.Fragment, Encoding.ASCII.GetBytes(header + @"
layout(std140) uniform _PushConstants { vec4 Color; };
out vec4 OutColor;
void main() { OutColor = Color; }
"), "main"))
            };
        }

        Texture target = CreateTarget();
        Framebuffer framebuffer = RF.CreateFramebuffer(new FramebufferDescription(null, target));
        Pipeline pipeline = CreatePipeline(framebuffer, shaders);
        Vector4 color = new Vector4(1, 2, 3, 4);

        CommandList cl = RF.CreateCommandList();
        cl.Begin();
        cl.SetFramebuffer(framebuffer);
        cl.SetPipeline(pipeline);
        cl.SetGraphicsPushConstants(ref color);
        cl.Draw(3);
        cl.End();
        GD.SubmitCommands(cl);
        GD.WaitForIdle();

        AssertPixels(target, new RgbaFloat(color), new RgbaFloat(color));
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(6u)]
    [InlineData(132u)]
    public unsafe void SetGraphicsPushConstants_InvalidSize_Throws(uint sizeInBytes)
    {
        Texture target = CreateTarget();
        Framebuffer framebuffer = RF.CreateFramebuffer(new FramebufferDescription(null, target));
        Pipeline pipeline = CreatePipeline(framebuffer, CreateShaders(VertexCode, FragmentCode));
        byte* data = stackalloc byte[132];
        IntPtr source = (IntPtr)data;

        CommandList cl = RF.CreateCommandList();
        cl.Begin();
        cl.SetPipeline(pipeline);
        Assert.Throws<NeoVeldridException>(() => cl.SetGraphicsPushConstants(source, sizeInBytes));
        cl.End();
    }

    [Fact]
    public void SetGraphicsPushConstants_NoPipeline_Throws()
    {
        Vector4 color = Vector4.One;
        CommandList cl = RF.CreateCommandList();
        cl.Begin();
        Assert.Throws<NeoVeldridException>(() => cl.SetGraphicsPushConstants(ref color));
        cl.End();
    }

    private Texture CreateTarget()
    {
        return RF.CreateTexture(TextureDescription.Texture2D(
            2, 1, 1, 1, PixelFormat.R32_G32_B32_A32_Float, TextureUsage.RenderTarget));
    }

    private Shader[] CreateShaders(string vertexCode, string fragmentCode)
    {
        return RF.CreateFromSpirv(
            new ShaderDescription(ShaderStages.Vertex, Encoding.ASCII.GetBytes(vertexCode), "main"),
            new ShaderDescription(ShaderStages.Fragment, Encoding.ASCII.GetBytes(fragmentCode), "main"));
    }

    private Pipeline CreatePipeline(Framebuffer framebuffer, Shader[] shaders, params ResourceLayout[] resourceLayouts)
    {
        return RF.CreateGraphicsPipeline(new GraphicsPipelineDescription(
            BlendStateDescription.SingleOverrideBlend,
            DepthStencilStateDescription.Disabled,
            RasterizerStateDescription.CullNone,
            PrimitiveTopology.TriangleList,
            new ShaderSetDescription(Array.Empty<VertexLayoutDescription>(), shaders),
            resourceLayouts,
            framebuffer.OutputDescription));
    }

    private void AssertPixels(Texture target, RgbaFloat left, RgbaFloat right)
    {
        Texture readback = GetReadback(target);
        MappedResourceView<RgbaFloat> view = GD.Map<RgbaFloat>(readback, MapMode.Read);
        RgbaFloat actualLeft = view[0, 0];
        RgbaFloat actualRight = view[1, 0];
        GD.Unmap(readback);
        Assert.Equal(left, actualLeft);
        Assert.Equal(right, actualRight);
    }
}

#if TEST_OPENGL
[Trait("Backend", "OpenGL")]
public class OpenGLPushConstantsTests : PushConstantsTests<OpenGLDeviceCreator> { }
#endif
#if TEST_OPENGLES
[Trait("Backend", "OpenGLES")]
public class OpenGLESPushConstantsTests : PushConstantsTests<OpenGLESDeviceCreator> { }
#endif
#if TEST_VULKAN
[Trait("Backend", "Vulkan")]
public class VulkanPushConstantsTests : PushConstantsTests<VulkanDeviceCreator> { }
#endif
#if TEST_D3D11
[Trait("Backend", "D3D11")]
public class D3D11PushConstantsTests : PushConstantsTests<D3D11DeviceCreator> { }
#endif
