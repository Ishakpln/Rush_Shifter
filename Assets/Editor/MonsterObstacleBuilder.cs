using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using Object = UnityEngine.Object;

public static class MonsterObstacleBuilder
{
    public const string FinaleName = "Monster finale";

    [MenuItem("Tools/Obstacles/Rebuild Monster Prefab")]
    public static void BuildAssets()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Build outside Play Mode.");
        Sprite[] frames = ImportFrames();
        var root = new GameObject("Monster"); root.SetActive(false);
        try
        {
            root.layer = LayerMask.NameToLayer("Obstacle");
            var body = root.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic; body.gravityScale = 0; body.mass = 2000;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            var voice = root.AddComponent<AudioSource>(); voice.playOnAwake = false; voice.ignoreListenerPause = true;
            var picture = new GameObject("Mosasaur artwork").AddComponent<SpriteRenderer>();
            picture.transform.SetParent(root.transform, false); picture.sprite = frames[6];
            picture.sharedMaterial = ProjectBuildAssets.Get<Material>("Obstacle materials/ObstacleSprites");
            picture.sortingLayerName = "Water"; picture.sortingOrder = 5;
            var mouth = new GameObject("Open jaws - catch zone").AddComponent<PolygonCollider2D>();
            mouth.transform.SetParent(root.transform, false); mouth.gameObject.layer = root.layer; mouth.isTrigger = true;
            mouth.SetPath(0, new[] { new Vector2(-4f, 14.2f), new Vector2(4f, 14.2f), new Vector2(0, 9.3f) });
            var monster = root.AddComponent<MonsterObstacle>(); var data = new SerializedObject(monster);
            data.FindProperty("picture").objectReferenceValue = picture;
            data.FindProperty("mouth").objectReferenceValue = mouth;
            data.FindProperty("showHealthBar").boolValue = false;
            data.FindProperty("damagePerImpulse").floatValue = 0;
            data.FindProperty("arrivalRoar").objectReferenceValue = ProjectBuildAssets.Get<AudioClip>("Monster audio/Roar");
            data.FindProperty("mouthClosingSound").objectReferenceValue = ProjectBuildAssets.Get<AudioClip>("Monster audio/Mouth closing");
            var list = data.FindProperty("frames"); list.arraySize = frames.Length;
            for (int i = 0; i < frames.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
            data.ApplyModifiedPropertiesWithoutUndo(); root.SetActive(true);
            ProjectBuildAssets.SavePrefab(root, "Obstacles/Monster"); AssetDatabase.SaveAssets();
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static Sprite[] ImportFrames()
    {
        string path = ProjectBuildAssets.Path("Monster art/Sheet");
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.GetSourceTextureWidthAndHeight(out int width, out int height);
        if (width % 6 != 0 || height % 5 != 0) throw new InvalidOperationException("Use the six-column, five-row monster sheet.");
        importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = 32; importer.mipmapEnabled = false; importer.alphaIsTransparency = true;
        importer.maxTextureSize = 4096; importer.npotScale = TextureImporterNPOTScale.None;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect; importer.SetTextureSettings(settings);
        var factories = new SpriteDataProviderFactories(); factories.Init();
        var provider = factories.GetSpriteEditorDataProviderFromObject(importer); provider.InitSpriteEditorDataProvider();
        var previous = provider.GetSpriteRects(); var rects = new List<SpriteRect>();
        // Fixed cells keep the waterline, head and mouth aligned throughout the GIF sequence.
        // Automatic tight slicing split some teeth into extra frames and moved the pivot.
        for (int i = 0; i < 25; i++)
        {
            string name = "mosasaur_spritesheet_" + i;
            var old = previous.FirstOrDefault(r => r.name == name);
            rects.Add(new SpriteRect { name = name, spriteID = old != null ? old.spriteID : GUID.Generate(),
                rect = new Rect(i % 6 * (width / 6), height - (i / 6 + 1) * (height / 5), width / 6, height / 5),
                alignment = SpriteAlignment.Custom, pivot = new Vector2(.5f, 0) });
        }
        provider.SetSpriteRects(rects.ToArray());
        provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
        provider.Apply(); importer.SaveAndReimport();
        var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s => s.name);
        return rects.Select(r => sprites[r.name]).ToArray();
    }

    [MenuItem("Tools/Obstacles/Add Monster Finale to Selected Level")]
    private static void BuildSelected()
    {
        var selected = Selection.activeGameObject;
        if (selected == null || selected.GetComponent<Level>() == null || !EditorUtility.IsPersistent(selected))
            throw new InvalidOperationException("Select the Level prefab in the Project window.");
        BuildAssets(); string path = AssetDatabase.GetAssetPath(selected);
        var root = PrefabUtility.LoadPrefabContents(path);
        try { Place(root.GetComponent<Level>()); PrefabUtility.SaveAsPrefabAsset(root, path); AssetDatabase.SaveAssets(); }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    public static void Place(Level level)
    {
        if (level == null || EditorUtility.IsPersistent(level) || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Use a loaded Level outside Play Mode.");
        if (level.transform.Find(FinaleName) != null) return;
        var terrain = level.Terrain;
        var ramp = level.GetComponentsInChildren<RampObstacle>(true).OrderBy(r => r.transform.position.x).Last();
        Vector3[] rampPoints = ramp.GetComponent<PolygonCollider2D>().GetPath(0).Select(p => ramp.transform.TransformPoint(p)).ToArray();
        float startX = rampPoints.Min(p => p.x), lipX = rampPoints.Max(p => p.x);
        float groundY = rampPoints.Min(p => p.y) - .03f;
        var template = terrain.Chunks.Last();
        if (template.RoadEnd.x > startX) throw new InvalidOperationException("The final ramp already overlaps terrain; configure this finale manually.");
        var profile = template.Shape.spriteShape;
        var settings = JsonUtility.FromJson<TerrainData.BuildSettings>(JsonUtility.ToJson(template.Settings));
        settings.moveLevelMarkers = false; settings.flatEndLength = 0; settings.hillHeight = 0; settings.bumpHeight = 0;
        settings.pointSpacing = 2; settings.groundDepth = 45; settings.startClearance = 2;
        bool moveMarkers = terrain.BuilderSettings.moveLevelMarkers; terrain.BuilderSettings.moveLevelMarkers = false;
        try
        {
            Vector3 begin = template.RoadEnd;
            var approach = new List<Vector3>(); var slopes = new List<float>();
            for (int i = 0; i <= 40; i++)
            {
                float t = i / 40f;
                approach.Add(new Vector3(Mathf.Lerp(begin.x, startX, t), Mathf.Lerp(begin.y, groundY, t * t * (3 - 2 * t))));
                slopes.Add((groundY - begin.y) * 6 * t * (1 - t) / (startX - begin.x));
            }
            Add("Approach", approach, slopes);
            Add("Launch bed", new[] { new Vector3(startX, groundY), new Vector3(lipX, groundY) }, new[] { 0f, 0f });
            float landingX = lipX + 22;
            Add("Water gap", new[] { new Vector3(lipX, groundY), new Vector3(lipX + .6f, groundY - 23),
                new Vector3(landingX - .6f, groundY - 23), new Vector3(landingX, groundY) }, new[] { 0f, 0f, 0f, 0f });
            Add("Landing", new[] { new Vector3(landingX, groundY), new Vector3(landingX + 55, groundY) }, new[] { 0f, 0f });

            var group = new GameObject(FinaleName).transform; group.SetParent(level.transform, false);
            var monster = (GameObject)PrefabUtility.InstantiatePrefab(ProjectBuildAssets.Get<GameObject>("Obstacles/Monster"), group);
            monster.name = "Mosasaur - final jump"; monster.transform.position = new Vector3((lipX + landingX) * .5f, groundY - 3);
            var water = ((GameObject)PrefabUtility.InstantiatePrefab(ProjectBuildAssets.Get<GameObject>("Terrain/Water prefab"), group)).GetComponent<DynamicWater>();
            water.name = "Monster jump pool"; water.transform.position = new Vector3((lipX + landingX) * .5f, groundY - 13);
            water.transform.rotation = Quaternion.identity; water.transform.localScale = Vector3.one;
            water.Boundary.offset = Vector2.zero; water.Boundary.size = new Vector2(22.4f, 20);
            var box = terrain.Finish as BoxCollider2D;
            Vector3 bottomOffset = box != null ? box.transform.TransformVector(new Vector3(box.offset.x, box.offset.y - box.size.y * .5f)) : Vector3.zero;
            terrain.Finish.transform.position = new Vector3(landingX + 50, groundY) - bottomOffset;
            terrain.Finish.gameObject.SetActive(true);
            terrain.NotifyChunksChanged(); EditorUtility.SetDirty(terrain);

            void Add(string name, IReadOnlyList<Vector3> worldPoints, IReadOnlyList<float> worldSlopes)
            {
                Vector3[] points = worldPoints.Select(terrain.transform.InverseTransformPoint).ToArray();
                settings.length = points.Last().x - points[0].x;
                settings.elevationChange = points.Last().y - points[0].y;
                var chunk = TerrainChunkBuilder.AddAuthoredChunk(terrain, points, worldSlopes, settings, profile);
                chunk.name = FinaleName + " - " + name;
            }
        }
        finally { terrain.BuilderSettings.moveLevelMarkers = moveMarkers; }
    }
}
