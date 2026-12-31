using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace ZeusAudioControl;

// Geometria 3D original, gerada em código (sem assets de marca):
// headset over-ear realista (arco acolchoado segmentado, sliders e
// yokes metálicos, conchas ovais com almofada profunda, anel de detalhe
// e microfone boom com espuma), variante do H510-PRO, earbuds e caixa
// de som. Normais suaves calculadas por vértice para sombreamento
// contínuo no Viewport3D do WPF; não precisa de assinatura digital
// nem de driver.
internal static class HeadsetGeometry
{
    internal enum Surface { Shell, Trim, Cushion, Metal, Inset }

    private static readonly Lazy<IReadOnlyDictionary<Surface, MeshGeometry3D>> Wireless = new(() => Build(true));
    private static readonly Lazy<IReadOnlyDictionary<Surface, MeshGeometry3D>> Generic = new(() => Build(false));
    private static readonly Lazy<IReadOnlyDictionary<Surface, MeshGeometry3D>> Buds = new(BuildEarbuds);
    private static readonly Lazy<IReadOnlyDictionary<Surface, MeshGeometry3D>> Box = new(BuildSpeaker);

    public static IReadOnlyDictionary<Surface, MeshGeometry3D> For(HeadsetIdentity identity) =>
        identity.Form switch
        {
            HeadsetForm.Earbuds => Buds.Value,
            HeadsetForm.Speaker => Box.Value,
            _ => identity.IsH510 ? Wireless.Value : Generic.Value
        };

    private static Dictionary<Surface, MeshGeometry3D> EmptyParts() =>
        Enum.GetValues<Surface>().ToDictionary(surface => surface, _ => new MeshGeometry3D());

    private static IReadOnlyDictionary<Surface, MeshGeometry3D> Frozen(
        Dictionary<Surface, MeshGeometry3D> parts)
    {
        foreach (var mesh in parts.Values)
        {
            SmoothNormals(mesh);
            mesh.Freeze();
        }
        return parts;
    }

    // Normais suaves: média das normais das faces por vértice. É o que
    // tira o aspecto "facetado/chapado" e dá volume real às curvas.
    private static void SmoothNormals(MeshGeometry3D mesh)
    {
        var normals = new Vector3D[mesh.Positions.Count];
        for (var i = 0; i + 2 < mesh.TriangleIndices.Count; i += 3)
        {
            var a = mesh.TriangleIndices[i];
            var b = mesh.TriangleIndices[i + 1];
            var c = mesh.TriangleIndices[i + 2];
            var normal = Vector3D.CrossProduct(
                mesh.Positions[b] - mesh.Positions[a],
                mesh.Positions[c] - mesh.Positions[a]);
            normals[a] += normal;
            normals[b] += normal;
            normals[c] += normal;
        }
        mesh.Normals.Clear();
        foreach (var normal in normals)
        {
            var length = normal.Length;
            mesh.Normals.Add(length > 1e-9
                ? normal / length
                : new Vector3D(0, 0, 1));
        }
    }

    // Par de earbuds: corpo oval + haste, detalhe colorido na face externa.
    private static IReadOnlyDictionary<Surface, MeshGeometry3D> BuildEarbuds()
    {
        var parts = EmptyParts();
        foreach (var side in new[] { -1, 1 })
        {
            var x = side * .72;
            Oval(parts[Surface.Shell], side, .55, 0,
                [(Math.Abs(x) - .34, .30, .30), (Math.Abs(x) - .10, .46, .44),
                 (Math.Abs(x) + .22, .44, .42), (Math.Abs(x) + .40, .30, .30),
                 (Math.Abs(x) + .44, 0, 0)]);
            Oval(parts[Surface.Trim], side, .55, 0,
                [(Math.Abs(x) + .36, .20, .20), (Math.Abs(x) + .45, .16, .16),
                 (Math.Abs(x) + .46, 0, 0)]);
            Oval(parts[Surface.Cushion], side, .55, .10,
                [(Math.Abs(x) - .30, .22, .20), (Math.Abs(x) - .48, .16, .14),
                 (Math.Abs(x) - .52, 0, 0)]);
            Pipe(parts[Surface.Shell],
                [new(x + side * .18, .28, -.05), new(x + side * .24, -.25, -.08),
                 new(x + side * .26, -.85, -.10)], .13);
            Pipe(parts[Surface.Trim],
                [new(x + side * .26, -.82, -.10), new(x + side * .26, -1.02, -.10)], .135);
        }
        return Frozen(parts);
    }

