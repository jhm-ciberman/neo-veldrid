using System;
using System.Diagnostics;
using Silk.NET.Core.Contexts;
using Silk.NET.Vulkan;
using VkApi = Silk.NET.Vulkan.Vk;

namespace NeoVeldrid.Vk;

internal unsafe static class VulkanUtil
{
    private static Lazy<bool> s_isVulkanLoaded = new Lazy<bool>(TryLoadVulkan);
    private static readonly Lazy<string[]> s_instanceExtensions = new Lazy<string[]>(EnumerateInstanceExtensions);

    [Conditional("DEBUG")]
    public static void CheckResult(Result result)
    {
        if (result != Result.Success)
        {
            throw new NeoVeldridException("Unsuccessful VkResult: " + result);
        }
    }

    public static bool TryFindMemoryType(PhysicalDeviceMemoryProperties memProperties, uint typeFilter, MemoryPropertyFlags properties, out uint typeIndex)
    {
        typeIndex = 0;

        for (int i = 0; i < memProperties.MemoryTypeCount; i++)
        {
            if (((typeFilter & (1 << i)) != 0)
                && (memProperties.MemoryTypes[i].PropertyFlags & properties) == properties)
            {
                typeIndex = (uint)i;
                return true;
            }
        }

        return false;
    }

    public static string[] EnumerateInstanceLayers()
    {
        using var vk = CreateApi();
        uint propCount = 0;
        Result result = vk.EnumerateInstanceLayerProperties(ref propCount, null);
        CheckResult(result);
        if (propCount == 0)
        {
            return Array.Empty<string>();
        }

        LayerProperties[] props = new LayerProperties[propCount];
        fixed (LayerProperties* propsPtr = props)
        {
            vk.EnumerateInstanceLayerProperties(ref propCount, propsPtr);
        }

        string[] ret = new string[propCount];
        for (int i = 0; i < propCount; i++)
        {
            fixed (byte* layerNamePtr = props[i].LayerName)
            {
                ret[i] = Util.GetString(layerNamePtr);
            }
        }

        return ret;
    }

    public static string[] GetInstanceExtensions() => s_instanceExtensions.Value;

    private static string[] EnumerateInstanceExtensions()
    {
        if (!IsVulkanLoaded())
        {
            return Array.Empty<string>();
        }

        using var vk = CreateApi();
        uint propCount = 0;
        Result result = vk.EnumerateInstanceExtensionProperties((byte*)null, ref propCount, null);
        if (result != Result.Success)
        {
            return Array.Empty<string>();
        }

        if (propCount == 0)
        {
            return Array.Empty<string>();
        }

        ExtensionProperties[] props = new ExtensionProperties[propCount];
        fixed (ExtensionProperties* propsPtr = props)
        {
            vk.EnumerateInstanceExtensionProperties((byte*)null, ref propCount, propsPtr);
        }

        string[] ret = new string[propCount];
        for (int i = 0; i < propCount; i++)
        {
            fixed (byte* extensionNamePtr = props[i].ExtensionName)
            {
                ret[i] = Util.GetString(extensionNamePtr);
            }
        }

        return ret;
    }

    /// <summary>
    /// Loads the Vulkan library and creates a new API instance for it.
    /// </summary>
    /// <exception cref="System.IO.FileNotFoundException">The Vulkan library could not be loaded.</exception>
    public static VkApi CreateApi()
    {
        // Mirrors Vk.GetApi(): functions the loader doesn't export are resolved through the current device or
        // instance.
        var ctx = new MultiNativeContext(
            SilkNativeContext.Create(
                ["vulkan-1.dll"],
                ["libvulkan.so.1", "libvulkan.so"],
                ["libvulkan.dylib", "libMoltenVK.dylib"]
            ),
            null
        );
        var vk = new VkApi(ctx);
        ctx.Contexts[1] = new LamdaNativeContext(name =>
        {
            if (name.EndsWith("ProcAddr"))
            {
                return 0;
            }

            nint ptr = vk.GetDeviceProcAddr(vk.CurrentDevice.GetValueOrDefault(), name);
            return ptr != 0 ? ptr : vk.GetInstanceProcAddr(vk.CurrentInstance.GetValueOrDefault(), name);
        });
        return vk;
    }

    public static bool IsVulkanLoaded() => s_isVulkanLoaded.Value;
    private static bool TryLoadVulkan()
    {
        try
        {
            using var vk = CreateApi();
            uint propCount;
            vk.EnumerateInstanceExtensionProperties((byte*)null, &propCount, null);
            return true;
        }
        catch { return false; }
    }

