namespace JellyJAV.Providers.R18Provider
{
    using MediaBrowser.Controller.Entities;
    using MediaBrowser.Controller.Entities.Movies;
    using MediaBrowser.Controller.Providers;
    using MediaBrowser.Model.Entities;
    using MediaBrowser.Model.Providers;
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Threading;
    using System.Threading.Tasks;
    using JellyJAV.Api;
    using Microsoft.Extensions.Logging;

    /// <summary>The provider for R18 video covers.</summary>
    public class R18ImageProvider : IRemoteImageProvider, IHasOrder
    {
        private const string FullImageMarker = "#full";

        private static readonly HttpClient HttpClient = CreateHttpClient();
        private readonly ILogger<R18ImageProvider> logger;

        /// <summary>Initializes a new instance of the <see cref="R18ImageProvider"/> class.</summary>
        /// <param name="logger">Instance of the <see cref="ILogger"/>.</param>
        public R18ImageProvider(ILogger<R18ImageProvider> logger)
        {
            this.logger = logger;
        }

        /// <inheritdoc />
        public string Name => "R18";

        /// <inheritdoc />
        public int Order => 99;

        /// <inheritdoc />
        public async Task<IEnumerable<RemoteImageInfo>> GetImages(BaseItem item, CancellationToken cancelToken)
        {
            var id = item.GetProviderId("R18");
            if (string.IsNullOrEmpty(id))
            {
                return Array.Empty<RemoteImageInfo>();
            }

            var primaryImageFormats = new[]
            {
                $"https://awsimgsrc.dmm.com/dig/digital/video/{id}/{id}pl.jpg",
                $"https://pics.dmm.co.jp/mono/movie/adult/{id}/{id}pl.jpg",
                $"https://awsimgsrc.dmm.com/dig/mono/movie/{id}/{id}pl.jpg",
                $"https://pics.dmm.co.jp/digital/video/{id}/{id}pl.jpg",
            };

            var primaryImage = await this.GetValidImageUrl(primaryImageFormats, cancelToken);

            if (string.IsNullOrEmpty(primaryImage))
            {
                this.logger.LogInformation("[JellyJAV] No cover found for {Id}", id);
            }
            else
            {
                this.logger.LogInformation("[JellyJAV] Offering cover {Url} for {Id}", primaryImage, id);
            }

            var samples = await this.GetSamples(id, cancelToken).ConfigureAwait(false);
            this.logger.LogInformation("[JellyJAV] Found {Count} sample images for {Id}", samples.Count, id);

            return CreateImages(primaryImage, samples);
        }

        /// <summary>Lists the images to offer: cover, thumb and backdrops.</summary>
        /// <param name="cover">The full jacket's url, or null if there is none.</param>
        /// <param name="samples">The sample screenshots' urls. Without any, the full jacket is the backdrop.</param>
        /// <returns>The images.</returns>
        public static IReadOnlyList<RemoteImageInfo> CreateImages(string? cover, IReadOnlyCollection<string> samples)
        {
            var images = new List<RemoteImageInfo>();
            void Add(ImageType type, string url) => images.Add(new RemoteImageInfo { ProviderName = "R18", Type = type, Url = url });

            if (cover is not null)
            {
                Add(ImageType.Primary, cover);
                Add(ImageType.Thumb, cover + FullImageMarker);
            }

            foreach (var sample in samples)
            {
                Add(ImageType.Backdrop, sample + FullImageMarker);
            }

            if (cover is not null && samples.Count == 0)
            {
                Add(ImageType.Backdrop, cover + FullImageMarker);
            }

            return images;
        }

        /// <inheritdoc />
        public Task<HttpResponseMessage> GetImageResponse(string url, CancellationToken cancelToken)
        {
            return GetCroppedImageResponse(url, this.logger, cancelToken);
        }

