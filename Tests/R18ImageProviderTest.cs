namespace Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Threading;
    using System.Threading.Tasks;
    using JellyJAV.Providers.R18Provider;
    using MediaBrowser.Controller.Entities.Movies;
    using Microsoft.Extensions.Logging.Abstractions;
    using NUnit.Framework;

    [TestFixture]
    public class R18ImageProviderTest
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
            Assert.That(R18ImageProvider.IsPlaceholder(url is null ? null : new Uri(url)), Is.EqualTo(expected));
        }

        // Live test against DMM's image hosts. Set JELLYJAV_LIVE=1 to run it.
        [Test]
        public async Task TestLiveCovers()
        {
            if (Environment.GetEnvironmentVariable("JELLYJAV_LIVE") != "1")
            {
                Assert.Ignore("JELLYJAV_LIVE not set.");
            }

            var provider = new R18ImageProvider(NullLogger<R18ImageProvider>.Instance);

            var found = (await provider.GetImages(MakeMovie("118abp00200"), CancellationToken.None)).ToList();
            Assert.That(found, Has.Count.EqualTo(1));
            using var cover = await provider.GetImageResponse(found[0].Url, CancellationToken.None);
            Assert.That(cover.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            var missing = await provider.GetImages(MakeMovie("zzzz99999"), CancellationToken.None);
            Assert.That(missing, Is.Empty);

            // DMM redirects this one to a placeholder with HTTP 200.
            using var placeholder = await provider.GetImageResponse(
                "https://pics.dmm.co.jp/digital/video/zzzz99999/zzzz99999pl.jpg",
                CancellationToken.None);
            Assert.That(placeholder.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        }

        private static Movie MakeMovie(string id)
        {
            return new Movie { ProviderIds = new Dictionary<string, string> { { "R18", id } } };
        }
    }
}
