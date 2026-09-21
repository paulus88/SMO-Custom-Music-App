# SMO-Custom-Music-App
A Windows app for creating custom music mods for Super Mario Odyssey.

Features:
- Replaces music in Super Mario Odyssey using custom MP3 or WAV files
- Supports all 82 tracks shown in the in-game Music List
- Includes support for 8-bit tracks
- Supports rhythm-sensitive and multi-layered tracks
- Preserves required original track duration, loops, regions, sample rates, and channel layouts
- Automatically shortens or repeats songs when fixed timing is required
- Single-track replacement mode
- Batch mode supporting up to 83 input files
- Ordered or randomized batch assignment
- Allows the same MP3 to be added multiple times
- Automatically combines shared prefetch changes in batch mods
- Creates mods for supported Nintendo Switch emulators
- Creates ready-to-install Atmosphère mods for Nintendo Switch
- German and English interface
- Searchable track list based on the in-game Music List
- Generates installation instructions and verification reports
- Creates a ZIP archive for every generated mod

<img width="1118" height="818" alt="Screenshot 2026-09-21 193150" src="https://github.com/user-attachments/assets/8b1ebe73-4032-4922-9bd3-1e8731cba591" />
<img width="982" height="711" alt="Screenshot 2026-09-21 193223" src="https://github.com/user-attachments/assets/0add3058-39f7-4e2e-87c1-fe7d09780e94" />

Requirements:
- A Windows PC
- A legally obtained copy of Super Mario Odyssey
- A complete RomFS dump from your own game
- The `SoundData` and `LocalizedData` folders from the RomFS
- At least one MP3 or WAV file you have permission to use
- A supported Nintendo Switch emulator, or an Atmosphère-enabled Nintendo Switch
- Enough free storage space for the generated mod files
- No external audio converter or FFmpeg installation is required
