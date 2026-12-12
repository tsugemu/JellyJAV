# JellyfinJav
Don't expect perfection.

# Metadata Providers
* javdatabase.com (Videos, English) — replaces R18.dev, which now blocks automated requests
* DMM/FANZA official API (Videos, Japanese) — optional fallback, only used when credentials are set
* AsianScreens (Actresses)
* Warashi Asian Pornstars (Actresses)

# Instructions
### Installation

Add the Repo url to Jellyfin using `https://raw.githubusercontent.com/Kyuhaku/JellyfinJAV/master/manifest.json`


### Optional: DMM API fallback
Videos are looked up on javdatabase.com first, which needs no account. If a video isn't found there (or the site is unreachable), the plugin can fall back to the official DMM/FANZA affiliate API:

1. Register at https://affiliate.dmm.com and create an API ID (account approval can take a few days).
2. Create an Affiliate ID ending in `990`-`999` (e.g. `yourname-990`); the API rejects other suffixes.
3. In Jellyfin, open Dashboard → Plugins → JellyfinJav and fill in **DMM API ID** and **DMM Affiliate ID**.

DMM returns titles, genres, studios and actress names in Japanese. Leave both fields empty to skip it.

Videos already matched through R18.dev keep their ID and refresh normally.

### Usage
When adding the media library, make sure to select "Content type: movies".

### Example File Names
* abp200.mkv
* ABP200.mkv
* ABP-200.mkv
* some random text abp-200 more random text.mkv
> This should still be how it works, I didn't change any of the filename detection, I've only ever tested with ABP-200 type of file naming.

# Development
### Requirements
* Docker
* Docker Compose
* Python
* .NET 5.0

### Building
    $ ./build.sh
    # Visit localhost:8096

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
