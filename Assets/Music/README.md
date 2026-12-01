# Background music

The three songs are assigned under **Background Music > Music Tracks** on the
menu controller in SampleScene and the music controller in TerrainWorkshop.
The player shuffles all three, plays each once per cycle, and avoids repeating
the last song when a new cycle begins. The next song starts automatically when
the current one finishes, including while game time or the audio listener is paused.

- `1/music1_mono.wav`: original song. The existing `music1_room.wav` is an older
  processed version of the same song and is not a separate playlist entry.
- `2/monume-game-video-636276.mp3`: new song, copied unchanged.
- `3/monume-theme-game-music-636271.mp3`: new song, copied unchanged.

On desktop, all tracks stream from disk. Music Volume, Garage Reverb Amount, Garage Reverb
Decay Time and Switch Duration apply to every song. In the main menu flow,
all screens outside gameplay use the same music-only garage reverb, including
pause and results. Gameplay smoothly bypasses that filter. Changing screens
keeps the current song and playback position.

WebGL uses a Compressed In Memory import override because browser audio does not
support FMOD streaming. Music still shuffles and plays across all screens. The
garage reverb filter is bypassed on WebGL, where Unity DSP filters are unavailable.
Browser autoplay rules require a click or key press before sound can start.
