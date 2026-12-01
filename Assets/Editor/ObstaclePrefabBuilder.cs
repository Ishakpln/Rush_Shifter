using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

public static class ObstaclePrefabBuilder
{
    private sealed class Art { public Sprite sprite; public List<Vector2> hull; }

    [MenuItem("Tools/Obstacles/Rebuild Generated Prefabs")]
    public static void BuildAssets()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Build obstacle assets outside Play Mode.");
        AssetDatabase.Refresh();
        var spriteMaterial = Material("ObstacleSprites", ProjectAssets.Current.SpriteUnlit, Color.white);
        var debris = Physics("Debris", .35f, .1f);
        var tree = Import("FallenTree", 4.2f);
        var rock = Import("GiantBoulder", 2.6f);
        var board = Import("WoodPlank", 3.1f);
        var concrete = Import("ConcreteRoadblock", 3.2f);
        BuildProp("FallenTree", tree, spriteMaterial, debris, 110, 160, .16f, 20, 3,
            BreakableObstacle.Breakup.LogSections, 4, .7f, false, false);
        BuildProp("GiantBoulder", rock, spriteMaterial, debris, 300, 1400, .05f, 60, 3.5f,
            BreakableObstacle.Breakup.RockFragments, 8, .9f, true, true);
        BuildProp("WoodenBarricade", board, spriteMaterial, debris, 35, 18, .4f, 8, 2.5f,
            BreakableObstacle.Breakup.DetachPlanks, 7, .55f, false, false);
        BuildProp("ConcreteRoadblock", concrete, spriteMaterial, debris, 420, 1100, .055f, 60, 3.5f,
            BreakableObstacle.Breakup.RockFragments, 9, 1f, true, true);
        BuildProjectile();
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        Debug.Log("OBSTACLE PREFABS BUILT: fallen tree, giant boulder, wooden barricade, concrete roadblock and test projectile.");
    }

    private static Art Import(string name, float width)
    {
        string path = ProjectBuildAssets.Path("Obstacle art/" + name);
        var image = new Texture2D(2, 2, TextureFormat.RGBA32, false); image.LoadImage(File.ReadAllBytes(path));
        var pixels = image.GetPixels32(); int left = image.width, right = 0, bottom = image.height, top = 0;
        var boundary = new List<Vector2>();
        for (int y = 0; y < image.height; y++)
        {
            int first = image.width, last = -1;
            for (int x = 0; x < image.width; x++) if (pixels[y * image.width + x].a > 64) { first = Mathf.Min(first, x); last = x; }
            if (last < first) continue;
            left = Mathf.Min(left, first); right = Mathf.Max(right, last + 1); bottom = Mathf.Min(bottom, y); top = y + 1;
            boundary.Add(new Vector2(first, y)); boundary.Add(new Vector2(last + 1, y + 1));
        }
        if (right <= left || top <= bottom) throw new InvalidOperationException(path + " has no visible sprite.");
        var rect = new Rect(left, bottom, right - left, top - bottom);
        float ppu = rect.width / width;
        var hull = ObstacleFractureGeometry.ConvexHull(boundary).Select(p => new Vector2((p.x - rect.center.x) / ppu, (p.y - bottom) / ppu)).ToList();
        UnityEngine.Object.DestroyImmediate(image);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = ppu;
        var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect; importer.SetTextureSettings(settings);
        importer.alphaIsTransparency = true; importer.mipmapEnabled = false; importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear; importer.maxTextureSize = 4096; importer.textureCompression = TextureImporterCompression.Uncompressed;
        var factories = new SpriteDataProviderFactories(); factories.Init();
        var provider = factories.GetSpriteEditorDataProviderFromObject(importer); provider.InitSpriteEditorDataProvider();
        var previous = provider.GetSpriteRects().FirstOrDefault(r => r.name == name);
        GUID id = previous != null ? previous.spriteID : GUID.Generate();
        provider.SetSpriteRects(new[] { new SpriteRect { name = name, rect = rect, alignment = SpriteAlignment.Custom, pivot = new Vector2(.5f, 0), spriteID = id } });
        provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(new[] { new SpriteNameFileIdPair(name, id) });
        provider.Apply(); importer.SaveAndReimport();
        return new Art { sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Single(), hull = hull };
    }

    private static void BuildProp(string name, Art art, Material material, PhysicsMaterial2D debris, float hp, float mass,
        float damage, float impulse, float speed, BreakableObstacle.Breakup kind, int count, float friction, bool locked, bool cracks)
    {
        var root = new GameObject(name); root.SetActive(false); root.layer = LayerMask.NameToLayer("Obstacle");
        try
        {
            var body = root.AddComponent<Rigidbody2D>(); body.mass = mass; body.gravityScale = 1;
            body.linearDamping = locked ? .6f : .2f; body.angularDamping = 3f;
            body.constraints = locked ? RigidbodyConstraints2D.FreezeRotation : RigidbodyConstraints2D.None;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous; body.interpolation = RigidbodyInterpolation2D.Interpolate;
            var physics = Physics(name, friction, .02f);
            SpriteRenderer artwork;
            if (kind == BreakableObstacle.Breakup.DetachPlanks)
            {
                Plank(root.transform, art.sprite, material, new Vector2(-1.18f, 1), 2, .23f, 90, 2);
                Plank(root.transform, art.sprite, material, new Vector2(1.18f, 1), 2, .23f, 90, 2);
                for (int i = 0; i < 3; i++) Plank(root.transform, art.sprite, material, new Vector2(0, .43f + i * .55f), 3, .32f, 0, 3);
                Plank(root.transform, art.sprite, material, new Vector2(0, 1), 3.05f, .22f, 34, 4);
                Plank(root.transform, art.sprite, material, new Vector2(0, 1), 3.05f, .22f, -34, 4);
                artwork = root.GetComponentInChildren<SpriteRenderer>(true);
                var box = root.AddComponent<BoxCollider2D>(); box.size = new Vector2(3, 2); box.offset = Vector2.up; box.sharedMaterial = physics;
            }
            else
            {
                artwork = new GameObject("Artwork").AddComponent<SpriteRenderer>(); artwork.transform.SetParent(root.transform, false);
                artwork.gameObject.layer = root.layer; artwork.sprite = art.sprite; artwork.sharedMaterial = material; artwork.sortingOrder = 3;
                var collider = root.AddComponent<PolygonCollider2D>(); collider.points = art.hull.ToArray(); collider.sharedMaterial = physics;
            }
            var obstacle = root.AddComponent<BreakableObstacle>(); var data = new SerializedObject(obstacle);
            data.FindProperty("health").floatValue = hp; data.FindProperty("damagePerImpulse").floatValue = damage;
            data.FindProperty("minimumImpactImpulse").floatValue = impulse; data.FindProperty("minimumImpactSpeed").floatValue = speed;
            data.FindProperty("healthBarSize").vector2Value = new Vector2(Mathf.Clamp(art.sprite.bounds.size.x * .8f, 1.6f, 3), .13f);
            data.FindProperty("healthBarOffset").floatValue = .25f;
            data.FindProperty("breakup").enumValueIndex = (int)kind; data.FindProperty("artwork").objectReferenceValue = artwork;
            data.FindProperty("pieceCount").intValue = count; data.FindProperty("debrisMaterial").objectReferenceValue = debris;
            data.FindProperty("showDamageCracks").boolValue = cracks; data.FindProperty("scatterSpeed").floatValue = kind == BreakableObstacle.Breakup.DetachPlanks ? 3.5f : 2f;
            data.FindProperty("upwardSpeed").floatValue = kind == BreakableObstacle.Breakup.DetachPlanks ? 4f : 2.8f;
            var outline = data.FindProperty("fractureOutline"); outline.arraySize = art.hull.Count;
            for (int i = 0; i < art.hull.Count; i++) outline.GetArrayElementAtIndex(i).vector2Value = art.hull[i];
            data.ApplyModifiedPropertiesWithoutUndo();
            root.SetActive(true); ProjectBuildAssets.SavePrefab(root, "Obstacles/" + name);
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    private static void Plank(Transform parent, Sprite sprite, Material material, Vector2 center, float length, float thickness, float angle, int order)
    {
        var renderer = new GameObject("Plank").AddComponent<SpriteRenderer>(); renderer.transform.SetParent(parent, false);
        renderer.gameObject.layer = parent.gameObject.layer; renderer.sprite = sprite; renderer.sharedMaterial = material; renderer.sortingOrder = order;
        Vector3 scale = new Vector3(length / sprite.bounds.size.x, thickness / sprite.bounds.size.y, 1);
        Quaternion rotation = Quaternion.Euler(0, 0, angle);
        renderer.transform.localScale = scale; renderer.transform.localRotation = rotation;
        renderer.transform.localPosition = (Vector3)center - rotation * Vector3.Scale(sprite.bounds.center, scale);
    }

    private static PhysicsMaterial2D Physics(string name, float friction, float bounce)
    {
        string path = ProjectBuildAssets.Path("Obstacle physics/" + name);
        var material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(path);
        if (material == null) { material = new PhysicsMaterial2D(name); ProjectBuildAssets.Create(material, "Obstacle physics/" + name); }
        material.friction = friction; material.bounciness = bounce; EditorUtility.SetDirty(material); return material;
    }

    private static Material Material(string name, Shader shader, Color color)
    {
        string path = ProjectBuildAssets.Path("Obstacle materials/" + name); var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) { material = new Material(shader); ProjectBuildAssets.Create(material, "Obstacle materials/" + name); }
        material.color = color; EditorUtility.SetDirty(material); return material;
    }

    private static void BuildProjectile()
    {
        var root = new GameObject("ObstacleProjectile"); root.SetActive(false); root.layer = LayerMask.NameToLayer("Ignore Raycast");
        try
        {
            var body = root.AddComponent<Rigidbody2D>(); body.bodyType = RigidbodyType2D.Kinematic; body.gravityScale = 0; body.mass = .05f;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var collider = root.AddComponent<CircleCollider2D>(); collider.radius = .04f; collider.isTrigger = true;
            var line = root.AddComponent<LineRenderer>(); line.useWorldSpace = false; line.positionCount = 2;
            line.SetPositions(new[] { new Vector3(-.18f, 0), new Vector3(.18f, 0) }); line.widthMultiplier = .055f;
            line.sharedMaterial = Material("Projectile", ProjectAssets.Current.VehiclePaper, new Color(1f, .78f, .18f)); line.sortingOrder = 20;
            root.AddComponent<ObstacleProjectile>(); root.SetActive(true); ProjectBuildAssets.SavePrefab(root, "Obstacles/ObstacleProjectile");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }
}
