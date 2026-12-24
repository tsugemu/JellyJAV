namespace JellyJAV.Api
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using AngleSharp.Html.Dom;
    using AngleSharp.Html.Parser;

    /// <summary>Thrown when javdatabase.com can't be read (blocked, down, or changed layout).</summary>
    public class JavDatabaseException : Exception
    {
        /// <summary>Initializes a new instance of the <see cref="JavDatabaseException"/> class.</summary>
        /// <param name="message">The error message.</param>
        public JavDatabaseException(string message)
            : base(message)
        {
        }
    }

    /// <summary>A scraping client for javdatabase.com (English metadata, no account needed).</summary>
    public static class JavDatabaseClient
    {
        private const string BaseUrl = "https://www.javdatabase.com/movies/";

        private static readonly HttpClient HttpClient = CreateHttpClient();
        private static readonly HtmlParser Parser = new HtmlParser();

        /// <summary>Searches for videos matching a jav code.</summary>
        /// <param name="searchCode">The jav code. Ex: ABP-001.</param>
        /// <param name="cancelToken">The cancellation token.</param>
        /// <returns>The matching videos (zero or one).</returns>
        public static async Task<IReadOnlyList<Video>> Search(string searchCode, CancellationToken cancelToken = default)
        {
            var video = await SearchFirst(searchCode, cancelToken).ConfigureAwait(false);
            return video.HasValue ? new[] { video.Value } : Array.Empty<Video>();
        }

        /// <summary>Loads the video page for a jav code.</summary>
        /// <param name="searchCode">The jav code. Ex: ABP-001.</param>
        /// <param name="cancelToken">The cancellation token.</param>
        /// <returns>The parsed video, or null if the page doesn't exist.</returns>
        public static async Task<Video?> SearchFirst(string searchCode, CancellationToken cancelToken = default)
        {
            var code = JavCode.Normalize(searchCode);
            if (code is null)
            {
                return null;
            }

            var url = BaseUrl + code.ToLowerInvariant() + "/";
            var html = await Fetch(url, cancelToken).ConfigureAwait(false);
            if (html is null)
            {
                return null;
            }

            var video = ParsePage(html);
            if (!video.HasValue)
            {
                var pageTitle = Parser.ParseDocument(html).Title?.Trim();
                throw new JavDatabaseException($"{url} loaded ({html.Length} chars, title \"{pageTitle}\") but has no movie data");
            }

            return video;
        }

        /// <summary>Loads a video by its DMM content id (the id r18.dev used).</summary>
        /// <param name="contentId">The content id. Ex: ssni00643.</param>
        /// <param name="cancelToken">The cancellation token.</param>
        /// <returns>The parsed video, or null if it can't be found.</returns>
        public static async Task<Video?> LoadVideo(string contentId, CancellationToken cancelToken = default)
        {
            if (contentId.Contains('-', StringComparison.Ordinal))
            {
                return await SearchFirst(contentId, cancelToken).ConfigureAwait(false);
            }

            var code = JavCode.FromContentId(contentId);
            if (code is null)
            {
                return null;
            }

            var video = await SearchFirst(code, cancelToken).ConfigureAwait(false);

            // Different releases can share a code; only accept the page for this exact content id.
            if (video.HasValue && !string.Equals(video.Value.Id, contentId, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return video;
        }

        /// <summary>Parses a javdatabase.com movie page.</summary>
        /// <param name="html">The page's html.</param>
        /// <returns>The parsed video, or null if the page has no movie data.</returns>
        public static Video? ParsePage(string html)
        {
            var doc = Parser.ParseDocument(html);

            var fields = new Dictionary<string, IHtmlElement>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in doc.QuerySelectorAll("p.mb-1").OfType<IHtmlElement>())
            {
                var label = p.QuerySelector("b")?.TextContent.Trim().TrimEnd(':').Trim();
                if (!string.IsNullOrEmpty(label) && !fields.ContainsKey(label))
                {
                    fields[label] = p;
                }
            }

            string? Text(string label)
            {
                if (!fields.TryGetValue(label, out var p))
                {
                    return null;
                }

                var bold = p.QuerySelector("b")?.TextContent ?? string.Empty;
                var value = p.TextContent.Trim();
                value = value.StartsWith(bold.Trim(), StringComparison.Ordinal) ? value.Substring(bold.Trim().Length) : value;
                value = value.Trim();
                return value.Length == 0 ? null : value;
            }

            List<string> Links(string label)
            {
                return fields.TryGetValue(label, out var p)
                    ? p.QuerySelectorAll("a").Select(a => a.TextContent.Trim()).Where(t => t.Length > 0).Distinct().ToList()
                    : new List<string>();
            }

            var dvdId = JavCode.Normalize(Text("DVD ID"));
            var contentId = Text("Content ID");
            var title = Text("Title");
            if (dvdId is null || string.IsNullOrEmpty(title))
            {
                return null;
            }

            var actresses = Links("Idol(s)/Actress(es)");
            var genres = Links("Genre(s)");
            var studio = Links("Studio").FirstOrDefault();

            DateTime? releaseDate = null;
            if (DateTime.TryParseExact(Text("Release Date"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                releaseDate = date;
            }

            var cover = doc.QuerySelector("meta[property='og:image']")?.GetAttribute("content")
                ?? doc.QuerySelector("#poster-container img")?.GetAttribute("src");
            var boxArt = doc.QuerySelector("#thumbnailContainer img")?.GetAttribute("src");
            var samples = doc.QuerySelectorAll("[data-image-src^='http']").Select(e => e.GetAttribute("data-image-src")!).Distinct().ToList();

            var actressImages = new Dictionary<string, string>();
            foreach (var img in doc.QuerySelectorAll(".idol-thumb img[alt][src^='http']"))
            {
                actressImages[img.GetAttribute("alt")!.Trim()] = img.GetAttribute("src")!.Replace("/idolimages/thumb/", "/idolimages/full/", StringComparison.Ordinal);
            }

            return new Video(
                id: string.IsNullOrEmpty(contentId) ? JavCode.GuessContentId(dvdId) : contentId,
                code: dvdId,
                title: StripTrailingActresses(title, actresses),
                actresses: actresses,
                genres: genres,
                studio: studio,
                boxArt: boxArt,
                cover: cover,
                releaseDate: releaseDate,
                samples: samples,
                actressImages: actressImages);
        }

        // Titles end with the actresses' names, ex: "... Away For 3 Days. Tsukasa Aoi Sayaka Otoshiro".
        private static string StripTrailingActresses(string title, IReadOnlyCollection<string> actresses)
        {
            var result = title.Trim();
            bool removed;
            do
            {
                removed = false;
                foreach (var name in actresses)
                {
                    if (result.Length > name.Length && result.EndsWith(" " + name, StringComparison.OrdinalIgnoreCase))
                    {
                        result = result.Substring(0, result.Length - name.Length).TrimEnd();
                        removed = true;
                    }
                }
            }
            while (removed);

            return result;
        }

        private static async Task<string?> Fetch(string url, CancellationToken cancelToken)
        {
            using var response = await HttpClient.GetAsync(url, cancelToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            var body = await response.Content.ReadAsStringAsync(cancelToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                var reason = body.Contains("Just a moment", StringComparison.Ordinal)
                    ? "blocked by a Cloudflare challenge"
                    : $"HTTP {(int)response.StatusCode}";
                throw new JavDatabaseException($"javdatabase.com request failed ({reason}): {url}");
            }

            return body;
        }

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All })
            {
                Timeout = TimeSpan.FromSeconds(30),
            };
            var version = typeof(JavDatabaseClient).Assembly.GetName().Version?.ToString(3) ?? "dev";
            client.DefaultRequestHeaders.UserAgent.ParseAdd($"Mozilla/5.0 (compatible; JellyJAV/{version}; +https://github.com/tsugemu/JellyJAV)");
            client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US,en;q=0.9");
            return client;
        }
    }
}
