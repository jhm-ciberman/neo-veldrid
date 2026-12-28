using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NeoVeldrid.Utilities;
using Xunit;

namespace NeoVeldrid.Tests;

public class OctreeTests
{
    // These bounds are not exactly representable, so halving and offsetting them rounds.
    private static readonly Vector3 RootCenter = new Vector3(0.1f, 0.7f, 0.3f);
    private const float RootHalfExtent = 3.3f;

    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(1, 1, -1)]
    [InlineData(1, -1, 1)]
    [InlineData(1, -1, -1)]
    [InlineData(-1, 1, 1)]
    [InlineData(-1, 1, -1)]
    [InlineData(-1, -1, 1)]
    [InlineData(-1, -1, -1)]
    public void AddItem_OutsideRoot_KeepsExistingItems(float x, float y, float z)
    {
        Octree<string> octree = CreateOctree();
        octree.AddItem(ItemBounds(RootCenter), "existing");

        octree.AddItem(ItemBounds(OutsideRoot(x, y, z)), "outside");

        Assert.Equal(["existing", "outside"], GetItems(octree));
    }

    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(1, 1, -1)]
    [InlineData(1, -1, 1)]
    [InlineData(1, -1, -1)]
    [InlineData(-1, 1, 1)]
    [InlineData(-1, 1, -1)]
    [InlineData(-1, -1, 1)]
    [InlineData(-1, -1, -1)]
    public void MoveItem_OutsideRoot_KeepsAllItems(float x, float y, float z)
    {
        Octree<string> octree = CreateOctree();
        octree.AddItem(ItemBounds(RootCenter), "existing");
        octree.AddItem(ItemBounds(RootCenter), "moved");

        octree.MoveItem("moved", ItemBounds(OutsideRoot(x, y, z)));

        Assert.Equal(["existing", "moved"], GetItems(octree));
    }

    [Fact]
    public void MoveItem_FromChildNodeToOutsideRoot_KeepsAllItems()
    {
        Octree<string> octree = CreateOctree();
        BoundingBox childItemBounds = ItemBounds(RootCenter + new Vector3(1f));
        octree.AddItem(childItemBounds, "existing1");
        octree.AddItem(childItemBounds, "existing2");
        octree.AddItem(childItemBounds, "moved");
        Assert.NotEmpty(octree.CurrentRoot.Children);

        octree.MoveItem("moved", ItemBounds(OutsideRoot(1, 1, 1)));

        Assert.Equal(["existing1", "existing2", "moved"], GetItems(octree));
    }

    [Fact]
    public void MoveContainedItem_CalledOnAncestorOfContainer_DoesNotDuplicateItem()
    {
        Octree<string> octree = CreateOctree();
        BoundingBox childItemBounds = ItemBounds(RootCenter + new Vector3(1f));
        octree.AddItem(childItemBounds, "existing1");
        octree.AddItem(childItemBounds, "existing2");
        OctreeItem<string> moved = octree.AddItem(childItemBounds, "moved");
        Assert.NotSame(octree.CurrentRoot, moved.Container);

        octree.CurrentRoot.MoveContainedItem(moved, childItemBounds);

        Assert.Equal(["existing1", "existing2", "moved"], GetItems(octree));
    }

    [Fact]
    public void Clear_ThenAddItems_ContainsOnlyNewItems()
    {
        Octree<string> octree = CreateOctree();
        BoundingBox childItemBounds = ItemBounds(RootCenter + new Vector3(1f));
        octree.AddItem(childItemBounds, "old");

        octree.Clear();
        Assert.Empty(GetItems(octree));

        octree.AddItem(childItemBounds, "new1");
        octree.AddItem(childItemBounds, "new2");
        octree.AddItem(childItemBounds, "new3");
        Assert.NotEmpty(octree.CurrentRoot.Children);
        Assert.Equal(["new1", "new2", "new3"], GetItems(octree));
    }

    private static Octree<string> CreateOctree()
    {
        Vector3 halfExtents = new Vector3(RootHalfExtent);
        return new Octree<string>(new BoundingBox(RootCenter - halfExtents, RootCenter + halfExtents), maxChildren: 2);
    }

    private static Vector3 OutsideRoot(float x, float y, float z)
        => RootCenter + new Vector3(x, y, z) * RootHalfExtent * 1.5f;

    private static BoundingBox ItemBounds(Vector3 center)
        => new BoundingBox(center - new Vector3(0.01f), center + new Vector3(0.01f));

    private static IEnumerable<string> GetItems(Octree<string> octree)
    {
        List<string> items = new List<string>();
        octree.GetAllContainedObjects(items);
        return items.Order();
    }
}
