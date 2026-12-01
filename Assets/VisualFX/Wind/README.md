# Airborne wind

`Airborne Wind.asset` holds the animation frames, separate low/mid/high audio
loops, volume limit, opacity, visual width, forward offset and response time.
It is assigned in **Tools > Project > Edit Runtime Asset References > Airborne
Wind**. All runtime references are Inspector assignments and survive renames.

The active vehicle's existing ground/water support query enables the effect.
Grounded or submerged vehicles fade to silence; garage previews do not play it.
The visual draws over the vehicle and follows its centre of mass with a fixed
horizontal offset. Wind lines always flow from right to left, including while
reversing, falling, or rotating; vehicle velocity never turns or flips them.
Only the visual is hidden while the Future Car thrusts in flying mode or the
SuperJet's afterburner input is held. The helicopter hides it only while pitching
down (S by default, respecting rebound controls). These rules do not mute wind
audio or change the airborne drag penalty. Other vehicles keep the normal visual.
It pauses with gameplay and resets during vehicle changes and transformations.

Speeds are in metres per second. Defaults start at 2 m/s, blend low to mid
by 15 m/s, and mid to high by 35 m/s. Overall strength reaches its limit at
50 m/s. Maximum Volume caps the combined three-source gain. Response Time
smooths changes in speed and the transition between ground and air.

The supplied GIF is extracted at its original 1243 x 571 canvas size into
32 transparent frames, played at 20 FPS. The original recordings are preserved;
`AudioFX/Wind/Loops` contains separate PCM loops with crossfaded joins.
To regenerate the prepared sources from the project root:

```powershell
python ArtSource/prepare_wind_effects.py --gif Assets/VisualFX/Wind.gif --low Assets/AudioFX/Wind/low.wav --mid Assets/AudioFX/Wind/mid.wav --high Assets/AudioFX/Wind/high.wav --frames Assets/VisualFX/Wind/Frames --loops Assets/AudioFX/Wind/Loops
```
