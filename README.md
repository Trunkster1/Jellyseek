# Jellyseek

A Jellyfin plugin that lets you request music from Soulseek. Search from inside Jellyfin, pick a result, and the whole album downloads through [slskd](https://github.com/slskd/slskd), then gets filed into your music library and scanned in.

- **Search from Jellyfin.** Results are grouped by folder (normally one album from one person), sorted best quality first, then by who can send it fastest.
- **Whole albums.** Picking a result downloads the entire folder it came from, plus its cover art, cue sheet, log and lyrics. Multi-disc folders (`CD1`, `Disc 2` and so on) come along too.
- **Tidy imports.** Finished albums are moved into your library as `Artist/Album`, using the files' tags, and Jellyfin is told to pick them up.
- **Live progress.** You can see queue position, progress, failures, and retry or cancel.
- **A button in the web interface** if you have the [File Transformation](https://github.com/IAmParadox27/jellyfin-plugin-file-transformation) plugin. Without it, Jellyseek is still available from the dashboard.
- **Admins only by default.** You can optionally let other users request music too, and they only see their own requests.

## Requirements

- **Jellyfin 12.x or the 13 betas.** The plugin is built against Jellyfin 12.0 (.NET 10). It won't load on 10.11 or earlier.
- **A running slskd instance** that's logged in to Soulseek.
- **Folder access for Jellyfin:**
  - it must be able to **read slskd's downloads folder**;
  - it must be able to **write to the library folder** you choose.
- **Optional: the File Transformation plugin,** for the button in the web interface.

## Install

### From the plugin repository

1. In Jellyfin, go to **Dashboard → Plugins → Repositories** and press **+**.
2. Add a repository named `Jellyseek` with this URL:
   ```
   https://raw.githubusercontent.com/Trunkster1/Jellyseek/main/manifest.json
   ```
3. Go to **Catalogue**, install **Jellyseek**, and restart Jellyfin.
4. Optional: install **File Transformation** too, for the Jellyseek button in the web interface. It comes from its own plugin repository; see [its page](https://github.com/IAmParadox27/jellyfin-plugin-file-transformation) for the URL.

### Manually

1. Download the latest zip from [Releases](https://github.com/Trunkster1/Jellyseek/releases).
2. Unzip it. Put `Jellyfin.Plugin.Jellyseek.dll` in a new folder named `Jellyseek` inside Jellyfin's `plugins` folder, which is in Jellyfin's data folder. For example:
   - Docker: `/config/plugins/Jellyseek/`
   - Linux package: `/var/lib/jellyfin/plugins/Jellyseek/`
   - Windows: `C:\ProgramData\Jellyfin\Server\plugins\Jellyseek\`
3. Restart Jellyfin.

## Set up slskd

1. **Create an API key for Jellyseek** in `slskd.yml`. It needs the `readwrite` role. Generate a key with `openssl rand -hex 32`:

   ```yaml
   web:
     authentication:
       api_keys:
         jellyseek:
           key: PASTE_A_LONG_RANDOM_KEY_HERE
           role: readwrite
           cidr: 0.0.0.0/0,::/0   # narrow this to the address Jellyfin connects from if you can
   ```

2. **Share some files.** Soulseek users who don't share are often refused or banned:

   ```yaml
   shares:
     directories:
       - /music
   ```

3. **Make the downloads folder visible to Jellyfin.** slskd saves each album to `<downloads>/<remote folder name>/`. If slskd and Jellyfin run in containers, mount the same host folder into both. The path can differ between them, because Jellyseek only needs to know where Jellyfin sees it.

Here's an example Docker Compose setup, with Jellyfin and slskd sharing one data folder:

```yaml
services:
  slskd:
    image: slskd/slskd:latest
    ports:
      - "5030:5030"
      - "50300:50300"
    volumes:
      - ./slskd:/app
      - /srv/data/slskd/downloads:/app/downloads
      - /srv/data/music:/music:ro
    restart: unless-stopped

  jellyfin:
    image: jellyfin/jellyfin:latest
    volumes:
      - ./jellyfin/config:/config
      - /srv/data/music:/data/music
      - /srv/data/slskd/downloads:/data/slskd-downloads
    # ...
```

With that setup, the Jellyseek settings would be:

| Setting | Value |
| --- | --- |
| slskd URL | `http://slskd:5030` |
| slskd downloads folder | `/data/slskd-downloads` |
| Library folder | `/data/music` (or a subfolder of it) |

## Configure Jellyseek

Open **Dashboard → Plugins → Jellyseek**. It may also be listed in the dashboard menu. Open **Settings** at the bottom of the page.

| Setting | What it's for |
| --- | --- |
| slskd URL | How the Jellyfin server reaches slskd, e.g. `http://localhost:5030`. |
| slskd API key | The `readwrite` key from above. |
| slskd downloads folder | slskd's completed downloads folder, as Jellyfin sees it. |
| Library folder | Where finished albums go. It should be inside a Jellyfin music library. |
| Minimum quality | Anything (best first), at least 256 kbps, or lossless only. |
| Search time | How long a Soulseek search runs (5–120 s, default 15). |
| File albums as Artist / Album | Uses the files' tags. If it's off, or the tags are missing, the folder keeps its Soulseek name. |
| Jellyseek button in the web interface | Needs the File Transformation plugin. |
| Let non-admin users request music | Off by default. |
| Clear finished transfers from slskd | Keeps slskd's download list tidy. |

Press **Test connection** to check that Jellyfin can reach slskd, that slskd is logged in, and that both folders are reachable and writable.

## Using it

1. Search for an artist and album, for example `Artist Album Name`. Fewer words usually find more.
2. Look at the results. Each one is a folder from one user, with:
   - **Quality**, for example `FLAC 24/96` or `MP3 320`;
   - **Availability**: a free upload slot, or the length of that user's queue;
   - **Speed**.
3. Press **Download album**. You'll see it under **Downloads** while it waits, transfers and is imported.
4. When it's done, the album is in your library. If some files fail, you can **Retry** them, or **Import what finished**.

### How results are ranked

1. Quality tier first:
   - hi-res lossless;
   - lossless;
   - lossy at 256 kbps or more;
   - lossy at 160 kbps or more (or unknown);
   - everything else.
2. Then, within each tier: users with a free upload slot, then folders with more matching tracks, then shorter queues, then faster users.

## Troubleshooting

- **The search finds nothing.** Check in slskd's own web interface that it's logged in to Soulseek. Then try fewer words.
- **"slskd refused the API key".** The key in Jellyseek must match `slskd.yml` exactly, have the `readwrite` role, and its `cidr` must include the address Jellyfin connects from.
- **"The files finished downloading but weren't found".** The downloads folder in Jellyseek's settings isn't where Jellyfin sees slskd's downloads. Check your volume mounts.
- **"Jellyfin can't write to …"** The user Jellyfin runs as needs write access to the library folder, and to the downloads folder, since files are moved out of it.
- **The album doesn't show up in Jellyfin.** Make sure the library folder is inside a music library, then run a library scan.
- **No button in the web interface.** Install File Transformation, restart Jellyfin, and refresh the page. Jellyseek is always available from the dashboard too.

## Building

You'll need the .NET 10 SDK:

```
dotnet build src/Jellyfin.Plugin.Jellyseek/Jellyfin.Plugin.Jellyseek.csproj -c Release
```

The plugin is `src/Jellyfin.Plugin.Jellyseek/bin/Release/net10.0/Jellyfin.Plugin.Jellyseek.dll`.

## Releasing

On GitHub, go to **Releases → Draft a new release**, create a tag such as `v1.0.1`, and publish it. Pushing a tag such as `v1.0.1` works too. Either way, the **Release** workflow then:

1. builds the plugin;
2. attaches a zip to a GitHub release;
3. adds the version to `manifest.json` on `main`, which is the URL Jellyfin's plugin catalogue reads.

The **Build** workflow runs on every push and keeps the latest DLL as a workflow artifact.

Each release declares `targetAbi` 12.0.0.0, so it installs on Jellyfin 12.x and on the 13 betas, which use the same .NET 10 runtime. If a future Jellyfin release changes the plugin interfaces, update the `Jellyfin.Controller` and `Jellyfin.Model` versions in the `.csproj` and `TARGET_ABI` in `scripts/update_manifest.py`.

## Please share back

Soulseek works because people share. Share your library in slskd, and only download music you have the right to.
