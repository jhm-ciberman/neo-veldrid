using System;
using System.Numerics;
using System.Text;
using NeoVeldrid;
using NeoVeldrid.SPIRV;
using SampleBase;

namespace PushConstants;

public class PushConstantsApplication : SampleApplication
{
    private const int GridSize = 20;

    private DeviceBuffer _viewProjectionBuffer = null!;
    private DeviceBuffer _vertexBuffer = null!;
    private DeviceBuffer _indexBuffer = null!;
    private Pipeline _pipeline = null!;
    private ResourceSet _viewProjectionSet = null!;
    private CommandList _cl = null!;
    private float _time;

    public PushConstantsApplication(ApplicationWindow window) : base(window) { }

    protected override void CreateResources(ResourceFactory factory)
    {
        Vertex[] vertices = GetCubeVertices();
        _vertexBuffer = factory.CreateBuffer(new BufferDescription(Vertex.SizeInBytes * (uint)vertices.Length, BufferUsage.VertexBuffer));
        GraphicsDevice.UpdateBuffer(_vertexBuffer, 0, vertices);

        ushort[] indices = GetCubeIndices();
        _indexBuffer = factory.CreateBuffer(new BufferDescription(sizeof(ushort) * (uint)indices.Length, BufferUsage.IndexBuffer));
        GraphicsDevice.UpdateBuffer(_indexBuffer, 0, indices);

        // All the cubes share the same camera, so its matrix is stored in a uniform buffer.
        _viewProjectionBuffer = factory.CreateBuffer(new BufferDescription(64, BufferUsage.UniformBuffer));
        ResourceLayout viewProjectionLayout = factory.CreateResourceLayout(new ResourceLayoutDescription(
            new ResourceLayoutElementDescription("ViewProjectionBuffer", ResourceKind.UniformBuffer, ShaderStages.Vertex)));
        _viewProjectionSet = factory.CreateResourceSet(new ResourceSetDescription(viewProjectionLayout, _viewProjectionBuffer));

        ShaderSetDescription shaderSet = new ShaderSetDescription(
            new[]
            {
                new VertexLayoutDescription(
                    new VertexElementDescription("Position", VertexElementSemantic.TextureCoordinate, VertexElementFormat.Float3),
                    new VertexElementDescription("Normal", VertexElementSemantic.TextureCoordinate, VertexElementFormat.Float3))
            },
            factory.CreateFromSpirv(
                new ShaderDescription(ShaderStages.Vertex, Encoding.UTF8.GetBytes(VertexCode), "main"),
                new ShaderDescription(ShaderStages.Fragment, Encoding.UTF8.GetBytes(FragmentCode), "main")));

        // Push constants are not part of the resource layouts.
        _pipeline = factory.CreateGraphicsPipeline(new GraphicsPipelineDescription(
            BlendStateDescription.SingleOverrideBlend,
            DepthStencilStateDescription.DepthOnlyLessEqual,
            RasterizerStateDescription.Default,
            PrimitiveTopology.TriangleList,
            shaderSet,
            viewProjectionLayout,
            MainSwapchain.Framebuffer.OutputDescription));

        _cl = factory.CreateCommandList();

        _camera.Position = new Vector3(0, 14, 22);
        _camera.Pitch = -0.6f;
    }

    protected override void Draw(float deltaSeconds)
    {
        _time += deltaSeconds;

        _cl.Begin();
        _cl.UpdateBuffer(_viewProjectionBuffer, 0, _camera.ViewMatrix * _camera.ProjectionMatrix);

        _cl.SetFramebuffer(MainSwapchain.Framebuffer);
        _cl.ClearColorTarget(0, RgbaFloat.Black);
        _cl.ClearDepthStencil(1f);
        _cl.SetPipeline(_pipeline);
        _cl.SetGraphicsResourceSet(0, _viewProjectionSet);
        _cl.SetVertexBuffer(0, _vertexBuffer);
        _cl.SetIndexBuffer(_indexBuffer, IndexFormat.UInt16);

        for (int z = 0; z < GridSize; z++)
        {
            for (int x = 0; x < GridSize; x++)
            {
                CubeInfo cube = GetCube(x, z);
                _cl.SetGraphicsPushConstants(cube);
                _cl.DrawIndexed(36, 1, 0, 0, 0);
            }
        }

        _cl.End();
        GraphicsDevice.SubmitCommands(_cl);
        GraphicsDevice.SwapBuffers(MainSwapchain);
        GraphicsDevice.WaitForIdle();
    }

    private CubeInfo GetCube(int x, int z)
    {
        const float Spacing = 1.6f;
        const float Center = (GridSize - 1) / 2f;

        float phase = (x + z) * 0.3f;
        Vector3 position = new Vector3((x - Center) * Spacing, MathF.Sin(_time * 2 + phase), (z - Center) * Spacing);

        return new CubeInfo
        {
            World = Matrix4x4.CreateRotationY(_time + phase) * Matrix4x4.CreateTranslation(position),
            Color = new Vector4((float)x / GridSize, 0.5f, (float)z / GridSize, 1)
        };
    }

