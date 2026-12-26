namespace Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using System.Threading;
    using System.Threading.Tasks;
    using JellyJAV.Providers.JellyJAVProvider;
    using MediaBrowser.Controller.Entities;
    using MediaBrowser.Controller.Library;
    using MediaBrowser.Model.Entities;
    using Microsoft.Extensions.Logging.Abstractions;
    using NUnit.Framework;

    [TestFixture]
    public class JellyJAVProviderTest
    {
        [Test]
        public void TestActressesGetTheirPhoto()
        {
            var video = new JellyJAV.Api.Video(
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

            var people = new JellyJAVProvider(null!, NullLogger<JellyJAVProvider>.Instance).AddActressesToPeople(video);

            Assert.That(people.Select(p => (p.Name, p.ImageUrl)), Is.EqualTo(new[]
            {
                ("Sayaka Otoshiro", (string?)null),
                ("Tsukasa Aoi", "https://a/tsukasa-aoi.webp"),
            }));
        }

        [TestCase("https://www.asianscreens.comhttps://www.asianscreens.com/a.jpg", "https://a/new.webp", true)]
        [TestCase("http://warashi-asian-pornstars.fr/a.jpg", "https://a/new.webp", true)]
        [TestCase("https://a/new.webp", "https://a/new.webp", false)]
        [TestCase("/config/metadata/People/K/Kimura Ako/folder.jpg", "https://a/new.webp", false)]
        [TestCase("https://www.asianscreens.comhttps://www.asianscreens.com/a.jpg", null, false)]
        [TestCase(null, "https://a/new.webp", false)]
        public async Task TestReplacesOnlyPhotosNeverDownloaded(string? saved, string? found, bool replaced)
        {
            var person = new Person { Name = "Kimura Ako" };
            if (saved is not null)
            {
                person.SetImage(new ItemImageInfo { Path = saved, Type = ImageType.Primary }, 0);
            }

            var library = DispatchProxy.Create<ILibraryManager, FakeLibrary>();
            var fake = (FakeLibrary)(object)library;
            fake.Person = person;
            var previous = BaseItem.LibraryManager;
            BaseItem.LibraryManager = library;
            try
            {
                var people = new[] { new PersonInfo { Name = "Kimura Ako", ImageUrl = found! } };
                await new JellyJAVProvider(library, NullLogger<JellyJAVProvider>.Instance).ReplaceStuckPhotos(people, CancellationToken.None);
            }
            finally
            {
                BaseItem.LibraryManager = previous;
            }

            Assert.That(person.GetImageInfo(ImageType.Primary, 0)?.Path, Is.EqualTo(replaced ? found : saved));
            Assert.That(fake.Updates, Is.EqualTo(replaced ? 1 : 0));
        }

        public class FakeLibrary : DispatchProxy
        {
            public Person? Person { get; set; }

            public int Updates { get; private set; }

            protected override object? Invoke(MethodInfo? method, object?[]? args)
            {
                switch (method!.Name)
                {
                    case nameof(ILibraryManager.GetPerson):
                        return this.Person;
                    case nameof(ILibraryManager.UpdateItemAsync):
                        this.Updates++;
                        return Task.CompletedTask;
                    default:
                        return null;
                }
            }
        }
    }
}
