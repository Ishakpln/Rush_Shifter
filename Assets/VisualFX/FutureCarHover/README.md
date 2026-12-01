# Future Car hover beams

The FutureCar prefab's **Future Car Hover Visuals** component plays the supplied
GIF beneath each folding tire in flying mode. Reverse Playback is enabled, so
the 36 frames run from last to first at the original 25 FPS.

The component exposes Frames, Frames Per Second, Reverse Playback, Beam Width,
Wheel Gap, Tint, and an offset for each wheel. Each beam follows its wheel's
artwork after suspension and folding updates, with its top anchored under the
tire and its orientation aligned to the chassis. Opacity follows the folding
progress; ground mode hides the beams. The renderers have no colliders.

Emission controls the HDR additive brightness. Glow Profile contains the bloom
settings; the effect enables HDR/post-processing while visible and releases its
shared camera scope when hidden. Other active lightning effects keep their scope.

Sprites share one crop and a top-centre pivot to keep the attachment steady.
The untouched source GIF and extraction report are in ArtSource/FutureCar/HoverBeam.
To regenerate the frames from the project root:

```powershell
python ArtSource/prepare_future_car_hover.py --source ArtSource/FutureCar/HoverBeam/ufo_transparent.gif --original ArtSource/FutureCar/HoverBeam/ufo_transparent.gif --frames Assets/VisualFX/FutureCarHover/Frames
```
