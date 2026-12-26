namespace Tests
{
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using JellyJAV.Providers;
    using JellyJAV.Providers.JellyJAVProvider;
    using MediaBrowser.Controller.Entities.Movies;
    using MediaBrowser.Model.Drawing;
    using MediaBrowser.Model.Entities;
    using Microsoft.Extensions.Logging.Abstractions;
    using NUnit.Framework;
    using SkiaSharp;

    [TestFixture]
    public class JellyJAVLogoProviderTest
    {
        [Test]
        public void TestRendersOutlinedTextOnTransparentBackground()
        {
            RequireFont();

            using var logo = SKBitmap.Decode(LogoRenderer.Render("SSNI-643"));

            var drawn = logo.Pixels.Select((p, i) => (p.Alpha, X: i % logo.Width, Y: i / logo.Width)).Where(p => p.Alpha > 0).ToList();
            var margins = new[] { drawn.Min(p => p.X), drawn.Min(p => p.Y), logo.Width - 1 - drawn.Max(p => p.X), logo.Height - 1 - drawn.Max(p => p.Y) };

            Assert.Multiple(() =>
            {
                Assert.That(margins, Is.All.InRange(1, 16));
                Assert.That(logo.Width, Is.GreaterThan(logo.Height * 3));
                Assert.That(logo.GetPixel(0, 0).Alpha, Is.Zero);
                Assert.That(logo.Pixels.Count(p => p == SKColors.White), Is.GreaterThan(1000));
                Assert.That(logo.Pixels.Count(p => p == new SKColor(32, 32, 32)), Is.GreaterThan(1000));
            });
        }

        [TestCase("ssni00643", true)]
        [TestCase("118abp00200", true)]
        [TestCase("SSNI-643", true)]
        [TestCase("not a code", false)]
        [TestCase(null, false)]
        public async Task TestGetImage(string? id, bool expected)
        {
            RequireFont();
            var movie = new Movie { ProviderIds = new Dictionary<string, string>() };
            if (id is not null)
            {
                movie.ProviderIds["JellyJAV"] = id;
            }

            var response = await new JellyJAVLogoProvider(NullLogger<JellyJAVLogoProvider>.Instance).GetImage(movie, ImageType.Logo, CancellationToken.None);

            Assert.That(response.HasImage, Is.EqualTo(expected));
            if (expected)
            {
                Assert.That(response.Format, Is.EqualTo(ImageFormat.Png));
                Assert.That(((MemoryStream)response.Stream).ToArray().Take(4), Is.EqualTo(new byte[] { 0x89, 0x50, 0x4E, 0x47 }));
            }
        }

        private static void RequireFont()
        {
            using var font = new SKFont(SKTypeface.FromFamilyName("sans-serif"), 20);
            using var blob = SKTextBlob.Create("A", font);
            if (blob is null || blob.Bounds.Width <= 0)
            {
                Assert.Ignore("No fonts installed.");
            }
        }
    }
}
