# Transformation metal effects

Runtime clips: `Assets/AudioFX/piece_departure.wav` and `piece_arrival.wav`.
Rebuild: `python ArtSource/prepare_transition_sounds.py` (NumPy + SciPy).
The existing Unity GUIDs and Inspector volume settings are preserved.

These replace the earlier procedural tonal effects with layered heavy metal
impacts, constant downward pitch shifts, low-frequency body, short dragging
contacts, mild saturation, and close room reflections. No pitch sweeps or
musical oscillators are used. Departure lasts 0.48 seconds; arrival lasts
0.40 seconds. Tails are damped for overlapping fragment events.

## Source recordings

Creator: Kenney (Kenney Vleugels).
Pack: [Impact Sounds](https://kenney.nl/assets/impact-sounds).
License: [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/).

The WAVs in `Sources/` are decoded, mono 44.1 kHz copies of these OGG files:

| Source | Original OGG SHA-256 |
| --- | --- |
| impactMetal_heavy_000 | e07045693e4a2b3d165c424e3dab4c781d9ff8880a386880ac89a51315d7f831 |
| impactMetal_heavy_001 | 83554049f81f4db9209379e103c30bfa63f65c42189a03f300b045c2c82e23ae |
| impactMetal_heavy_002 | b914c8f1eb7c0f34bb165d7c77f4be0351f6be0660c13c53e65424e262e2c093 |
| impactMetal_medium_002 | 7e89ce2ca0dbda95ea2b78d4b50791cab35c10d20e9f5ccd45dd0b00e99ff548 |
| impactMetal_medium_003 | 2a185e2e57211d02c1bdd33b872d6b6a2fe83e6c14f4e56f426a95e717acf08e |

Retrieved from the [public mirror](https://github.com/euuuuuuan/voidclad-public/tree/main/assets/sfx/kenney).
Its [credits](https://github.com/euuuuuuan/voidclad-public/blob/main/CREDITS.md)
identify these as Kenney's CC0 files and supply matching hashes.
No film audio is used.

The build also writes `Library/CodexChecks/MetalTransformationPreview.wav`,
a twelve-piece sequence at the default game volumes with accelerating
departures and overlapping arrivals. It is not a runtime asset.
