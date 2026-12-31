using Xunit;

namespace NeoVeldrid.Tests;

// Regression tests for specific device creation bugs that have been fixed in NeoVeldrid. Each
// test creates its own device instead of using the shared fixture, because the bugs under test
// are in the device creation path itself.
public class GraphicsDeviceRegressionTests
{
#if TEST_VULKAN
    // Regression test for a bug where the Vulkan backend passed the validation layer names to
    // vkCreateDevice as well as to vkCreateInstance. Device layers are deprecated and recent
    // validation layers report them as an error (VUID-VkDeviceCreateInfo-enabledLayerCount-12384),
    // so no device could be created with GraphicsDeviceOptions.Debug enabled.
    //
    // The bug only shows up when the validation layers are installed, so the test is skipped when
    // they are missing instead of passing without checking anything.
    [Fact]
    [Trait("Backend", "Vulkan")]
    public void CreateVulkan_DebugWithValidationLayer_Succeeds()
    {
        using (GraphicsDevice gd = GraphicsDevice.CreateVulkan(new GraphicsDeviceOptions(false)))
        {
            Assert.SkipUnless(
                gd.GetVulkanInfo().AvailableInstanceLayers.Contains("VK_LAYER_KHRONOS_validation"),
                "The Vulkan validation layers are not installed.");
        }

        using (GraphicsDevice gd = GraphicsDevice.CreateVulkan(new GraphicsDeviceOptions(true)))
        {
            // Throws if a validation error was reported while the device was created.
            gd.WaitForIdle();
        }
    }
#endif
}
