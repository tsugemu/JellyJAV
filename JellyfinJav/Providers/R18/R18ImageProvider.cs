namespace JellyfinJav.Providers.R18Provider
{
    using MediaBrowser.Controller.Entities;
    using MediaBrowser.Controller.Entities.Movies;
    using MediaBrowser.Controller.Providers;
    using MediaBrowser.Model.Entities;
    using MediaBrowser.Model.Providers;
    using System;
    using System.Collections.Generic;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Threading;
    using System.Threading.Tasks;
    using Microsoft.Extensions.Logging;

    /// <summary>The provider for R18 video covers.</summary>
    public class R18ImageProvider : IRemoteImageProvider, IHasOrder
    {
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
                // If no valid image URL is found, return the fallback URL
                primaryImage = $"https://awsimgsrc.dmm.com/dig/digital/video/{id}/{id}pl.jpg";
            }

            if (string.IsNullOrEmpty(primaryImage))
            {
                // If the primary image URL is empty, return an empty collection
                return Array.Empty<RemoteImageInfo>();
            }

            this.logger.LogInformation("[JellyfinJav] Offering cover {Url} for {Id}", primaryImage, id);

            return new[]
            {
                new RemoteImageInfo
                {
                    ProviderName = this.Name,
                    Type = ImageType.Primary,
                    Url = primaryImage,
                },
            };
        }

        /// <inheritdoc />
        public Task<HttpResponseMessage> GetImageResponse(string url, CancellationToken cancelToken)
        {
            return GetCroppedImageResponse(url, this.logger, cancelToken);
        }

        /// <summary>Downloads an image and, if it's a full DVD jacket, crops it to the front cover.</summary>
        /// <param name="url">The image url.</param>
        /// <param name="logger">The logger.</param>
        /// <param name="cancelToken">The cancellation token.</param>
        /// <returns>The http response, with the cropped image as content when cropping applied.</returns>
        public static async Task<HttpResponseMessage> GetCroppedImageResponse(string url, ILogger logger, CancellationToken cancelToken)
        {
            var httpResponse = await HttpClient.GetAsync(url, cancelToken).ConfigureAwait(false);
            if (!httpResponse.IsSuccessStatusCode)
            {
                logger.LogWarning("[JellyfinJav] Cover {Url} returned HTTP {Status}", url, (int)httpResponse.StatusCode);
                return httpResponse;
            }

            var original = await httpResponse.Content.ReadAsByteArrayAsync(cancelToken).ConfigureAwait(false);
            var contentType = httpResponse.Content.Headers.ContentType;

            if (CoverCropper.TryCropFrontCover(original, out var cropped))
            {
                if (cropped is not null)
                {
                    logger.LogInformation("[JellyfinJav] Cover {Url} cropped to front cover ({Before} -> {After} bytes)", url, original.Length, cropped.Length);
                    httpResponse.Content = new ByteArrayContent(cropped);
                    httpResponse.Content.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
                    return httpResponse;
                }

                logger.LogInformation("[JellyfinJav] Cover {Url} is already a poster, not cropped", url);
            }
            else
            {
                logger.LogWarning(
                    "[JellyfinJav] Couldn't crop cover {Url}, using the full image. {Reason}",
                    url,
                    CoverCropper.LoadError ?? string.Empty);
            }

            // Not a jacket, or cropping failed: hand back the original bytes (the stream was already read).
            httpResponse.Content = new ByteArrayContent(original);
            httpResponse.Content.Headers.ContentType = contentType;
            return httpResponse;
        }

        /// <inheritdoc />
        public IEnumerable<ImageType> GetSupportedImages(BaseItem item)
        {
            return new[] { ImageType.Primary };
        }

        /// <inheritdoc />
        public bool Supports(BaseItem item) => item is Movie;

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0");
            return client;
        }

        private async Task<string?> GetValidImageUrl(IEnumerable<string> imageFormats, CancellationToken cancellationToken)
        {
            foreach (var imageUrl in imageFormats)
            {
                try
                {
                    using (var client = new HttpClient())
                    using (var response = await client.GetAsync(imageUrl, cancellationToken))
                    {
                        if (response.IsSuccessStatusCode)
                        {
                            // If the response is successful, return the URL
                            return imageUrl;
                        }
                    }
                }
                catch (HttpRequestException)
                {
                    // Ignore HttpRequestException and try the next URL
                }
                catch (OperationCanceledException)
                {
                    // If the operation is canceled, propagate the cancellation
                    throw;
                }
                catch (Exception)
                {
                    // Ignore other exceptions and try the next URL
                }
            }

            // If no valid image URL is found, return null
            return null;
        }
    }
}