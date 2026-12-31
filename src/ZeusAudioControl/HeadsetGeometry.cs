using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace ZeusAudioControl;

// Geometria 3D original, gerada em código (sem assets de marca):
// headset over-ear genérico, variante do H510-PRO, earbuds e caixa de
// som. Renderizada pelo Viewport3D do WPF; não precisa de assinatura
// digital nem de driver.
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
        foreach (var mesh in parts.Values) mesh.Freeze();
        return parts;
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
        const int sides = 28;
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
        var parts = Enum.GetValues<Surface>().ToDictionary(surface => surface, _ => new MeshGeometry3D());
        var width = wireless ? 1.46 : 1.38;
        Arc(parts[Surface.Shell], width, 1.75, .13, .34, .04, Math.PI - .04);
        Arc(parts[Surface.Metal], width + .004, 1.75, .025, .335, .16, Math.PI - .16);
        Arc(parts[Surface.Cushion], width - .07, 1.66, .125, .30, .30, Math.PI - .30);
        Arc(parts[Surface.Trim], width - .155, 1.51, .032, .20, .40, Math.PI - .40);

        foreach (var side in new[] { -1, 1 })
        {
            var centerY = -.64;
            var centerZ = .035;
            var support = new Point3D(side * width, .10, 0);
            Pipe(parts[Surface.Metal], [support, new(side * (width + .04), -.13, 0), new(side * (width + .09), -.32, 0)], .068);
            var outer = width + .39;
            Pipe(parts[Surface.Shell], [new(side * (width + .06), -.11, 0), new(side * (width + .24), -.28, .15),
                new(side * outer, -.43, .31), new(side * outer, -.65, .40)], .086);
            Pipe(parts[Surface.Shell], [new(side * (width + .06), -.11, 0), new(side * (width + .24), -.28, -.14),
                new(side * outer, -.43, -.28), new(side * outer, -.65, -.37)], .086);

            Oval(parts[Surface.Shell], side, centerY, centerZ,
                [(width - .08, .75, .57), (width + .08, .85, .67), (width + .37, .83, .64), (width + .48, .72, .55)]);
            Oval(parts[Surface.Trim], side, centerY, centerZ,
                [(width + .448, .727, .576), (width + .49, .721, .566), (width + .51, .674, .524)]);
            Oval(parts[Surface.Shell], side, centerY, centerZ,
                [(width + .488, .675, .526), (width + .54, .60, .46), (width + .56, .57, .42), (width + .56, 0, 0)]);
            Oval(parts[Surface.Cushion], side, centerY, centerZ,
                [(width + .04, .80, .61), (width - .08, .84, .66), (width - .27, .82, .63),
                 (width - .37, .72, .55), (width - .39, .54, .38), (width - .31, .44, .29), (width - .17, .43, .28)]);
            Oval(parts[Surface.Inset], side, centerY, centerZ,
                [(width - .165, .45, .31), (width - .18, .35, .23), (width - .19, 0, 0)]);

            if (wireless)
            {
                var cap = side * (width + .565);
                Pipe(parts[Surface.Trim], [new(cap, -.86, -.16), new(cap, -.62, -.04), new(cap, -.43, .19)], .019);
                Pipe(parts[Surface.Trim], [new(cap, -.87, -.01), new(cap, -.65, .10), new(cap, -.51, .23)], .015);
                Pipe(parts[Surface.Metal], [new(side * (width + .18), -1.33, -.26), new(side * (width + .27), -1.33, -.26)], .055);
            }
        }

        var mic = new Point3D(-width - .19, -1.03, .47);
        Pipe(parts[Surface.Metal], [mic, new(-width - .10, -1.13, .65)], .078);
        Pipe(parts[Surface.Shell], [new(-width - .10, -1.13, .65), new(-1.35, -1.27, .84),
            new(-1.12, -1.37, 1.08), new(-.87, -1.41, 1.30), new(-.65, -1.43, 1.47)], .050);
        Pipe(parts[Surface.Trim], [new(-.71, -1.425, 1.42), new(-.63, -1.435, 1.49)], .060);
        Pipe(parts[Surface.Inset], [new(-.65, -1.43, 1.46), new(-.53, -1.45, 1.55), new(-.28, -1.45, 1.72)], .097);

        foreach (var mesh in parts.Values) mesh.Freeze();
        return parts;
    }

    private static void Arc(MeshGeometry3D mesh, double x, double y, double thickness, double depth, double from, double to)
    {
        const int steps = 36;
        const int sides = 12;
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
                mesh.Positions.Add(new((x + radial) * c, (y + radial) * s + .10, depth * Rounded(Math.Sin(section), .58)));
            }
        }
        Stitch(mesh, first, steps + 1, sides);
    }

    private static void Oval(MeshGeometry3D mesh, int side, double y, double z, (double X, double Y, double Z)[] sections)
    {
        const int sides = 32;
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

    private static void Pipe(MeshGeometry3D mesh, Point3D[] path, double radius)
    {
        const int sides = 10;
        var first = mesh.Positions.Count;
        for (var i = 0; i < path.Length; i++)
        {
            var direction = path[Math.Min(i + 1, path.Length - 1)] - path[Math.Max(i - 1, 0)];
            direction.Normalize();
            var up = Math.Abs(direction.Y) > .9 ? new Vector3D(0, 0, 1) : new Vector3D(0, 1, 0);
            var a = Vector3D.CrossProduct(direction, up);
            a.Normalize();
            var b = Vector3D.CrossProduct(direction, a);
            var crossSection = i == 0 || i == path.Length - 1 ? radius * .65 : radius;
            for (var j = 0; j < sides; j++)
            {
                var angle = 2 * Math.PI * j / sides;
                mesh.Positions.Add(path[i] + crossSection * (Math.Cos(angle) * a + Math.Sin(angle) * b));
            }
        }
        Stitch(mesh, first, path.Length, sides);
        for (var j = 1; j < sides - 1; j++)
        {
            Triangle(mesh, first, first + j + 1, first + j);
            var last = first + (path.Length - 1) * sides;
            Triangle(mesh, last, last + j, last + j + 1);
        }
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
