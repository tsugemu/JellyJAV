namespace JellyJAV.Providers.JellyJAVProvider
{
    using MediaBrowser.Controller.Entities.Movies;
    using MediaBrowser.Controller.Providers;
    using MediaBrowser.Model.Entities;
    using MediaBrowser.Model.Providers;

    /// <summary>External ID for a JellyJAV video.</summary>
    public class JellyJAVExternalId : IExternalId
    {
        /// <inheritdoc />
        public string ProviderName => "JellyJAV";

        /// <inheritdoc />
        public string Key => "JellyJAV";

        /// <inheritdoc />
        public string UrlFormatString => "https://www.dmm.co.jp/digital/videoa/-/detail/=/cid={0}/";

        /// <inheritdoc />
        public ExternalIdMediaType? Type => ExternalIdMediaType.Movie;

        /// <inheritdoc />
        public bool Supports(IHasProviderIds item)
        {
            return item is Movie;
        }
    }
}