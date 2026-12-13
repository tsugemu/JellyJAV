namespace Tests
{
    using System;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Threading.Tasks;
    using JellyfinJav.Api;
    using NUnit.Framework;

    [TestFixture]
    public class DmmClientTest
    {
        private const string SampleItem = @"{
            ""content_id"": ""ssni00643"",
            ""title"": ""Sample title"",
            ""imageURL"": {
                ""list"": ""https://pics.dmm.co.jp/digital/video/ssni00643/ssni00643pt.jpg"",
                ""small"": ""https://pics.dmm.co.jp/digital/video/ssni00643/ssni00643ps.jpg"",
                ""large"": ""https://pics.dmm.co.jp/digital/video/ssni00643/ssni00643pl.jpg""
            },
            ""date"": ""2019-12-07 10:00:00"",
            ""iteminfo"": {
                ""genre"": [ { ""id"": 6012, ""name"": ""Genre A"" }, { ""id"": 4025, ""name"": ""Genre B"" } ],
                ""maker"": [ { ""id"": 3152, ""name"": ""S1 NO.1 STYLE"" } ],
                ""actress"": [ { ""id"": 1, ""name"": ""Actress A"", ""ruby"": ""a"" } ]
            }
        }";

        [TestCase("ABP-001", "ABP-001")]
        [TestCase("abp001", "ABP-001")]
        [TestCase("SSIS-1", "SSIS-001")]
        [TestCase("IPX-1234", "IPX-1234")]
        [TestCase("not a code", null)]
        public void TestNormalizeCode(string input, string? expected)
        {
            Assert.That(JavCode.Normalize(input), Is.EqualTo(expected));
        }

        [TestCase("ssni00643", "SSNI-643")]
        [TestCase("118abp00001", "ABP-001")]
        [TestCase("h_1234abc00123", "ABC-123")]
        [TestCase("ipx01234", "IPX-1234")]
        public void TestCodeFromContentId(string contentId, string expected)
        {
            Assert.That(JavCode.FromContentId(contentId), Is.EqualTo(expected));
        }

        [TestCase("SSIS-001", "ssis00001")]
        [TestCase("IPX-1234", "ipx01234")]
        public void TestGuessContentId(string code, string expected)
        {
            Assert.That(JavCode.GuessContentId(code), Is.EqualTo(expected));
        }

        [Test]
        public void TestParseItem()
        {
            var video = DmmClient.ParseItem(JsonNode.Parse(SampleItem));

            Assert.That(video.HasValue, Is.True);
            Assert.Multiple(() =>
            {
                Assert.That(video!.Value.Id, Is.EqualTo("ssni00643"));
                Assert.That(video.Value.Code, Is.EqualTo("SSNI-643"));
                Assert.That(video.Value.Title, Is.EqualTo("Sample title"));
                Assert.That(video.Value.Actresses, Is.EqualTo(new[] { "Actress A" }));
                Assert.That(video.Value.Genres, Is.EqualTo(new[] { "Genre A", "Genre B" }));
                Assert.That(video.Value.Studio, Is.EqualTo("S1 NO.1 STYLE"));
                Assert.That(video.Value.Cover, Does.EndWith("ssni00643pl.jpg"));
                Assert.That(video.Value.BoxArt, Does.EndWith("ssni00643ps.jpg"));
                Assert.That(video.Value.ReleaseDate, Is.EqualTo(new DateTime(2019, 12, 7)));
            });
        }

        [Test]
        public void TestParseItemMissingFields()
        {
            Assert.That(DmmClient.ParseItem(JsonNode.Parse(@"{ ""title"": ""x"" }")).HasValue, Is.False);
        }

        [Test]
        public void TestMissingCredentials()
        {
            Assert.Throws<DmmApiException>(() => new DmmClient(string.Empty, null));
        }

        // Live test against the real API. Set DMM_API_ID and DMM_AFFILIATE_ID to run it.
        [Test]
        public async Task TestLiveSearch()
        {
            var apiId = Environment.GetEnvironmentVariable("DMM_API_ID");
            var affiliateId = Environment.GetEnvironmentVariable("DMM_AFFILIATE_ID");
            if (string.IsNullOrEmpty(apiId) || string.IsNullOrEmpty(affiliateId))
            {
                Assert.Ignore("DMM_API_ID / DMM_AFFILIATE_ID not set.");
            }

            var client = new DmmClient(apiId, affiliateId);
            var video = await client.SearchFirst("SSNI-643");

            Assert.That(video.HasValue, Is.True);
            Assert.That(video!.Value.Id, Is.EqualTo("ssni00643"));

            var none = await client.Search("ZZZZ-999");
            Assert.That(none.Any(), Is.False);
        }
    }
}
