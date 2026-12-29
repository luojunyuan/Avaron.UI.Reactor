using System.Globalization;

namespace Compatibility;

internal static class ReviewD3Generators
{
    private sealed record Row(string Id, string? ParentId, double Value);
    private sealed record Triple(double A, double B, double C);

    private static string N(params double[] values) =>
        string.Join(",", values.Select(v => v.ToString("G12", CultureInfo.InvariantCulture)));

    internal static string[] Observe()
    {
        var results = new List<string>();

        var path = new PathBuilder(3);
        bool pathFluent = ReferenceEquals(path, path.MoveTo(0, 0).LineTo(1.23456, 2.34567)
            .QuadraticCurveTo(3, 4, 5, 6).BezierCurveTo(7, 8, 9, 10, 11, 12)
            .Rect(1, 2, 3, 4).ClosePath());
        results.Add("path:" + pathFluent + "/" + path);

        var arc = new ArcGenerator();
        bool arcFluent = ReferenceEquals(arc, arc.SetInnerRadius(10).SetOuterRadius(40).SetCornerRadius(0).SetDigits(4));
        var arcPath = arc.Generate(0, Math.PI / 2);
        var pieArc = new PieArc<string>("slice", 1, 0, 0, Math.PI / 2, 0);
        results.Add("arc:" + arcFluent + "/" + arcPath + "/" + arc.Generate(pieArc) + "/" +
            N(ArcGenerator.Centroid(0, Math.PI / 2, 0, 100).x, ArcGenerator.Centroid(0, Math.PI / 2, 0, 100).y));

        var areaArray = AreaGenerator.FromArrays();
        var areaCustom = AreaGenerator.Create<(double X, double Y)>(p => p.X, p => p.Y);
        var areaCtor = new AreaGenerator<(double X, double Y)>((p, _) => p.X, (_, _) => 0, (p, _) => p.Y);
        results.Add("area:" + areaArray.Generate(new[] { new[] { 0d, 1d }, new[] { 2d, 3d } }) + "/" +
            areaCustom.Generate(new (double, double)[] { (0, 2), (3, 4) }) + "/" +
            areaCtor.Generate(new (double, double)[] { (0, 2), (3, 4) }));

        var lineArray = LineGenerator.FromArrays();
        var lineTuple = LineGenerator.Create();
        var lineCustom = LineGenerator.Create<(double X, double Y)>(p => p.X, p => p.Y);
        var lineCtor = new LineGenerator<(double X, double Y)>((p, _) => p.X, (p, _) => p.Y);
        bool lineFluent = ReferenceEquals(lineArray, lineArray.SetX((_, _) => 0).SetY((_, i) => i)
            .SetDefined((_, i) => i != 1).SetCurve(D3Curve.Cardinal).SetDigits(4));
        results.Add("line:" + lineFluent + "/" + lineArray.Digits + "/" +
            lineArray.Generate(new[] { new[] { 0d, 1d }, new[] { 2d, 3d }, new[] { 4d, 5d } }) + "/" +
            lineTuple.Generate(new (double, double)[] { (0d, 1d), (2d, 3d) }) + "/" +
            lineCustom.Generate(new (double, double)[] { (0, 1), (2, 3) }) + "/" +
            lineCtor.Generate(new (double, double)[] { (0, 1), (2, 3) }));

        var pie = PieGenerator.Create();
        var pieCtor = new PieGenerator<double>((v, _) => v);
        bool pieFluent = ReferenceEquals(pie, pie.SetStartAngle(0.2).SetEndAngle(Math.PI)
            .SetPadAngle(0.05).SetSortValues((a, b) => a.CompareTo(b)));
        var pies = pie.Generate(new[] { 1d, 3d, 2d });
        results.Add("pie:" + pieFluent + "/" + pies.Length + "/" +
            string.Join(";", pies.Select(p => p.Data + ":" + p.Value + ":" + p.Index + ":" +
                N(p.StartAngle, p.EndAngle, p.PadAngle))) + "/" + pieCtor.Generate(new[] { 1d, 2d }).Length);

        var bins = BinGenerator.Create().SetThresholdCount(3).Generate(new[] { 0d, 1, 2, 4, 8 });
        var binCtor = new BinGenerator<double>(v => v).SetThresholdCount(2).Generate(new[] { 0d, 2, 4 });
        results.Add("bin:" + bins.Length + "/" + string.Join(";", bins.Select(b => N(b.X0, b.X1) + ":" + b.Count + ":" + string.Join(",", b.Items))) +
            "/" + binCtor.Length);

        var chord = new ChordLayout();
        var chordPad = new ChordLayout().SetPadAngle(0.1);
        var matrix = new[] { new[] { 10d, 20d }, new[] { 30d, 40d } };
        var chordData = chord.Generate(matrix);
        var chordPadData = chordPad.Generate(matrix);
        var ribbon = new RibbonGenerator().SetRadius(80);
        results.Add("chord:" + chordData.Groups.Length + "/" + chordData.Chords.Length + "/" +
            string.Join(";", chordData.Groups.Select(g => N(g.StartAngle, g.EndAngle))) + "/" +
            chordPadData.Groups[0].EndAngle + "/" + ribbon.Generate(chordData.Chords[0]));
        results.Add("chord-record:" + chordData.Groups[0].StartAngle + "/" + chordData.Chords[0].Source.EndAngle);

        var stack = StackGenerator.Create<Triple>();
        var stackCtor = new StackGenerator<Triple>();
        bool stackFluent = ReferenceEquals(stack, stack.SetKeys("a", "b", "c")
            .SetValue((r, key) => key switch { "a" => r.A, "b" => r.B, "c" => r.C, _ => 0 }));
        var series = stack.Generate(new[] { new Triple(1, 2, 3), new Triple(4, 5, 6) });
        results.Add("stack:" + stackFluent + "/" + series.Length + "/" +
            string.Join(";", series.Select(s => s.Key + ":" + string.Join(",", s.Points.Select(p => N(p.Y0, p.Y1))))) +
            "/" + stackCtor.Generate(new[] { new Triple(1, 2, 3) }).Length);

        var cluster = ClusterLayout.Create<Triple>();
        bool clusterFluent = ReferenceEquals(cluster, cluster.Size(200, 160));
        var clusterTree = cluster.Hierarchy(new Triple(0, 0, 0), t => t.A == 0
            ? new[] { new Triple(1, 0, 0), new Triple(2, 0, 0) } : null);
        var clusterLayout = cluster.Layout(clusterTree);
        var curved = LineGenerator.FromArrays().SetCurve(D3Curve.CardinalWithTension(0.5));
        var catmull = LineGenerator.FromArrays().SetCurve(D3Curve.CatmullRomWithAlpha(0.5));
        results.Add("cluster:" + clusterFluent + "/" + clusterLayout.Children.Count + "/" +
            string.Join(";", clusterLayout.Descendants().Select(n => n.Depth + ":" + N(n.X, n.Y))) + "/" +
            curved.Generate(new[] { new[] { 0d, 1d }, new[] { 2d, 3d }, new[] { 4d, 5d } }) + "/" +
            catmull.Generate(new[] { new[] { 0d, 1d }, new[] { 2d, 3d }, new[] { 4d, 5d } }));

        var rows = new[] { new Row("root", null, 0), new Row("a", "root", 10), new Row("b", "root", 20) };
        var stratify = Stratify.Create<Row>();
        var stratifyCtor = new Stratify<Row>();
        bool stratifyFluent = ReferenceEquals(stratify, stratify.SetId(r => r.Id).SetParentId(r => r.ParentId));
        var tree = stratify.Build(rows);
        var treeMap = stratify.BuildTreemap(rows, r => r.Value);
        var treePartition = stratify.BuildPartition(rows, r => r.Value);
        results.Add("stratify:" + stratifyFluent + "/" + tree.Data.Id + "/" + tree.Children.Count + "/" +
            treeMap.Value + "/" + treePartition.Value + "/" + stratifyCtor.Build(new[] { new Row("one", null, 1) }).Data.Id);

        var points = new (double x, double y)[] { (0, 0), (100, 0), (0, 100), (100, 100), (50, 50) };
        var delaunay = Delaunay.From(points);
        var voronoi = delaunay.Voronoi(0, 0, 100, 100);
        results.Add("delaunay:" + delaunay.Points.Length + "/" + delaunay.Triangles.Length + "/" +
            string.Join(",", delaunay.Hull) + "/" + delaunay.Find(1, 1) + "/" +
            string.Join(",", delaunay.Neighbors(0)) + "/" + voronoi.Circumcenters.Length + "/" +
            voronoi.Contains(0, 0, 0) + "/" + (voronoi.CellPolygon(0)?.Length ?? -1));

        var contourValues = Enumerable.Range(0, 16).Select(i => (double)(i % 4 + i / 4)).ToArray();
        var contour = new ContourGenerator(4, 4).SetThresholds(2, 4);
        var contours = contour.Generate(contourValues);
        var density = new DensityContourGenerator().SetSize(20, 20).SetBandwidth(3).SetThresholdCount(2)
            .Generate(new (double, double)[] { (1d, 1d), (2d, 2d), (10d, 10d) });
        var autoContours = new ContourGenerator(4, 4).SetThresholdCount(3).Generate(contourValues);
        results.Add("contour:" + contours.Length + "/" + string.Join(";", contours.Select(c => c.Value + ":" + c.Coordinates.Count)) +
            "/" + autoContours.Length + "/" + density.Length);

        var symbol = SymbolGenerator.Create<object?>(D3Symbol.Circle, 64);
        var square = SymbolGenerator.Create<object?>(D3Symbol.Square, 100);
        var symbolCtor = new SymbolGenerator<object?>((_, _) => D3Symbol.Triangle, (_, _) => 36);
        results.Add("symbol:" + symbol.Generate(null) + "/" + square.Generate(null) + "/" + symbolCtor.Generate(null));
        var linkV = LinkGenerator.Vertical<(double x, double y)>(p => p.x, p => p.y);
        var linkH = LinkGenerator.Horizontal<(double x, double y)>(p => p.x, p => p.y);
        var linkCtor = new LinkGenerator<((double x, double y) source, (double x, double y) target)>(
            p => p.source, p => p.target);
        results.Add("link:" + linkV.Generate((source: (0d, 0d), target: (10d, 10d))) + "/" +
            linkH.Generate((source: (0d, 0d), target: (10d, 10d))) + "/" +
            linkCtor.Generate((source: (0d, 0d), target: (10d, 10d))));
        var radialLine = RadialLineGenerator.Create().SetCurve(D3Curve.Cardinal);
        var radialLineCtor = new RadialLineGenerator<(double a, double r)>((p, _) => p.a, (p, _) => p.r);
        var radialArea = RadialAreaGenerator.Create<(double a, double r)>(p => p.a, _ => 20, p => p.r);
        var radialAreaCtor = new RadialAreaGenerator<(double a, double r)>((p, _) => p.a, (_, _) => 20, (p, _) => p.r);
        var radialLink = RadialLinkGenerator.Create<(double a, double r)>(p => p.a, p => p.r);
        var radialLinkCtor = new RadialLinkGenerator<((double a, double r) source, (double a, double r) target)>(
            p => p.source, p => p.target);
        results.Add("radial:" + radialLine.Generate(new (double, double)[] { (0d, 20d), (1d, 30d), (2d, 25d) }) + "/" +
            radialLineCtor.Generate(new (double, double)[] { (0d, 20d), (1d, 30d), (2d, 25d) }) + "/" +
            radialArea.Generate(new (double, double)[] { (0d, 40d), (1d, 50d), (2d, 45d) }) + "/" +
            radialAreaCtor.Generate(new (double, double)[] { (0d, 40d), (1d, 50d), (2d, 45d) }) + "/" +
            radialLink.Generate((source: (0d, 20d), target: (Math.PI, 40d))) + "/" +
            radialLinkCtor.Generate((source: (0d, 20d), target: (Math.PI, 40d))));

        var explicitArc = new ArcGenerator().SetDigits(3)
            .Generate(0, Math.PI * 0.75, 0.1, 5, 24) ?? "";
        var partialArea = new AreaGenerator<(double x, double y)>((p, _) => p.x, (_, _) => 0, (p, _) => p.y)
            .SetX1((p, _) => p.x + 1)
            .SetDefined((_, index) => index != 1)
            .SetDigits(2)
            .Generate(new (double, double)[] { (0, 1), (1, 2), (2, 3) }) ?? "";
        var partialBins = BinGenerator.Create<double>(value => value)
            .SetThresholds((_, _) => new[] { 1d, 3d })
            .Generate(new[] { 0d, 1, 2, 3, 4 });
        var partialChord = new ChordLayout().Generate(new[] { new[] { 2d, 1 }, new[] { 3d, 4 } });
        var partialDelaunay = Delaunay.From(new (double, double)[] { (0, 0), (2, 0), (0, 2), (2, 2) });
        var partialDensity = new DensityContourGenerator().SetSize(12, 12).SetCellSize(2)
            .SetThresholds(0.01, 0.02)
            .Generate(new (double, double)[] { (1, 1), (6, 6), (10, 10) });
        var partialLinkGenerator = new LinkGenerator<(double x, double y)>(p => p, p => (p.x + 4, p.y + 2));
        var partialPie = new PieGenerator<double>((value, index) => value + index)
            .SetSort(null)
            .Generate(new[] { 1d, 2, 3 });
        var partialRadialArea = new RadialAreaGenerator<(double angle, double radius)>(
            (p, _) => p.angle, (_, _) => 5, (p, _) => p.radius)
            .Generate(new (double, double)[] { (0, 10), (1, 12), (2, 8) }) ?? "";
        var partialRadialLine = new RadialLineGenerator<(double angle, double radius)>(
            (p, _) => p.angle, (p, _) => p.radius)
            .Generate(new (double, double)[] { (0, 10), (1, 12), (2, 8) }) ?? "";
        var partialRadialLink = new RadialLinkGenerator<((double angle, double radius) source, (double angle, double radius) target)>(
            p => p.source, p => p.target)
            .Generate((source: (0d, 10d), target: (Math.PI / 2, 20d))) ?? "";
        var partialRibbon = new RibbonGenerator().SetRadius(24).Generate(partialChord.Chords[0]) ?? "";
        var sankey = new SankeyGraph
        {
            Nodes = [new SankeyNode { Id = "s0" }, new SankeyNode { Id = "s1" }],
            Links = [new SankeyLink { SourceId = "s0", TargetId = "s1", Value = 2 }]
        };
        new SankeyLayout().Size(100, 80).SetNodeWidth(10).SetIterations(1).Layout(sankey);
        var partialSankey = SankeyLayout.LinkPath(sankey.Links[0], 2) ?? "";
        var partialStack = StackGenerator.Create<Triple>().SetKeys("a", "b")
            .SetValue((r, key) => key == "a" ? r.A : r.B)
            .Generate(new[] { new Triple(2, 3, 0), new Triple(4, 1, 0) });
        var partialTree = Stratify.Create<Row>().SetId(r => r.Id).SetParentId(r => r.ParentId)
            .Build(new[] { new Row("root", null, 0), new Row("child", "root", 1) });
        var partialSymbol = SymbolGenerator.Create<object?>(D3Symbol.Diamond, 49).Generate(null, 2) ?? "";
        results.Add("partial:" + explicitArc + "/" + partialArea + "/" +
            string.Join(";", partialBins.Select(b => N(b.X0, b.X1) + ":" + b.Count)) + "/" +
            partialChord.Groups.Length + "/" + partialDelaunay.Neighbors(0).Count() + "/" +
            partialDensity.Length + "/" + partialLinkGenerator.Generate((1d, 2d)) + "/" +
            partialPie.Length + "/" + partialRadialArea + "/" +
            partialRadialLine + "/" + partialRadialLink + "/" + partialRibbon + "/" + partialSankey + "/" +
            partialStack.Length + "/" + partialTree.Data.Id + "/" + partialSymbol);

        var chordEnd = new ChordEnd { Index = 1, StartAngle = 0.2, EndAngle = 1.2, Value = 3 };
        var chordArc = new ChordArc { Source = chordEnd, Target = chordEnd };
        var chordGroup = new ChordGroup { Index = 1, StartAngle = 0.2, EndAngle = 1.2, Value = 3 };
        var chordDataRecord = new ChordData { Groups = new[] { chordGroup }, Chords = new[] { chordArc } };
        var forceLink = new ForceLink(1, 2, 0.5, 10);
        forceLink.Deconstruct(out var forceSource, out var forceTarget, out var forceStrength, out var forceDistance);
        var pieRecord = new PieArc<string>("record", 2, 1, 0.1, 1.1, 0.05);
        pieRecord.Deconstruct(out var pieData, out var pieValue, out var pieIndex, out var pieStart,
            out var pieEnd, out var piePad);
        var stackPoint = new StackPoint(2, 5);
        stackPoint.Deconstruct(out var stackY0, out var stackY1);
        var packRoot = new PackNode<string> { Data = "root" };
        var packChild = new PackNode<string> { Data = "child", Parent = packRoot };
        packRoot.Children.Add(packChild);
        var partitionRoot = new PartitionNode<string> { Data = "root" };
        var partitionChild = new PartitionNode<string> { Data = "child", Parent = partitionRoot };
        partitionRoot.Children.Add(partitionChild);
        var treemapRoot = new TreemapNode<string> { Data = "root" };
        var treemapChild = new TreemapNode<string> { Data = "child", Parent = treemapRoot };
        treemapRoot.Children.Add(treemapChild);
        var treeRoot = new TreeLayout<string>().Hierarchy("root", value => value == "root" ? new[] { "child" } : null);
        var structFlags = string.Join("/", new[]
        {
            chordArc.Equals(chordArc), chordArc.Equals((object)chordArc), chordArc.GetHashCode() == chordArc.GetHashCode(), chordArc.ToString().Length > 0,
            chordDataRecord.Equals(chordDataRecord), chordDataRecord.Equals((object)chordDataRecord), chordDataRecord.GetHashCode() == chordDataRecord.GetHashCode(), chordDataRecord.ToString().Length > 0,
            chordEnd.Equals(chordEnd), chordEnd.Equals((object)chordEnd), chordEnd.GetHashCode() == chordEnd.GetHashCode(), chordEnd.ToString().Length > 0,
            chordGroup.Equals(chordGroup), chordGroup.Equals((object)chordGroup), chordGroup.GetHashCode() == chordGroup.GetHashCode(), chordGroup.ToString().Length > 0,
            forceLink.Equals(forceLink), forceLink.Equals((object)forceLink), forceLink.GetHashCode() == forceLink.GetHashCode(), forceLink.ToString().Length > 0,
            pieRecord.Equals(pieRecord), pieRecord.Equals((object)pieRecord), pieRecord.GetHashCode() == pieRecord.GetHashCode(), pieRecord.ToString().Length > 0,
            stackPoint.Equals(stackPoint), stackPoint.Equals((object)stackPoint), stackPoint.GetHashCode() == stackPoint.GetHashCode(), stackPoint.ToString().Length > 0
        });
        results.Add("structs:" + structFlags + "/" +
            $"{forceSource},{forceTarget},{forceStrength},{forceDistance}/{pieData},{pieValue},{pieIndex},{pieStart},{pieEnd},{piePad}/{stackY0},{stackY1}/" +
            packRoot.Descendants().Count() + "/" + partitionChild.Ancestors().Count() + "/" + partitionRoot.Descendants().Count() + "/" +
            treemapRoot.Descendants().Count() + "/" + treeRoot.Descendants().Count());

        var areaFactory = AreaGenerator.Create<(double x, double y)>(p => p.x, p => p.y, p => p.y + 1)
            .SetX((p, _) => p.x)
            .SetX0((p, _) => p.x)
            .SetX1((p, _) => p.x + 1)
            .SetY0((_, _) => 0)
            .SetY1((p, _) => p.y)
            .SetDefined((_, i) => i != 1)
            .SetDigits(2);
        var areaFactoryPath = areaFactory.Generate(new (double, double)[] { (0, 1), (1, 2), (2, 3) }) ?? "";
        var binFactory = BinGenerator.Create<double>(value => value)
            .SetValue(value => value * 2)
            .SetThresholds((_, _) => new[] { 2d, 6d });
        var binFactoryResult = binFactory.Generate(new[] { 0d, 1, 2, 3 });
        var separatedCluster = ClusterLayout.Create<Triple>()
            .Size(100, 80)
            .Separation((a, b) => a.Parent == b.Parent ? 1 : 2);
        var separatedTree = separatedCluster.Hierarchy(new Triple(0, 0, 0), t => t.A == 0
            ? new[] { new Triple(1, 0, 0), new Triple(2, 0, 0) } : null);
        separatedCluster.Layout(separatedTree);
        var forceNode = new ForceNode { Radius = 5, Label = "radius" };
        var lineSetter = LineGenerator.FromArrays().SetY((_, index) => index * 2);
        var lineSetterPath = lineSetter.Generate(new[] { new[] { 0d, 1 }, new[] { 2d, 3 } }) ?? "";
        var linkSetter = new LinkGenerator<(double x, double y)>(p => p, p => (p.x + 2, p.y + 3))
            .SetDigits(2)
            .SetSource(p => p)
            .SetTarget(p => (p.x + 2, p.y + 3));
        var linkSetterPath = linkSetter.Generate((1d, 2d)) ?? "";
        var packConfigured = PackLayout.Create<string>().SetPadding(1).Size(40)
            .Layout("root", value => value == "root" ? new[] { "child" } : null, value => value == "child" ? 2 : 0);
        var partitionConfigured = PartitionLayout.Create<string>().Size(20, 20).SetPadding(1).SetRound(true)
            .Layout(partitionRoot);
        var pathFactory = PathBuilder.Create().MoveTo(0, 0).LineTo(1, 1).ToString();
        var pathRoundFactory = PathBuilder.CreateRound(2).MoveTo(0, 0).LineTo(1.2345, 2.3456).ToString();
        var pieFactory = PieGenerator.Create<string>(value => value.Length);
        var pieFactoryResult = pieFactory.SetValue((value, index) => value.Length + index)
            .SetSort((a, b) => a.Length.CompareTo(b.Length))
            .Generate(new[] { "a", "bbb" });
        var pieOneShot = PieGenerator.Generate(new[] { "a", "bb" }, value => value.Length, false, 0.1);
        var radialAreaConfigured = new RadialAreaGenerator<(double angle, double radius)>((p, _) => p.angle,
            (_, _) => 4, (p, _) => p.radius)
            .SetAngle((p, _) => p.angle)
            .SetStartAngle((p, _) => p.angle)
            .SetEndAngle((p, _) => p.angle + 0.1)
            .SetInnerRadius((_, _) => 4)
            .SetOuterRadius((p, _) => p.radius)
            .SetDefined((_, i) => i != 1)
            .SetDigits(2)
            .Generate(new (double, double)[] { (0, 8), (1, 9), (2, 10) }) ?? "";
        var radialLineConfigured = new RadialLineGenerator<(double angle, double radius)>((p, _) => p.angle,
            (p, _) => p.radius)
            .SetAngle((p, _) => p.angle)
            .SetRadius((p, _) => p.radius)
            .SetDefined((_, i) => i != 1)
            .SetDigits(2)
            .Generate(new (double, double)[] { (0, 8), (1, 9), (2, 10) }) ?? "";
        var radialLinkConfigured = new RadialLinkGenerator<((double angle, double radius) source, (double angle, double radius) target)>(
            p => p.source, p => p.target)
            .SetSource(p => p.source)
            .SetTarget(p => p.target)
            .SetDigits(2)
            .Generate((source: (0d, 8d), target: (Math.PI, 10d))) ?? "";
        var ribbonDigits = new RibbonGenerator().SetDigits(2).Generate(partialChord.Chords[0]) ?? "";
        var sankeyConfigured = new SankeyLayout().Size(100, 80).SetAlign(SankeyNodeAlign.Right)
            .SetIterations(1).SetNodeWidth(10).Layout(sankey);
        sankey.Nodes[0].Label = "source";
        var mutableStackPoint = new StackPoint(0, 1) { Y0 = 2, Y1 = 4 };
        var symbolDigits = SymbolGenerator.Create<object?>(D3Symbol.Circle, 16).SetDigits(2).Generate(null) ?? "";
        var treemapHierarchy = TreemapLayout.Create<string>()
            .Hierarchy("root", value => value == "root" ? new[] { "child" } : null, value => value == "child" ? 2 : 0);
        var treemapConfigured = TreemapLayout.Create<string>().Size(40, 30).SetPadding(1)
            .SetPaddingInner(0.5).SetPaddingOuter(1.5).SetTiling(TreemapTiling.Slice);
        treemapConfigured.Layout(treemapHierarchy);
        results.Add("setters:" + areaFactoryPath + "/" + string.Join(";", binFactoryResult.Select(b => b.Count)) + "/" +
            separatedTree.Descendants().Count() + "/" + forceNode.Radius + "/" + partialDelaunay.Halfedges.Length + "/" +
            lineSetterPath + "/" + linkSetterPath + "/" + packConfigured.Descendants().Count() + "/" +
            partitionConfigured.Height + "/" + pathFactory + "/" + pathRoundFactory + "/" + pieFactoryResult.Length + "/" +
            pieOneShot.Length + "/" + radialAreaConfigured + "/" + radialLineConfigured + "/" + radialLinkConfigured + "/" +
            ribbonDigits + "/" + sankeyConfigured.Nodes[0].Height + "/" + sankey.Nodes[0].Label + "/" +
            mutableStackPoint.Y0 + "," + mutableStackPoint.Y1 + "/" + symbolDigits + "/" + treemapHierarchy.Children.Count);
        var arcInstanceCentroid = new ArcGenerator().Centroid(0, Math.PI / 2, 5, 25);
        var arcStaticCentroid = ArcGenerator.Centroid(0, Math.PI / 2, 5, 25);
        var symbolOverload = SymbolGenerator.Create()
            .SetSize(16)
            .SetType(D3Symbol.Square)
            .Generate(null) ?? "";
        var symbolDelegateOverload = new SymbolGenerator<object?>(
                (_, _) => D3Symbol.Circle, (_, _) => 9)
            .SetSize((_, index) => 9 + index)
            .SetType((_, _) => D3Symbol.Triangle)
            .Generate(null, 1) ?? "";
        results.Add("ambiguous:" + N(arcInstanceCentroid.x, arcInstanceCentroid.y) + "/" +
            N(arcStaticCentroid.x, arcStaticCentroid.y) + "/" + symbolOverload + "/" + symbolDelegateOverload);
        return results.ToArray();
    }
}
