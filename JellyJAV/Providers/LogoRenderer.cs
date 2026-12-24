namespace JellyJAV.Providers
{
    using System;

    public static class LogoRenderer
    {
        private const float FontSize = 160;
        private const float OutlineWidth = 14;
        private const int Padding = 16;

        public static byte[] Render(string text)
        {
            var skia = CoverCropper.LoadSkiaAssembly();
            Type Get(string name) => skia.GetType("SkiaSharp." + name, true)!;
            object New(string name, params object?[] args) => Activator.CreateInstance(Get(name), args)!;
            object Value(string type, string name) => Enum.Parse(Get(type), name);
            object? Call(string type, string method, params object[] args) =>
                Get(type).GetMethod(method, Array.ConvertAll(args, a => a.GetType()))!.Invoke(null, args);

            using dynamic paint = New("SKPaint");
            paint.IsAntialias = true;
            paint.TextSize = FontSize;
            paint.StrokeWidth = OutlineWidth;
            paint.StrokeJoin = (dynamic)Value("SKStrokeJoin", "Round");
            paint.Typeface = (dynamic?)Call(
                "SKTypeface",
                "FromFamilyName",
                "sans-serif",
                Value("SKFontStyleWeight", "Bold"),
                Value("SKFontStyleWidth", "Normal"),
                Value("SKFontStyleSlant", "Upright"));

            var measured = new[] { text, New("SKRect") };
            Get("SKPaint").GetMethod("MeasureText", new[] { typeof(string), Get("SKRect").MakeByRefType() })!.Invoke((object)paint, measured);
            dynamic bounds = measured[1];
            if (bounds.Width <= 0)
            {
                throw new InvalidOperationException("No font available to draw the logo");
            }

            var width = (int)Math.Ceiling(bounds.Width) + (2 * Padding);
            var height = (int)Math.Ceiling(bounds.Height) + (2 * Padding);
            float x = Padding - bounds.Left;
            float y = Padding - bounds.Top;
            using dynamic surface = Call("SKSurface", "Create", New("SKImageInfo", width, height))!;

            paint.Style = (dynamic)Value("SKPaintStyle", "Stroke");
            paint.Color = (dynamic)New("SKColor", (byte)32, (byte)32, (byte)32);
            surface.Canvas.DrawText(text, x, y, paint);

            paint.Style = (dynamic)Value("SKPaintStyle", "Fill");
            paint.Color = (dynamic)New("SKColor", (byte)255, (byte)255, (byte)255);
            surface.Canvas.DrawText(text, x, y, paint);

            using dynamic image = surface.Snapshot();
            using dynamic data = image.Encode((dynamic)Value("SKEncodedImageFormat", "Png"), 100);
            return data.ToArray();
        }
    }
}
