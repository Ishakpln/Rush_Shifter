# Blue sedan enemy

Prefab: `Assets/Vehicle/EnemyCar/2/EnemySedan.prefab`.

The first numbered enemy prefab was used as the physics template. Motor speed,
torque, driven wheel, suspension and tire coefficients are preserved. Body and
wheel positions/colliders fit the sedan artwork. Visible length is approximately
80% of enemy 1. Every Rigidbody2D mass is multiplied by 0.75: chassis 60, wheels
6 each, root 0.75 (total 72.75 versus 97).

Artwork was prepared with the built-in imagegen tool from the user's blue sedan
reference. Both PNGs preserve their generated transparency without raster edits.

Body prompt: preserve the blue sedan design, flat orthographic side view, front
facing right, remove both wheels and tires, leave transparent wheel well openings
and background, retain glass and continuous door sill, no ground/shadow/logos.

Wheel prompt: one centered perfectly circular orthographic sedan wheel, dark
road tire, silver twenty-spoke radial rim, dark gaps and subdued brake disc,
plain silver hub and five lug nuts, transparent square background, no text,
perspective or external shadow.

The sprite import sizes provide the final relative scale; the prefab has no
runtime visual resizing script. Its root X scale is negative so the whole
assembly (artwork, wheels and colliders) faces left toward the approaching player.
EnemyCar's wheel motors drive left. Assign the whole prefab to an EnemySpawner's
Enemy Prefab field to use it.

Validation: 30 checks passed in the isolated Unity 6000.3.2f1 project for both
enemy prefabs, including idle settling, leftward travel, wheel attachment,
grass contact and proximity spawning with the correct facing. Log:
`Library/CodexChecks/EnemyDirection.log`.