    // Caixa de som: corpo arredondado, woofer e tweeter na face frontal.
    private static IReadOnlyDictionary<Surface, MeshGeometry3D> BuildSpeaker()
    {
        var parts = EmptyParts();
        BoxMesh(parts[Surface.Shell], 0, 0, 0, 1.15, 1.55, .85, .16);
        // Cones como tubos curtos apontando para a face frontal (+Z).
        Pipe(parts[Surface.Trim], [new(0, -.45, .80), new(0, -.45, .92)], .60);
        Pipe(parts[Surface.Inset], [new(0, -.45, .90), new(0, -.45, .98)], .34);
        Pipe(parts[Surface.Trim], [new(0, .78, .80), new(0, .78, .90)], .30);
        Pipe(parts[Surface.Inset], [new(0, .78, .88), new(0, .78, .95)], .16);
        Pipe(parts[Surface.Trim], [new(-.85, -1.48, .86), new(.85, -1.48, .86)], .045);
        return Frozen(parts);
    }

    // Caixa com cantos arredondados via anéis ovais empilhados em Y.
    private static void BoxMesh(MeshGeometry3D mesh, double cx, double cy, double cz,
        double halfWidth, double halfHeight, double halfDepth, double round)
    {
        var sections = new[]
        {
            (cy - halfHeight, halfWidth - round, halfDepth - round),
            (cy - halfHeight + round, halfWidth, halfDepth),
            (cy + halfHeight - round, halfWidth, halfDepth),
            (cy + halfHeight, halfWidth - round, halfDepth - round)
        };
        const int sides = 36;
        var first = mesh.Positions.Count;
        foreach (var (y, width, depth) in sections)
        {
            for (var j = 0; j < sides; j++)
            {
                var angle = 2 * Math.PI * j / sides;
                mesh.Positions.Add(new(
                    cx + width * Rounded(Math.Cos(angle), .55), y,
                    cz + depth * Rounded(Math.Sin(angle), .55)));
            }
        }
        Stitch(mesh, first, sections.Length, sides);
        // Tampas simples em leque.
        var bottom = mesh.Positions.Count;
        mesh.Positions.Add(new(cx, cy - halfHeight, cz));
        var top = mesh.Positions.Count;
        mesh.Positions.Add(new(cx, cy + halfHeight, cz));
        var lastRing = first + (sections.Length - 1) * sides;
        for (var j = 0; j < sides; j++)
        {
            Triangle(mesh, bottom, first + (j + 1) % sides, first + j);
            Triangle(mesh, top, lastRing + j, lastRing + (j + 1) % sides);
        }
    }

