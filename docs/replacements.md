# Texture, movie and music replacements

[AC1Recomp](../README.md) · [Video and audio](video.md) · [Japanese voices](undub.md)

Choose the game in the main launcher. In **Mods**, select a mod’s name to edit its options and tick its box to enable it. Use the folder shown in the launcher. The paths below start in `mods/<game>/` in the active data folder. Put your files under `replacement/`.

| Disc | Folder under `mods/` | Opening movie under `replacement/` |
| --- | --- | --- |
| Armored Core 1.0 | `armored-core-1.0` | `fmv/157932.mp4` |
| Armored Core 1.1 | `armored-core-1.1` | `fmv/157932.mp4` |
| Project Phantasma | `project-phantasma` | `fmv/129039.mp4` |
| Master of Arena | `master-of-arena` for both discs | `fmv/209541.mp4` for Disc 1 |

## HD textures

Open **Mods → HD Texture Packs**. Select your pack directory or put the replacement images in `replacement/textures/`. Use Vulkan or OpenGL. To create a pack, enable texture dumping, visit the relevant screens, then turn dumping off. Keep each filename from `dump/textures/` and preserve transparency when resizing.

## Movies

1. Make `ffmpeg` available on your system. Choose Vulkan or OpenGL, turn off **System → Skip FMVs** and enable **Mods → Custom FMVs → Load replacement FMVs**.
2. Start the original movie and check `replacement/fmv/movies.log` for the expected filename. Place your MP4 or WebM beside the log and relaunch.
3. Match the original duration. The game keeps its own sound, timing and skip controls. MP4 takes priority over WebM. Live AC1 Undub checks `158787.mp4` before `157932.mp4` for the intro.

To extract your own movies, select the BIN or CUE under **Game**, then use **Custom FMVs → Dump FMVs → Open dumps**. The output goes to `dump/fmv/`. Choose **Original STR instead of MP4** to keep original sectors.

## Music

Enable **Custom Soundtrack**, choose an **Original track** and select a replacement. MP3, FLAC, Ogg Vorbis and WAV are supported. See `replacement/music/TRACKS.txt` for slot names.

For **Automatic**, put a file such as `BGM00_00.mp3` in `replacement/music/`. To rotate multiple songs for that slot, put them in `replacement/music/BGM00_00/`. The Nest and garage use `BGM02_00` in AC1 and Project Phantasma, or `BGM04_00` in Master of Arena. Their original music plays in game.

Use **Live reload** to pick up changed files. Keep a state’s `.pst.music` companion and the same music library to resume replacement playback.
