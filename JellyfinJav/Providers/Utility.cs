namespace JellyfinJav.Providers
{
    using MediaBrowser.Controller.Entities;
    using MediaBrowser.Controller.Library;
    using MediaBrowser.Controller.Providers;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>A general utility class for random functions.</summary>
    public static class Utility
    {
        // "ABP-200", "some text abp-200 more text"
        private static readonly Regex HyphenCodeRx = new Regex(@"([A-Za-z]+)-(\d+)", RegexOptions.Compiled);

        // "abp200", "ABP200.mkv"
        private static readonly Regex CompactCodeRx = new Regex(@"(?<![A-Za-z])([A-Za-z]{2,6})(\d{3,5})(?!\d)", RegexOptions.Compiled);

        /// <summary>
        /// When setting the video title in a Provider, we lose the JAV code details in MovieInfo.
        /// So this is used to retrieve the JAV code to then be able to search using a different Provider.
        /// </summary>
        /// <param name="info">The video's info.</param>
        /// <param name="libraryManager">Instance of the <see cref="ILibraryManager" />.</param>
        /// <returns>The video's original title.</returns>
        public static string GetVideoOriginalTitle(MovieInfo info, ILibraryManager libraryManager)
        {
            // An empty name would match any item in the library.
            if (string.IsNullOrEmpty(info.Name))
            {
                return info.Name ?? string.Empty;
            }

            var searchQuery = new InternalItemsQuery
            {
                Name = info.Name,
            };
            var result = libraryManager.GetItemList(searchQuery).FirstOrDefault();

            if (result == null)
            {
                return info.Name;
            }

            return result.OriginalTitle ?? result.Name;
        }

        /// <summary>Extracts the jav code from a video's name, filename or path.</summary>
        /// <param name="filename">The video's name, filename or path. Ex: "some text abp-200.mkv".</param>
        /// <returns>The normalized jav code (ex: "ABP-200"), or null if none is found.</returns>
        public static string? ExtractCodeFromFilename(string? filename)
        {
            if (string.IsNullOrWhiteSpace(filename))
            {
                return null;
            }

            // Only look at the last path segment so folder names don't get picked up.
            var name = filename.Substring(filename.LastIndexOfAny(new[] { '/', '\\' }) + 1);

            var match = HyphenCodeRx.Match(name);
            if (!match.Success)
            {
                match = CompactCodeRx.Match(name);
            }

            return match.Success ? Api.JavCode.Normalize(match.Groups[1].Value + "-" + match.Groups[2].Value) : null;
        }

        /// <summary>Creates a video's display name according to the plugin's selected configuration.</summary>
        /// <param name="video">The video.</param>
        /// <returns>The video's created display name.</returns>
        public static string CreateVideoDisplayName(Api.Video video)
        {
            return Plugin.Instance?.Configuration.VideoDisplayName switch
            {
                VideoDisplayName.CodeTitle => video.Code + " " + video.Title,
                VideoDisplayName.Title => video.Title,
                _ => throw new System.Exception("Impossible to reach.")
            };
        }
    }
}