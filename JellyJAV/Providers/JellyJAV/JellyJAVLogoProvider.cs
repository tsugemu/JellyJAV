namespace JellyJAV.Providers.JellyJAVProvider
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using JellyJAV.Api;
    using MediaBrowser.Controller.Entities;
    using MediaBrowser.Controller.Entities.Movies;
    using MediaBrowser.Controller.Providers;
    using MediaBrowser.Model.Drawing;
    using MediaBrowser.Model.Entities;
    using Microsoft.Extensions.Logging;

    public class JellyJAVLogoProvider : IDynamicImageProvider, IHasOrder
    {
        private readonly ILogger<JellyJAVLogoProvider> logger;

        public JellyJAVLogoProvider(ILogger<JellyJAVLogoProvider> logger)
        {
            this.logger = logger;
        }

        public string Name => "JellyJAV";

        public int Order => 99;

        public IEnumerable<ImageType> GetSupportedImages(BaseItem item)
        {
            return new[] { ImageType.Logo };
        }

        public bool Supports(BaseItem item) => item is Movie;

        public Task<DynamicImageResponse> GetImage(BaseItem item, ImageType type, CancellationToken cancellationToken)
        {
            var id = item.GetProviderId("JellyJAV");
            var code = JavCode.FromContentId(id) ?? JavCode.Normalize(id);
            if (code is null)
            {
                return Task.FromResult(new DynamicImageResponse());
            }

            try
            {
                return Task.FromResult(new DynamicImageResponse
                {
                    HasImage = true,
                    Format = ImageFormat.Png,
                    Stream = new MemoryStream(LogoRenderer.Render(code)),
                });
            }
            catch (Exception e)
            {
                this.logger.LogWarning(e, "[JellyJAV] Couldn't draw the logo for {Code}", code);
                return Task.FromResult(new DynamicImageResponse());
            }
        }
    }
}
