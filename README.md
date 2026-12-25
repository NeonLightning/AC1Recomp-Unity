# AC1Recomp

Play **Armored Core**, **Project Phantasma**, and **Master of Arena** on Windows or Linux with widescreen support, customizable controls, and in-game settings.

<a href="https://recomplauncher.com/game/ac1recomp"><picture><source media="(prefers-color-scheme: dark)" srcset="https://recomplauncher.com/assets/press/launcher/badge-light.svg"><img alt="Get it on RecompLauncher" src="https://recomplauncher.com/assets/press/launcher/badge-dark.svg" height="48"></picture></a>

AC1Recomp builds each game locally from your own US PlayStation disc image. The packages include the launcher, Unity player and offline build tools. They contain no disc images or recompiled game code. You can set up and play offline without installing the Unity Editor or a separate compiler.

## What’s new in 0.4.0

- **Overlay caching** reuses compiled code across launches. A progress indicator shows when new overlays are compiling.
- **Widescreen combat** moves the AP, energy, timer, radar and weapon displays toward the screen edges while keeping the aiming reticle centered.
- **HD textures** use mipmaps on eligible distant surfaces in Vulkan and OpenGL. Menu and HUD artwork stays at full resolution.
- **Frame interpolation** reduces blending at moving edges and during flashes to limit ghosting.

### Default controls

