using System;
using System.Runtime.CompilerServices;

namespace NeoVeldrid.OpenGL.NoAllocEntryList;

internal unsafe struct NoAllocSetPushConstantsEntry
{
    public readonly bool IsGraphics;
    public readonly uint SizeInBytes;
    public fixed byte Data[(int)CommandList.MaxPushConstantsSize];

    public NoAllocSetPushConstantsEntry(bool isGraphics, IntPtr source, uint sizeInBytes)
    {
        IsGraphics = isGraphics;
        SizeInBytes = sizeInBytes;
        fixed (byte* data = Data)
        {
            Unsafe.CopyBlock(data, source.ToPointer(), sizeInBytes);
        }
    }
}