    private static IReadOnlyDictionary<Surface, MeshGeometry3D> Build(bool wireless)
    {
        var parts = EmptyParts();
        var width = wireless ? 1.42 : 1.36;

        // Arco principal: casca espessa e larga, faixa metálica interna,
        // almofada segmentada em 5 gomos e costura na cor da marca.
        Arc(parts[Surface.Shell], width, 1.72, .165, .37, .03, Math.PI - .03);
        Arc(parts[Surface.Metal], width - .015, 1.72, .05, .345, .18, Math.PI - .18);
        for (var pad = 0; pad < 5; pad++)
        {
            var from = .62 + pad * .40;
            Arc(parts[Surface.Cushion], width - .11, 1.62, .135, .315, from, from + .30);
        }
        Arc(parts[Surface.Trim], width - .02, 1.72, .175, .02, .35, Math.PI - .35, .335);
        Arc(parts[Surface.Trim], width - .02, 1.72, .175, .02, .35, Math.PI - .35, -.335);

        foreach (var side in new[] { -1, 1 })
        {
            var centerY = -.62;
            var centerZ = .035;

            // Slider vertical metálico saindo da ponta do arco.
            BoxMesh(parts[Surface.Metal], side * (width + .01), .02, 0, .075, .26, .11, .035);
            BoxMesh(parts[Surface.Shell], side * (width + .01), .30, 0, .11, .13, .16, .05);

            // Yoke em garfo: dois braços curvos (frente/trás) até os
            // pivôs da concha, como num headset gamer real.
            foreach (var front in new[] { 1, -1 })
            {
                Pipe(parts[Surface.Metal],
                    [new(side * (width + .03), -.10, front * .05),
                     new(side * (width + .16), -.22, front * .34),
                     new(side * (width + .30), -.40, front * .55),
                     new(side * (width + .34), -.52, front * .58)], .058);
                // Pivô: disco metálico + tampa na cor da marca.
                Pipe(parts[Surface.Metal],
                    [new(side * (width + .26), -.52, front * .58),
                     new(side * (width + .42), -.52, front * .58)], .095);
                Pipe(parts[Surface.Trim],
                    [new(side * (width + .42), -.52, front * .58),
                     new(side * (width + .47), -.52, front * .58)], .055);
            }

            // Concha oval alta com profundidade: corpo, anel de detalhe
            // na cor da marca e tampa externa em domo.
            Oval(parts[Surface.Shell], side, centerY, centerZ,
                [(width - .10, .78, .58), (width + .02, .90, .68),
                 (width + .28, .94, .71), (width + .46, .88, .66)]);
            Oval(parts[Surface.Trim], side, centerY, centerZ,
                [(width + .455, .885, .665), (width + .50, .865, .645)]);
            Oval(parts[Surface.Shell], side, centerY, centerZ,
                [(width + .50, .86, .64), (width + .60, .76, .56),
                 (width + .66, .58, .42), (width + .68, .34, .24),
                 (width + .68, 0, 0)]);

            // Almofada profunda em formato de rosca (cushion) e cavidade
            // interna com a tela do driver recuada.
            Oval(parts[Surface.Cushion], side, centerY, centerZ,
                [(width + .06, .84, .62), (width - .10, .90, .67),
                 (width - .28, .89, .66), (width - .40, .80, .58),
                 (width - .44, .64, .44), (width - .40, .52, .34),
                 (width - .28, .47, .30)]);
            Oval(parts[Surface.Inset], side, centerY, centerZ,
                [(width - .27, .48, .31), (width - .22, .38, .24),
                 (width - .20, 0, 0)]);
            Oval(parts[Surface.Trim], side, centerY, centerZ,
                [(width - .285, .50, .325), (width - .30, .485, .31)]);

            if (wireless)
            {
                // Linhas de detalhe na tampa externa, roda de volume e
                // botão na parte inferior da concha direita.
                var cap = side * (width + .685);
                Pipe(parts[Surface.Trim], [new(cap, -.88, -.18), new(cap, -.62, -.05), new(cap, -.40, .20)], .018);
                Pipe(parts[Surface.Trim], [new(cap, -.89, -.02), new(cap, -.65, .10), new(cap, -.48, .25)], .014);
                if (side > 0)
                {
                    Pipe(parts[Surface.Metal],
                        [new(side * (width + .30), -1.42, -.30),
                         new(side * (width + .46), -1.42, -.30)], .11);
                    Pipe(parts[Surface.Trim],
                        [new(side * (width + .20), -1.50, .18),
                         new(side * (width + .34), -1.50, .18)], .045);
                }
            }
        }

        // Microfone boom articulado na concha esquerda: base metálica,
        // haste curva, anel de detalhe e cápsula com espuma.
        Pipe(parts[Surface.Metal],
            [new(-width - .32, -1.02, .40), new(-width - .20, -1.14, .58),
             new(-width - .08, -1.22, .72)], .09);
        Pipe(parts[Surface.Shell],
            [new(-width - .08, -1.22, .72), new(-1.28, -1.34, .94),
             new(-1.05, -1.42, 1.16), new(-.82, -1.46, 1.36),
             new(-.66, -1.47, 1.48)], .052);
        Pipe(parts[Surface.Trim],
            [new(-.72, -1.465, 1.43), new(-.64, -1.47, 1.50)], .062);
        Ellipsoid(parts[Surface.Inset],
            new Point3D(-.46, -1.48, 1.64), new Vector3D(.62, -.03, .55), .30, .135);
        Ellipsoid(parts[Surface.Trim],
            new Point3D(-.60, -1.475, 1.53), new Vector3D(.62, -.03, .55), .07, .10);

        return Frozen(parts);
    }

    private static void Arc(MeshGeometry3D mesh, double x, double y, double thickness,
        double depth, double from, double to, double z = 0)
    {
        const int steps = 64;
        const int sides = 20;
        var first = mesh.Positions.Count;
        for (var step = 0; step <= steps; step++)
        {
            var angle = from + (to - from) * step / steps;
            var c = Math.Cos(angle);
            var s = Math.Sin(angle);
            for (var j = 0; j < sides; j++)
            {
                var section = 2 * Math.PI * j / sides;
                var radial = thickness * Rounded(Math.Cos(section), .60);
                mesh.Positions.Add(new((x + radial) * c, (y + radial) * s + .10,
                    z + depth * Rounded(Math.Sin(section), .58)));
            }
        }
        Stitch(mesh, first, steps + 1, sides);
    }

    private static void Oval(MeshGeometry3D mesh, int side, double y, double z, (double X, double Y, double Z)[] sections)
    {
        const int sides = 48;
        var first = mesh.Positions.Count;
        foreach (var (x, height, depth) in sections)
        {
            for (var j = 0; j < sides; j++)
            {
                var angle = side * 2 * Math.PI * j / sides;
                mesh.Positions.Add(new(side * x, y + height * Rounded(Math.Cos(angle), .79), z + depth * Rounded(Math.Sin(angle), .83)));
            }
        }
        Stitch(mesh, first, sections.Length, sides);
    }