    /// <summary>
    /// Gets the dependency that makes a render pass wait for the attachment writes of the previous ones.
    /// Framebuffers and pipelines must use the same dependency for their render passes to be compatible.
    /// </summary>
    public static SubpassDependency GetExternalSubpassDependency(bool hasDepthAttachment)
    {
        SubpassDependency dependency = new SubpassDependency();
        dependency.SrcSubpass = VkApi.SubpassExternal;
        dependency.SrcStageMask = PipelineStageFlags.ColorAttachmentOutputBit;
        dependency.SrcAccessMask = AccessFlags.ColorAttachmentWriteBit;
        dependency.DstStageMask = PipelineStageFlags.ColorAttachmentOutputBit;
        dependency.DstAccessMask = AccessFlags.ColorAttachmentReadBit | AccessFlags.ColorAttachmentWriteBit;

        if (hasDepthAttachment)
        {
            const PipelineStageFlags depthStages = PipelineStageFlags.EarlyFragmentTestsBit | PipelineStageFlags.LateFragmentTestsBit;
            dependency.SrcStageMask |= depthStages;
            dependency.SrcAccessMask |= AccessFlags.DepthStencilAttachmentWriteBit;
            dependency.DstStageMask |= depthStages;
            dependency.DstAccessMask |= AccessFlags.DepthStencilAttachmentReadBit | AccessFlags.DepthStencilAttachmentWriteBit;
        }

        return dependency;
    }

