using System.Windows;
using DS4Windows;
using System.Windows.Media;

namespace DS4WinWPF.DS4Forms;

internal static class DualShock3Artwork
{
    internal const string ResourceName = "Controllers/DualShock3/Front.png";
    internal const double Width = 1536;
    internal const double Height = 1024;

    internal static Geometry GetControl(DS4Controls control)
    {
        return control switch
        {
            DS4Controls.Cross => Face(1227.5, 514),
            DS4Controls.Circle => Face(1345, 398),
            DS4Controls.Square => Face(1113.5, 398),
            DS4Controls.Triangle => Face(1227, 286),
            DS4Controls.PS => new EllipseGeometry(new Point(767.5, 484.5), 45.5, 46.5),
            DS4Controls.Share => new RectangleGeometry(new Rect(597, 385, 78, 48), 9, 9),
            DS4Controls.Options => Geometry.Parse("M865,390 C865,382 870,378 877,381 L939,400 C948,402 948,412 939,415 L877,434 C870,437 865,432 865,425 Z"),
            DS4Controls.L1 => Geometry.Parse("M200,154 C201,142 201,121 210,112 C230,95 277,90 313,90 C348,90 394,97 414,109 C425,115 426,130 427,154 C428,165 422,171 411,167 C378,154 348,147 313,147 C279,147 247,155 217,167 C205,172 198,165 200,154 Z"),
            DS4Controls.R1 => Reflect(DS4Controls.L1),
            DS4Controls.L2 => Geometry.Parse("M213,99 L220,55 C222,40 233,30 251,26 C283,15 322,15 351,19 C386,23 405,32 412,49 C416,59 417,78 422,99 C390,87 349,79 315,79 C278,79 245,86 213,99 Z"),
            DS4Controls.R2 => Reflect(DS4Controls.L2),
            DS4Controls.DpadUp => Geometry.Parse("M266,279 Q266,262 282,262 L342,262 Q358,262 358,279 L358,329 Q358,341 349,349 L326,371 Q312,382 299,371 L275,349 Q266,341 266,330 Z"),
            DS4Controls.DpadDown => Geometry.Parse("M266,514 L266,465 Q266,455 274,446 L299,422 Q312,412 325,422 L350,446 Q358,455 358,465 L358,514 Q358,532 341,532 L283,532 Q266,532 266,514 Z"),
            DS4Controls.DpadLeft => Geometry.Parse("M175,367 Q175,349 192,349 L245,349 Q254,349 262,357 L286,381 Q297,396 286,411 L262,436 Q254,444 245,444 L192,444 Q175,444 175,427 Z"),
            DS4Controls.DpadRight => Geometry.Parse("M449,367 Q449,349 432,349 L379,349 Q370,349 362,357 L338,381 Q327,396 338,411 L362,436 Q370,444 379,444 L432,444 Q449,444 449,427 Z"),
            DS4Controls.L3 => Stick(536, 647, 0),
            DS4Controls.LYNeg => Stick(536, 647, 1),
            DS4Controls.LXPos => Stick(536, 647, 2),
            DS4Controls.LYPos => Stick(536, 647, 3),
            DS4Controls.LXNeg => Stick(536, 647, 4),
            DS4Controls.R3 => Stick(997, 647, 0),
            DS4Controls.RYNeg => Stick(997, 647, 1),
            DS4Controls.RXPos => Stick(997, 647, 2),
            DS4Controls.RYPos => Stick(997, 647, 3),
            DS4Controls.RXNeg => Stick(997, 647, 4),
            _ => Geometry.Empty,
        };
    }

    internal static Geometry Fit(DS4Controls control, double width, double height)
    {
        double scale = System.Math.Min(width / Width, height / Height);
        Geometry geometry = GetControl(control);
        return new GeometryGroup
        {
            Children = new GeometryCollection { geometry },
            Transform = new MatrixTransform(scale, 0, 0, scale,
                (width - Width * scale) / 2, (height - Height * scale) / 2),
        };
    }

    private static Geometry Face(double x, double y) =>
        new EllipseGeometry(new Point(x, y), 58.5, 59);

    private static Geometry Reflect(DS4Controls control)
    {
        return new GeometryGroup
        {
            Children = new GeometryCollection { GetControl(control) },
            Transform = new MatrixTransform(-1, 0, 0, 1, Width, 0),
        };
    }

    private static Geometry Stick(double x, double y, int direction)
    {
        if (direction == 0)
            return new EllipseGeometry(new Point(x, y), 49, 49);

        // Split the visible stick cap into four directions around the click target.
        var circle = new EllipseGeometry(new Point(x, y), 114.5, 118.5);
        var inner = new EllipseGeometry(new Point(x, y), 49, 49);
        var ring = new CombinedGeometry(GeometryCombineMode.Exclude, circle, inner);
        var wedge = new PathGeometry(new[]
        {
            new PathFigure(new Point(x, y), new[]
            {
                new LineSegment(new Point(x - 120, y - 120), true),
                new LineSegment(new Point(x + 120, y - 120), true)
            }, true),
        });
        wedge.Transform = new RotateTransform((direction - 1) * 90, x, y);
        return new CombinedGeometry(GeometryCombineMode.Intersect, ring, wedge);
    }
}
