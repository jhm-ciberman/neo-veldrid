using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using Xunit;

namespace NeoVeldrid.Tests;

#if TEST_VULKAN
// Regression tests for a bug where Vulkan render passes did not wait for the attachment writes of
// the previous render passes, so two passes could access the same color or depth target at the
// same time.
//
// These tests only cover the order of attachment accesses. They do not cover reading a target in a
// shader or copying it between passes, or access to buffers.
//
// The missing dependency is only reported when the Vulkan validation layers are installed and their
// synchronization validation is enabled, for example by setting the VK_LAYER_VALIDATE_SYNC
// environment variable to 1. Without it these tests only check the final contents of the targets, which
// are usually correct even with the bug.
//
// The cases with a single submission always detect the bug. The others can miss it, because the
// validation layers see no hazard if the GPU has already finished the previous submission.
[Trait("Backend", "Vulkan")]
public class VulkanRenderPassDependencyRegressionTests : GraphicsDeviceTestBase<VulkanDeviceCreator>
{
    private const uint Size = 64;
    private const int PassCount = 4;

    // Every pass clears its targets. This is the test that detects a pass that does not wait for the
    // color or depth writes of the previous one.
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ConsecutiveRenderPasses_ToSameTargets_AreSynchronized(bool useDepth, bool useSingleSubmission)
    {
        Texture color = RF.CreateTexture(TextureDescription.Texture2D(
            Size, Size, 1, 1, PixelFormat.R8_G8_B8_A8_UNorm, TextureUsage.RenderTarget));
        Texture depth = useDepth
            ? RF.CreateTexture(TextureDescription.Texture2D(
                Size, Size, 1, 1, PixelFormat.R16_UNorm, TextureUsage.DepthStencil))
            : null;

        SubmitPasses(color, depth, useSingleSubmission, (cl, pass) =>
        {
            cl.ClearColorTarget(0, pass == PassCount - 1 ? RgbaFloat.Green : RgbaFloat.Red);
            if (useDepth)
            {
                cl.ClearDepthStencil(1f);
            }
        });

        AssertAllTexels(color, RgbaByte.Green);
    }

    // Only the first pass clears. The others load both targets, and use the previous contents for blending
    // and for the depth test. This checks those contents, that the dependency covers the depth test, and
    // that the render passes of the pipeline and the framebuffers are compatible. The validation layers do
    // not report every missing dependency when a target is loaded, so the test above is still needed.
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ConsecutiveRenderPasses_DrawingOverLoadedTargets_AreSynchronized(bool useSampledTargets, bool useSingleSubmission)
    {
        TextureUsage extraUsage = useSampledTargets ? TextureUsage.Sampled : 0;
        Texture color = RF.CreateTexture(TextureDescription.Texture2D(
            Size, Size, 1, 1, PixelFormat.R8_G8_B8_A8_UNorm, TextureUsage.RenderTarget | extraUsage));
        Texture depth = RF.CreateTexture(TextureDescription.Texture2D(
            Size, Size, 1, 1, PixelFormat.R32_Float, TextureUsage.DepthStencil | extraUsage));

        Vector4[] colors = { new(1, 0, 0, 1), new(0, 0, 1, 1), new(0, 1, 0, 1), new(0, 0, 1, 1) };
        float[] depths = { 0.5f, 0.75f, 0.25f, 0.3f };

        // One full screen quad for each pass.
        ColoredVertex[] vertices = new ColoredVertex[PassCount * 4];
        for (int i = 0; i < vertices.Length; i++)
        {
            vertices[i].Color = colors[i / 4];
            vertices[i].Position = new Vector2((i & 1) * 2 - 1, (i & 2) - 1);
        }

        uint vertexSize = (uint)Unsafe.SizeOf<ColoredVertex>();
        DeviceBuffer vertexBuffer = RF.CreateBuffer(new BufferDescription(
            vertexSize * (uint)vertices.Length, BufferUsage.StructuredBufferReadOnly, vertexSize));
        GD.UpdateBuffer(vertexBuffer, 0, vertices);
        // These tests are not about the synchronization of the upload.
        GD.WaitForIdle();

        ResourceLayout layout = RF.CreateResourceLayout(new ResourceLayoutDescription(
            new ResourceLayoutElementDescription("InputVertices", ResourceKind.StructuredBufferReadOnly, ShaderStages.Vertex)));
        ResourceSet set = RF.CreateResourceSet(new ResourceSetDescription(layout, vertexBuffer));
        Pipeline pipeline = RF.CreateGraphicsPipeline(new GraphicsPipelineDescription(
            BlendStateDescription.SingleAdditiveBlend,
            new DepthStencilStateDescription(true, true, ComparisonKind.Less),
            RasterizerStateDescription.CullNone,
            PrimitiveTopology.TriangleStrip,
            new ShaderSetDescription(
                Array.Empty<VertexLayoutDescription>(),
                TestShaders.LoadVertexFragment(RF, "ColoredQuadRenderer")),
            layout,
            new OutputDescription(
                new OutputAttachmentDescription(depth.Format),
                new OutputAttachmentDescription(color.Format))));

        SubmitPasses(color, depth, useSingleSubmission, (cl, pass) =>
        {
            if (pass == 0)
            {
                cl.ClearColorTarget(0, RgbaFloat.Clear);
                cl.ClearDepthStencil(1f);
            }

            cl.SetPipeline(pipeline);
            cl.SetGraphicsResourceSet(0, set);
            cl.SetFullScissorRects();
            // The shader outputs a depth of 0, so the viewport decides the depth of the quad.
            cl.SetViewport(0, new Viewport(0, 0, Size, Size, depths[pass], depths[pass]));
            cl.Draw(4, 1, (uint)pass * 4, 0);
        });

        // The blue quads are behind the previous one, so only red and green are added together.
        AssertAllTexels(color, new RgbaByte(255, 255, 0, 255));
        if (useSampledTargets)
        {
            // Depth targets can only be copied if they are also sampled.
            AssertAllTexels(depth, 0.25f);
        }
    }

    private void SubmitPasses(Texture color, Texture depth, bool useSingleSubmission, Action<CommandList, int> recordPass)
    {
        // Two framebuffers with the same targets, so that switching between them starts a new render pass.
        Framebuffer[] framebuffers =
        {
            RF.CreateFramebuffer(new FramebufferDescription(depth, color)),
            RF.CreateFramebuffer(new FramebufferDescription(depth, color)),
        };

        // Record everything first, so that separate submissions follow each other as closely as possible.
        CommandList[] commandLists = new CommandList[useSingleSubmission ? 1 : PassCount];
        for (int i = 0; i < commandLists.Length; i++)
        {
            commandLists[i] = RF.CreateCommandList();
            commandLists[i].Begin();
            for (int pass = i; pass < (useSingleSubmission ? PassCount : i + 1); pass++)
            {
                commandLists[i].SetFramebuffer(framebuffers[pass % 2]);
                recordPass(commandLists[i], pass);
            }
            commandLists[i].End();
        }

        foreach (CommandList cl in commandLists)
        {
            GD.SubmitCommands(cl);
        }

        // Throws if a validation error was reported.
        GD.WaitForIdle();
    }

    private void AssertAllTexels<T>(Texture texture, T expected) where T : unmanaged
    {
        Texture readback = GetReadback(texture);
        MappedResourceView<T> view = GD.Map<T>(readback, MapMode.Read);
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                Assert.Equal(expected, view[x, y]);
            }
        }
        GD.Unmap(readback);
    }
}
#endif
