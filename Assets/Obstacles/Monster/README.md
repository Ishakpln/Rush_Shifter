# Mosasaur monster

`Monster.prefab` is an invincible ambush obstacle. Its `MonsterObstacle` component holds the animation frames, mouth collider and both sound clips as Inspector references. Damage and collision impacts cannot kill it; it has no health bar.

The monster waits until the player approaches, roars as it emerges, then follows the active vehicle horizontally within **Tracking Range** at **Tracking Speed**. It stops following during the snap animation. A bite causes the existing Game Over popup only when the vehicle's main body centre is inside **Open jaws - catch zone** at **Closed Mouth Frame**. Earlier overlap or a wheel in the mouth is insufficient. A missed bite submerges and retries. Vehicle transformations use the currently simulated vehicle.

The sheet uses 25 fixed 432 × 535 cells, a common bottom-centre pivot, 32 pixels per unit and the GIF's 110 ms frame timing. Frames 0–5 rise, 6–11 hold the open mouth, 12–17 snap (closure at frame 14), and 18–24 submerge. Change the frame indices and **Frames Per Second** together if replacing the artwork. Edit the Polygon Collider 2D on the mouth child to adjust the space between the jaws.

The assigned `Roar` plays on emergence; `MouthClosing` plays once at each closure, including a miss. Pause freezes the monster and its voice. The lethal snap sound finishes while the Game Over menu is open.

Terrain Workshop uses its own test vehicle instead of the normal level manager. The monster also runs there, pausing its behavior and voice while editing fields. A lethal bite pauses the test and shows Game Over in the workshop panel. Press **R**, **Retry test**, or **Test From Selected Chunk** to respawn the vehicle and rearm the monster; terrain edits remain intact.

In `LevelCopy`, **Monster finale** sits beyond the authored final large ramp. Four additional terrain chunks connect the approach, support the ramp, form a 22-metre water gap and provide a landing. The monster emerges at the gap's waterline. The finish trigger is on the landing beyond the encounter. The existing ramp retains its authored position and scale.

Use **Tools → Obstacles → Rebuild Monster Prefab** to rebuild from the Inspector references in **Project Build Assets**. **Add Monster Finale to Selected Level** adds the section to a selected Level prefab once; repeating it preserves an existing finale.
