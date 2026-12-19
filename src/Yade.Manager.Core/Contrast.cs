namespace Yade.Manager.Core;

/// <summary>A colour without transparency.</summary>
public readonly record struct Rgb(byte R, byte G, byte B);

/// <summary>Contrast after WCAG 2.1, for colours that do not come from the tokens, such as the syntax colours of the code
/// view (change raise-contrast-on-anthracite).</summary>
public static class Contrast
{
    /// <summary>Least ratio of text.</summary>
    public const double Text = 4.5;

    public static double Ratio(Rgb one, Rgb other)
    {
        var (a, b) = (Luminance(one), Luminance(other));
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    /// <summary><paramref name="color"/>, mixed with as little white as needed to be readable on the dark
    /// <paramref name="ground"/>; the hue stays.</summary>
    public static Rgb Readable(Rgb color, Rgb ground, double least = Text)
    {
        for (var white = 0; white < 100; white += 5)
        {
            var lighter = new Rgb(Mix(color.R, white), Mix(color.G, white), Mix(color.B, white));
            if (Ratio(lighter, ground) >= least)
            {
                return lighter;
            }
        }

        return new Rgb(255, 255, 255);
    }

    /// <summary>The lighter of two grounds: what is readable on it is readable on the other one, too.</summary>
    public static Rgb Lighter(Rgb one, Rgb other) => Luminance(one) >= Luminance(other) ? one : other;

    private static byte Mix(byte channel, int white) => (byte)(channel + ((255 - channel) * white / 100));

    private static double Luminance(Rgb color)
    {
        static double Channel(byte raw)
        {
            var value = raw / 255d;
            return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Channel(color.R)) + (0.7152 * Channel(color.G)) + (0.0722 * Channel(color.B));
    }
}
