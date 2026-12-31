using System;
using System.Numerics;
using System.Runtime.InteropServices;
using Xunit;

namespace NeoVeldrid.Tests;

// Regression tests for specific bugs that have been fixed in NeoVeldrid. Each test in this
// file exists to prevent a particular past bug from coming back; they are not part of the
// general behavioral coverage in TextureTests.cs and should not be relied on as
// documentation of the public contract. The test name and a comment above each test should
// describe the bug it guards against.
//
// This is a partial of TextureTestBase<T>, so any test added here is automatically picked
// up by every per-backend concrete subclass declared at the bottom of TextureTests.cs
// (VulkanTextureTests, D3D11TextureTests, OpenGLTextureTests, OpenGLESTextureTests).
public abstract partial class TextureTestBase<T> where T : GraphicsDeviceCreator
{
    // Regression test for a Vulkan backend bug where R16_G16_Float and R32_G32_Float were
    // mapped to their 4-component VK_FORMAT_..._SFLOAT counterparts, doubling the per-pixel
    // byte size of every texture in those formats. Pure upload-then-readback round-trips
    // could hide the bug because the wrong stride was applied symmetrically on both copies.
    // Clearing the render target exposes it: the clear color carries B and A components
    // that should be discarded for a 2-component target, so any leakage of B/A into the
    // readback proves the underlying texture has the wrong number of components.
    [Fact]
    public void ClearColorTarget_R32_G32_Float_OnlyWritesTwoComponents()
    {
        const uint width = 4;
        const uint height = 1;

        Texture target = RF.CreateTexture(TextureDescription.Texture2D(
            width, height, 1, 1, PixelFormat.R32_G32_Float, TextureUsage.RenderTarget));
        Framebuffer fb = RF.CreateFramebuffer(new FramebufferDescription(null, target));

        CommandList cl = RF.CreateCommandList();
        cl.Begin();
        cl.SetFramebuffer(fb);
        // 999f and 7777f are deliberately distinctive sentinels for the B and A channels.
        // The target is R32_G32_Float, so by the contract those two values must be ignored
        // and every pixel must read back as exactly (3, 5). The sentinels ensure that any
        // accidental leakage of B/A into the readback is loud and unambiguous.
        cl.ClearColorTarget(0, new RgbaFloat(3f, 5f, 999f, 7777f));
        cl.End();
        GD.SubmitCommands(cl);
        GD.WaitForIdle();

        Texture staging = RF.CreateTexture(TextureDescription.Texture2D(
            width, height, 1, 1, PixelFormat.R32_G32_Float, TextureUsage.Staging));
        cl.Begin();
        cl.CopyTexture(target, 0, 0, 0, 0, 0, staging, 0, 0, 0, 0, 0, width, height, 1, 1);
        cl.End();
        GD.SubmitCommands(cl);
        GD.WaitForIdle();

        MappedResourceView<Vector2> view = GD.Map<Vector2>(staging, MapMode.Read);
        try
        {
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Assert.Equal(new Vector2(3f, 5f), view[x, y]);
                }
            }
        }
        finally
        {
            GD.Unmap(staging);
        }

        cl.Dispose();
        fb.Dispose();
        staging.Dispose();
        target.Dispose();
    }

    [Fact]
    public void ClearColorTarget_R16_G16_Float_OnlyWritesTwoComponents()
    {
        const uint width = 4;
        const uint height = 1;

        Texture target = RF.CreateTexture(TextureDescription.Texture2D(
            width, height, 1, 1, PixelFormat.R16_G16_Float, TextureUsage.RenderTarget));
        Framebuffer fb = RF.CreateFramebuffer(new FramebufferDescription(null, target));

        CommandList cl = RF.CreateCommandList();
        cl.Begin();
        cl.SetFramebuffer(fb);
        // 999f and 7777f are deliberately distinctive sentinels for the B and A channels:
        // the target is R16_G16_Float, so by the contract those two values must be ignored
        // and every pixel must read back as exactly (1, 2). All four values are exactly
        // representable in IEEE-754 binary16, so the float32 -> float16 narrowing the clear
        // path performs is lossless and would faithfully preserve the sentinels if a bug
        // ever let them leak into the readback.
        cl.ClearColorTarget(0, new RgbaFloat(1f, 2f, 999f, 7777f));
        cl.End();
        GD.SubmitCommands(cl);
        GD.WaitForIdle();

        Texture staging = RF.CreateTexture(TextureDescription.Texture2D(
            width, height, 1, 1, PixelFormat.R16_G16_Float, TextureUsage.Staging));
        cl.Begin();
        cl.CopyTexture(target, 0, 0, 0, 0, 0, staging, 0, 0, 0, 0, 0, width, height, 1, 1);
        cl.End();
        GD.SubmitCommands(cl);
        GD.WaitForIdle();

        MappedResourceView<HalfVector2> view = GD.Map<HalfVector2>(staging, MapMode.Read);
        try
        {
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Assert.Equal((Half)1f, view[x, y].X);
                    Assert.Equal((Half)2f, view[x, y].Y);
                }
            }
        }
        finally
        {
            GD.Unmap(staging);
        }

        cl.Dispose();
        fb.Dispose();
        staging.Dispose();
        target.Dispose();
    }

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    private struct HalfVector2
    {
        public Half X;
        public Half Y;
    }
}

