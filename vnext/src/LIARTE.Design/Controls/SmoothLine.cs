using Avalonia;
using Avalonia.Media;

namespace LIARTE.Design.Controls;

/// <summary>
/// Curva cúbica monotônica (Fritsch–Carlson): passa por todos os pontos e nunca sobe nem desce além
/// deles. Uma curva comum criaria picos entre os meses que não existem nos dados.
/// </summary>
public static class SmoothLine
{
    /// <param name="points">Pontos em ordem crescente e com o mesmo espaçamento horizontal.</param>
    /// <returns>Dois pontos de controle para cada trecho entre pontos vizinhos.</returns>
    public static IReadOnlyList<(Point First, Point Second)> Controls(IReadOnlyList<Point> points)
    {
        if (points.Count < 2)
        {
            return [];
        }

        var slopes = new double[points.Count - 1];
        for (var index = 0; index < slopes.Length; index++)
        {
            slopes[index] = (points[index + 1].Y - points[index].Y) / (points[index + 1].X - points[index].X);
        }

        var tangents = new double[points.Count];
        (tangents[0], tangents[^1]) = (slopes[0], slopes[^1]);
        for (var index = 1; index < slopes.Length; index++)
        {
            // Média harmônica: suave na mesma direção e plana onde a série muda de sentido.
            var (before, after) = (slopes[index - 1], slopes[index]);
            tangents[index] = before * after <= 0 ? 0 : 2 * before * after / (before + after);
        }

        var controls = new (Point, Point)[slopes.Length];
        for (var index = 0; index < controls.Length; index++)
        {
            var (from, to) = (points[index], points[index + 1]);
            var third = (to.X - from.X) / 3;
            controls[index] = (new Point(from.X + third, from.Y + (tangents[index] * third)), new Point(to.X - third, to.Y - (tangents[index + 1] * third)));
        }

        return controls;
    }

    /// <param name="points">Pontos da curva.</param>
    /// <param name="baseline">Quando informada, fecha a área entre a curva e essa altura.</param>
    public static Geometry Geometry(IReadOnlyList<Point> points, double? baseline = null)
    {
        var geometry = new StreamGeometry();
        using var context = geometry.Open();
        context.BeginFigure(points[0], isFilled: baseline is not null);
        var controls = Controls(points);
        for (var index = 0; index < controls.Count; index++)
        {
            context.CubicBezierTo(controls[index].First, controls[index].Second, points[index + 1]);
        }

        if (baseline is { } y)
        {
            context.LineTo(new Point(points[^1].X, y));
            context.LineTo(new Point(points[0].X, y));
        }

        context.EndFigure(isClosed: baseline is not null);
        return geometry;
    }
}
