namespace Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Threading;
    using System.Threading.Tasks;
    using JellyJAV.Providers.JellyJAVProvider;
    using MediaBrowser.Controller.Entities.Movies;
    using MediaBrowser.Model.Entities;
    using Microsoft.Extensions.Logging.Abstractions;
    using NUnit.Framework;
    using SkiaSharp;

    [TestFixture]
    public class JellyJAVImageProviderTest
    {
        [TestCase("https://pics.dmm.com/mono/movie/n/now_printing/now_printing.jpg", true)]
        [TestCase("https://imgsrc.dmm.com/pics/mono/movie/n/now_printing/now_printing.jpg?q=88&f=.jpg&w=800&h=800", true)]
        [TestCase("https://pics.dmm.com/mono/noimage/now_printing.jpg", true)]
        [TestCase("https://pics.dmm.com/mono/noimage/movie/adult_pl.jpg", true)]
        [TestCase("https://pics.dmm.co.jp/digital/video/ssni00643/ssni00643pl.jpg", false)]
        [TestCase("https://awsimgsrc.dmm.com/dig/mono/movie/118abp00200/118abp00200pl.jpg", false)]
        [TestCase(null, false)]
        public void TestIsPlaceholder(string? url, bool expected)
        {
            Assert.That(JellyJAVImageProvider.IsPlaceholder(url is null ? null : new Uri(url)), Is.EqualTo(expected));
        }

        [Test]
        public void TestSamplesAreThumbsAndBackdrops()
        {
            var images = JellyJAVImageProvider.CreateImages("https://a/pl.jpg", new[] { "https://a/1.jpg", "https://a/2.jpg" });

            Assert.Multiple(() =>
            {
                Assert.That(images.Select(i => (i.Type, i.Url)), Is.EqualTo(new[]
                {
                    (ImageType.Primary, "https://a/pl.jpg"),
                    (ImageType.Thumb, "https://a/2.jpg#full"),
                    (ImageType.Thumb, "https://a/1.jpg#full"),
                    (ImageType.Backdrop, "https://a/1.jpg#full"),
                    (ImageType.Backdrop, "https://a/2.jpg#full"),
                }));
                Assert.That(images.Select(i => i.Width), Is.All.Null, "Jellyfin drops backdrops declared narrower than 1280px");
            });
        }

        [Test]
        public void TestJacketIsThumbAndBackdropWithoutSamples()
        {
            var images = JellyJAVImageProvider.CreateImages("https://a/pl.jpg", Array.Empty<string>());

            Assert.That(images.Select(i => (i.Type, i.Url)), Is.EqualTo(new[]
            {
                (ImageType.Primary, "https://a/pl.jpg"),
                (ImageType.Thumb, "https://a/pl.jpg#full"),
                (ImageType.Backdrop, "https://a/pl.jpg#full"),
            }));
        }

        [Test]
        public void TestImagesWithoutCover()
        {
            Assert.That(JellyJAVImageProvider.CreateImages(null, Array.Empty<string>()), Is.Empty);
            Assert.That(JellyJAVImageProvider.CreateImages(null, new[] { "https://a/1.jpg" }).Select(i => i.Type), Is.EqualTo(new[] { ImageType.Thumb, ImageType.Backdrop }));
        }

        [TestCase("", 379)]
        [TestCase("#full", 800)]
        public async Task TestCropsUnlessFull(string marker, int expectedWidth)
        {
            var jacket = CoverCropperTest.MakeImage(800, 538, canvas => canvas.Clear(SKColors.Red));
            using var server = new HttpListener();
            server.Prefixes.Add("http://localhost:18096/");
            server.Start();
            var serving = Task.Run(async () =>
            {
                var context = await server.GetContextAsync();
                context.Response.ContentType = "image/jpeg";
                context.Response.Close(jacket, true);
            });

            var provider = new JellyJAVImageProvider(NullLogger<JellyJAVImageProvider>.Instance);
            using var response = await provider.GetImageResponse("http://localhost:18096/pl.jpg" + marker, CancellationToken.None);
            await serving;

            using var image = SKBitmap.Decode(await response.Content.ReadAsByteArrayAsync());
            Assert.Multiple(() =>
            {
                Assert.That(image.Width, Is.EqualTo(expectedWidth));
                Assert.That(image.Height, Is.EqualTo(538));
                Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("image/jpeg"));
            });
        }

        [Test]
        public async Task TestLiveCovers()
        {
            if (Environment.GetEnvironmentVariable("JELLYJAV_LIVE") != "1")
            {
                Assert.Ignore("JELLYJAV_LIVE not set.");
            }

            var provider = new JellyJAVImageProvider(NullLogger<JellyJAVImageProvider>.Instance);

            var found = (await provider.GetImages(MakeMovie("118abp00200"), CancellationToken.None)).ToList();
            Assert.That(found.Select(i => i.Type).Distinct(), Is.EqualTo(new[] { ImageType.Primary, ImageType.Thumb, ImageType.Backdrop }));
            Assert.That(found.Count(i => i.Type == ImageType.Backdrop), Is.GreaterThan(1));
            using var cover = await provider.GetImageResponse(found[0].Url, CancellationToken.None);
            Assert.That(cover.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            using var thumb = await provider.GetImageResponse(found[1].Url, CancellationToken.None);
            Assert.That(thumb.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            foreach (var id in new[] { "118abp00200", "ssni00643" })
            {
                var images = await provider.GetImages(MakeMovie(id), CancellationToken.None);
                using var backdrop = await provider.GetImageResponse(images.First(i => i.Type == ImageType.Backdrop).Url, CancellationToken.None);
                Assert.That(backdrop.StatusCode, Is.EqualTo(HttpStatusCode.OK), id);
                using var backdropImage = SKBitmap.Decode(await backdrop.Content.ReadAsByteArrayAsync());
                Assert.That(backdropImage.Width, Is.GreaterThan(backdropImage.Height), id);
                TestContext.Out.WriteLine($"{id} backdrop {backdropImage.Width}x{backdropImage.Height}");
            }

            using var coverImage = SKBitmap.Decode(await cover.Content.ReadAsByteArrayAsync());
            using var thumbImage = SKBitmap.Decode(await thumb.Content.ReadAsByteArrayAsync());
            Assert.That(coverImage.Width, Is.LessThan(coverImage.Height));
            Assert.That(thumbImage.Width, Is.GreaterThan(thumbImage.Height));

            var missing = await provider.GetImages(MakeMovie("zzzz99999"), CancellationToken.None);
            Assert.That(missing, Is.Empty);

            using var placeholder = await provider.GetImageResponse(
                "https://pics.dmm.co.jp/digital/video/zzzz99999/zzzz99999pl.jpg",
                CancellationToken.None);
            Assert.That(placeholder.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        }

        private static Movie MakeMovie(string id)
        {
            return new Movie { ProviderIds = new Dictionary<string, string> { { "JellyJAV", id } } };
        }
    }
}
