using System.Reflection;

namespace Compatibility;

internal static class ReviewD3Types
{
    private static readonly (string Name, string Kind)[] Types =
    [
        ("ArcGenerator", "class"),
        ("AreaGenerator", "static class"),
        ("AreaGenerator<T>", "class"),
        ("BandScale", "static class"),
        ("BandScale<TDomain>", "class"),
        ("Bin<T>", "class"),
        ("BinGenerator", "static class"),
        ("BinGenerator<T>", "class"),
        ("ChordArc", "struct"),
        ("ChordData", "struct"),
        ("ChordEnd", "struct"),
        ("ChordGroup", "struct"),
        ("ChordLayout", "class"),
        ("ClusterLayout", "static class"),
        ("ClusterLayout<T>", "class"),
        ("ContourGenerator", "class"),
        ("ContourMultiPolygon", "class"),
        ("D3Curve", "static class"),
        ("Delaunay", "class"),
        ("DensityContourGenerator", "class"),
        ("ForceLink", "struct"),
        ("ForceNode", "class"),
        ("ForceSimulation", "class"),
        ("LineGenerator", "static class"),
        ("LineGenerator<T>", "class"),
        ("LinkGenerator", "static class"),
        ("LinkGenerator<T>", "class"),
        ("OrdinalScale", "static class"),
        ("OrdinalScale<TDomain>", "class"),
        ("PackLayout", "static class"),
        ("PackLayout<T>", "class"),
        ("PackNode<T>", "class"),
        ("PartitionLayout", "static class"),
        ("PartitionLayout<T>", "class"),
        ("PartitionNode<T>", "class"),
        ("PathBuilder", "class"),
        ("PieArc<T>", "struct"),
        ("PieGenerator", "static class"),
        ("PieGenerator<T>", "class"),
        ("PointScale", "static class"),
        ("PointScale<TDomain>", "class"),
        ("PowScale", "class"),
        ("QuantileScale", "class"),
        ("QuantizeScale", "class"),
        ("RadialAreaGenerator", "static class"),
        ("RadialAreaGenerator<T>", "class"),
        ("RadialLineGenerator", "static class"),
        ("RadialLineGenerator<T>", "class"),
        ("RadialLinkGenerator", "static class"),
        ("RadialLinkGenerator<T>", "class"),
        ("RibbonGenerator", "class"),
        ("SankeyGraph", "class"),
        ("SankeyLayout", "class"),
        ("SankeyLink", "class"),
        ("SankeyNode", "class"),
        ("StackGenerator", "static class"),
        ("StackGenerator<T>", "class"),
        ("StackPoint", "struct"),
        ("StackSeries", "class"),
        ("Stratify", "static class"),
        ("Stratify<T>", "class"),
        ("SymbolGenerator", "static class"),
        ("SymbolGenerator<T>", "class"),
        ("ThresholdScale", "class"),
        ("TreeLayout", "static class"),
        ("TreeLayout<T>", "class"),
        ("TreeNode<T>", "class"),
        ("TreemapLayout", "static class"),
        ("TreemapLayout<T>", "class"),
        ("TreemapNode<T>", "class"),
        ("Voronoi", "class"),
    ];

    private static string MetadataName(string name)
    {
        int start = name.IndexOf('<');
        if (start < 0) return name;
        int arity = 1;
        for (int i = start + 1; i < name.Length; i++)
            if (name[i] == ',') arity++;
        return name[..start] + "`" + arity;
    }

    internal static string[] Observe()
    {
        Assembly assembly = typeof(ArcGenerator).Assembly;
        var exported = assembly.GetExportedTypes();
        return ["types:" + string.Join(";", Types.Select(item =>
        {
            var type = exported.SingleOrDefault(t => t.Name == MetadataName(item.Name));
            return item.Name + ":" + item.Kind + ":" + (type?.IsPublic ?? false) + ":" +
                (type?.IsValueType ?? false) + ":" + (type?.IsAbstract ?? false) + ":" +
                (type?.IsGenericTypeDefinition ?? false);
        }))];
    }
}
