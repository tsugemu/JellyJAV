# JellyJAV
JAV metadata providers for Jellyfin. Don't expect perfection.

# Metadata Providers
* javdatabase.com (Videos, English) — replaces R18.dev
* DMM/FANZA official API (Videos, Japanese) — optional fallback, only used when credentials are set
* AsianScreens (Actresses)
* Warashi Asian Pornstars (Actresses)

Covers come from DMM. Wide jacket scans (back + front) are cropped to the front cover using the SkiaSharp library bundled with Jellyfin, so it works on Linux, Docker and Windows.

# Instructions
### Installation
Requires Jellyfin 10.10.7 or newer.

If the original JellyfinJav plugin is installed, uninstall it first. JellyJAV is a separate plugin and both would register the same metadata providers (R18, Asianscreens, Warashi). Videos already matched keep their IDs.

**From the plugin repository:** in Jellyfin, open Dashboard → Plugins → Repositories and add
`https://raw.githubusercontent.com/tsugemu/JellyJAV/master/manifest.json`

**Manually:**
1. Download `jellyjav_<version>.zip` from the [releases page](https://github.com/tsugemu/JellyJAV/releases), or build it yourself (see [Packaging](#packaging)).
2. Unzip it into a new folder inside Jellyfin's `plugins` directory, e.g. `plugins/JellyJAV_<version>/`. It must contain `JellyJAV.dll`, `AngleSharp.dll` and `meta.json`.
3. Delete any older `JellyJAV_*` folders. Jellyfin loads only one copy, and an old one with the same version number can win.
4. Restart Jellyfin.

### Optional: DMM API fallback
Videos are looked up on javdatabase.com first, which needs no account. If a video isn't found there (or the site is unreachable), the plugin can fall back to the official DMM/FANZA affiliate API:

1. Register at https://affiliate.dmm.com and create an API ID (account approval can take a few days).
2. Create an Affiliate ID ending in `990`-`999` (e.g. `yourname-990`); the API rejects other suffixes.
3. In Jellyfin, open Dashboard → Plugins → JellyJAV and fill in **DMM API ID** and **DMM Affiliate ID**.

DMM returns titles, genres, studios and actress names in Japanese. Leave both fields empty to skip it.

Videos already matched through R18.dev keep their ID and refresh normally.

### Usage
When adding the media library, make sure to select "Content type: movies".

The video code is read from the file name, or from the file path when Jellyfin passes no name (e.g. in "Identify").

### Example File Names
* abp200.mkv
* ABP200.mkv
* ABP-200.mkv
* some random text abp-200 more random text.mkv

### Troubleshooting
Every lookup is logged in Jellyfin's log with the `[JellyJAV]` prefix: what was searched, whether it was found, and which cover was offered and cropped.

If a cover isn't cropped, Jellyfin is probably using a local image instead (a `poster.jpg`/`folder.jpg` next to the video, or one embedded in the file). Remove it, or use "Refresh metadata" with "Replace existing images".

# Development
### Requirements
* .NET 8 SDK (or Docker, see below)
* Docker and Docker Compose, for the local Jellyfin test server
* Python, for packaging

### Building
    $ ./build.sh
    # Visit localhost:8096

Without a local .NET SDK:

    $ docker run --rm -v "$PWD":/src -w /src mcr.microsoft.com/dotnet/sdk:8.0 dotnet build JellyJAV/JellyJAV.csproj -c Release

### Tests
    $ cd Tests && dotnet test

Tests that hit live sites are skipped by default. Set `JELLYJAV_LIVE=1` to run the javdatabase.com ones, and `DMM_API_ID` / `DMM_AFFILIATE_ID` for the DMM one.

### Packaging
    $ python package.py
    # manifest.json will update, and the package will be zipped up in release/

### General
JAV files for testing purposes are stored in videos/

# Screenshots
![Grid Example](screenshots/example-grid.jpg)
![Video Example](screenshots/example-video.jpg)
![Actress Example](screenshots/example-actress.jpg)

# License
Licensed under AGPL-3.0-only
