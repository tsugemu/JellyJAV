namespace Tests
{
    using System;
    using System.Collections.Generic;
    using System.Net.Http;
    using System.Threading.Tasks;
    using JellyJAV.Api;
    using NUnit.Framework;

    [TestFixture]
    public class JavDatabaseClientTest
    {
        // Trimmed copy of the structure of a javdatabase.com movie page.
        private const string SamplePage = @"<html><head>
            <meta property=""og:image"" content=""https://pics.dmm.co.jp/digital/video/ssis00001/ssis00001pl.jpg"" />
            </head><body>
            <h1>SSIS-001 - Some Title. Tsukasa Aoi Sayaka Otoshiro</h1>
            <div id=""poster-container""><img src=""https://www.javdatabase.com/covers/full/ss/ssis00001pl.webp""></div>
            <div id=""thumbnailContainer""><img src=""https://www.javdatabase.com/covers/thumb/ss/ssis00001ps.webp""></div>
            <a href=""#"" data-image-src=""https://pics.dmm.co.jp/digital/video/ssis00001/ssis00001jp-1.jpg""></a>
            <a href=""#"" data-image-src=""https://pics.dmm.co.jp/digital/video/ssis00001/ssis00001jp-2.jpg""></a>
            <a href=""#"" data-image-src=""https://pics.dmm.co.jp/digital/video/ssis00001/ssis00001jp-2.jpg""></a>
            <a href=""#"" data-image-src=""""></a>
            <div class=""idol-thumb""><a href=""#""><img src=""https://www.javdatabase.com/idolimages/thumb/sayaka-otoshiro.webp""width=""160"" alt=""Sayaka Otoshiro""></a></div>
            <div class=""idol-thumb""><a href=""#""><img src="""" alt=""Tsukasa Aoi""></a></div>
            <p class=""mb-1""><b>Title: </b>Some Title. Tsukasa Aoi Sayaka Otoshiro</p>
            <p class=""mb-1""><b>JAV Series: </b></p>
            <p class=""mb-1""><b>DVD ID: </b>SSIS-001</p>
            <p class=""mb-1""><b>Content ID: </b>ssis00001</p>
            <p class=""mb-1""><b>Release Date: </b>2021-02-18</p>
            <p class=""mb-1""><b>Studio: </b><span><a href=""#"">S1 NO.1 STYLE</a></span></p>
            <p class=""mb-1""><b>Genre(s): </b><span><a href=""#"">Beautiful Girl</a></span> <span><a href=""#"">Drama</a></span></p>
            <p class=""mb-1""><b>Idol(s)/Actress(es): </b> <span><a href=""#"">Sayaka Otoshiro</a></span> <span><a href=""#"">Tsukasa Aoi</a></span></p>
            </body></html>";

        [Test]
        public void TestParsePage()
        {
            var video = JavDatabaseClient.ParsePage(SamplePage);

            Assert.That(video.HasValue, Is.True);
            Assert.Multiple(() =>
            {
                Assert.That(video!.Value.Id, Is.EqualTo("ssis00001"));
                Assert.That(video.Value.Code, Is.EqualTo("SSIS-001"));
                Assert.That(video.Value.Title, Is.EqualTo("Some Title."));
                Assert.That(video.Value.Actresses, Is.EqualTo(new[] { "Sayaka Otoshiro", "Tsukasa Aoi" }));
                Assert.That(video.Value.Genres, Is.EqualTo(new[] { "Beautiful Girl", "Drama" }));
                Assert.That(video.Value.Studio, Is.EqualTo("S1 NO.1 STYLE"));
                Assert.That(video.Value.Cover, Is.EqualTo("https://pics.dmm.co.jp/digital/video/ssis00001/ssis00001pl.jpg"));
                Assert.That(video.Value.BoxArt, Does.EndWith("ssis00001ps.webp"));
                Assert.That(video.Value.ReleaseDate, Is.EqualTo(new DateTime(2021, 2, 18)));
                Assert.That(video.Value.ActressImages, Is.EqualTo(new Dictionary<string, string>
                {
                    { "Sayaka Otoshiro", "https://www.javdatabase.com/idolimages/full/sayaka-otoshiro.webp" },
                }));
                Assert.That(video.Value.Samples, Is.EqualTo(new[]
                {
                    "https://pics.dmm.co.jp/digital/video/ssis00001/ssis00001jp-1.jpg",
                    "https://pics.dmm.co.jp/digital/video/ssis00001/ssis00001jp-2.jpg",
                }));
            });
        }

        [Test]
        public void TestParsePageWithoutMovie()
        {
            Assert.That(JavDatabaseClient.ParsePage("<html><body><h1>Not found</h1></body></html>").HasValue, Is.False);
        }

        // Live tests hit javdatabase.com. Set JELLYJAV_LIVE=1 to run them.
        [Test]
        public async Task TestLiveSearchAndLoad()
        {
            if (Environment.GetEnvironmentVariable("JELLYJAV_LIVE") != "1")
            {
                Assert.Ignore("JELLYJAV_LIVE not set.");
            }

            var byCode = await JavDatabaseClient.SearchFirst("ssni643");
            Assert.That(byCode.HasValue, Is.True);
            Assert.That(byCode!.Value.Id, Is.EqualTo("ssni00643"));
            Assert.That(byCode.Value.Actresses, Is.Not.Empty);
            Assert.That(byCode.Value.Genres, Is.Not.Empty);
            TestContext.Out.WriteLine(byCode.Value.ToString());

            Assert.That(byCode.Value.ActressImages.Keys, Is.EquivalentTo(byCode.Value.Actresses));
            using var http = new HttpClient();
            foreach (var url in byCode.Value.ActressImages.Values)
            {
                using var photo = await http.GetAsync(url);
                Assert.That(photo.Content.Headers.ContentType?.MediaType, Does.StartWith("image/"), url);
            }

            var byId = await JavDatabaseClient.LoadVideo("ssni00643");
            Assert.That(byId.HasValue, Is.True);
            Assert.That(byId!.Value.Code, Is.EqualTo("SSNI-643"));

            // A jav code stored as the "JellyJAV" id must work too.
            var codeAsId = await JavDatabaseClient.LoadVideo("OFJE-646");
            Assert.That(codeAsId.HasValue, Is.True);
            Assert.That(codeAsId!.Value.Id, Is.EqualTo("ofje00646"));

            var none = await JavDatabaseClient.SearchFirst("ZZZZ-999");
            Assert.That(none.HasValue, Is.False);
        }
    }
}
