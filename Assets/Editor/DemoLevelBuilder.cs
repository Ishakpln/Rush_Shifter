using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.U2D;

// An authored route recipe built with the same chunk generator and save path as
// Terrain Workshop. The resulting prefab needs no demo-only gameplay script.
public static class DemoLevelBuilder
{
    public static string Output => ProjectBuildAssets.Path("Terrain/Demo level");
    static Sprite block;
    static Material props;
    static TerrainData terrain;
    static Transform signs, water, obstacles, scenery;
    static int section;

    static T Load<T>(string id) where T : UnityEngine.Object => ProjectBuildAssets.Get<T>(id);

    [MenuItem("Tools/Terrain/Build 4200m Demo LevelBackUp")]
    static void MenuBuild()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode before building the demo.");
        if (File.Exists(Output) && !EditorUtility.DisplayDialog("Rebuild demo terrain?",
            "Replace LevelBackUp.prefab with the original 4200 metre demo recipe?", "Rebuild", "Cancel")) return;
        var result = Build();
        Selection.activeObject = result;
        EditorGUIUtility.PingObject(result);
    }

    public static GameObject Build()
    {
        PrepareArt();
        var root = new GameObject("LevelBackUp");
        try
        {
            section = 0;
            var level = root.AddComponent<Level>();
            terrain = Child(root.transform, "Terrain").gameObject.AddComponent<TerrainData>();
            var start = Child(terrain.transform, "Start");
            var finish = Child(terrain.transform, "Finish").gameObject.AddComponent<BoxCollider2D>();
            finish.isTrigger = true; finish.size = new Vector2(3f, 90f); finish.offset = Vector2.up * 45f;
            terrain.SetMarkers(start, finish);
            var settings = new SerializedObject(terrain);
            settings.FindProperty("colliderPointSpacing").floatValue = .15f;
            settings.ApplyModifiedPropertiesWithoutUndo();
            signs = Child(root.transform, "Route signs");
            water = Child(root.transform, "Water");
            obstacles = Child(root.transform, "Obstacles");
            scenery = Child(root.transform, "Scenery");

            // Each group starts and ends with a short level transfer zone.
            Road("01 Meadow warm-up", 260, TerrainData.TerrainType.Grass, 1.3f, 75, .12f, 10);
            Road("02 Sunset boulevard", 390, TerrainData.TerrainType.Asphalt, 1.8f, 100, .04f, 18);
            Road("03 Aero waveway", 350, TerrainData.TerrainType.Asphalt, 8, 18, .3f, 5);
            Road("04 Axle breaker", 360, TerrainData.TerrainType.Grass, 10, 13, 2.8f, 3.5f);
            Road("05 Scrapyard", 350, TerrainData.TerrainType.Grass, 3, 55, .15f, 10);
            Road("06 Frozen ascent", 170, TerrainData.TerrainType.Snow, 5, 25, .7f, 5, 26);
            Road("06 Ice descent", 130, TerrainData.TerrainType.Snow, 7, 18, .6f, 4, -26);
            Road("07 Marina approach", 70, TerrainData.TerrainType.Grass, 1, 40, 0, 8);
            Road("07 Marina entry", 60, TerrainData.TerrainType.Grass, 0, 40, 0, 8, -14);
            Road("07 Marina floor", 140, TerrainData.TerrainType.Grass, 1, 35, .15f, 8);
            Road("07 Marina slipway", 60, TerrainData.TerrainType.Grass, 0, 40, 0, 8, 14);
            Road("08 Quay transfer", 50, TerrainData.TerrainType.Asphalt, 0, 40, 0, 8);
            Road("08 Sprint canal entry", 40, TerrainData.TerrainType.Grass, 0, 40, 0, 8, -14);
            Road("08 Sprint canal", 200, TerrainData.TerrainType.Grass, 0, 40, 0, 8);
            Road("08 Spillway approach", 50, TerrainData.TerrainType.Asphalt, 0, 40, 0, 8, 12);
            Road("08 Launch lip", 12, TerrainData.TerrainType.Asphalt, 0, 10, 0, 8, 4, 0);
            Road("08 Spillway gap down", 3, TerrainData.TerrainType.Grass, 0, 2, 0, 1, -32, 0);
            Road("08 Spillway gap up", 3, TerrainData.TerrainType.Grass, 0, 2, 0, 1, 16, 0);
            Road("08 Landing pool", 102, TerrainData.TerrainType.Grass, 0, 40, 0, 8);
            Road("08 Exit beach", 60, TerrainData.TerrainType.Grass, 0, 40, 0, 8, 14);
            Road("09 Deep sea entry", 60, TerrainData.TerrainType.Grass, 0, 40, 0, 8, -60);
            Road("09 Abyss floor", 120, TerrainData.TerrainType.Grass, 3, 35, .2f, 10);
            Road("09 Seamount ascent", 70, TerrainData.TerrainType.Grass, 0, 40, 0, 8, 16);
            Road("09 Seamount descent", 70, TerrainData.TerrainType.Grass, 0, 40, 0, 8, -16);
            Road("09 Deep exit floor", 60, TerrainData.TerrainType.Grass, 2, 40, .2f, 8);
            Road("09 Surface slipway", 80, TerrainData.TerrainType.Grass, 0, 40, 0, 8, 60);
            Road("10 Flight transfer", 60, TerrainData.TerrainType.Asphalt, 0, 40, 0, 8);
            Road("10 Canyon takeoff", 70, TerrainData.TerrainType.Asphalt, 4, 22, .2f, 8, 32);
            Road("10 Canyon drop", 40, TerrainData.TerrainType.Grass, 0, 30, 0, 8, -82);
            Road("10 Storm canyon", 120, TerrainData.TerrainType.Grass, 8, 17, 1, 4);
            Road("10 Canyon wall", 60, TerrainData.TerrainType.Grass, 0, 20, 0, 8, 92);
            Road("11 Frozen ridge", 90, TerrainData.TerrainType.Snow, 9, 18, 1, 4, 15);
            Road("11 Jagged crown", 110, TerrainData.TerrainType.Grass, 13, 9, 2, 2.8f, 8);
            Road("11 Summit scrapyard", 100, TerrainData.TerrainType.Asphalt, 3, 20, .3f, 6, -10);
            Road("11 Final aero waves", 120, TerrainData.TerrainType.Asphalt, 10, 14, .4f, 4, 10);
            Road("12 Finish approach", 110, TerrainData.TerrainType.Grass, 3, 38, .2f, 8, -5, 15);

            Pool("Marina - boat handling", 2080, 2340, 0, -45);
            Pool("Sprint canal - speedboat", 2390, 2692, 0, -45);
            Pool("Spillway landing pool", 2698, 2860, 0, -45);
            Pool("Deep sea - submarine", 2860, 3320, 0, -105);
            Rect(scenery, "Deep sea backdrop", new Vector2(3090, -52), new Vector2(460, 104),
                new Color(.035f, .13f, .19f), "Background", 110);
            Cliff("First submerged gate", 2990, 3020, -25);
            Cliff("Second submerged gate", 3155, 3185, -35);
            foreach (float x in new[] { 2940f, 2970, 3028, 3070, 3110, 3140, 3195, 3220 })
            {
                float y = x < 3050 ? -38f : x < 3130 ? -34f : -45f;
                Rect(scenery, "Dive guide beacon", new Vector2(x, y), new Vector2(.3f, 1.3f), new Color(.35f, .95f, .8f), "Default", 10);
            }

            Board(12, "MEADOW RUN", "EASY START", false);
            Board(245, "SUNSET BOULEVARD", "HYPERCAR / SUPERCAR", false);
            Board(630, "AERO WAVEWAY", "TRACK CAR", true);
            Board(980, "AXLE BREAKER", "MONSTER TRUCK", true);
            Board(1340, "SCRAPYARD", "BOUNCER / PUNCHER", true);
            Board(1690, "FROZEN PASS", "WATCH YOUR GRIP", true);
            Board(2045, "MARINA", "BOAT - W / S", false);
            Board(2355, "SPILLWAY RUN", "SPEEDBOAT - KEEP SPEED", true);
            Board(2650, "LAUNCH LIP", "COMMIT TO THE JUMP", true);
            Board(2835, "DEEP GATES", "SUBMARINE - DIVE 40 m", true);
            Board(3328, "STORM CANYON", "HELI / FUTURE CAR", true);
            Board(3665, "SUMMIT GAUNTLET", "ICE - ROCKS - SCRAP", true);
            Board(4080, "THE LAST STRETCH", "FINISH AHEAD", false);
            foreach (var item in new[] { new Vector2(1445, 3), new Vector2(1530, 5), new Vector2(1640, 6), new Vector2(3910, 6) })
                Crates(item.x, (int)item.y);
            SpawnPoint(1400, false); SpawnPoint(1570, true); SpawnPoint(1670, false); SpawnPoint(3945, false);
            var background = Backgrounds(root.transform);
            var info = new SerializedObject(level);
            info.FindProperty("terrainData").objectReferenceValue = terrain;
            info.FindProperty("backgrounds").objectReferenceValue = background;
            info.FindProperty("oneStarTime").floatValue = 900;
            info.FindProperty("twoStarTime").floatValue = 600;
            info.FindProperty("threeStarTime").floatValue = 420;
            info.FindProperty("slots").intValue = Level.MaxVehicleSlots;
            info.FindProperty("finishLineSprite").objectReferenceValue = Load<Sprite>("Terrain/Finish line");
            info.ApplyModifiedPropertiesWithoutUndo();
            terrain.SelectChunk(0);
            terrain.SetChunkPreviewEnabled(terrain.Chunks[0], true);
            terrain.SetChunkPreviewEnabled(terrain.Chunks[1], true);
            if (Mathf.Abs(terrain.Chunks.Last().MaxX - 4200) > .01f) throw new Exception("Demo length is not 4200m.");
            var saved = TerrainWorkshopBridge.Save(level, Output);
            ProjectBuildAssets.Track("Terrain/Demo level", saved); AssetDatabase.SaveAssets();
            Debug.Log("DEMO BUILT: " + Output + "; " + terrain.Chunks.Count + " editable chunks, 4200m.");
            return saved;
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    static Transform Child(Transform parent, string name)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false); return go.transform;
    }

    static void Road(string name, float length, TerrainData.TerrainType surface, float hills, float hillWidth,
        float bumps, float bumpWidth, float rise = 0, float flats = 3)
    {
        terrain.ChunkProfile = RoadProfile(surface);
        var s = terrain.BuilderSettings;
        s.startPoint = Vector2.zero; s.length = length; s.pointSpacing = length < 15 ? .5f : 2.5f;
        s.surface = surface; s.hillHeight = hills; s.hillWidth = hillWidth; s.bumpHeight = bumps; s.bumpWidth = bumpWidth;
        s.elevationChange = rise; s.flatEndLength = Mathf.Min(flats, length * .2f); s.groundDepth = 110;
        s.seed = 8603 + section++ * 137; s.moveLevelMarkers = true; s.startClearance = 2;
        int first = terrain.Chunks.Count;
        TerrainChunkBuilder.AddChunk(terrain);
        for (int i = first; i < terrain.Chunks.Count; i++)
            terrain.Chunks[i].name = name + " [" + terrain.Chunks[i].MinX.ToString("0") + "-" + terrain.Chunks[i].MaxX.ToString("0") + "m]";
    }

    static void Pool(string name, float left, float right, float surface, float bottom)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>("Terrain/Water prefab"));
        go.name = name; go.transform.SetParent(water, false); go.transform.localPosition = new Vector3((left + right) * .5f, (surface + bottom) * .5f);
        go.GetComponent<BoxCollider2D>().size = new Vector2(right - left, surface - bottom);
        var data = new SerializedObject(go.GetComponent<DynamicWater>());
        data.FindProperty("pointSpacing").floatValue = 1;
        data.FindProperty("idleWaveHeight").floatValue = .05f;
        data.FindProperty("idleWavelength").floatValue = 9;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    static float Height(float x)
    {
        var chunk = terrain.Chunks.First(c => x >= c.MinX - .01f && x <= c.MaxX + .01f);
        var edge = chunk.RoadCollider; var points = edge.points;
        for (int i = 1; i < points.Length; i++)
        {
            Vector2 a = edge.transform.TransformPoint(points[i - 1] + edge.offset), b = edge.transform.TransformPoint(points[i] + edge.offset);
            if (x >= a.x && x <= b.x) return Mathf.Lerp(a.y, b.y, Mathf.InverseLerp(a.x, b.x, x));
        }
        return chunk.RoadStart.y;
    }

    static SpriteRenderer Rect(Transform parent, string name, Vector2 position, Vector2 size, Color color, string layer = "Default", int order = 0)
    {
        var go = Child(parent, name); go.localPosition = position; go.localScale = new Vector3(size.x, size.y, 1);
        var sr = go.gameObject.AddComponent<SpriteRenderer>(); sr.sprite = block; sr.sharedMaterial = props; sr.color = color;
        sr.sortingLayerName = layer; sr.sortingOrder = order; return sr;
    }

    static void Board(float x, string title, string subtitle, bool warning)
    {
        float y = Height(x);
        var parent = Child(signs, title); parent.localPosition = new Vector2(x, y);
        Rect(parent, "Post", new Vector2(0, 1.8f), new Vector2(.16f, 3.6f), new Color(.26f, .18f, .13f), "Default", 3);
        Rect(parent, "Border", new Vector2(0, 3.5f), new Vector2(8.4f, 2.05f), new Color(.12f, .14f, .17f), "Default", 4);
        Rect(parent, "Face", new Vector2(0, 3.5f), new Vector2(8.1f, 1.8f), warning ? new Color(.95f, .71f, .22f) : new Color(.91f, .88f, .73f), "Default", 5);
        var label = Child(parent, "Route label"); label.localPosition = new Vector3(0, 3.5f, -.02f);
        var text = label.gameObject.AddComponent<TextMesh>(); text.text = title + "\n" + subtitle;
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); text.fontSize = 64;
        text.characterSize = .22f; text.anchor = TextAnchor.MiddleCenter; text.alignment = TextAlignment.Center; text.color = new Color(.08f, .1f, .13f);
        var renderer = label.GetComponent<MeshRenderer>(); renderer.sharedMaterial = text.font.material; renderer.sortingOrder = 6;
        Vector3 textSize = renderer.bounds.size;
        label.localScale = Vector3.one * Mathf.Min(1f, 7.4f / Mathf.Max(.01f, textSize.x), 1.35f / Mathf.Max(.01f, textSize.y));
    }

    static void Crates(float x, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float offset = i < 3 ? i * 1.7f : (i - 3) * 1.7f + .7f;
            float px = x + offset, size = 1.5f;
            var go = Child(obstacles, "Scrap crate"); go.localPosition = new Vector2(px, Height(px) + .9f + (i >= 3 ? 1.6f : 0));
            go.gameObject.layer = LayerMask.NameToLayer("Obstacle");
            Rect(go, "Crate body", Vector2.zero, Vector2.one * size, new Color(.45f, .3f, .18f));
            var collider = go.gameObject.AddComponent<BoxCollider2D>(); collider.size = Vector2.one * size;
            var body = go.gameObject.AddComponent<Rigidbody2D>(); body.mass = 12; body.collisionDetectionMode = CollisionDetectionMode2D.Continuous; body.interpolation = RigidbodyInterpolation2D.Interpolate;
            var health = go.gameObject.AddComponent<Obstacle>();
            var data = new SerializedObject(health); data.FindProperty("health").floatValue = 45; data.FindProperty("minimumImpactImpulse").floatValue = 15;
            data.FindProperty("healthBarSize").vector2Value = new Vector2(1.4f, .12f); data.ApplyModifiedPropertiesWithoutUndo();
            for (int j = -1; j <= 1; j += 2)
            {
                Rect(go, "Steel band", new Vector2(j * .48f, 0), new Vector2(.12f, size), new Color(.22f, .25f, .27f), "Default", 1);
                Rect(go, "Edge", new Vector2(0, j * .68f), new Vector2(size, .1f), new Color(.23f, .17f, .12f), "Default", 1);
            }
        }
    }

    static void SpawnPoint(float x, bool sedan)
    {
        var host = Child(obstacles, "Oncoming car trigger " + x); host.localPosition = new Vector2(x, Height(x) + 1.8f);
        var data = new SerializedObject(host.gameObject.AddComponent<EnemySpawner>());
        data.FindProperty("enemyPrefab").objectReferenceValue = Load<GameObject>(sedan ? "Obstacles/Enemy sedan" : "Obstacles/Enemy car");
        data.FindProperty("triggerDistance").floatValue = 45; data.ApplyModifiedPropertiesWithoutUndo();
    }

    static void Cliff(string name, float left, float right, float bottom)
    {
        string path = ProjectBuildAssets.Path("Demo profiles/Rock");
        var profile = AssetDatabase.LoadAssetAtPath<SpriteShape>(path);
        if (profile == null)
        {
            profile = UnityEngine.Object.Instantiate(Load<SpriteShape>("Terrain profiles/Asphalt"));
            profile.name = "Deep gate rock"; profile.angleRanges.Clear();
            foreach (var corner in profile.cornerSprites) { corner.sprites.Clear(); corner.sprites.Add(null); }
            ProjectBuildAssets.Create(profile, "Demo profiles/Rock");
        }
        foreach (var corner in profile.cornerSprites) { corner.sprites.Clear(); corner.sprites.Add(null); }
        EditorUtility.SetDirty(profile); AssetDatabase.SaveAssetIfDirty(profile);
        var host = Child(scenery, name); host.localPosition = new Vector2(left, bottom); host.gameObject.layer = LayerMask.NameToLayer("Obstacle");
        var shape = host.gameObject.AddComponent<SpriteShapeController>(); shape.spriteShape = profile; shape.autoUpdateCollider = false; shape.worldSpaceUVs = true; shape.splineDetail = (int)QualityDetail.High;
        Vector2[] points = { Vector2.zero, new Vector2(-3, 1025), new Vector2(right - left + 3, 1025), new Vector2(right - left, -2) };
        shape.spline.Clear();
        for (int i = 0; i < points.Length; i++) { shape.spline.InsertPointAt(i, points[i]); shape.spline.SetTangentMode(i, ShapeTangentMode.Linear); }
        shape.spline.isOpenEnded = false; shape.RefreshSpriteShape();
        var renderer = host.GetComponent<SpriteShapeRenderer>(); renderer.sortingLayerName = TerrainData.SortingLayerName; renderer.sortingOrder = 2; renderer.color = new Color(.48f, .52f, .57f);
        host.gameObject.AddComponent<PolygonCollider2D>().points = points;
    }

    static Background Backgrounds(Transform parent)
    {
        var bg = Child(parent, "Backgrounds").gameObject.AddComponent<Background>();
        var data = new SerializedObject(bg); var layers = data.FindProperty("layers"); layers.arraySize = 4;
        string[] names = { "Meadow", "Hills", "Mountains", "Sky" };
        string[] backgroundIds = { "Demo backgrounds/Meadow", "Demo backgrounds/Hills", "Demo backgrounds/Mountains", "Demo backgrounds/Sky" };
        float[] heights = { 26, 20, 28, 40 }, offsets = { -17, -9, -4, 0 }, factors = { .65f, .4f, .16f, 1 };
        for (int i = 0; i < 4; i++)
        {
            var child = Child(bg.transform, names[i]); var sr = child.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = Load<Sprite>(backgroundIds[i]); sr.sharedMaterial = props; sr.sortingLayerName = "Background"; sr.sortingOrder = 104 - i;
            child.localScale = Vector3.one * heights[i] / sr.sprite.bounds.size.y;
            var layer = layers.GetArrayElementAtIndex(i); layer.FindPropertyRelative("element").objectReferenceValue = child.gameObject;
            layer.FindPropertyRelative("parallaxFactor").floatValue = factors[i]; layer.FindPropertyRelative("offsetY").floatValue = offsets[i];
            layer.FindPropertyRelative("scale").floatValue = 1; layer.FindPropertyRelative("repeatable").boolValue = true;
        }
        data.ApplyModifiedPropertiesWithoutUndo(); return bg;
    }

    static void PrepareArt()
    {
        AssetDatabase.Refresh();
        string path = ProjectBuildAssets.Path("Demo art/Block");
        if (!File.Exists(path))
        {
            var texture = new Texture2D(4, 4); texture.SetPixels(Enumerable.Repeat(Color.white, 16).ToArray()); texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(texture); AssetDatabase.ImportAsset(path);
        }
        var import = (TextureImporter)AssetImporter.GetAtPath(path); import.textureType = TextureImporterType.Sprite;
        import.spriteImportMode = SpriteImportMode.Single; import.spritePixelsPerUnit = 4; import.mipmapEnabled = false;
        var textureSettings = new TextureImporterSettings(); import.ReadTextureSettings(textureSettings);
        textureSettings.spriteMeshType = SpriteMeshType.FullRect; import.SetTextureSettings(textureSettings); import.SaveAndReimport();
        block = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        ProjectBuildAssets.Track("Demo art/Block", block);
        if (block == null) throw new InvalidOperationException("Demo block must import as a single sprite.");
        props = AssetDatabase.LoadAssetAtPath<Material>(ProjectBuildAssets.Path("Materials/Demo props"));
        if (props == null) { props = new Material(ProjectAssets.Current.SpriteUnlit); ProjectBuildAssets.Create(props, "Materials/Demo props"); }
    }

    static SpriteShape RoadProfile(TerrainData.TerrainType surface)
    {
        string path = ProjectBuildAssets.Path("Demo profiles/" + surface);
        var existing = AssetDatabase.LoadAssetAtPath<SpriteShape>(path);
        if (existing != null)
        {
            foreach (var corner in existing.cornerSprites) { corner.sprites.Clear(); corner.sprites.Add(null); }
            EditorUtility.SetDirty(existing); AssetDatabase.SaveAssetIfDirty(existing); return existing;
        }
        var source = Load<SpriteShape>(surface == TerrainData.TerrainType.Asphalt ? "Terrain profiles/Asphalt" :
            surface == TerrainData.TerrainType.Snow ? "Terrain profiles/Snow" : "Terrain profiles/Grass");
        var original = source.angleRanges.SelectMany(r => r.sprites).First(s => s != null);
        var texture = original.texture;
        // Read a temporary copy rather than changing the original texture's
        // import settings. Ignore faint export glow/padding around the strip.
        var pixels = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        pixels.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(texture)));
        var colors = pixels.GetPixels32(); int bottom = pixels.height, top = 0;
        for (int y = 0; y < pixels.height; y++)
            for (int x = 0; x < pixels.width; x++)
                if (colors[y * pixels.width + x].a > 100) { bottom = Mathf.Min(bottom, y); top = Mathf.Max(top, y + 1); break; }
        float ratio = (float)texture.height / pixels.height;
        int min = Mathf.FloorToInt(bottom * ratio), max = Mathf.CeilToInt(top * ratio);
        UnityEngine.Object.DestroyImmediate(pixels);
        if (max <= min) throw new InvalidOperationException("Road artwork has no opaque strip.");
        var sprite = Sprite.Create(texture, new Rect(0, min, texture.width, max - min), new Vector2(.5f, 1),
            (max - min) / .45f, 0, SpriteMeshType.FullRect);
        sprite.name = surface + " demo road edge";
        var profile = UnityEngine.Object.Instantiate(source); profile.name = surface + " demo road"; profile.useSpriteBorders = false;
        var range = (AngleRange)source.angleRanges[0].Clone(); range.start = -80; range.end = 80; range.sprites.Clear(); range.sprites.Add(sprite);
        profile.angleRanges.Clear(); profile.angleRanges.Add(range);
        foreach (var corner in profile.cornerSprites) { corner.sprites.Clear(); corner.sprites.Add(null); }
        ProjectBuildAssets.Create(profile, "Demo profiles/" + surface); AssetDatabase.AddObjectToAsset(sprite, profile);
        EditorUtility.SetDirty(profile); AssetDatabase.SaveAssetIfDirty(profile); return profile;
    }
}
