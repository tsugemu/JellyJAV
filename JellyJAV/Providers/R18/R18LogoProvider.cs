namespace JellyJAV.Providers.R18Provider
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

    public class R18LogoProvider : IDynamicImageProvider, IHasOrder
    {
        private readonly ILogger<R18LogoProvider> logger;

        public R18LogoProvider(ILogger<R18LogoProvider> logger)
        {
            this.logger = logger;
        }

        public string Name => "R18";

        public int Order => 99;

        public IEnumerable<ImageType> GetSupportedImages(BaseItem item)
        {
            return new[] { ImageType.Logo };
        }

        public bool Supports(BaseItem item) => item is Movie;

        public Task<DynamicImageResponse> GetImage(BaseItem item, ImageType type, CancellationToken cancellationToken)
        {
            var id = item.GetProviderId("R18");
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
