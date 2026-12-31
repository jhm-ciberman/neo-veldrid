using System;
using System.Runtime.CompilerServices;

namespace NeoVeldrid.OpenGL.NoAllocEntryList;

internal unsafe struct NoAllocSetGraphicsPushConstantsEntry
{
    public readonly uint SizeInBytes;
    public fixed byte Data[(int)CommandList.MaxPushConstantsSize];

    public NoAllocSetGraphicsPushConstantsEntry(IntPtr source, uint sizeInBytes)
    {
        SizeInBytes = sizeInBytes;
        fixed (byte* data = Data)
        {
            Unsafe.CopyBlock(data, source.ToPointer(), sizeInBytes);
        }
    }
}
