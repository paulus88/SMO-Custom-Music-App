# Odyssey Music Builder 1.1

Odyssey Music Builder is an unofficial Windows tool for replacing music in a legally dumped copy of Super Mario Odyssey. It accepts MP3 and WAV files and creates ready-to-install LayeredFS mods for supported emulators or an Atmosphère-enabled Nintendo Switch.

## Important
It's in Beta, so there can be Bugs!
Compatibility with other mods has not been tested.

## Features

- All 83 tracks shown in the in-game Music List can be replaced.
- 142 of 144 detected internal targets are supported
- Single-track and batch creation with ordered or random assignment.
- Built-in MP3/WAV conversion; no external converter is required.
- German and English interface with a persistent language selector.
- Emulator output and Atmosphère Switch output.
- Shareable patch output for individual tracks and batches, plus an in-app patch installer.
- Original RomFS files are read only and are never modified.
- New in 1.1: loop editor with waveform and preview; set your own loop start and end, also in batch mode.
- New in 1.1: loudness is matched to the original track automatically, with a fine-adjustment slider (±24 dB).
- New in 1.1: listen to the original game track and to your song (as it will sound in the game) inside the app.
- New in 1.1: redesigned interface.

<img width="1118" height="818" alt="Screenshot 2026-10-09 165837" src="https://github.com/user-attachments/assets/9a806aad-b53b-4060-abfe-cf69e2a4cffe" />
<img width="980" height="708" alt="Screenshot 2026-10-09 165852" src="https://github.com/user-attachments/assets/a76d7b68-d9cb-4403-98f1-12be625ec91c" />

## Requirements

- Windows with .NET Framework 4.x.
- A complete RomFS dump from your own copy of Super Mario Odyssey.
- `SoundData` and `LocalizedData` must both be present in the dump.
- For console use: a Switch environment capable of loading legitimate LayeredFS mods through Atmosphère.

No game files, keys, firmware, copyrighted music, or Nintendo assets are included.

## Use

1. Keep `Odyssey-Music.exe`, its `.config` file, and the `lib` folder together.
2. Run `Odyssey-Music.exe`.
3. Select the complete RomFS folder or its `SoundData` folder.
4. Select a game track and choose or drop an MP3/WAV file.
5. Choose `Emulator`, `Nintendo Switch`, or `Shareable patch` as the output.
6. Select **Create mod**. Generated files are written to `My Mods` beside the application.

Batch mode accepts up to 83 input files. Hidden targets are filled automatically from the selected files.

## Custom loops and loudness

Click **Loop …** to open the loop editor. Drag the start and end markers, use the mouse wheel to zoom, and press **Hear the seam** to hear the jump from the loop end back to the loop start. The loop start is moved to the next stream block boundary; the skipped samples are appended after the loop end, so the result sounds the same. Layered tracks keep their original length and loop. Rhythm tracks accept a custom loop, but the game's beat-synced effects may then drift.

**Match the original's loudness** (on by default) measures both tracks (ITU-R BS.1770) and adjusts your song to the loudness of the game track it replaces. The slider adds a fine adjustment. A soft limiter prevents clipping.

## Shareable patches

Choose **Shareable patch** and create the mod. Only `SHARE-THIS-PATCH.zip` in the resulting folder is intended for sharing. It contains changed byte ranges, file paths, and hashes, not ready-to-install game files. The recipient opens Odyssey Music Builder, chooses their own unmodified RomFS dump, clicks **Apply patch**, selects the ZIP and the desired emulator or Switch target. The original game files must match the patch's SHA-256 hashes. The resulting playable mod contains game data and must not be redistributed.

Patch mode reduces the amount of original game data copied into the distributable package. It does **not** guarantee that every changed byte is free of Nintendo-owned material, or that sharing the patch is legally safe. Use only music you have the right to share. Do not distribute the generated full mod, your RomFS dump, or copyrighted songs without permission.

## Installation

### Emulator

Open the game's mod directory in your emulator and copy the generated `Odyssey-Music` folder into it. Disable other music mods that replace the same files or shared prefetch archives.

### Nintendo Switch

Copy the generated `atmosphere` folder to the root of the SD card and merge folders. The resulting path is:

```text
atmosphere/contents/0100000000010000/romfs/SoundData
```

Fully power off the console before changing SD card files. Back up an existing title folder before merging, and disable conflicting music mods.

## Building from source

Run `BUILD.ps1` on Windows. It uses the .NET Framework C# compiler included with Windows. The required third-party DLLs and their complete license texts are stored in `lib`. A component overview is available in [`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md).

## Known limitations

Two hidden targets are not currently replaceable:

- Snow Kingdom town jingle
- New Donk City scenario 2 layered stream

## Legal notice

This is an unofficial fan-made tool and is not affiliated with or endorsed by Nintendo. Super Mario Odyssey and related names are trademarks of their respective owners. Use only game data and music you have the legal right to use and distribute.

Generated mods can still contain unmodified game data, including parts of the original audio streams and archives. Creating a mod from your own game dump does not automatically give you permission to publish or share that mod. Check the rights to all game data and music it contains before distributing it. Do not include your RomFS dump in a release.
