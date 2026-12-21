# Sound credits

## crash-cymbal.bytes

- **Source:** Versilian Studios Chamber Orchestra 2, Community Edition (VSCO 2 CE), file
  `Percussion/cymbal-crash1_ff_rr1.wav`, from https://github.com/sgossner/VSCO-2-CE
- **Licence:** CC0 1.0 Universal (public domain dedication), as stated in that repository's LICENSE file.
  No attribution is required; this note is kept as a record of where the sound came from.
- **Changes:** mixed down to mono, trimmed to the first 2.5 seconds with a 1 second fade-out, and normalised.
  It is an ordinary 16-bit PCM WAV file, named `.bytes` so Unity loads it as raw data (a TextAsset) and so it
  stays in plain git rather than Git LFS.

The game loads it with `Resources.Load<TextAsset>` and reads the WAV itself (GuitarSynth) and plays it for every crash cymbal. If the file is
missing, the game falls back to its synthesised crash.
