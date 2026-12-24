namespace Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using JellyJAV.Api;
    using JellyJAV.Providers.R18Provider;
    using Microsoft.Extensions.Logging.Abstractions;
    using NUnit.Framework;

    [TestFixture]
    public class R18ProviderTest
    {
        [Test]
        public void TestActressesGetTheirPhoto()
        {
            var video = new Video(
                id: "ssis00001",
                code: "SSIS-001",
                title: "Title",
                actresses: new[] { "Sayaka Otoshiro", "Tsukasa Aoi" },
                genres: Array.Empty<string>(),
                studio: null,
                boxArt: null,
                cover: null,
                releaseDate: null,
                actressImages: new Dictionary<string, string> { { "Tsukasa Aoi", "https://a/tsukasa-aoi.webp" } });

            var people = new R18Provider(null!, NullLogger<R18Provider>.Instance).AddActressesToPeople(video);

            Assert.That(people.Select(p => (p.Name, p.ImageUrl)), Is.EqualTo(new[]
            {
                ("Sayaka Otoshiro", (string?)null),
                ("Tsukasa Aoi", "https://a/tsukasa-aoi.webp"),
            }));
        }
    }
}