- **WASD** moves and strafes. Use the arrows to turn and aim, Space to boost, Left Shift to fire, Q to switch weapons and E for the blade.
- **Keyboard** and **Keyboard + Mouse** save separate layouts. Use the [keyboard wizard](#keyboard-layouts) in the main launcher or any game launcher to map and review your keys.
- Controllers use the active keyboard layout as their fallback. Duplicating face buttons on controller shoulders leaves keyboard strafing and pitch intact.

## Download AC1Recomp

Open **Releases** on this repository and select **0.4.0**. Under **Assets**, download the package for your system and its matching checksum.

| Platform | Package for 0.4.0 | How to start |
| --- | --- | --- |
| Windows x64 | `armored-core-recomp-0.4.0-windows-x64.zip` | Extract the ZIP and open `ArmoredCoreLauncher.exe`. |
| Linux x86-64, including Bazzite and SteamOS | `AC1Recomp-0.4.0-x86_64.AppImage` | Allow the file to run as a program, then open it. |
| Linux x86-64 | `armored-core-recomp-0.4.0-linux-x64.tar.gz` | Extract with `tar -xzf` and open `ArmoredCoreLauncher`. |

The AppImage’s `.zsync` file is update metadata. To verify a package, download its matching `.sha256` file into the same folder. On Linux, run `sha256sum -c AC1Recomp-0.4.0-x86_64.AppImage.sha256` for the AppImage or substitute the tarball’s checksum filename. On Windows, run `Get-FileHash .\armored-core-recomp-0.4.0-windows-x64.zip -Algorithm SHA256` in PowerShell and compare the hash with the one in the ZIP’s `.sha256` file.

RecompLauncher installs the Windows ZIP or Linux AppImage and runs Easy Setup. The tarball is a manual Linux fallback. **Using Wine?** Open a terminal in the extracted ZIP folder and run `bash runtime/Launcher-Wine.sh`. Preserve hard links when extracting the Linux tarball to save disk space.

**Windows and Wine** — Keep the install and data folders close to the drive root. If setup reports `Filename longer than 260 characters`, shorten the path to the build cache by using a shorter data folder, then run setup again. For example, use `C:\AC1` for the installation and `C:\ACData` for a separate RecompLauncher data folder.

The AppImage updater and RecompLauncher use the shared AC1Recomp release channel. For this build, download the 0.4.0 assets from this repository directly.

**Updating?** [Back up your saves](#controls-and-saves) first. Extract the new archive into a fresh writable folder. Keep the entire `runtime` directory, including `runtime/toolchain`, beside the launcher. Allow space for disc images, locally generated code and the build cache.

## Getting started

Choose a CHD, CUE, BIN or raw ISO. If you have a CUE and BIN, select the CUE and keep the files together. A raw ISO retains all 2,352 bytes per sector. A 2,048-byte ISO loses audio data.

| Game | US discs for regular play | For [Japanese voices](#japanese-voices-undub) |
| --- | --- | --- |
| Armored Core | v1.0 original (SCUS-94182) or v1.1 rerelease (SLUS-01323) | Either revision with live Undub |
| Project Phantasma | SLUS-00670 | One patch |
| Master of Arena | Disc 1 (SLUS-01030) and Disc 2 (SLUS-01081), in that order | One patch for each disc |

### First-time setup

1. Open Armored Core Launcher, choose a game and select your disc image under **Game**. For Master of Arena, fill in both disc slots.
2. Click **⚙ SET UP**. A second window opens. For Armored Core, the window is called **AC1**.
3. Verify the disc and choose **Generate & rebuild**. Let the build finish even if the window closes.
4. Reopen the launcher and click **▶ PLAY**. Keep the disc image available for future launches.

Repeat these steps for each game you want to play. The first build can take several minutes. During play, **Building overlay cache** means the game is compiling additional code in the background. You may see brief pauses the first time you enter a scene. Later visits can reuse cached code.

## RecompLauncher

Choose a game and run **Easy Setup** with your own disc images. After setup, press **Play** to start that game directly. In **Settings**, change display, audio and fast-forward options or turn on **Bundled mods**. Choose **Use game settings** to keep the selections from the in-game menu. Use **Open Mods Folder** for local packages.

RecompLauncher backs up the shared `saves` folder for all three games. Existing AC1Recomp savestates remain supported across updates through narrowly scoped compatibility handling; migration never rewrites the original state file. Memory cards remain in the standard raw PlayStation format and stay usable across builds. Back up the folder before updating.

## Controls and saves

The launcher starts in your system’s light or dark theme. If your system reports no preference, it starts in dark mode. Use **Light mode** or **Dark mode** in the top right to switch for this session.

Use the keyboard or any connected controller in the standalone launcher. The amber outline shows focus. The Play button uses a cyan outline.

| Action | Keyboard | Controller |
| --- | --- | --- |
| Move between items | Arrow keys or Tab / Shift+Tab | D-pad or left stick |
| Select or toggle | Enter or Space | A / Cross |
| Previous or next tab | F1 / F2 | LB / RB or L1 / R1 |
| Close a list, stop editing or return to games | Esc | B / Circle |
| Focus Play or Set Up | F5 | Start / Options |

Press Right from the game list to focus the active tab, then Down to enter its settings. Long lists scroll as you move. Focusing Play or Set Up requires a separate press to confirm. Use a keyboard for typed text and keyboard bindings.

Choose your gameplay controller under **Controls → Scheme → Control device**.

Find your saves under **System → Memory card folder**. Back up that folder before updating. If you use RecompLauncher, back up `recompdata/saves/`.

### Vulkan

**Vulkan is the recommended renderer.** Select **Video → Renderer → Vulkan** and launch the game. Press **Esc** or the controller’s **Guide** button to open the same in-game settings menu. Vulkan supports bezel artwork, custom movies, mipmap emulation and anisotropic filtering. Unity scales [original movies](#original-movie-scaling) on both Vulkan and OpenGL.

### Camera distance

For **Armored Core US 1.0 and 1.1**, choose **Video → Display → Camera distance** in the launcher. Scroll below **Aspect ratio** to find it. The original chase camera is **100%**. Try **150%** for a wider view of your surroundings.

In a single-player mission or AC Test, open **Esc → Display → Camera distance** and resume to see the change. In-game changes last for the session. The launcher sets the default for your next launch.

### Keyboard layouts

In the main launcher or any individual game launcher, open **Controls → Keyboard** or **Controls → Keyboard + Mouse**. Choose **Use keyboard layout** or **Use keyboard + mouse** to activate that layout. Each tab remembers its keys. The **Controller** tab shows the active fallback keys. Changing controllers keeps those keys.

| Action | Default key |
| --- | --- |
| Forward / backward | W / S |
| Strafe left / right | A / D |
| Turn left / right | Left / Right arrows |
| Look up / down | Up / Down arrows |
| Boost / jump | Space |
| Fire | Left Shift |
| Change weapon | Q |
| Energy blade | E |
| Target Assist when enabled / L3 | T / V |
| Start / Select | Enter / Right Shift |

These actions assume the default in-game pad assignments. Use the arrow keys for horizontal navigation in game menus.

Choose **Keyboard wizard** to map the 16 main controls in order. Press a key to assign it, Tab to skip, Backspace to go back or Delete to clear. Occupied keys swap. Review the result and press Enter to apply and activate the layout. Esc discards the draft. You can also edit one key at a time or expand **Stick directions** to assign optional analog inputs.

**Reset this layout** restores only the current tab, including mouse buttons and sensitivity on **Keyboard + Mouse**. Use **Save settings** in a game launcher or **Sync settings to games** in the main launcher.

### Mouse aiming

In **Controls → Keyboard + Mouse**, select **Use keyboard + mouse** and adjust **Mouse aim sensitivity**. The **Mouse aiming** switch under **Scheme** selects the same layout. With **Mouse aiming** on, the in-game **Input** menu also shows **Mouse aim sensitivity (%)**; accepted changes save to `settings.toml`. The mouse controls turn and pitch continuously during single-player combat. It releases the pointer in title screens, replays, the pause menu and when the window loses focus.

| Mouse input | Default action |
| --- | --- |
| Movement | Turn and look up/down |
| Left button | Fire |
| Right button | Change weapon |
| Middle button | Target Assist lock/unlock (when enabled) |

Use the three mouse button dropdowns in **Controls → Keyboard + Mouse** to assign any of the game’s twelve pad actions, Target Assist or Disabled. Mouse buttons follow the game's own button assignments. Keyboard and controller bindings remain available. With **Dual analog buttons → Proportional sticks** enabled, supported missions scale the turning and pitch speed with mouse movement. Target Assist takes over while locked, and moving the mouse can switch targets. Target Assist remains optional. Enabling it pauses RetroAchievements for the entire session.

Mouse aiming and remapping were tested in AC1 combat on Linux OpenGL, Linux Vulkan and Windows under Wine. The other four US discs were boot-tested with mouse mode enabled. Combat across Project Phantasma and Master of Arena and native Windows gameplay still need testing.

### Proportional sticks

In **Controls → Scheme**, select a controller and enable **Dual analog buttons**, then **Proportional sticks**. In single-player missions and AC Test, push the left stick partway to walk or strafe more slowly. Use the right stick for finer turns and vertical aim. Full travel keeps the AC’s normal speed limits.

Use the default stick bindings for continuous input. The left stick steers between the game’s eight walking directions while keeping its original animations. Boost, menus and Link VS keep their usual controls. Turn off **Proportional sticks** to return to the digital twin-stick mapping.

## Configuring mods

In **Mods**, select a name to see its settings. Tick the box beside the name to enable it. Graphics settings are shared across all three games. Custom Soundtrack, Undub and cheats are set separately for each game. Click **Sync settings to games** to save now, or start a game.

### Custom Soundtrack

1. Select a game in **Armored Core Launcher**. Open **Mods** and tick **Custom Soundtrack**.
2. Pick an **Original track** and use **Preview original** to identify it from your disc. You can give it a name in **Original title**. Replacement files show artist and title when available.
3. Choose a **Replacement**, or leave it on **Automatic** and use the folders below. Preview clips last up to 15 seconds.
4. Press **Play**. Your disc stays unchanged and you can use Undub at the same time.

The launcher shows the full folder path. Open `TRACKS.txt` in `mods/<game>/replacement/music/` for the slot list. **Choose folder** also works with your own music library. Use MP3, FLAC, Ogg Vorbis or WAV.

- **Raven's Nest and garage** — use **BGM02_00** in Armored Core and Project Phantasma, or **BGM04_00** in Master of Arena. Put songs in the matching folder under `mods/<game>/replacement/music/`. You can preview replacements in the launcher. The game plays the original from instrument samples, so you can only hear it in-game.
- **One song** — use a matching name such as `BGM00_00.mp3`.
- **Random songs for one slot** — put songs with any filenames inside `BGM00_00/`. With **Loop replacements** on, another song plays when one ends. With it off, playback ends in silence. Empty the folder to go back to the single file.
- **Shuffle automatic slots** — randomly assign top-level files to slots without pools when the disc opens. Manual selections and **Original disc** always take priority.
- **Include original tracks in rotation** — lets each Automatic slot randomly play its own original alongside your songs. The game music resumes where it is in-game. With looping on, it plays for one disc cycle or two minutes at Raven's Nest before the next pick. Manual choices stay fixed.
- **Live reload** — add or replace files while playing. The game checks during music playback. Replacing the active song restarts it. Use **Refresh** in the launcher to reread updated tags.

**Seamless loops** softens the join between repeats. **Crossfade** blends song changes for up to five seconds. **Finish song before switching** delays a change to another replacement until the current song ends or reaches its crossfade. The game still controls stops, fades and disc audio. **Normalize volume** estimates a consistent level from each song's opening. **Music volume** adjusts both original and replacement music.

Keep the `.pst.music` file beside its F7 save state to restore the same song and playback position. Use the same music files and settings on the other PC. Older states still load without it.

### Japanese voices (Undub)

**Using an original disc image?** The standalone launcher can apply [swosho’s UNDUB v1.1-beta patches](https://www.reddit.com/r/armoredcore/comments/pm8j6f/undub_patches_for_the_entire_1st_gen/) as you play. You keep one unmodified image and use about 83–122 MiB of extra storage per disc.

1. Finish setup with the original US image. For Armored Core, **v1.0 and v1.1** use the same live patch.
2. Select the game in Armored Core Launcher. Open **Mods → Undub → Import Xdelta** and choose the extracted `.xdelta` file.
3. Wait until the disc shows **Imported**. For Master of Arena, import the second patch and check that both discs show **Imported**.
4. Tick **Undub** and press **Play**. To restore English voices, untick **Undub** and relaunch.

**Applying Xdelta outside the launcher?** The Armored Core patch still requires the US v1.1 rerelease. Use live Undub for v1.0.

**Already patched your image?** Select the patched BIN/CUE, raw ISO or CHD during setup and leave Undub off. To return to English, select the original image and run setup again. Use a memory card save when switching versions.

If a text box closes early, the Japanese line can finish at its original speed. The next spoken line takes priority, so you may hear a voice briefly after skipping a scene.

### Graphics

In single-player widescreen combat, the energy bar and AP sit near the left edge. The timer, radar, and weapon readouts sit near the right edge. The compass and targeting box keep their original reference point. Standard 4:3 positioning is unchanged.

Vulkan and OpenGL use smaller versions of HD textures when eligible world polygons recede into the distance. The main menu, HUD, and indexed replacements keep full-resolution artwork. This preserves the text in your pack. It does not add detail to low-resolution originals.

The **Display** and **Graphics** panels under **Video** share built-in graphics settings with **Mods**. PGXP Precision, Image Filtering, Enhanced Audio and Rewind use one configuration in `mods/state.toml`. Older launcher preferences are migrated when the updated launcher is opened and saved. Use the feature's controls in either panel to edit the shared setting. Fast boot and HLE BIOS now save in settings format 2, preserving the HLE default for older profiles. Enhanced Audio controls the SPU's higher-precision mix. The output sample rate is fixed at 44.1 kHz. The retired legacy Frame generation control is disabled.

**Frame interpolation** blends consecutive frames through Unity at display refresh on OpenGL and Vulkan. Unity shows the newest frame immediately and blends in up to 50% of the previous frame. Unity reduces the blend for queued frames and fades it out where colors change sharply, such as at moving silhouettes or weapon flashes. This can soften movement but may leave faint trails. Turn it off for the sharpest response. It does not change the simulation rate or generate new game frames. The 30 FPS cap temporarily disables the blend while preserving your preference. xBR texture filtering requires OpenGL. Vulkan and Software use bilinear filtering for that choice.

Enable **Video → Lock to 30 FPS** for a steady 30 FPS picture at normal game speed. You can also set it in **Mods → Custom FMVs** or toggle it for the current session under **Display** in the in-game menu. The game still processes input and audio at its usual rate.

- **Internal Resolution** defaults to **4x**. Pick a scale or choose **Auto**. Turning it off returns to native resolution.
- **CRT Filter** needs a **Screen model** such as **CRT** or **Trinitron** for a visible change. For scanlines, set **Scanlines** to **On** and adjust **Scanline strength**.
- **Bezel Artwork** draws artwork around the fitted game image through Unity with Vulkan or OpenGL. Enable it under **Mods → Bezel Artwork** and use a PNG or JPEG for custom artwork. Choose **Raven**, **Eclipse** or **Crown**, or use **Selected file...** at the bottom of the dropdown to browse for your own image. The preview below the dropdown shows the 4:3 game area. The same bezel selection applies to all three games. The visible margins depend on the fitted image and movie aspect ratio.

Under **Video**, choose **Internal Resolution** to sharpen 3D graphics without resizing the window. Software, OpenGL and Vulkan accept 1× through 12×. The actual scale depends on GPU limits and memory. Start at 4× and try 8× if gameplay stays smooth. Restart after changing Vulkan or Software resolution. High scales can be especially slow in Software mode.

Under **Video**, select **OpenGL** or **Vulkan** and turn on **Mipmap emulation** to reduce shimmering on distant surfaces. **Anisotropic filtering** helps textures stay sharp at an angle. Start with **4×** or **8×**. Use **1×** to switch it off. Original textures need mipmap emulation for this setting. HD packs also depend on your graphics driver and the selected texture filter.

### Original movie scaling

Enable **Mods → Image Filtering**, set **Smoothing** to **Smooth**, then choose **FMV filtering**. These settings apply to original disc movies across all three games on Vulkan and OpenGL.

| Filter | What you’ll see |
| --- | --- |
| Nearest | Hard pixel edges, like the original low-resolution picture |
| Bilinear | A softer picture with smoother transitions |
| Sharp bilinear | Crisp pixel interiors with smoothing along the edges |
| Bicubic | Smoother curves with more detail than bilinear |

Use **Esc → Movies → FMV filtering** to change the filter for the current session. The in-game menu calls Sharp bilinear **Sharp**. The separate **Smoothing → Sharp** setting forces nearest-neighbor scaling. Replacement videos use their own playback settings.

### Custom movies

1. Make sure the `ffmpeg` command is available on your system. Choose **OpenGL** or **Vulkan**, turn off **Skip FMVs** in **System**, then enable **Mods → Custom FMVs → Load replacement FMVs**. This is the same switch as **Video → Custom movies**.
2. Launch the game and watch the start of the movie you want to replace. Check `movies.log` in the game's `replacement/fmv` folder under `mods/` next to the launcher. It lists possible filenames as movies play.
3. Add your own MP4 or WebM using the number from the log. Restart the game to test.

These opening movie filenames work with the US discs. Use the same number with `.webm` for WebM files.

| Game | File next to the launcher |
| --- | --- |
| Armored Core 1.0 | `mods/armored-core-1.0/replacement/fmv/157932.mp4` |
| Armored Core 1.1 | `mods/armored-core-1.1/replacement/fmv/157932.mp4` |
| Project Phantasma | `mods/project-phantasma/replacement/fmv/129039.mp4` |
| Master of Arena (Disc 1) | `mods/master-of-arena/replacement/fmv/209541.mp4` |

With live Undub enabled, AC1 still accepts the original filenames above. If you have both `158787.mp4` and `157932.mp4`, the Undub intro uses `158787.mp4` first.

Use a local video that matches the original duration. The game keeps its audio, timing and skip controls. A shorter video returns to the original picture. A longer one stops when the scene ends. MP4 takes priority over WebM. If decoding fails, the game shows the original. You can use upscaled movies up to 4096 × 2160. The player supports up to 60 fps. With **Lock to 30 FPS**, a 60 fps video shows every other frame. A 65-second movie still lasts 65 seconds. The decoder takes its frame rate when the movie starts, so disabling the lock mid-movie restores full-rate decoding on the next movie. Lower frame rates keep their original timing by repeating frames. For smoother motion, supply a 60 fps video with distinct frames. Try 720p if playback stutters.

#### Dump movies from your own disc

Select a game and choose its BIN or CUE on the **Game** tab. In **Mods**, select the **Custom FMVs** name and click **Dump FMVs**. Click **Open dumps** to see the results. You can leave playback off while dumping. For original disc sectors, check **Original STR instead of MP4** before dumping.

To do the same from the project folder, run one of these commands with Python 3 and FFmpeg installed.

```sh
python3 scripts/dump_fmvs.py armored-core
python3 scripts/dump_fmvs.py project-phantasma
python3 scripts/dump_fmvs.py master-of-arena
```

The script reads the game's raw BIN file under `games/<game>/disc/`. Use `--bin "/path/to/disc.bin"` to select another copy. Add `--list` to preview the files or `--raw` to keep the original STR sectors instead of converting to video-only MP4.

Both AC1 revisions use the same AC1 executable. The launcher chooses the game folder from the selected disc. AC1 1.0 and 1.1 use separate folders because movie `192620.mp4` differs. Both Arena discs share one folder. Existing dumps are skipped.

| Folder under `mods/<game>/` | Contents |
| --- | --- |
| `dump/fmv/` | Movies extracted from your disc |
| `dump/music/` | Reserved for original music exports |
| `dump/textures/` | Original textures captured while playing |
| `replacement/fmv/` | Your MP4 or WebM replacements |
| `replacement/music/` | Your music, slot folders and `TRACKS.txt` |
| `replacement/textures/` | Your replacement textures |

Use **Mods → HD Texture Packs** for texture capture and playback. Leave the pack folder unset to use these defaults.

OpenGL and Vulkan preload up to 512 MiB of decoded replacement images. Larger packs still work. Images outside that budget load on demand, so you may briefly see the original texture. Both renderers reuse replacements already on the GPU. When Vulkan reaches its texture budget, it frees older images in batches to keep frequently used textures available.

The 16:9 and 21:9 views use one projection across the screen on OpenGL and Vulkan. The combat HUD keeps its original proportions. Armored Core 1.0 and 1.1 show startup dialogs and base menus at 4:3 so the text fits. Combat uses your selected aspect ratio. These changes happen inside the same window and leave the internal resolution setting alone.

### Single-player cheats

Select a game, open **Mods → Cheats**, tick the box and choose the effects you want. Start the game from the launcher. Changes take effect on the next launch.

- **Target Assist** is shared across all three games. Turn it on in **Mods → Cheats** or the in-game **Cheats** menu. It works independently of **Enable cheats** and pauses RetroAchievements for the rest of the session.
  - Press R3 or the configured mouse button (middle-click by default) to lock onto a visible enemy in range. The targeting frame turns light red while locked. Press again to release.
  - Flick the right stick or mouse to switch enemies. Pull down to cancel when there is no target in that direction.
  - Cover can interrupt line of sight for about two seconds, or about ten seconds when radar covers the target.
  - Project Phantasma and Master of Arena keep the assist corrections for the current Arena replay in memory. Playback uses the game's replay cameras.
  - These changes come from [AC1Recomp PR #9 by Brian Blakely](https://github.com/NeonLightning/AC1Recomp/pull/9).
  - Supported modes include Armored Core 1.0 and 1.1 missions, Project Phantasma missions and Arena, and Master of Arena missions, AC Test and EX Arena. In EX Arena, face your opponent before locking on. Target Assist disengages during replays. In Armored Core and Master of Arena, walls within the same room may not block the lock.
- All three games offer max credits, infinite AP, energy and ammunition, and part unlocks.
- Armored Core also offers Human Plus, unlimited mission time and weak enemies.
- Master of Arena has a weak opponent option for the arena.

Active cheats pause RetroAchievements for the session. Link VS ignores cheats. **Use a separate save slot.** Credits, inventory and other changes can remain in a saved game. **Clear cheats** turns off the options for future launches. It cannot undo changes you saved.

## RetroAchievements

RetroAchievements support powered by RetroAchievements (retroachievements.org)

AC1Recomp sends unlocks directly to [RetroAchievements](https://retroachievements.org/). They use the original game's achievement set, stay separate from Recomp Achievements and do not appear in RecompLauncher.

Open **Achievements** in the main launcher and sign in once for all three games. Leave it blank to play offline. Unlocks and progress appear during play. Sign out in the same tab before switching accounts.

**Cheats and Target Assist disable unlocks for the rest of the session.** Turn both off and restart the game to resume earning achievements.

This integration supports [casual mode](https://docs.retroachievements.org/general/recomps-and-decomps). You can keep visual mods, fast-forward and save states enabled. Hardcore mode and leaderboards are unavailable. An “Unknown Emulator” warning may appear until RetroAchievements registers AC1Recomp.

## In-game overlay

Press **Esc** or the controller’s **Guide** button to open the menu while playing. Use the arrow keys, D-pad, or left stick to move and adjust settings. Press **Enter** or **A** to select, and **Esc** or **B** to go back.

| Menu | What you can change |
| --- | --- |
| **System** | Resume, choose a state slot, save or load a state, pause while the menu is open, return to the launcher, restart or quit. |
| **Link VS** | Reopen connection settings while VS Start is highlighted, or disconnect from a linked game. |
| **Display** | Adjust window size, fullscreen, aspect ratio, camera distance, the 30 FPS lock, VSync, smoothing, CRT filter and scanlines. |
| **Graphics** | Choose a renderer, set internal and dynamic resolution, reduce geometry wobble, smooth edges and adjust texture filtering, mipmaps, anisotropy and dithering. OpenGL also has render and presentation thread options. |
| **Input** | Choose the controller port and configure dual analog, proportional sticks, mouse aim sensitivity, deadzone, duplicate face buttons and low latency. |
| **Playback** | Set fast-forward speed, button behavior and audio. Configure rewind, snapshot count and capture interval. |
| **Audio** | Adjust volume and high-quality SPU audio. |
| **Music** | Control the custom soundtrack, volume, normalization, shuffle, original tracks, looping, transitions and live reload. |
| **Movies** | Skip cutscenes, enable replacement movies or change [original movie scaling](#original-movie-scaling) on Vulkan and OpenGL. |
| **Cheats** | Toggle **Target Assist** directly. For other options turn on **Enable cheats**, then choose the cheats available for your game. |
| **Disc** | Reinsert the current disc or switch discs in Master of Arena. Choose **Selected disc**, then **Insert disc and resume**. |

If your stick drifts, raise **Input → Stick deadzone (%)** a little at a time. This changes player one for the current session. For a lasting change, use **Controls → Scheme → Stick deadzone** in the launcher (0–50%, default 10%).

Available options depend on the game, renderer and network mode. Use the launcher for lasting defaults. **Applied** means the setting took effect for this session. Changing rewind depth or switching rewind off clears its history. Activating a cheat stops RetroAchievements until you restart the game. Turning cheats off cannot undo changes already written to a save.

**Twin-stick controls** let you move and strafe with the left stick and turn and aim with the right. With **Duplicate face buttons** enabled, use **L1** to switch weapons, **R1** to boost, **L2** for the energy blade, and **R2** to fire.

**Save states** let you pick up at the exact moment you saved. Under **System**, choose a **State slot**, then **Save state**. To return to it, select the same slot and choose **Load state**. Use a different slot to keep your previous state.

Older compatible single-player states load directly from their original slots. Loading leaves the file unchanged. Save to a new slot to keep a copy in the current format. For other builds or multiplayer, use a memory card save.

## Multiplayer with Link VS

For **Armored Core US 1.0 and 1.1**, finish setup on each PC and use a trusted network. Start the game normally on both PCs. Choose **VS Mode (Link)** at the title screen. You can use **Assemble** first. Select **VS Start** to open the connection menu.

1. **Host** selects **Serve** and shares the LAN address and TCP port (default `9418`).
2. **Client** opens a numeric keypad. Enter the host’s IPv4 address, choose **OK**, check the port and select **Connect**.
3. The match starts automatically once connected. Choose **Cancel** or press **B / Esc** on the role selection or waiting screen to return to the VS menu without starting. Open **Esc / Guide → Link VS → Connection** to disconnect.

Use the D-pad or left stick to highlight a key, **A / Cross** to enter it, **X / Square** to delete and **Start** to finish. You can also type the address directly and press **Enter**. To change the port, select **TCP port**, clear the current number and enter the same port on both PCs.

Link VS uses the native game presentation with OpenGL or Vulkan. The [launcher method](LINK-VS.md) remains available and can also look up your public IP.

Each player uses their own single-player saves. Avoid pausing, fast-forwarding, or loading a save state during a match.

**Playing on one PC?** Open the launcher twice and connect to `127.0.0.1`. With two controllers, **Automatic** assigns one to each player. If both windows use the same memory cards, the second plays on a copy. Its changes stay separate.

## Troubleshooting

### The launcher says Undub is unavailable

Select an unmodified US v1.0 or v1.1 disc under **Game** and check that **Mods → Undub** shows **Imported**. For a prepatched disc, leave the switch off. The launcher checks the disc contents when you press Play. Renaming the file won’t change its revision.

If you want to check an original BIN yourself, its CRC32 is `F0E0806D` for v1.0 or `32D117F3` for v1.1. These values apply to the unmodified BIN. The compressed CHD has a different checksum.

### The patch still shows Missing patch

Check that you imported the extracted v1.1-beta Xdelta for the selected game and disc. If Wine stalls, cancel the import, close the launcher and restart it from the extracted ZIP folder with `bash runtime/Launcher-Wine.sh`. For a source build, use `bash scripts/Launcher-Wine.sh` from the project folder.

### If the screen stays black

Try **Vulkan** at native internal resolution, then try OpenGL as a fallback. Turn off external textures and other graphics mods for the test. If it still happens, share the game version, GPU and driver, refresh rate, and whether you see the BIOS intro or the game logo. Include the latest `logs/unity-player.log` and `logs/unity-game.log` from the active game data folder and mention whether you use Windows or Wine.

## More help

See the [reference guide](scripts/REFERENCE.md) for launcher settings, RecompLauncher, and instructions for building from source.

## Unity runtime

| Executable | Selection |
| --- | --- |
| ArmoredCoreLauncher | Setup and title selection |
| runtime/AC1 | Armored Core 1.0 or 1.1 |
| runtime/ArmoredCoreProjectPhantasma | Project Phantasma |
| runtime/ArmoredCoreMasterOfArena | Master of Arena discs 1 and 2 |

UnityPlayer.so on Linux and UnityPlayer.dll on Windows present frames from a separate native renderer process running
the same game binary. The renderer uses a hidden SDL window and exchanges
frames and input with Unity through shared memory. Play requires a Vulkan-capable
GPU and driver. Set `AC1_NATIVE=1` for the native window. Link VS stays native.
Windows uses the same four names with an .exe suffix. Allow space for Unity data
next to the generated executable. NTFS can share the files with hard links.

### Diagnosing stutter

Set `PSX_RUNTIME_PERF_DIAG=1` and `PSX_FPS_TELEMETRY=1` before starting the
launcher. The expanded FPS display shows the following measurements.

- **Game** measures guest vblanks. **Simulation** measures wall time spent
  running the guest between presents. **VK fence max** is the longest wait
  for a reusable Vulkan frame slot. **Compiler busy** counts frames that
  overlap an overlay build and shows the longest simulation time among them.
- **Audio** shows queued milliseconds. An underrun means the device ran
  out of audio. Dropped audio frames count stereo sample pairs discarded
  when the buffer filled. These counters accumulate over the audio session.
- **Unity** measures player updates. **No new frame** counts updates without
  fresh input from the renderer. **Overwritten** counts complete frames
  replaced before Unity took them. Some repeats are expected on high-refresh
  displays and some skips are expected with the 30 FPS cap.
- The graph shows the last 240 Unity frame intervals, capped at 48 ms.
  The white line marks 16.7 ms. Orange bars exceed 25 ms. **1% low** uses
  the average duration of the slowest 1% of that history.

The logs are in `logs/unity-game.log` and `logs/unity-player.log`. For an
offline AC1 comparison, set `PSX_IDLE_SKIP=0` to run the full mission timer
and movie queue polling loops. Unset it to restore the optimized path.
The optimization keeps guest time advancing and stops before the next
device event. Movie playback retains the normal disc and audio timing.

## Building the Windows packages on Linux

Install the matching Windows Mono player module and the MinGW x64 toolchain.
Use a clean unity/build-win folder and keep the Linux player in unity/build.
Review unity/windows-player.json before packaging. The build excludes the
standalone Unity executable and crash handler.

```sh
xvfb-run -a bash unity/scripts/build-windows-player.sh
python3 unity/index.py
bash scripts/build_windows.sh
```

## Building the Linux packages

Set UNITY_EDITOR to your Unity 6000.0.85f2 Editor binary. With glslc and the
AC1Recomp Linux build dependencies installed, run from the repository root
with a clean unity/build directory.

```sh
xvfb-run -a bash unity/scripts/build-player.sh
python3 unity/shader.py
python3 unity/index.py
# Review unity/player.json and unity/sources.json before packaging.
AC1RECOMP_DIST_DIR="$PWD/dist/candidate" scripts/build_linux_packages.sh both /tmp
```

Run `python3 scripts/check_unity_install.py PATH` on the extracted tarball
directory containing `ArmoredCoreLauncher`.

### Testing offline setup

To test a full game build, create the Ubuntu 22.04 runtime image once, then run the package checks from the repository root. Use your own US Armored Core 1.0 CUE and matching BIN or a CHD. Each run needs a new output directory outside the checkout.

```sh
docker build -t ac1-jammy-runtime -f scripts/jammy/Runtime.Dockerfile scripts/jammy
disc="/path/to/Armored Core.cue"
bash scripts/test_cleanroom_build.sh dist/candidate/*.AppImage "$disc" "$HOME/ac1-appimage-test"
bash scripts/test_cleanroom_build.sh dist/candidate/*.tar.gz "$disc" "$HOME/ac1-tar-test"
```

The script runs setup with networking disabled and no system compiler. It checks the generated executable and its library dependencies. Keep the output private because it contains game data. If you keep packages directly in `dist/`, adjust the paths above.

For 0.4.0, both Linux packages and the Windows ZIP built US Armored Core 1.0 offline. Separate boot tests reached the game menus on an RTX 3060 using Vulkan at 4×. The Windows test ran under Wine. Native Windows and the other four disc versions were outside this test.

For a prepared disposable profile, run
`bash scripts/test_unity_display.sh ENTRY PROFILE TITLE DISC RENDERER`.
ENTRY is the unpacked AppRun or tarball launcher. The test rig uses Xvfb
and xauth for a private desktop and blocks access to those tools inside
the game. Neither is required for play.

### Private Linux development build

Open a prepared game executable directly or choose **Game → Open this game's own launcher**.
Each individual launcher uses the same settings panels as the hub, with the game fixed.
**Save settings** updates shared launcher preferences and writes the selected game's
configuration. Use **Sync settings to games** in the hub to apply them to all three.
For disc verification and memory card management, choose **Game → Advanced disc and memory card tools**.
Use `--launcher` to force the menu and `--no-launcher` to start play directly.

Run `build/linux/ArmoredCoreLauncher` to select a game. All three generated
executables and their Unity runtime dependencies live beside the launcher.
To restage a prepared three-game profile, run
`scripts/stage_local_linux.sh /path/to/extracted-kit /path/to/prepared-data`.
The script needs rsync, Python 3 and GNU strip. The first local SDK stage downloads the pinned RetComM Linux archive if it is missing. Later stages can reuse the verified archive offline. Keep personal replacement files under
`mods/<game>/replacement/` and undub data under `mods/undub/`.
Staging leaves existing mod files in place. The private build contains disc
data and generated code. Only use the separate setup packages in
`dist/candidate/` for distribution.
