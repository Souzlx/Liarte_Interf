using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace LIARTE.Design.Controls;

/// <summary>
/// Marca oficial sobre fundo escuro: as letras ficam brancas e o "A" conserva as cores originais,
/// com o mesmo recorte (22% a 47% da largura) da versão Python. O arquivo não é alterado.
/// </summary>
public sealed class BrandLogo : Control
{
    private const double ColoredStart = 0.22;
    private const double ColoredEnd = 0.47;

    public static readonly StyledProperty<Bitmap?> SourceProperty = AvaloniaProperty.Register<BrandLogo, Bitmap?>(nameof(Source));

    static BrandLogo()
    {
        AffectsRender<BrandLogo>(SourceProperty);
        AffectsMeasure<BrandLogo>(SourceProperty);
    }

    public BrandLogo()
    {
        AutomationProperties.SetName(this, "LIARTE");
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.HighQuality);
    }

    public Bitmap? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        if (Source is not { } source)
        {
            return;
        }

        var area = new Rect(Bounds.Size);
        var left = area.Width * ColoredStart;
        var right = area.Width * ColoredEnd;
        var mask = new ImageBrush(source) { Stretch = Stretch.Fill };
        foreach (var letters in new[] { new Rect(0, 0, left, area.Height), new Rect(right, 0, area.Width - right, area.Height) })
        {
            using (context.PushClip(letters))
            using (context.PushOpacityMask(mask, area))
            {
                context.FillRectangle(Brushes.White, area);
            }
        }

        using (context.PushClip(new Rect(left, 0, right - left, area.Height)))
        {
            context.DrawImage(source, area);
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Source is not { } source)
        {
            return default;
        }

        var ratio = source.Size.Width / source.Size.Height;
        var height = double.IsFinite(availableSize.Height) ? availableSize.Height : source.Size.Height;
        return new Size(Math.Min(height * ratio, availableSize.Width), Math.Min(height, availableSize.Width / ratio));
    }
}