    // Elipsoide orientado (cápsula de espuma do microfone).
    private static void Ellipsoid(MeshGeometry3D mesh, Point3D center, Vector3D axis,
        double halfLength, double radius)
    {
        axis.Normalize();
        var up = Math.Abs(axis.Y) > .9 ? new Vector3D(0, 0, 1) : new Vector3D(0, 1, 0);
        var a = Vector3D.CrossProduct(axis, up);
        a.Normalize();
        var b = Vector3D.CrossProduct(axis, a);
        const int rings = 14;
        const int sides = 24;
        var first = mesh.Positions.Count;
        for (var ring = 0; ring <= rings; ring++)
        {
            var t = -1 + 2.0 * ring / rings;
            var profile = radius * Math.Sqrt(Math.Max(0, 1 - t * t));
            var ringCenter = center + axis * (t * halfLength);
            for (var j = 0; j < sides; j++)
            {
                var angle = 2 * Math.PI * j / sides;
                mesh.Positions.Add(ringCenter +
                    profile * (Math.Cos(angle) * a + Math.Sin(angle) * b));
            }
        }
        Stitch(mesh, first, rings + 1, sides);
    }

    private static void Pipe(MeshGeometry3D mesh, Point3D[] path, double radius)
    {
        var points = SmoothPath(path);
        const int sides = 16;
        var first = mesh.Positions.Count;
        for (var i = 0; i < points.Length; i++)
        {
            var direction = points[Math.Min(i + 1, points.Length - 1)] - points[Math.Max(i - 1, 0)];
            if (direction.LengthSquared < 1e-12) direction = new Vector3D(0, 1, 0);
            direction.Normalize();
            var up = Math.Abs(direction.Y) > .9 ? new Vector3D(0, 0, 1) : new Vector3D(0, 1, 0);
            var a = Vector3D.CrossProduct(direction, up);
            a.Normalize();
            var b = Vector3D.CrossProduct(direction, a);
            var crossSection = i == 0 || i == points.Length - 1 ? radius * .72 : radius;
            for (var j = 0; j < sides; j++)
            {
                var angle = 2 * Math.PI * j / sides;
                mesh.Positions.Add(points[i] + crossSection * (Math.Cos(angle) * a + Math.Sin(angle) * b));
            }
        }
        Stitch(mesh, first, points.Length, sides);
        for (var j = 1; j < sides - 1; j++)
        {
            Triangle(mesh, first, first + j + 1, first + j);
            var last = first + (points.Length - 1) * sides;
            Triangle(mesh, last, last + j, last + j + 1);
        }
    }

    // Subdivide o caminho com Catmull-Rom para hastes e boom curvarem
    // de forma contínua em vez de segmentos retos.
    private static Point3D[] SmoothPath(Point3D[] path)
    {
        if (path.Length < 3) return path;
        var points = new List<Point3D>();
        for (var i = 0; i < path.Length - 1; i++)
        {
            var p0 = path[Math.Max(i - 1, 0)];
            var p1 = path[i];
            var p2 = path[i + 1];
            var p3 = path[Math.Min(i + 2, path.Length - 1)];
            for (var step = 0; step < 5; step++)
            {
                var t = step / 5.0;
                var t2 = t * t;
                var t3 = t2 * t;
                points.Add(new Point3D(
                    .5 * (2 * p1.X + (-p0.X + p2.X) * t +
                          (2 * p0.X - 5 * p1.X + 4 * p2.X - p3.X) * t2 +
                          (-p0.X + 3 * p1.X - 3 * p2.X + p3.X) * t3),
                    .5 * (2 * p1.Y + (-p0.Y + p2.Y) * t +
                          (2 * p0.Y - 5 * p1.Y + 4 * p2.Y - p3.Y) * t2 +
                          (-p0.Y + 3 * p1.Y - 3 * p2.Y + p3.Y) * t3),
                    .5 * (2 * p1.Z + (-p0.Z + p2.Z) * t +
                          (2 * p0.Z - 5 * p1.Z + 4 * p2.Z - p3.Z) * t2 +
                          (-p0.Z + 3 * p1.Z - 3 * p2.Z + p3.Z) * t3)));
            }
        }
        points.Add(path[^1]);
        return [.. points];
    }

    private static double Rounded(double value, double power) => Math.CopySign(Math.Pow(Math.Abs(value), power), value);

    private static void Stitch(MeshGeometry3D mesh, int first, int rings, int sides)
    {
        for (var ring = 0; ring < rings - 1; ring++)
        {
            for (var index = 0; index < sides; index++)
            {
                var a = first + ring * sides + index;
                var b = first + ring * sides + (index + 1) % sides;
                Triangle(mesh, a, b, a + sides);
                Triangle(mesh, b, b + sides, a + sides);
            }
        }
    }

    private static void Triangle(MeshGeometry3D mesh, int a, int b, int c)
    {
        mesh.TriangleIndices.Add(a);
        mesh.TriangleIndices.Add(b);
        mesh.TriangleIndices.Add(c);
    }
}
