# Terrain decor

Open a level prefab, select a chunk under its Terrain object, and expand
**Terrain Chunk > Surface decor > Decor**. Each array element assigns a `Decor`
prefab and its own placement settings:

- **Surface:** generate this entry only on the matching chunk surface.
- **Distribution:** Even, Jittered, or Random. Jitter moves positions within
  evenly spaced cells; Random scatters freely while respecting minimum spacing.
- **Amount:** use Count for a maximum number, or Spacing for a distance measured
  along the upper spline in world metres.
- **Scale Range:** X is the minimum uniform multiplier, Y the maximum.
- **Seed:** produces the same positions, scales, and flips when regenerated.
- **Edge Padding / Minimum Spacing:** keep clear of chunk ends and neighbouring
  instances of this entry. Water and Maximum Slope can further reduce the count.
- **Follow Slope:** enable for rocks or ground cover; leave off for upright trees.
- **Surface Offset:** sinks or raises the prefab's ground anchor slightly.

Inspector edits regenerate the selected chunk. **Regenerate Surface Decor** also
refreshes it manually. Moving spline points updates active editor previews;
Terrain Workshop rebuilds retain each chunk's decor settings. Generated objects
are children of the chunk, so terrain streaming hides them with their ground.
Saved level prefabs already contain these objects; gameplay does not scatter
them every frame or whenever a chunk becomes visible.

Decor prefabs use the `Decor` component and an anchor at their base. They need
no physics components. The supplied CherryTree uses the original PNG, a trunk
base pivot, and a sorting order behind vehicles and terrain.
