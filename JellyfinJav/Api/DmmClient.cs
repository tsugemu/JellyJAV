namespace JellyfinJav.Api
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using System.Text.Json;
    using System.Text.Json.Nodes;

    /// <summary>Thrown when the DMM API is misconfigured or returns an error.</summary>
    public class DmmApiException : Exception
    {
        /// <summary>Initializes a new instance of the <see cref="DmmApiException"/> class.</summary>
        /// <param name="message">The error message.</param>
        public DmmApiException(string message)
            : base(message)
        {
        }
    }

    /// <summary>A client for the official DMM/FANZA affiliate API (v3).</summary>
    public class DmmClient
    {
        private const string Endpoint = "https://api.dmm.com/affiliate/v3/ItemList";

        private static readonly HttpClient HttpClient = new HttpClient(new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
        })
        {
            Timeout = TimeSpan.FromSeconds(30),
        };

        private readonly string apiId;
        private readonly string affiliateId;

        /// <summary>Initializes a new instance of the <see cref="DmmClient"/> class.</summary>
        /// <param name="apiId">The DMM API ID.</param>
        /// <param name="affiliateId">The DMM affiliate ID (must end in 990-999).</param>
        public DmmClient(string? apiId, string? affiliateId)
        {
            if (string.IsNullOrWhiteSpace(apiId) || string.IsNullOrWhiteSpace(affiliateId))
            {
                throw new DmmApiException("DMM API ID and Affiliate ID are not configured. Set them in the plugin settings.");
            }

            this.apiId = apiId.Trim();
            this.affiliateId = affiliateId.Trim();
        }

        /// <summary>Creates a client using the credentials saved in the plugin configuration.</summary>
        /// <returns>A configured client.</returns>
        public static DmmClient FromConfiguration()
        {
            var config = Plugin.Instance?.Configuration;
            return new DmmClient(config?.DmmApiId, config?.DmmAffiliateId);
        }

        /// <summary>Creates a client from the plugin configuration, or returns null when no credentials are set.</summary>
        /// <returns>A configured client, or null.</returns>
        public static DmmClient? TryFromConfiguration()
        {
            var config = Plugin.Instance?.Configuration;
            if (string.IsNullOrWhiteSpace(config?.DmmApiId) || string.IsNullOrWhiteSpace(config?.DmmAffiliateId))
            {
                return null;
            }

            return new DmmClient(config.DmmApiId, config.DmmAffiliateId);
        }

        /// <summary>Converts one item of an ItemList response into a <see cref="Video"/>.</summary>
        /// <param name="item">The JSON item.</param>
        /// <returns>The parsed video, or null if required fields are missing.</returns>
        public static Video? ParseItem(JsonNode? item)
        {
            var contentId = Str(item?["content_id"]);
            var title = Str(item?["title"]);
            if (string.IsNullOrEmpty(contentId) || string.IsNullOrEmpty(title))
            {
                return null;
            }

            var info = item!["iteminfo"];
            var actresses = Names(info?["actress"]);
            var genres = Names(info?["genre"]);
            var studio = Names(info?["maker"]).FirstOrDefault() ?? Names(info?["label"]).FirstOrDefault();

            var cover = Str(item["imageURL"]?["large"]);
            var boxArt = Str(item["imageURL"]?["small"]);

            DateTime? releaseDate = null;
            if (DateTime.TryParse(Str(item["date"]), CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                releaseDate = date.Date;
            }

            return new Video(
                id: contentId,
                code: JavCode.FromContentId(contentId) ?? contentId.ToUpperInvariant(),
                title: title,
                actresses: actresses,
                genres: genres,
                studio: studio,
                boxArt: boxArt,
                cover: cover,
                releaseDate: releaseDate);
        }

        /// <summary>Searches for videos matching a jav code.</summary>
        /// <param name="searchCode">The jav code. Ex: ABP-001.</param>
        /// <param name="cancelToken">The cancellation token.</param>
        /// <returns>Every video whose code matches.</returns>
        public async Task<IReadOnlyList<Video>> Search(string searchCode, CancellationToken cancelToken = default)
        {
            var code = JavCode.Normalize(searchCode);
            if (code is null)
            {
                return Array.Empty<Video>();
            }

            // Most digital releases use "<letters><5-digit number>" as content id, so try that exact lookup first.
            var guessedId = JavCode.GuessContentId(code);
            var exact = await this.Query(new Dictionary<string, string> { { "cid", guessedId } }, cancelToken).ConfigureAwait(false);
            if (exact.Count > 0)
            {
                return exact;
            }

            // Fall back to a keyword search, keeping only items whose content id maps to the same code.
            var found = await this.Query(new Dictionary<string, string> { { "keyword", code }, { "hits", "30" } }, cancelToken).ConfigureAwait(false);
            return found.Where(v => v.Code == code).ToList();
        }

        /// <summary>Searches for a video by jav code, and returns the first result.</summary>
        /// <param name="searchCode">The jav code. Ex: ABP-001.</param>
        /// <param name="cancelToken">The cancellation token.</param>
        /// <returns>The parsed video, or null if nothing matched.</returns>
        public async Task<Video?> SearchFirst(string searchCode, CancellationToken cancelToken = default)
        {
            var results = await this.Search(searchCode, cancelToken).ConfigureAwait(false);
            return results.Count > 0 ? results[0] : (Video?)null;
        }

        /// <summary>Loads a video by its DMM content id.</summary>
        /// <param name="id">The DMM content id. Ex: ssni00643.</param>
        /// <param name="cancelToken">The cancellation token.</param>
        /// <returns>The parsed video, or null if it doesn't exist.</returns>
        public async Task<Video?> LoadVideo(string id, CancellationToken cancelToken = default)
        {
            var results = await this.Query(new Dictionary<string, string> { { "cid", id } }, cancelToken).ConfigureAwait(false);
            return results.Count > 0 ? results[0] : (Video?)null;
        }

        private static string? Str(JsonNode? node)
        {
            return node is JsonValue value && value.TryGetValue<string>(out var s) ? s : null;
        }

        private static List<string> Names(JsonNode? array)
        {
            if (array is not JsonArray items)
            {
                return new List<string>();
            }

            return items
                .Select(i => Str(i?["name"]))
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Select(n => n!.Trim())
                .Distinct()
                .ToList();
        }

        private async Task<IReadOnlyList<Video>> Query(Dictionary<string, string> parameters, CancellationToken cancelToken)
        {
            var query = new Dictionary<string, string>
            {
                { "api_id", this.apiId },
                { "affiliate_id", this.affiliateId },
                { "site", "FANZA" },
                { "service", "digital" },
                { "floor", "videoa" },
                { "output", "json" },
            };
            foreach (var p in parameters)
            {
                query[p.Key] = p.Value;
            }

            var url = Endpoint + "?" + string.Join("&", query.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value)}"));

            using var response = await HttpClient.GetAsync(url, cancelToken).ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync(cancelToken).ConfigureAwait(false);

            JsonNode? json;
            try
            {
                json = JsonNode.Parse(body);
            }
            catch (JsonException)
            {
                throw new DmmApiException($"DMM API returned HTTP {(int)response.StatusCode} with a non-JSON body.");
            }

            var result = json?["result"];
            var status = result?["status"] is JsonValue sv && sv.TryGetValue<int>(out var st) ? st : (int)response.StatusCode;
            if (status != 200)
            {
                var errors = result?["errors"]?.ToJsonString();
                throw new DmmApiException($"DMM API error {status}: {Str(result?["message"])} {errors}".Trim());
            }

            if (result?["items"] is not JsonArray items)
            {
                return Array.Empty<Video>();
            }

            return items.Select(ParseItem).Where(v => v.HasValue).Select(v => v!.Value).ToList();
        }
    }
}
