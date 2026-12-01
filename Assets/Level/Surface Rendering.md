# Road surface artwork

Terrain SpriteShape profiles use angle ranges from -89.99 to 89.99 degrees so
only upward-facing road edges receive surface sprites. The eight corner slots
each contain a null sprite reference, and sprite borders are disabled. The
closed spline and its fill texture remain intact, including at profile seams.

New chunks and **Repair Surface Rendering** in Terrain Workshop use the same
rules and align road sprites to their top edge. The collider geometry is kept
separate from the artwork. Existing saved terrain profiles have been updated.
