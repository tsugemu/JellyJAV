namespace JellyJAV.Providers
{
    using System;
    using System.Linq;
    using System.Reflection;

    /// <summary>
    /// Crops a full DVD jacket (back + spine + front) down to the front cover.
    /// Uses the SkiaSharp that Jellyfin already ships, through reflection, so the plugin works with
    /// both SkiaSharp 2.x (Jellyfin 10.10) and 3.x (newer releases) without bundling either.
    /// </summary>
    public static class CoverCropper
    {
        // DMM "pl.jpg" jackets are 800x538 and the front cover is the rightmost 379px.
        private const double FrontCoverRatio = 379.0 / 538.0;

        // Images narrower than this ratio are already a poster and are left alone.
        private const double MinJacketRatio = 1.2;

        private static readonly Lazy<Skia?> SkiaApi = new Lazy<Skia?>(Skia.Load);

        /// <summary>Gets the reason SkiaSharp couldn't be loaded, if any.</summary>
        public static string? LoadError => SkiaApi.Value is null ? Skia.Error : null;

        /// <summary>Crops a DVD jacket to its front cover.</summary>
        /// <param name="image">The encoded image (jpeg, png, webp…).</param>
        /// <param name="cropped">The cropped jpeg, or null when the image doesn't need cropping.</param>
        /// <returns>False if cropping was needed but failed.</returns>
        public static bool TryCropFrontCover(byte[] image, out byte[]? cropped)
        {
            cropped = null;
            var skia = SkiaApi.Value;
            if (skia is null)
            {
                return false;
            }

            object? source = null;
            object? subset = null;
            object? data = null;
            try
            {
                source = skia.FromEncodedData.Invoke(null, new object[] { image });
                if (source is null)
                {
                    return false;
                }

                var width = (int)skia.Width.GetValue(source)!;
                var height = (int)skia.Height.GetValue(source)!;
                if (height == 0 || (double)width / height < MinJacketRatio)
                {
                    return true;
                }

                var cropWidth = Math.Min(width, (int)Math.Round(height * FrontCoverRatio));
                var rect = skia.CreateRect.Invoke(null, new object[] { width - cropWidth, 0, cropWidth, height });
                subset = skia.Subset.Invoke(source, new[] { rect });
                if (subset is null)
                {
                    return false;
                }

                data = skia.Encode.Invoke(subset, new[] { skia.JpegFormat, (object)92 });
                cropped = data is null ? null : (byte[]?)skia.ToArray.Invoke(data, null);
                return cropped is not null;
            }
            catch (Exception)
            {
                cropped = null;
                return false;
            }
            finally
            {
                (data as IDisposable)?.Dispose();
                (subset as IDisposable)?.Dispose();
                (source as IDisposable)?.Dispose();
            }
        }

        internal static Assembly LoadSkiaAssembly()
        {
            return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "SkiaSharp")
                ?? Assembly.Load("SkiaSharp");
        }

        private sealed class Skia
        {
            public static string? Error { get; private set; }

            public MethodInfo FromEncodedData { get; private init; } = null!;

            public PropertyInfo Width { get; private init; } = null!;

            public PropertyInfo Height { get; private init; } = null!;

            public MethodInfo CreateRect { get; private init; } = null!;

            public MethodInfo Subset { get; private init; } = null!;

            public MethodInfo Encode { get; private init; } = null!;

            public object JpegFormat { get; private init; } = null!;

            public MethodInfo ToArray { get; private init; } = null!;

            public static Skia? Load()
            {
                try
                {
                    var assembly = LoadSkiaAssembly();

                    var image = assembly.GetType("SkiaSharp.SKImage", true)!;
                    var rectI = assembly.GetType("SkiaSharp.SKRectI", true)!;
                    var format = assembly.GetType("SkiaSharp.SKEncodedImageFormat", true)!;
                    var data = assembly.GetType("SkiaSharp.SKData", true)!;

                    return new Skia
                    {
                        FromEncodedData = Required(image.GetMethod("FromEncodedData", new[] { typeof(byte[]) }), "SKImage.FromEncodedData(byte[])"),
                        Width = Required(image.GetProperty("Width"), "SKImage.Width"),
                        Height = Required(image.GetProperty("Height"), "SKImage.Height"),
                        CreateRect = Required(rectI.GetMethod("Create", new[] { typeof(int), typeof(int), typeof(int), typeof(int) }), "SKRectI.Create"),
                        Subset = Required(image.GetMethod("Subset", new[] { rectI }), "SKImage.Subset(SKRectI)"),
                        Encode = Required(image.GetMethod("Encode", new[] { format, typeof(int) }), "SKImage.Encode(format, quality)"),
                        JpegFormat = Enum.Parse(format, "Jpeg"),
                        ToArray = Required(data.GetMethod("ToArray", Type.EmptyTypes), "SKData.ToArray()"),
                    };
                }
                catch (Exception e)
                {
                    Error = e.GetType().Name + ": " + e.Message;
                    return null;
                }
            }

            private static T Required<T>(T? member, string name)
                where T : class
            {
                return member ?? throw new MissingMemberException("SkiaSharp is missing " + name);
            }
        }
    }
}
