# Garage water pool

`GarageVehiclePreview` opens `WaterPool.prefab` automatically when the selected prefab inherits `Boat` or is a `Submarine`. It works in both the garage and the configuration preview. Selecting a land vehicle closes the pool and restores the original concrete floor and shadow.

The pool surrounds a real `DynamicWater` trigger. Vehicles drop into it, splash, float and bob under buoyancy and water drag. Boats retain their hull's distributed buoyancy. The submarine uses centered lift in this preview because its gameplay depth/pitch controller is disabled. Vehicle prefab scales and the shared preview camera zoom remain unchanged.

The opening spans the entire preview for every water vehicle, including boats and speedboats. Both side rims stay beyond the screen edges. Its width follows the preview camera when the window is resized, while still accommodating wider vehicle prefabs.

The live preview is clipped below the bottom of the opaque front rim. A vehicle that dips deeper stays hidden behind the foreground floor, including during its initial splash. The cutoff follows the pool's visible depth and camera framing; physics and generated thumbnails remain independent of this visual mask.

Select **WaterPool.prefab → Garage Water Pool** to tune:

- **Vehicle Padding / Minimum Width:** minimum clearance around the vehicle. The full preview width also sets a lower limit, keeping the pool edge to edge.
- **Minimum Depth:** the physics depth below the surface, also expanded for tall vehicles.
- **Surface Height:** waterline relative to the normal garage floor.
- **Visible Depth:** the displayed recess down to the front rim. The physics volume continues below it.

On the **Pool water → Dynamic Water** component, tune buoyancy, drag, waves, colors and splash particles. **Depth Tint Distance** and **Depth Opacity** make deeper water darker and less transparent, following the waves without stretching the gradient to fit the opening. The rim is generated from a small mesh and shares the existing water material; no garage background image is replaced.

The water and vehicle live in the same isolated physics scene. The garage steps both using unscaled time, so gameplay remains paused. Preview water is excluded from gameplay water queries. A random clip from **Splash Sounds** plays when a vehicle enters through the surface, with impact speed controlling its volume. **Max Splash Volume** caps the combined splashes, and **Full Splash Volume Speed** sets the impact speed that reaches this cap. These sounds play while gameplay is paused, independently of the gameplay camera position, and stop when the pool closes. Surface sweep and submerged loops remain disabled in the preview. The existing horizontal vehicle lock and wheel locks remain in effect.
