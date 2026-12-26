using System.Numerics;
using ImGuiNET;
using Xunit;

namespace NeoVeldrid.Tests;

public abstract class ImGuiRendererTests<T> : GraphicsDeviceTestBase<T> where T : GraphicsDeviceCreator
{
    [Theory]
    [InlineData(100, 100)]
    [InlineData(50, 50)]
    [InlineData(200, 100)]
    [InlineData(67, 100)]
    public void RenderLastFrame_DrawsTheFrameAgain(uint width, uint height)
    {
        Framebuffer screen = CreateFramebuffer(100, 100, PixelFormat.R32_G32_B32_A32_Float);
        Framebuffer target = CreateFramebuffer(width, height, PixelFormat.R8_G8_B8_A8_UNorm);
        using ImGuiRenderer renderer = new ImGuiRenderer(GD, screen.OutputDescription, 100, 100);
        DrawClippedRect();

        CommandList cl = RF.CreateCommandList();
        cl.Begin();
        cl.SetFramebuffer(screen);
        cl.ClearColorTarget(0, RgbaFloat.Black);
        renderer.Render(GD, cl);
        renderer.RenderLastFrame(GD, cl, target);
        cl.ClearColorTarget(0, RgbaFloat.Black);
        cl.SetViewport(0, new Viewport(0, 0, 10, 10, 0, 1));
        renderer.RenderLastFrame(GD, cl, target);
        cl.End();
        GD.SubmitCommands(cl);
        GD.WaitForIdle();

        AssertClippedRect<RgbaFloat>(screen, RgbaFloat.Red, RgbaFloat.Black);
        AssertClippedRect<RgbaByte>(target, RgbaByte.Red, RgbaByte.Black);
    }

    [Fact]
    public void RenderLastFrame_WithoutRenderedFrame_DrawsNothing()
    {
        Framebuffer target = CreateFramebuffer(100, 100, PixelFormat.R8_G8_B8_A8_UNorm);
        using ImGuiRenderer renderer = new ImGuiRenderer(GD, target.OutputDescription, 100, 100);
        DrawClippedRect();

        CommandList cl = RF.CreateCommandList();
        cl.Begin();
        cl.SetFramebuffer(target);
        cl.ClearColorTarget(0, RgbaFloat.Black);
        renderer.RenderLastFrame(GD, cl, target);
        cl.End();
        GD.SubmitCommands(cl);
        GD.WaitForIdle();

        AssertClippedRect<RgbaByte>(target, RgbaByte.Black, RgbaByte.Black);
    }

    [Fact]
    public void GetOrCreateImGuiBinding_AfterRecreatingDeviceResources_ReturnsUsableBinding()
    {
        Framebuffer target = CreateFramebuffer(100, 100, PixelFormat.R8_G8_B8_A8_UNorm);
        Texture texture = RF.CreateTexture(TextureDescription.Texture2D(
            1, 1, 1, 1, PixelFormat.R8_G8_B8_A8_UNorm, TextureUsage.Sampled));
        using ImGuiRenderer renderer = new ImGuiRenderer(GD, target.OutputDescription, 100, 100, autoInit: false);
        renderer.GetOrCreateImGuiBinding(GD.ResourceFactory, texture);

        GD.WaitForIdle();
        renderer.DestroyDeviceObjects();
        renderer.CreateDeviceResources(GD, target.OutputDescription);
        GD.WaitForIdle();

        nint binding = renderer.GetOrCreateImGuiBinding(GD.ResourceFactory, texture);
        Assert.False(renderer.GetImageResourceSet(binding).IsDisposed);
    }

    private Framebuffer CreateFramebuffer(uint width, uint height, PixelFormat format)
    {
        Texture color = RF.CreateTexture(TextureDescription.Texture2D(
            width, height, 1, 1, format, TextureUsage.RenderTarget));
        return RF.CreateFramebuffer(new FramebufferDescription(null, color));
    }

    // The clip rect is centered vertically, so it reads back the same on backends with a bottom-left origin.
    private static void DrawClippedRect()
    {
        ImDrawListPtr drawList = ImGui.GetForegroundDrawList();
        drawList.PushClipRect(new Vector2(20, 30), new Vector2(60, 70));
        drawList.AddRectFilled(new Vector2(-10, -10), new Vector2(110, 110), 0xFF0000FF);
        drawList.PopClipRect();
    }

    private void AssertClippedRect<TPixel>(Framebuffer framebuffer, TPixel inside, TPixel outside) where TPixel : unmanaged
    {
        uint width = framebuffer.Width;
        uint height = framebuffer.Height;
        Texture readback = GetReadback(framebuffer.ColorTargets[0].Target);
        MappedResourceView<TPixel> readView = GD.Map<TPixel>(readback, MapMode.Read);
        for (uint y = 0; y < height; y++)
            for (uint x = 0; x < width; x++)
            {
                bool isInsideX = x >= width * 20 / 100 && x < width * 60 / 100;
                bool isInsideY = y >= height * 30 / 100 && y < height * 70 / 100;
                Assert.Equal(isInsideX && isInsideY ? inside : outside, readView[x, y]);
            }
        GD.Unmap(readback);
    }
}

#if TEST_OPENGL
[Trait("Backend", "OpenGL")]
public class OpenGLImGuiRendererTests : ImGuiRendererTests<OpenGLDeviceCreator> { }
#endif
#if TEST_OPENGLES
[Trait("Backend", "OpenGLES")]
public class OpenGLESImGuiRendererTests : ImGuiRendererTests<OpenGLESDeviceCreator> { }
#endif
#if TEST_VULKAN
[Trait("Backend", "Vulkan")]
public class VulkanImGuiRendererTests : ImGuiRendererTests<VulkanDeviceCreator> { }
#endif
#if TEST_D3D11
[Trait("Backend", "D3D11")]
public class D3D11ImGuiRendererTests : ImGuiRendererTests<D3D11DeviceCreator> { }
#endif
