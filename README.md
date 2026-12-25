# JellyJAV

<img width="1200" height="400" alt="logo-horizontal-light-1200x400" src="https://github.com/user-attachments/assets/0d3a3996-17bd-438a-a5e2-f07d4d4804bb" />



JAV metadata providers for Jellyfin. Matches videos by the code in their file name (e.g. `ABP-200`) and fills in title, release date, studio, genres, actresses, cover, thumb, backdrop and logo.

# Metadata Providers
In Jellyfin's library settings, the providers appear under these names:

| Name in Jellyfin | Used for | Source | Language |
|---|---|---|---|
| **R18** | Videos: metadata, cover, thumb, backdrop, logo and actress photos | [javdatabase.com](https://www.javdatabase.com), then the DMM/FANZA API as an optional fallback | English (javdatabase), Japanese (DMM) |
| **Asianscreens** | Actresses: birthdate, birthplace, photo | [asianscreens.com](https://www.asianscreens.com) | English |
| **Warashi** | Actresses: birthdate, birthplace, photo | [warashi-asian-pornstars.fr](http://warashi-asian-pornstars.fr) | English |

- The video provider is still called **R18**, so videos matched by older versions keep their ID and refresh normally. That ID is the DMM content id (e.g. `ssni00643`).
- Videos are looked up on javdatabase.com first. That needs no account. DMM is tried only if javdatabase.com has no match or can't be reached, and only when API credentials are set (see [DMM API fallback](#optional-dmm-api-fallback)).
- Covers are downloaded from DMM. Wide jacket scans (back + front) are cropped to the front cover with the SkiaSharp library bundled with Jellyfin, so cropping works on Linux, Docker and Windows.
- The **Thumb** and **Backdrops** are the video's sample screenshots listed on javdatabase.com, which may be explicit. The Thumb uses the second one, so it differs from the first backdrop; with only one, both share it. If there are none, the full jacket is used. Jellyfin saves one backdrop by default; raise the limit in the library's image settings to get more.
- **Logos** are drawn by the plugin: the video's code (e.g. `SSNI-643`) in white with a dark outline, on a transparent background. No source publishes real ones. The system needs at least one font installed; the official Docker image has several.
- **Actress photos** come from javdatabase.com together with the video. An actress who already has a photo keeps it. Videos found only through the DMM API bring no photos.
- **Warashi** was down for maintenance (HTTP 503) in December 2026. While it is, it returns nothing.

# Installation
Requires **Jellyfin 10.10.7 or newer**.

> [!IMPORTANT]
> If the original JellyfinJav plugin is installed, uninstall it first. JellyJAV has its own plugin ID, but both plugins register providers with the same names (R18, Asianscreens, Warashi), so they would appear twice in your library settings. Videos already matched keep their IDs.

### Option A: from the plugin repository (recommended)
1. In Jellyfin, open **Dashboard → Plugins → Repositories** and click **+**.
2. Enter any name (e.g. `JellyJAV`) and this URL:
   ```
   https://raw.githubusercontent.com/tsugemu/JellyJAV/main/manifest.json
   ```
3. Open **Dashboard → Plugins → Catalog**, find **JellyJAV** under *Metadata* and click **Install**.
4. Restart Jellyfin.

Future updates show up in the catalog.

### Option B: manual install
1. Download `jellyjav_<version>.zip` from the [releases page](https://github.com/tsugemu/JellyJAV/releases), or build it yourself (see [Packaging](#packaging)).
2. Unzip it into a new folder inside Jellyfin's `plugins` directory, e.g. `plugins/JellyJAV_<version>/`. The folder must contain `JellyJAV.dll`, `AngleSharp.dll` and `meta.json`.
3. Delete any older `JellyJAV_*` folders. Jellyfin loads only one copy, and an old one with the same version number can win.
4. Restart Jellyfin.

### Set up the library
1. Add a library with **Content type: Movies** (or edit an existing one).
2. Under **Metadata downloaders** and **Image fetchers**, enable **R18** and move it to the top.
3. Scan the library.

# Configuration
Open **Dashboard → Plugins → JellyJAV**.

| Setting | Options | Default |
|---|---|---|
| Actress Name Order | `First Name - Last Name` or `Last Name - First Name` (Japanese order) | Last Name - First Name |
| Video Display Name | `Title` (e.g. *The Title of the Video*) or `Code Title` (e.g. *ABP-200 The Title of the Video*) | Title |
| DMM API ID / DMM Affiliate ID | Credentials for the optional DMM fallback | Empty (fallback off) |

### Optional: DMM API fallback
If a video isn't found on javdatabase.com, the plugin can look it up with the official DMM/FANZA affiliate API:

1. Register at https://affiliate.dmm.com and create an API ID. Account approval can take a few days.
2. Create an Affiliate ID ending in `990`–`999` (e.g. `yourname-990`). The API rejects other suffixes.
3. Enter both in **DMM API ID** and **DMM Affiliate ID** and click **Save**.

DMM returns titles, genres, studios and actress names in Japanese. Leave both fields empty to turn the fallback off.

# File Names
The video code is read from the file name. When Jellyfin passes no name (e.g. in **Identify**), it is read from the file path instead, using only the file name and not the parent folders.

The code is normalized to `LETTERS-NUMBER` with at least 3 digits, so these all match **ABP-200**:

| File name | Matched code |
|---|---|
| `ABP-200.mkv` | ABP-200 |
| `abp-200.mkv` | ABP-200 |
| `ABP200.mkv` | ABP-200 |
| `abp200.mkv` | ABP-200 |
| `some random text abp-200 more random text.mkv` | ABP-200 |
| `/media/videos/SSIS-001/SSIS-001.mp4` | SSIS-001 |
| `D:\JAV\ssni643.mp4` | SSNI-643 |

Without a hyphen, the code needs 2–6 letters followed by 3–5 digits (`abp200` works, `abp20` doesn't). With a hyphen, any number of digits works (`ABP-20` becomes `ABP-020`).

If a video isn't matched, use **Identify** and type the code (e.g. `SSNI-643`) or the DMM content id (e.g. `ssni00643`) in the **R18** field.

# Troubleshooting
Every lookup is logged in Jellyfin's log with the `[JellyJAV]` prefix: the code that was searched, which source found it, and which cover was offered and cropped.

- **"No jav code found"**: the file name has no recognizable code. Rename it (see [File Names](#file-names)) or use **Identify**.
- **Cover isn't cropped**: Jellyfin is probably using a local image instead (a `poster.jpg`/`folder.jpg` next to the video, or one embedded in the file). Remove it, or use **Refresh metadata** with **Replace existing images**.
- **Cover shows "Now Printing" or "No Image"**: older versions could save DMM's placeholder as the cover. Use **Refresh metadata** with **Replace existing images** to fix it. If DMM has no real cover, none is saved.
- **Videos added with an older version have no Thumb, Backdrop, Logo or actress photos**: use **Refresh metadata** with **Search for missing metadata**, and check that **Thumb**, **Backdrop** and **Logo** are enabled in the library's image settings.
- **Thumb shows the whole jacket**: version 1.0.0.2 and older saved it that way. Use **Refresh metadata** with **Replace existing images**. Videos without sample screenshots keep the jacket.
- **An actress still has no photo**: older versions could save an address that never loads (Asianscreens or Warashi). Use **Refresh metadata** with **Search for missing metadata** on one of the actress's videos, or on the whole library, to replace it.
- **Plugin doesn't load or shows an old version**: check that only one `JellyJAV_*` folder exists in `plugins/`, then restart Jellyfin.

# Development
### Requirements
* .NET 8 SDK (or Docker, see below)
* Docker and Docker Compose, for the local Jellyfin test server
* Python 3, for packaging

### Building
```bash
./build.sh
```
This builds the plugin and starts a Jellyfin test server at http://localhost:8896 with the plugin loaded. Put test videos in `videos/` (git-ignored). The server mounts that folder at `/media/videos`.

Without a local .NET SDK:
```bash
docker run --rm -v "$PWD":/src -w /src mcr.microsoft.com/dotnet/sdk:8.0 dotnet build JellyJAV/JellyJAV.csproj -c Release
```

### Tests
```bash
cd Tests && dotnet test
```
Tests that hit live sites are skipped by default. Set `JELLYJAV_LIVE=1` to run the javdatabase.com and DMM cover ones, and `DMM_API_ID` / `DMM_AFFILIATE_ID` to run the DMM one.

### Packaging
```bash
python package.py
```
This builds in Release mode, zips the plugin into `release/jellyjav_<version>.zip` and adds the version to `manifest.json`. The version comes from `AssemblyVersion` in `JellyJAV/JellyJAV.csproj`.

# License
Licensed under AGPL-3.0-only
