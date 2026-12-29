using System.Globalization;

namespace Compatibility;

// Exercises the public layout APIs and reads the resulting node geometry.
internal static class ReviewD3Hierarchy
{
    private sealed record Item(string Name, double Value, Item[]? Children = null);

    private static string N(params double[] values) =>
        string.Join(",", values.Select(v => v.ToString("G12", CultureInfo.InvariantCulture)));

    internal static string[] Observe()
    {
        var root = new Item("root", 0, [new("a", 25), new("b", 0, [new("b1", 30), new("b2", 45)])]);
        static IEnumerable<Item>? Children(Item item) => item.Children;
        static double Value(Item item) => item.Value;
        var results = new List<string>();

        var partition = new PartitionLayout<Item>();
        bool partitionFluent = ReferenceEquals(partition, partition.Size(200, 100).SetPadding(2).SetRound(true));
        var p = partition.Layout(root, Children, Value);
        var manualPartition = new PartitionNode<Item> { Data = root, Depth = 3 };
        results.Add("partition:" + partitionFluent + "/" + ReferenceEquals(p, partition.Layout(p)) + "/" +
            manualPartition.Data.Name + "/" + manualPartition.Depth + "/" + p.Data.Name + "/" + p.Children.Count);
        foreach (var n in p.Descendants())
        {
            var polar = n.ToPolar(200, 100, 50);
            results.Add("p:" + n.Data.Name + "/" + n.Depth + "/" +
                N(n.Value, n.X0, n.X1, n.Y0, n.Y1, n.Width, n.Height) + "/" +
                n.TopAncestor.Data.Name + "/" + string.Join(",", n.Ancestors().Select(a => a.Data.Name)) + "/" +
                N(polar.startAngle, polar.endAngle, polar.innerRadius, polar.outerRadius));
        }
        results.Add("partition-leaves:" + string.Join(",", p.Leaves().Select(n => n.Data.Name)) + "/" +
            (PartitionLayout.Create<Item>().GetType() == partition.GetType()));

        var pack = new PackLayout<Item>();
        bool packFluent = ReferenceEquals(pack, pack.Size(100).SetPadding(2));
        var c = pack.Layout(root, Children, Value);
        var manualPack = new PackNode<Item> { Data = root, Depth = 3 };
        results.Add("pack:" + packFluent + "/" + manualPack.Data.Name + "/" + manualPack.Depth + "/" +
            (PackLayout.Create<Item>().GetType() == pack.GetType()));
        foreach (var n in c.Descendants())
            results.Add("c:" + n.Data.Name + "/" + n.Depth + "/" + n.Children.Count + "/" +
                N(n.Value, n.X, n.Y, n.R) + "/" + n.TopAncestor.Data.Name);
        results.Add("pack-leaves:" + string.Join(",", c.Leaves().Select(n => n.Data.Name)));

        var tree = new TreeLayout<Item>();
        bool treeFluent = ReferenceEquals(tree, tree.Size(200, 160).Separation(1.5));
        var t = tree.Hierarchy(root, Children);
        bool treeIdentity = ReferenceEquals(t, tree.Layout(t));
        var manualTree = new TreeNode<Item>(root);
        results.Add("tree:" + treeFluent + "/" + treeIdentity + "/" + manualTree.Data.Name + "/" +
            (TreeLayout.Create<Item>().GetType() == tree.GetType()));
        void Visit(TreeNode<Item> n)
        {
            results.Add("t:" + n.Data.Name + "/" + n.Depth + "/" + n.Children.Count + "/" +
                (n.Parent?.Data.Name ?? "-") + "/" + n.TopAncestor.Data.Name + "/" + N(n.X, n.Y));
            foreach (var child in n.Children) Visit(child);
        }
        Visit(t);

        var treemap = new TreemapLayout<Item>();
        bool treemapFluent = ReferenceEquals(treemap, treemap.Size(200, 100).SetPadding(2).SetTiling(TreemapTiling.SliceDice));
        var m = treemap.Hierarchy(root, Children, Value);
        bool treemapIdentity = ReferenceEquals(m, treemap.Layout(m));
        var manualMap = new TreemapNode<Item> { Data = root, Depth = 3 };
        results.Add("treemap:" + treemapFluent + "/" + treemapIdentity + "/" + manualMap.Data.Name + "/" +
            manualMap.Depth + "/" + (TreemapLayout.Create<Item>().GetType() == treemap.GetType()));
        foreach (var n in m.Descendants())
            results.Add("m:" + n.Data.Name + "/" + n.Depth + "/" + n.Children.Count + "/" +
                N(n.Value, n.X0, n.X1, n.Y0, n.Y1, n.Width, n.Height) + "/" + n.TopAncestor.Data.Name);
        results.Add("treemap-leaves:" + string.Join(",", m.Leaves().Select(n => n.Data.Name)));

        var graph = new SankeyGraph
        {
            Nodes = [new() { Id = "a" }, new() { Id = "b" }, new() { Id = "c" }],
            Links = [new() { SourceId = "a", TargetId = "c", Value = 3 },
                new() { SourceId = "b", TargetId = "c", Value = 2 }]
        };
        var sankey = new SankeyLayout();
        bool sankeyFluent = ReferenceEquals(sankey, sankey.Size(200, 100).SetNodePadding(5));
        bool graphIdentity = ReferenceEquals(graph, sankey.Layout(graph));
        results.Add("sankey:" + sankeyFluent + "/" + graphIdentity + "/" + graph.Nodes.Count + "/" + graph.Links.Count);
        foreach (var n in graph.Nodes)
            results.Add("s:" + n.Id + "/" + n.Depth + "/" + n.SourceLinks.Count + "/" + n.TargetLinks.Count + "/" +
                N(n.Value, n.X0, n.X1, n.Y0, n.Y1));
        foreach (var l in graph.Links)
            results.Add("l:" + l.SourceId + "/" + l.TargetId + "/" + l.Source?.Id + "/" + l.Target?.Id + "/" +
                N(l.Value, l.Width, l.Y0, l.Y1) + "/" + SankeyLayout.LinkPath(l));
        return results.ToArray();
    }
}