#if TEST_VULKAN
// Regression tests for a bug where the Vulkan backend created its images with the Preinitialized
// layout. That layout is only meant for linear images whose memory is written by the host, and
// recent validation layers report it as an error for optimal images
// (VUID-VkImageCreateInfo-initialLayout-12478).
//
// The bug is only detected when the Vulkan validation layers are installed. Without them these tests
// only check that the calls succeed and, for the compute shader, that its output is correct.
[Trait("Backend", "Vulkan")]
public class VulkanTextureLayoutRegressionTests : GraphicsDeviceTestBase<VulkanDeviceCreator>
{
    // Covers creating the image and the clear or transition that the constructor submits. A texture that
    // is only used as storage has neither, so it is still in its initial layout afterwards.
    [Theory]
    [InlineData(PixelFormat.R8_G8_B8_A8_UNorm, TextureUsage.Sampled)]
    [InlineData(PixelFormat.R8_G8_B8_A8_UNorm, TextureUsage.Storage)]
    [InlineData(PixelFormat.R8_G8_B8_A8_UNorm, TextureUsage.Sampled | TextureUsage.Storage)]
    [InlineData(PixelFormat.R8_G8_B8_A8_UNorm, TextureUsage.Sampled | TextureUsage.Cubemap)]
    [InlineData(PixelFormat.R8_G8_B8_A8_UNorm, TextureUsage.RenderTarget)]
    [InlineData(PixelFormat.R8_G8_B8_A8_UNorm, TextureUsage.RenderTarget | TextureUsage.Sampled)]
    [InlineData(PixelFormat.R16_UNorm, TextureUsage.DepthStencil)]
    [InlineData(PixelFormat.R16_UNorm, TextureUsage.DepthStencil | TextureUsage.Sampled)]
    public void CreateTexture_ReportsNoValidationErrors(PixelFormat format, TextureUsage usage)
    {
        RF.CreateTexture(TextureDescription.Texture2D(16, 16, 2, 1, format, usage));

        // Throws if a validation error was reported.
        GD.WaitForIdle();
    }

    // Covers the transition out of the initial layout when the first use is a copy. Nothing has been
    // written to the source, so its contents are undefined and must not be checked.
    [Fact]
    public void CopyTexture_FromNewStorageTexture_ReportsNoValidationErrors()
    {
        Texture source = RF.CreateTexture(TextureDescription.Texture2D(
            16, 16, 1, 1, PixelFormat.R8_G8_B8_A8_UNorm, TextureUsage.Storage));
        Texture destination = RF.CreateTexture(TextureDescription.Texture2D(
            16, 16, 1, 1, PixelFormat.R8_G8_B8_A8_UNorm, TextureUsage.Staging));

        CommandList cl = RF.CreateCommandList();
        cl.Begin();
        cl.CopyTexture(source, destination);
        cl.End();
        GD.SubmitCommands(cl);
        GD.WaitForIdle();
    }

    // Covers the transition out of the initial layout when the first use is a compute shader. The shader
    // writes every texel, so the contents are defined afterwards and can be checked.
    [Theory]
    [InlineData(TextureUsage.Storage)]
    [InlineData(TextureUsage.Storage | TextureUsage.Sampled)]
    public void Dispatch_WritingNewStorageTexture_WritesEveryTexel(TextureUsage usage)
    {
        const uint Size = 4;
        Texture texture = RF.CreateTexture(TextureDescription.Texture2D(
            Size, Size, 1, 1, PixelFormat.R32_G32_B32_A32_Float, usage));

        ResourceLayout layout = RF.CreateResourceLayout(new ResourceLayoutDescription(
            new ResourceLayoutElementDescription("ComputeOutput", ResourceKind.TextureReadWrite, ShaderStages.Compute)));
        ResourceSet set = RF.CreateResourceSet(new ResourceSetDescription(layout, texture));
        Pipeline pipeline = RF.CreateComputePipeline(new ComputePipelineDescription(
            TestShaders.LoadCompute(RF, "ComputeTextureGenerator"), layout, 4, 1, 1));

        CommandList cl = RF.CreateCommandList();
        cl.Begin();
        cl.SetPipeline(pipeline);
        cl.SetComputeResourceSet(0, set);
        cl.Dispatch(Size / 4, Size, 1);
        cl.End();
        GD.SubmitCommands(cl);

        // Throws if a validation error was reported.
        GD.WaitForIdle();

        RgbaFloat[] expectedColumns = { RgbaFloat.Red, RgbaFloat.Green, RgbaFloat.Blue, RgbaFloat.White };
        Texture readback = GetReadback(texture);
        MappedResourceView<RgbaFloat> view = GD.Map<RgbaFloat>(readback, MapMode.Read);
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                Assert.Equal(expectedColumns[x], view[x, y]);
            }
        }
        GD.Unmap(readback);
    }
}
#endif
