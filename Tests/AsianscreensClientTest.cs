namespace Tests
{
    using System;
    using System.Linq;
    using System.Net.Http;
    using System.Threading.Tasks;
    using AngleSharp.Html.Parser;
    using JellyJAV.Api;
    using NUnit.Framework;

    [TestFixture]
    public class AsianscreensClientTest
    {
        [TestCase("<img src='https://www.asianscreens.com/products/400000/portraits/a.jpg'>", "https://www.asianscreens.com/products/400000/portraits/a.jpg")]
        [TestCase("<img src='/products/400000/portraits/a.jpg'>", "https://www.asianscreens.com/products/400000/portraits/a.jpg")]
        [TestCase("<img src='https://www.asianscreens.com/products/400000/portraits/no_picture_available.gif'>", null)]
        [TestCase("<img src='/products/400000/portraits/no_picture_available.gif'>", null)]
        [TestCase("<p>No photo</p>", null)]
        public void TestGetCover(string html, string? expected)
        {
            Assert.That(AsianscreensClient.GetCover(new HtmlParser().ParseDocument(html)), Is.EqualTo(expected));
        }

        [Test]
        public async Task TestLivePhotos()
        {
            if (Environment.GetEnvironmentVariable("JELLYJAV_LIVE") != "1")
            {
                Assert.Ignore("JELLYJAV_LIVE not set.");
            }

            var client = new AsianscreensClient();
            var result = (await client.Search("Tsukasa Aoi")).First();
            Assert.That(result.Id, Is.EqualTo("tsukasa_aoi2"));

            var actress = await client.LoadActress(result.Id);
            Assert.That(actress.HasValue, Is.True);

            using var http = new HttpClient();
            foreach (var url in new[] { result.Cover!.ToString(), actress!.Value.Cover! })
            {
                using var photo = await http.GetAsync(url);
                Assert.That(photo.Content.Headers.ContentType?.MediaType, Does.StartWith("image/"), url);
            }
        }
    }
}
