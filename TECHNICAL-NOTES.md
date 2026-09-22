# Technical Notes

## Catalog and routing

The application reads the visible Music List names and order directly from the selected RomFS localization resources. German uses `LocalizedData/EUde`; English uses `LocalizedData/USen`. Audio routing is resolved from `SoundData/BgmData.bfsar`.

The visible list contains 82 original entries plus the additional title-screen target. All 83 visible targets are supported. The scanner also discovers 61 hidden randomizer candidates; 59 of those are supported, for 142 supported targets in total.

## Audio conversion

MP3 and WAV inputs are decoded internally. The generated stream preserves the target sample rate, codec requirements, channel layout, and relevant loop or region metadata. Rhythm-sensitive and layered streams retain their required original timing.

## Prefetch handling

When several tracks share one stream or prefetch archive, batch changes are combined per stream first. The final stream is then used to generate one coherent prefetch update. This prevents overlapping metadata changes inside `BgmResourceStdPrefetch.aras` or the embedded BFSAR prefetch.

## Output layouts

Emulator output:

```text
Odyssey-Music/romfs/SoundData
```

Atmosphère output:

```text
atmosphere/contents/0100000000010000/romfs/SoundData
```

The audio payload is identical; only the installation wrapper differs.
