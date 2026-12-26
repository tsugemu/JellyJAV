namespace JellyJAV.Providers.JellyJAVProvider
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using Jellyfin.Data.Enums;
    using JellyJAV.Api;
    using MediaBrowser.Controller.Entities;
    using MediaBrowser.Controller.Entities.Movies;
    using MediaBrowser.Controller.Library;
    using MediaBrowser.Controller.Providers;
    using MediaBrowser.Model.Entities;
    using MediaBrowser.Model.Providers;
    using Microsoft.Extensions.Logging;

    /// <summary>The provider for JellyJAV videos.</summary>
    public class JellyJAVProvider : IRemoteMetadataProvider<Movie, MovieInfo>, IHasOrder
    {
        private readonly ILibraryManager libraryManager;
        private readonly ILogger<JellyJAVProvider> logger;

#pragma warning disable SA1614 // Element parameter documentation should have text
        /// <summary>
        /// Initializes a new instance of the <see cref="JellyJAVProvider"/> class.
        /// </summary>
        /// <param name="libraryManager"></param>
        /// <param name="logger"></param>
        public JellyJAVProvider(ILibraryManager libraryManager, ILogger<JellyJAVProvider> logger)
#pragma warning restore SA1614 // Element parameter documentation should have text
        {
            this.libraryManager = libraryManager;
            this.logger = logger;
        }

        /// <inheritdoc />
        public string Name => "JellyJAV";

        /// <inheritdoc />
        public int Order => 99;

        /// <inheritdoc />
        public async Task<MetadataResult<Movie>> GetMetadata(MovieInfo info, CancellationToken cancelToken)
        {
            var originalTitle = Utility.GetVideoOriginalTitle(info, this.libraryManager);
            info.Name = originalTitle;

            info.ProviderIds.TryGetValue("JellyJAV", out var id);
            var code = Utility.ExtractCodeFromFilename(originalTitle) ?? Utility.ExtractCodeFromFilename(info.Path);
            if (string.IsNullOrEmpty(id) && code is null)
            {
                this.logger.LogInformation("[JellyJAV] No jav code found in \"{Title}\" ({Path})", originalTitle, info.Path);
                return new MetadataResult<Movie>();
            }

            var video = (await this.FindVideos(id, code, cancelToken).ConfigureAwait(false)).Cast<Api.Video?>().FirstOrDefault();
            if (!video.HasValue)
            {
                this.logger.LogInformation("[JellyJAV] No match for \"{Title}\"", originalTitle);
                return new MetadataResult<Movie>();
            }

            var people = this.AddActressesToPeople(video.Value);
            await this.ReplaceStuckPhotos(people, cancelToken).ConfigureAwait(false);

            var studios = string.IsNullOrEmpty(video.Value.Studio) ? Array.Empty<string>() : new[] { video.Value.Studio };

            return new MetadataResult<Movie>
            {
                Item = new Movie
                {
                    OriginalTitle = info.Name,
                    Name = Utility.CreateVideoDisplayName(video.Value),
                    PremiereDate = video.Value.ReleaseDate,
                    ProductionYear = video.Value.ReleaseDate?.Year,
                    ProviderIds = new Dictionary<string, string> { { "JellyJAV", video.Value.Id } },
                    Studios = studios,
                    Genres = video.Value.Genres.ToArray(),
                },
                People = people,
                HasMetadata = true,
            };
        }

        /// <inheritdoc />
        public async Task<IEnumerable<RemoteSearchResult>> GetSearchResults(MovieInfo info, CancellationToken cancelToken)
        {
            info.ProviderIds.TryGetValue("JellyJAV", out var id);
            var code = Utility.ExtractCodeFromFilename(info.Name) ?? Utility.ExtractCodeFromFilename(info.Path);
            if (string.IsNullOrEmpty(id) && code is null)
            {
                this.logger.LogInformation("[JellyJAV] No jav code found in search \"{Name}\" ({Path})", info.Name, info.Path);
                return Array.Empty<RemoteSearchResult>();
            }

            var videos = await this.FindVideos(id, code, cancelToken).ConfigureAwait(false);
            return videos.Select(ToSearchResult).ToList();
        }

        /// <inheritdoc />
        public Task<HttpResponseMessage> GetImageResponse(string url, CancellationToken cancelToken)
        {
            // Identify can save the search result's image as the poster, so crop it here too.
            return JellyJAVImageProvider.GetCroppedImageResponse(url, this.logger, cancelToken);
        }

        /// <summary>
        /// Looks a video up by content id (if known) or by code. Tries javdatabase.com first, then the
        /// DMM API when credentials are configured.
        /// </summary>
        private async Task<IReadOnlyList<Api.Video>> FindVideos(string? id, string? code, CancellationToken cancelToken)
        {
            // The "JellyJAV" id is normally a content id (ssni00643), but a jav code (SSNI-643) may have been typed in.
            if (!string.IsNullOrEmpty(id) && id.Contains('-', StringComparison.Ordinal))
            {
                code = JavCode.Normalize(id) ?? code;
                id = null;
            }

            var lookups = new List<(string Key, bool ById)>();
            if (!string.IsNullOrEmpty(id))
            {
                lookups.Add((id, true));
            }

            if (code is not null)
            {
                lookups.Add((code, false));
            }

            foreach (var (key, byId) in lookups)
            {
                var found = await this.LookupJavDatabase(key, byId, cancelToken).ConfigureAwait(false);
                if (found.Count > 0)
                {
                    return found;
                }
            }

            var dmm = DmmClient.TryFromConfiguration();
            if (dmm is null)
            {
                this.logger.LogInformation("[JellyJAV] DMM fallback skipped (no credentials configured)");
                return Array.Empty<Api.Video>();
            }

            foreach (var (key, byId) in lookups)
            {
                try
                {
                    this.logger.LogInformation("[JellyJAV] DMM - Looking up {Key}", key);
                    var found = byId
                        ? ToList(await dmm.LoadVideo(key, cancelToken).ConfigureAwait(false))
                        : await dmm.Search(key, cancelToken).ConfigureAwait(false);
                    if (found.Count > 0)
                    {
                        this.logger.LogInformation("[JellyJAV] DMM - Found {Code} ({Id})", found[0].Code, found[0].Id);
                        return found;
                    }

                    this.logger.LogInformation("[JellyJAV] DMM - No match for {Key}", key);
                }
                catch (Exception e) when (IsSourceFailure(e, cancelToken))
                {
                    this.logger.LogWarning("[JellyJAV] DMM - {Message}", e.Message);
                }
            }

            return Array.Empty<Api.Video>();
        }

        private async Task<IReadOnlyList<Api.Video>> LookupJavDatabase(string key, bool byId, CancellationToken cancelToken)
        {
            var watch = Stopwatch.StartNew();
            try
            {
                this.logger.LogInformation("[JellyJAV] javdatabase - Looking up {Kind} {Key}", byId ? "content id" : "code", key);
                var found = byId
                    ? ToList(await JavDatabaseClient.LoadVideo(key, cancelToken).ConfigureAwait(false))
                    : await JavDatabaseClient.Search(key, cancelToken).ConfigureAwait(false);
                if (found.Count > 0)
                {
                    this.logger.LogInformation("[JellyJAV] javdatabase - Found {Code} ({Id}) in {Ms} ms", found[0].Code, found[0].Id, watch.ElapsedMilliseconds);
                    return found;
                }

                this.logger.LogInformation("[JellyJAV] javdatabase - No match for {Key} ({Ms} ms)", key, watch.ElapsedMilliseconds);
            }
            catch (OperationCanceledException) when (cancelToken.IsCancellationRequested)
            {
                this.logger.LogWarning("[JellyJAV] javdatabase - Lookup of {Key} cancelled by Jellyfin after {Ms} ms", key, watch.ElapsedMilliseconds);
                throw;
            }
            catch (Exception e)
            {
                this.logger.LogWarning(e, "[JellyJAV] javdatabase - Lookup of {Key} failed after {Ms} ms: {Message}", key, watch.ElapsedMilliseconds, e.Message);
            }

            return Array.Empty<Api.Video>();
        }

        private static bool IsSourceFailure(Exception e, CancellationToken cancelToken)
        {
            // A timeout surfaces as TaskCanceledException; a real cancellation should still propagate.
            return e is JavDatabaseException || e is DmmApiException || e is HttpRequestException
                || (e is TaskCanceledException && !cancelToken.IsCancellationRequested);
        }

        private static IReadOnlyList<Api.Video> ToList(Api.Video? video)
        {
            return video.HasValue ? new[] { video.Value } : Array.Empty<Api.Video>();
        }

        private static RemoteSearchResult ToSearchResult(Api.Video video)
        {
            return new RemoteSearchResult
            {
                Name = video.Code + " " + video.Title,
                ProviderIds = new Dictionary<string, string> { { "JellyJAV", video.Id } },
                ImageUrl = video.BoxArt ?? video.Cover,
                PremiereDate = video.ReleaseDate,
                ProductionYear = video.ReleaseDate?.Year,
                SearchProviderName = "JellyJAV",
            };
        }

        private static string NormalizeActressName(string name)
        {
            if (Plugin.Instance?.Configuration.ActressNameOrder == ActressNameOrder.LastFirst)
            {
                return string.Join(" ", name.Split(' ').Reverse());
            }

            return name;
        }

        public List<PersonInfo> AddActressesToPeople(Api.Video video)
        {
            var people = new List<PersonInfo>();

            if (video.Actresses == null || !video.Actresses.Any())
            {
                this.logger.LogInformation("[JellyJAV] No actresses found in video metadata.");
                return people;
            }

            foreach (var actress in video.Actresses)
            {
                var person = new PersonInfo
                {
                    Name = NormalizeActressName(actress),
                    Type = PersonKind.Actor,
                    ImageUrl = video.ActressImages.GetValueOrDefault(actress),
                };
                AddPerson(person, people);
            }

            return people;
        }

        public async Task ReplaceStuckPhotos(IEnumerable<PersonInfo> people, CancellationToken cancelToken)
        {
            foreach (var person in people.Where(p => !string.IsNullOrEmpty(p.ImageUrl)))
            {
                try
                {
                    var saved = this.libraryManager.GetPerson(person.Name);
                    var photo = saved?.GetImageInfo(ImageType.Primary, 0);
                    if (saved is null || photo is null || photo.IsLocalFile || photo.Path == person.ImageUrl)
                    {
                        continue;
                    }

                    this.logger.LogInformation("[JellyJAV] Replacing the photo of {Name}, never downloaded from {Url}", person.Name, photo.Path);
                    saved.SetImage(new ItemImageInfo { Path = person.ImageUrl, Type = ImageType.Primary }, 0);
                    await saved.UpdateToRepositoryAsync(ItemUpdateType.ImageUpdate, cancelToken).ConfigureAwait(false);
                }
                catch (Exception e) when (!cancelToken.IsCancellationRequested)
                {
                    this.logger.LogWarning(e, "[JellyJAV] Couldn't replace the photo of {Name}", person.Name);
                }
            }
        }

        private void AddPerson(PersonInfo p, List<PersonInfo> people)
        {
            if (people == null)
            {
                people = new List<PersonInfo>();
            }

            PeopleHelper.AddPerson(people, p);
        }
    }
}