        /// <summary>Downloads an image and, if it's a full DVD jacket, crops it to the front cover.</summary>
        /// <param name="url">The image url. Ending it in "#full" skips the cropping.</param>
        /// <param name="logger">The logger.</param>
        /// <param name="cancelToken">The cancellation token.</param>
        /// <returns>The http response, with the cropped image as content when cropping applied.</returns>
        public static async Task<HttpResponseMessage> GetCroppedImageResponse(string url, ILogger logger, CancellationToken cancelToken)
        {
            var httpResponse = await HttpClient.GetAsync(url, cancelToken).ConfigureAwait(false);
            if (!httpResponse.IsSuccessStatusCode)
            {
                logger.LogWarning("[JellyJAV] Cover {Url} returned HTTP {Status}", url, (int)httpResponse.StatusCode);
                return httpResponse;
            }

            if (IsPlaceholder(httpResponse.RequestMessage?.RequestUri))
            {
                logger.LogWarning("[JellyJAV] Cover {Url} is a DMM placeholder, ignoring it", url);
                httpResponse.StatusCode = HttpStatusCode.NotFound;
                return httpResponse;
            }

            if (url.EndsWith(FullImageMarker, StringComparison.Ordinal))
            {
                return httpResponse;
            }

            var original = await httpResponse.Content.ReadAsByteArrayAsync(cancelToken).ConfigureAwait(false);
            var contentType = httpResponse.Content.Headers.ContentType;

            if (CoverCropper.TryCropFrontCover(original, out var cropped))
            {
                if (cropped is not null)
                {
                    logger.LogInformation("[JellyJAV] Cover {Url} cropped to front cover ({Before} -> {After} bytes)", url, original.Length, cropped.Length);
                    httpResponse.Content = new ByteArrayContent(cropped);
                    httpResponse.Content.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
                    return httpResponse;
                }

                logger.LogInformation("[JellyJAV] Cover {Url} is already a poster, not cropped", url);
            }
            else
            {
                logger.LogWarning(
                    "[JellyJAV] Couldn't crop cover {Url}, using the full image. {Reason}",
                    url,
                    CoverCropper.LoadError ?? string.Empty);
            }

            // Not a jacket, or cropping failed: hand back the original bytes (the stream was already read).
            httpResponse.Content = new ByteArrayContent(original);
            httpResponse.Content.Headers.ContentType = contentType;
            return httpResponse;
        }

        /// <summary>Checks if a url is DMM's "now printing" or "no image" picture.</summary>
        /// <param name="finalUrl">The url after following redirects.</param>
        /// <returns>True if the url is a placeholder.</returns>
        public static bool IsPlaceholder(Uri? finalUrl)
        {
            var path = finalUrl?.AbsolutePath ?? string.Empty;
            return path.Contains("/now_printing", StringComparison.Ordinal) || path.Contains("/noimage/", StringComparison.Ordinal);
        }

        /// <inheritdoc />
        public IEnumerable<ImageType> GetSupportedImages(BaseItem item)
        {
            return new[] { ImageType.Primary, ImageType.Thumb, ImageType.Backdrop };
        }

        /// <inheritdoc />
        public bool Supports(BaseItem item) => item is Movie;

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0");
            return client;
        }

        private async Task<IReadOnlyCollection<string>> GetSamples(string id, CancellationToken cancelToken)
        {
            try
            {
                var video = await JavDatabaseClient.LoadVideo(id, cancelToken).ConfigureAwait(false);
                return video.HasValue ? video.Value.Samples.ToList() : Array.Empty<string>();
            }
            catch (Exception e) when (!cancelToken.IsCancellationRequested)
            {
                this.logger.LogWarning("[JellyJAV] Couldn't load sample images for {Id}: {Message}", id, e.Message);
                return Array.Empty<string>();
            }
        }

        private async Task<string?> GetValidImageUrl(IEnumerable<string> imageFormats, CancellationToken cancellationToken)
        {
            foreach (var imageUrl in imageFormats)
            {
                try
                {
                    using (var response = await HttpClient.GetAsync(imageUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
                    {
                        if (response.IsSuccessStatusCode && !IsPlaceholder(response.RequestMessage?.RequestUri))
                        {
                            // If the response is successful, return the URL
                            return imageUrl;
                        }
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    // If the operation is canceled, propagate the cancellation
                    throw;
                }
                catch (Exception)
                {
                }
            }

            // If no valid image URL is found, return null
            return null;
        }
    }
}