    private static Vertex[] GetCubeVertices()
    {
        return new Vertex[]
        {
            // Top
            new Vertex(new Vector3(-0.5f, +0.5f, -0.5f), Vector3.UnitY),
            new Vertex(new Vector3(+0.5f, +0.5f, -0.5f), Vector3.UnitY),
            new Vertex(new Vector3(+0.5f, +0.5f, +0.5f), Vector3.UnitY),
            new Vertex(new Vector3(-0.5f, +0.5f, +0.5f), Vector3.UnitY),
            // Bottom
            new Vertex(new Vector3(-0.5f, -0.5f, +0.5f), -Vector3.UnitY),
            new Vertex(new Vector3(+0.5f, -0.5f, +0.5f), -Vector3.UnitY),
            new Vertex(new Vector3(+0.5f, -0.5f, -0.5f), -Vector3.UnitY),
            new Vertex(new Vector3(-0.5f, -0.5f, -0.5f), -Vector3.UnitY),
            // Left
            new Vertex(new Vector3(-0.5f, +0.5f, -0.5f), -Vector3.UnitX),
            new Vertex(new Vector3(-0.5f, +0.5f, +0.5f), -Vector3.UnitX),
            new Vertex(new Vector3(-0.5f, -0.5f, +0.5f), -Vector3.UnitX),
            new Vertex(new Vector3(-0.5f, -0.5f, -0.5f), -Vector3.UnitX),
            // Right
            new Vertex(new Vector3(+0.5f, +0.5f, +0.5f), Vector3.UnitX),
            new Vertex(new Vector3(+0.5f, +0.5f, -0.5f), Vector3.UnitX),
            new Vertex(new Vector3(+0.5f, -0.5f, -0.5f), Vector3.UnitX),
            new Vertex(new Vector3(+0.5f, -0.5f, +0.5f), Vector3.UnitX),
            // Back
            new Vertex(new Vector3(+0.5f, +0.5f, -0.5f), -Vector3.UnitZ),
            new Vertex(new Vector3(-0.5f, +0.5f, -0.5f), -Vector3.UnitZ),
            new Vertex(new Vector3(-0.5f, -0.5f, -0.5f), -Vector3.UnitZ),
            new Vertex(new Vector3(+0.5f, -0.5f, -0.5f), -Vector3.UnitZ),
            // Front
            new Vertex(new Vector3(-0.5f, +0.5f, +0.5f), Vector3.UnitZ),
            new Vertex(new Vector3(+0.5f, +0.5f, +0.5f), Vector3.UnitZ),
            new Vertex(new Vector3(+0.5f, -0.5f, +0.5f), Vector3.UnitZ),
            new Vertex(new Vector3(-0.5f, -0.5f, +0.5f), Vector3.UnitZ),
        };
    }

    private static ushort[] GetCubeIndices()
    {
        return new ushort[]
        {
            0,1,2, 0,2,3,
            4,5,6, 4,6,7,
            8,9,10, 8,10,11,
            12,13,14, 12,14,15,
            16,17,18, 16,18,19,
            20,21,22, 20,22,23,
        };
    }

    private const string VertexCode = @"
#version 450

layout(set = 0, binding = 0) uniform ViewProjectionBuffer
{
    mat4 ViewProjection;
};

layout(push_constant, std140) uniform CubeInfo
{
    mat4 World;
    vec4 Color;
} Cube;

layout(location = 0) in vec3 Position;
layout(location = 1) in vec3 Normal;
layout(location = 0) out vec4 fsin_color;

void main()
{
    gl_Position = ViewProjection * Cube.World * vec4(Position, 1);

    vec3 normal = mat3(Cube.World) * Normal;
    float light = 0.3 + 0.7 * max(dot(normal, normalize(vec3(0.4, 1, 0.6))), 0);
    fsin_color = vec4(Cube.Color.rgb * light, 1);
}";

    private const string FragmentCode = @"
#version 450

layout(location = 0) in vec4 fsin_color;
layout(location = 0) out vec4 fsout_color;

void main()
{
    fsout_color = fsin_color;
}";
}

/// <summary>
/// The push constants of a single cube. The fields match the CubeInfo block in the vertex shader.
/// </summary>
public struct CubeInfo
{
    public Matrix4x4 World;
    public Vector4 Color;
}

public struct Vertex
{
    public const uint SizeInBytes = 24;

    public Vector3 Position;
    public Vector3 Normal;

    public Vertex(Vector3 position, Vector3 normal)
    {
        Position = position;
        Normal = normal;
    }
}
