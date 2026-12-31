---
uid: push-constants
---

# Push Constants

Push constants are a small block of data that you can change between draw calls without creating a [DeviceBuffer](xref:NeoVeldrid.DeviceBuffer) or a [ResourceSet](xref:NeoVeldrid.ResourceSet). They are a good fit for data that is different for every object you draw, like a world matrix, a color, or an index into a structured buffer. Compute shaders can use them too.

## Using Push Constants

Declare a block with the `push_constant` and `std140` layouts in your GLSL shader. The block and its variable can have any name.

```GLSL
#version 450

layout(push_constant, std140) uniform ObjectInfo
{
    mat4 World;
    vec4 Color;
} Object;

layout(location = 0) in vec3 Position;
layout(location = 0) out vec4 fsin_Color;

void main()
{
    gl_Position = Object.World * vec4(Position, 1);
    fsin_Color = Object.Color;
}
```

Then define a struct with the same fields in C#:

```C#
struct ObjectInfo
{
    public Matrix4x4 World;
    public Vector4 Color;
}
```

After setting the graphics [Pipeline](xref:NeoVeldrid.Pipeline), call [SetGraphicsPushConstants](xref:NeoVeldrid.CommandList#NeoVeldrid_CommandList_SetGraphicsPushConstants__1___0__) before each draw:

```C#
commandList.SetPipeline(pipeline);
foreach (SceneObject obj in objects)
{
    ObjectInfo info = new ObjectInfo { World = obj.World, Color = obj.Color };
    commandList.SetGraphicsPushConstants(info);
    commandList.DrawIndexed(obj.IndexCount, 1, obj.IndexStart, 0, 0);
}
```

You can also pass an array or a span.

Push constants are not part of a [ResourceLayout](xref:NeoVeldrid.ResourceLayout), so the Pipeline description doesn't change.

## Compute Shaders

Declare the block in the same way in a compute shader. After setting the compute Pipeline, call [SetComputePushConstants](xref:NeoVeldrid.CommandList#NeoVeldrid_CommandList_SetComputePushConstants__1___0__) before each dispatch:

```C#
commandList.SetPipeline(computePipeline);
commandList.SetComputeResourceSet(0, resourceSet);

DispatchInfo info = new DispatchInfo { Time = time };
commandList.SetComputePushConstants(info);
commandList.Dispatch(groupCountX, groupCountY, 1);
```

Graphics and compute push constants are separate. Setting one doesn't change the other.

## Rules

* Push constants can hold up to 128 bytes, and their size must be a multiple of 4. That is enough for two `mat4` values. Use a [uniform buffer](xref:shaders-and-resources#uniform-buffer) for anything larger. On Vulkan, a block that is too large is only reported by the validation layers, so test your shaders with [GraphicsDeviceOptions.Debug](xref:NeoVeldrid.GraphicsDeviceOptions#NeoVeldrid_GraphicsDeviceOptions_Debug) enabled.
* Pass the whole block in each call. It isn't possible to update only some of its fields.
* Set the push constants again after you set a different Pipeline of the same kind, graphics or compute, and after [CommandList.Begin](xref:NeoVeldrid.CommandList#NeoVeldrid_CommandList_Begin).
* If more than one shader stage uses push constants, copy the whole block to each of them, with the same field names, types and order. If the blocks are different, nothing is drawn on OpenGL. For the same reason, don't use `layout(offset = N)` to give each stage its own part of the block.
* A Pipeline that uses push constants can have up to 13 uniform buffers.

## Memory Layout

With `std140`, the fields of the block have the same memory layout as in a uniform buffer, and your C# struct needs to match it. For example, each element of an array takes at least 16 bytes, even if it is a `float`. To send an array of 8 floats without padding, declare it as `vec4`:

```GLSL
layout(push_constant, std140) uniform BlurInfo
{
    vec4 Weights[2]; // 8 floats
} Blur;
```

```C#
float[] weights = new float[8];
commandList.SetGraphicsPushConstants(weights);
```

If you leave `std140` out, GLSL uses the `std430` layout. Simple blocks still work, but some types, like `float` arrays, `mat2` and nested structs, are packed in a way that some backends don't support, and the shader can fail to compile there. On Direct3D 11, a nested struct that needs padding between its fields, like a `float` followed by a `vec2`, fails even with `std140`. This also happens in uniform buffers.

## Native Shaders

If you create your shaders with NeoVeldrid.SPIRV, you can skip this section. If you write HLSL or OpenGL-style GLSL by hand, declare push constants as follows:

* Direct3D 11: a `cbuffer` in register `b13`. Registers `b0` to `b12` are free for your uniform buffers.
```
cbuffer ObjectInfo : register(b13) { ... }
```
* OpenGL and OpenGL ES: a `std140` uniform block named `_PushConstants`.
```
layout(std140) uniform _PushConstants { ... };
```
