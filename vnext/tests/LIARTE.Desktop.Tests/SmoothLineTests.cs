using Avalonia;
using LIARTE.Design.Controls;

namespace LIARTE.Desktop.Tests;

public sealed class SmoothLineTests
{
    /// <summary>A curva é só acabamento: entre dois meses, ela não pode passar do maior nem do menor deles.</summary>
    [Theory]
    [InlineData(new double[] { 10, 10, 80, 5, 5, 90 })]
    [InlineData(new double[] { 0, 100, 0, 100, 0, 100 })]
    [InlineData(new double[] { 5, 6, 7, 200, 201, 202 })]
    [InlineData(new double[] { -40, 30, 30, -10, 0, 0 })]
    public void Curva_nunca_ultrapassa_os_valores_vizinhos(double[] values)
    {
        var points = values.Select((value, index) => new Point(index * 40, value)).ToArray();
        var controls = SmoothLine.Controls(points);
        Assert.Equal(points.Length - 1, controls.Count);
        for (var index = 0; index < controls.Count; index++)
        {
            var (from, to) = (points[index].Y, points[index + 1].Y);
            for (var step = 0; step <= 50; step++)
            {
                var t = step / 50d;
                var y = (Math.Pow(1 - t, 3) * from) + (3 * Math.Pow(1 - t, 2) * t * controls[index].First.Y)
                    + (3 * (1 - t) * t * t * controls[index].Second.Y) + (Math.Pow(t, 3) * to);
                Assert.InRange(y, Math.Min(from, to) - 1e-9, Math.Max(from, to) + 1e-9);
            }
        }
    }

    [Fact]
    public void Um_ponto_isolado_nao_gera_trecho() => Assert.Empty(SmoothLine.Controls([new Point(1, 2)]));
}
