# Installing AC1Recomp

[AC1Recomp](../README.md) · [Releases](https://github.com/NeonLightning/AC1Recomp-Unity/releases) · [Moving saves](saves.md)

## Choose a package

Under **Assets**, choose a package by its filename ending. The AppImage’s `.zsync` file is update metadata.

| System | Filename ending | Start |
| --- | --- | --- |
| Windows x64 | `windows-x64.zip` | Extract everything to a short writable path such as `C:\AC1`. Open `ArmoredCoreLauncher.exe`. |
| Linux x86-64 | `.AppImage` | Allow the file to run as a program in its properties, then open it. |
| Linux x86-64 | `linux-x64.tar.gz` | Extract with `tar -xzf` to preserve hard links. Open `ArmoredCoreLauncher`. |
| Wine | Windows ZIP | From the extracted folder run `bash runtime/Launcher-Wine.sh`. |

**Windows testing** — We tested the Windows ZIP under Wine on Linux. We haven’t tested it on native Windows.

Keep `runtime/` beside the launcher and allow room for disc tracks, generated files and cache. For updates, [back up your saves](saves.md) and extract to a fresh folder. If you use the 0.4.0 AppImage, download 0.4.1 from the [Unity releases page](https://github.com/NeonLightning/AC1Recomp-Unity/releases) once. The earlier updater points to the original project.

To verify the 0.4.1 AppImage, put its matching checksum beside the file and run `sha256sum -c AC1Recomp-0.4.1-x86_64.AppImage.sha256`. For a tarball, substitute its checksum filename. In PowerShell, run `Get-FileHash .\armored-core-recomp-0.4.1-windows-x64.zip -Algorithm SHA256` and compare the result with the supplied checksum. Adjust the version to match your download.

## Set up a game

Use a [supported US disc](../README.md#start-playing). Select the CUE for multi-track images and keep all tracks beside it. Raw ISOs need 2,352-byte sectors to preserve audio. Leave **System → BIOS image** empty to use the bundled OpenBIOS.

Select the title under **Game**, add its disc image and click **Set Up**. After verification, choose **Generate & rebuild**. The first build can take several minutes. Wait for it to finish, reopen the launcher and choose **Play**. Repeat for each game. Both AC1 revisions share the same executable.

For Master of Arena, keep both disc paths configured. At the disc prompt, press **Esc → Disc → Selected disc**, choose the requested disc, then **Insert disc and resume**.

## RecompLauncher

Choose a game, supply the disc images under **Easy Setup**, then press **Play**. The three games share the installation’s `recompdata/` folder. Use **Settings → Bundled mods** for the included options. **Use game settings** keeps the game’s own selections. For this edition, download the [release assets](https://github.com/NeonLightning/AC1Recomp-Unity/releases) directly. The listing is shared with the original AC1Recomp.

## Mission cache

If your build shows **Mission cache**, choose a mode before **Generate & rebuild**. Available options depend on the build, title and disc. Matching compiled files can be reused across launches.

| Mode | When it prepares code |
| --- | --- |
| Combat focused | Prepares common combat code during setup. |
| Quick setup | Minimizes initial work and reuses existing code. |
| Build on load | Builds missing code as you enter a supported area. The first visit can take longer. |
| Full setup | Prepares the available list for the selected disc during setup. |

On Linux, **Combat focused** prepares these files from a verified US disc. Each module has a matching address range file.

| Game | Shared combat modules | Opening modules |
| --- | ---: | ---: |
| Armored Core 1.0 | 9 | 2 |
| Armored Core 1.1 | 4 | 2 |
| Project Phantasma | 7 | 2 |
| Master of Arena | 8 | 7 |

Master uses Disc 1 to build the common code. Both discs have their own read-ahead lists. **Quick setup** and **Build on load** still recognize the lists. A working cache can report zero new modules on a mission’s first load.

Keep the cache when switching modes. Rebuilding code and [moving saves](saves.md) are separate tasks.