    public static void TransitionImageLayout(
        VkApi vk,
        CommandBuffer cb,
        Image image,
        uint baseMipLevel,
        uint levelCount,
        uint baseArrayLayer,
        uint layerCount,
        ImageAspectFlags aspectMask,
        ImageLayout oldLayout,
        ImageLayout newLayout)
    {
        Debug.Assert(oldLayout != newLayout);
        ImageMemoryBarrier barrier = new ImageMemoryBarrier(sType: StructureType.ImageMemoryBarrier);
        barrier.OldLayout = oldLayout;
        barrier.NewLayout = newLayout;
        barrier.SrcQueueFamilyIndex = VkApi.QueueFamilyIgnored;
        barrier.DstQueueFamilyIndex = VkApi.QueueFamilyIgnored;
        barrier.Image = image;
        barrier.SubresourceRange.AspectMask = aspectMask;
        barrier.SubresourceRange.BaseMipLevel = baseMipLevel;
        barrier.SubresourceRange.LevelCount = levelCount;
        barrier.SubresourceRange.BaseArrayLayer = baseArrayLayer;
        barrier.SubresourceRange.LayerCount = layerCount;

        PipelineStageFlags srcStageFlags = PipelineStageFlags.None;
        PipelineStageFlags dstStageFlags = PipelineStageFlags.None;

        if ((oldLayout == ImageLayout.Undefined || oldLayout == ImageLayout.Preinitialized) && newLayout == ImageLayout.TransferDstOptimal)
        {
            barrier.SrcAccessMask = AccessFlags.None;
            barrier.DstAccessMask = AccessFlags.TransferWriteBit;
            srcStageFlags = PipelineStageFlags.TopOfPipeBit;
            dstStageFlags = PipelineStageFlags.TransferBit;
        }
        else if (oldLayout == ImageLayout.ShaderReadOnlyOptimal && newLayout == ImageLayout.TransferSrcOptimal)
        {
            barrier.SrcAccessMask = AccessFlags.ShaderReadBit;
            barrier.DstAccessMask = AccessFlags.TransferReadBit;
            srcStageFlags = PipelineStageFlags.FragmentShaderBit;
            dstStageFlags = PipelineStageFlags.TransferBit;
        }
        else if (oldLayout == ImageLayout.ShaderReadOnlyOptimal && newLayout == ImageLayout.TransferDstOptimal)
        {
            barrier.SrcAccessMask = AccessFlags.ShaderReadBit;
            barrier.DstAccessMask = AccessFlags.TransferWriteBit;
            srcStageFlags = PipelineStageFlags.FragmentShaderBit;
            dstStageFlags = PipelineStageFlags.TransferBit;
        }
        else if (oldLayout == ImageLayout.Preinitialized && newLayout == ImageLayout.TransferSrcOptimal)
        {
            barrier.SrcAccessMask = AccessFlags.None;
            barrier.DstAccessMask = AccessFlags.TransferReadBit;
            srcStageFlags = PipelineStageFlags.TopOfPipeBit;
            dstStageFlags = PipelineStageFlags.TransferBit;
        }
        else if (oldLayout == ImageLayout.Preinitialized && newLayout == ImageLayout.General)
        {
            barrier.SrcAccessMask = AccessFlags.None;
            barrier.DstAccessMask = AccessFlags.ShaderReadBit | AccessFlags.ShaderWriteBit;
            srcStageFlags = PipelineStageFlags.TopOfPipeBit;
            dstStageFlags = PipelineStageFlags.ComputeShaderBit;
        }
        else if (oldLayout == ImageLayout.Preinitialized && newLayout == ImageLayout.ShaderReadOnlyOptimal)
        {
            barrier.SrcAccessMask = AccessFlags.None;
            barrier.DstAccessMask = AccessFlags.ShaderReadBit;
            srcStageFlags = PipelineStageFlags.TopOfPipeBit;
            dstStageFlags = PipelineStageFlags.FragmentShaderBit;
        }
        else if (oldLayout == ImageLayout.General && newLayout == ImageLayout.ShaderReadOnlyOptimal)
        {
            barrier.SrcAccessMask = AccessFlags.ShaderWriteBit;
            barrier.DstAccessMask = AccessFlags.ShaderReadBit;
            srcStageFlags = PipelineStageFlags.ComputeShaderBit;
            dstStageFlags = PipelineStageFlags.FragmentShaderBit;
        }
        else if (oldLayout == ImageLayout.ShaderReadOnlyOptimal && newLayout == ImageLayout.General)
        {
            barrier.SrcAccessMask = AccessFlags.ShaderReadBit;
            barrier.DstAccessMask = AccessFlags.ShaderReadBit;
            srcStageFlags = PipelineStageFlags.FragmentShaderBit;
            dstStageFlags = PipelineStageFlags.ComputeShaderBit;
        }

        else if (oldLayout == ImageLayout.TransferSrcOptimal && newLayout == ImageLayout.ShaderReadOnlyOptimal)
        {
            barrier.SrcAccessMask = AccessFlags.TransferReadBit;
            barrier.DstAccessMask = AccessFlags.ShaderReadBit;
            srcStageFlags = PipelineStageFlags.TransferBit;
            dstStageFlags = PipelineStageFlags.FragmentShaderBit;
        }
        else if (oldLayout == ImageLayout.TransferDstOptimal && newLayout == ImageLayout.ShaderReadOnlyOptimal)
        {
            barrier.SrcAccessMask = AccessFlags.TransferWriteBit;
            barrier.DstAccessMask = AccessFlags.ShaderReadBit;
            srcStageFlags = PipelineStageFlags.TransferBit;
            dstStageFlags = PipelineStageFlags.FragmentShaderBit;
        }
        else if (oldLayout == ImageLayout.TransferSrcOptimal && newLayout == ImageLayout.TransferDstOptimal)
        {
            barrier.SrcAccessMask = AccessFlags.TransferReadBit;
            barrier.DstAccessMask = AccessFlags.TransferWriteBit;
            srcStageFlags = PipelineStageFlags.TransferBit;
            dstStageFlags = PipelineStageFlags.TransferBit;
        }
        else if (oldLayout == ImageLayout.TransferDstOptimal && newLayout == ImageLayout.TransferSrcOptimal)
        {
            barrier.SrcAccessMask = AccessFlags.TransferWriteBit;
            barrier.DstAccessMask = AccessFlags.TransferReadBit;
            srcStageFlags = PipelineStageFlags.TransferBit;
            dstStageFlags = PipelineStageFlags.TransferBit;
        }
        else if (oldLayout == ImageLayout.ColorAttachmentOptimal && newLayout == ImageLayout.TransferSrcOptimal)
        {
            barrier.SrcAccessMask = AccessFlags.ColorAttachmentWriteBit;
            barrier.DstAccessMask = AccessFlags.TransferReadBit;
            srcStageFlags = PipelineStageFlags.ColorAttachmentOutputBit;
            dstStageFlags = PipelineStageFlags.TransferBit;
        }
        else if (oldLayout == ImageLayout.ColorAttachmentOptimal && newLayout == ImageLayout.TransferDstOptimal)
        {
            barrier.SrcAccessMask = AccessFlags.ColorAttachmentWriteBit;
            barrier.DstAccessMask = AccessFlags.TransferWriteBit;
            srcStageFlags = PipelineStageFlags.ColorAttachmentOutputBit;
            dstStageFlags = PipelineStageFlags.TransferBit;
        }
        else if (oldLayout == ImageLayout.ColorAttachmentOptimal && newLayout == ImageLayout.ShaderReadOnlyOptimal)
        {
            barrier.SrcAccessMask = AccessFlags.ColorAttachmentWriteBit;
            barrier.DstAccessMask = AccessFlags.ShaderReadBit;
            srcStageFlags = PipelineStageFlags.ColorAttachmentOutputBit;
            dstStageFlags = PipelineStageFlags.FragmentShaderBit;
        }
        else if (oldLayout == ImageLayout.DepthStencilAttachmentOptimal && newLayout == ImageLayout.ShaderReadOnlyOptimal)
        {
            barrier.SrcAccessMask = AccessFlags.DepthStencilAttachmentWriteBit;
            barrier.DstAccessMask = AccessFlags.ShaderReadBit;
            srcStageFlags = PipelineStageFlags.LateFragmentTestsBit;
            dstStageFlags = PipelineStageFlags.FragmentShaderBit;
        }
        else if (oldLayout == ImageLayout.ColorAttachmentOptimal && newLayout == ImageLayout.PresentSrcKhr)
        {
            barrier.SrcAccessMask = AccessFlags.ColorAttachmentWriteBit;
            barrier.DstAccessMask = AccessFlags.MemoryReadBit;
            srcStageFlags = PipelineStageFlags.ColorAttachmentOutputBit;
            dstStageFlags = PipelineStageFlags.BottomOfPipeBit;
        }
        else if (oldLayout == ImageLayout.TransferDstOptimal && newLayout == ImageLayout.PresentSrcKhr)
        {
            barrier.SrcAccessMask = AccessFlags.TransferWriteBit;
            barrier.DstAccessMask = AccessFlags.MemoryReadBit;
            srcStageFlags = PipelineStageFlags.TransferBit;
            dstStageFlags = PipelineStageFlags.BottomOfPipeBit;
        }
        else if (oldLayout == ImageLayout.TransferDstOptimal && newLayout == ImageLayout.ColorAttachmentOptimal)
        {
            barrier.SrcAccessMask = AccessFlags.TransferWriteBit;
            barrier.DstAccessMask = AccessFlags.ColorAttachmentWriteBit;
            srcStageFlags = PipelineStageFlags.TransferBit;
            dstStageFlags = PipelineStageFlags.ColorAttachmentOutputBit;
        }
        else if (oldLayout == ImageLayout.TransferDstOptimal && newLayout == ImageLayout.DepthStencilAttachmentOptimal)
        {
            barrier.SrcAccessMask = AccessFlags.TransferWriteBit;
            barrier.DstAccessMask = AccessFlags.DepthStencilAttachmentWriteBit;
            srcStageFlags = PipelineStageFlags.TransferBit;
            dstStageFlags = PipelineStageFlags.LateFragmentTestsBit;
        }
        else if (oldLayout == ImageLayout.General && newLayout == ImageLayout.TransferSrcOptimal)
        {
            barrier.SrcAccessMask = AccessFlags.ShaderWriteBit;
            barrier.DstAccessMask = AccessFlags.TransferReadBit;
            srcStageFlags = PipelineStageFlags.ComputeShaderBit;
            dstStageFlags = PipelineStageFlags.TransferBit;
        }
        else if (oldLayout == ImageLayout.General && newLayout == ImageLayout.TransferDstOptimal)
        {
            barrier.SrcAccessMask = AccessFlags.ShaderWriteBit;
            barrier.DstAccessMask = AccessFlags.TransferWriteBit;
            srcStageFlags = PipelineStageFlags.ComputeShaderBit;
            dstStageFlags = PipelineStageFlags.TransferBit;
        }
        else if (oldLayout == ImageLayout.PresentSrcKhr && newLayout == ImageLayout.TransferSrcOptimal)
        {
            barrier.SrcAccessMask = AccessFlags.MemoryReadBit;
            barrier.DstAccessMask = AccessFlags.TransferReadBit;
            srcStageFlags = PipelineStageFlags.BottomOfPipeBit;
            dstStageFlags = PipelineStageFlags.TransferBit;
        }
        else
        {
            Debug.Fail("Invalid image layout transition.");
        }

        vk.CmdPipelineBarrier(
            cb,
            srcStageFlags,
            dstStageFlags,
            DependencyFlags.None,
            0, null,
            0, null,
            1, &barrier);
    }
}

internal unsafe static class VkPhysicalDeviceMemoryPropertiesEx
{
    public static MemoryType GetMemoryType(this PhysicalDeviceMemoryProperties memoryProperties, uint index)
    {
        return memoryProperties.MemoryTypes[(int)index];
    }
}
