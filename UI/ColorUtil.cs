using System;
using System.Windows.Media;

namespace TeluzaPets.UI
{
    public static class ColorUtil
    {
        public static Color Parse(string hex, Color? fallback = null)
        {
            try { return (Color)ColorConverter.ConvertFromString(hex); }
            catch { return fallback ?? Colors.White; }
        }

        public static SolidColorBrush Brush(string hex, Color? fallback = null)
        {
            var b = new SolidColorBrush(Parse(hex, fallback ?? Colors.White));
            b.Freeze();
            return b;
        }

        public static Color Shade(Color c, double amount)
        {
            // amount > 0 lightens, < 0 darkens
            if (amount >= 0)
            {
                return Color.FromRgb(
                    (byte)(c.R + (255 - c.R) * amount),
                    (byte)(c.G + (255 - c.G) * amount),
                    (byte)(c.B + (255 - c.B) * amount));
            }
            double f = 1 + amount;
            return Color.FromRgb((byte)(c.R * f), (byte)(c.G * f), (byte)(c.B * f));
        }

        public static SolidColorBrush WithAlpha(Color c, byte alpha)
        {
            var b = new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
            b.Freeze();
            return b;
        }
    }
}