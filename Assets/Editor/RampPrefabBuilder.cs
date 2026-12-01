using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using Object = UnityEngine.Object;

public static class RampPrefabBuilder
{
    private const float PixelsPerUnit = 50f;

    [MenuItem("Tools/Obstacles/Rebuild Ramp Prefabs")]
    public static void BuildAssets()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Build ramps outside Play Mode.");
        string[] sizes = { "Small", "Medium", "Large" };
        for (int i = 0; i < sizes.Length; i++) Build(sizes[i], new[] { 180f, 280f, 420f }[i]);
        AssetDatabase.SaveAssets();
    }

    private static void Build(string size, float health)
    {
        string path = ProjectBuildAssets.Path("Ramp art/" + size);
        var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        Rect rect; Vector2[] deck; Vector2[] outline;
        try
        {
            if (!source.LoadImage(File.ReadAllBytes(path))) throw new InvalidOperationException("Cannot read ramp artwork.");
            var pixels = source.GetPixels32(); int width = source.width, height = source.height;
            int left = width, right = 0, bottom = height, top = -1, tip = -1;
            for (int y = 0; y < height; y++) for (int x = 0; x < width; x++)
            {
                if (pixels[y * width + x].a < 64) continue;
                left = Mathf.Min(left, x); right = Mathf.Max(right, x + 1); bottom = Mathf.Min(bottom, y);
                if (y >= top) { top = y; tip = x; }
            }
            if (right <= left || top < bottom) throw new InvalidOperationException("Ramp artwork has no opaque pixels.");
            rect = new Rect(left, bottom, right - left, top + 1 - bottom);
            var points = new List<Vector2>();
            for (int x = left; x <= tip; x++)
                for (int y = top; y >= bottom; y--)
                    if (pixels[y * width + x].a >= 64)
                    { points.Add(new Vector2((x - left) / PixelsPerUnit, (y + 1 - bottom) / PixelsPerUnit)); break; }
            deck = Simplify(points, .015f).ToArray();
            outline = deck.Concat(new[] { new Vector2(rect.width / PixelsPerUnit, 0), Vector2.zero }).ToArray();
        }
        finally { Object.DestroyImmediate(source); }

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = PixelsPerUnit; importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
        importer.npotScale = TextureImporterNPOTScale.None; importer.maxTextureSize = 1024;
        importer.textureCompression = TextureImporterCompression.Uncompressed; importer.filterMode = FilterMode.Bilinear;
        importer.wrapMode = TextureWrapMode.Clamp;
        var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect; importer.SetTextureSettings(settings);
        var factories = new SpriteDataProviderFactories(); factories.Init();
        var data = factories.GetSpriteEditorDataProviderFromObject(importer); data.InitSpriteEditorDataProvider();
        string name = size + "Ramp";
        var previous = data.GetSpriteRects().FirstOrDefault(r => r.name == name);
        GUID id = previous != null ? previous.spriteID : GUID.Generate();
        data.SetSpriteRects(new[] { new SpriteRect { name = name, rect = rect, alignment = SpriteAlignment.Custom, pivot = Vector2.zero, spriteID = id } });
        data.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(new[] { new SpriteNameFileIdPair(name, id) });
        data.Apply(); importer.SaveAndReimport();
        Sprite art = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Single(s => s.name == name);
        var root = new GameObject(name); root.SetActive(false); root.layer = LayerMask.NameToLayer("Obstacle");
        try
        {
            root.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            var renderer = root.AddComponent<SpriteRenderer>(); renderer.sprite = art; renderer.sortingOrder = -2;
            renderer.sharedMaterial = ProjectBuildAssets.Get<Material>("Obstacle materials/ObstacleSprites");
            var collider = root.AddComponent<PolygonCollider2D>(); collider.points = outline;
            collider.sharedMaterial = ProjectBuildAssets.Get<PhysicsMaterial2D>("Obstacle physics/WoodenBarricade");
            var ramp = root.AddComponent<RampObstacle>(); var serialized = new SerializedObject(ramp);
            serialized.FindProperty("health").floatValue = health;
            serialized.FindProperty("damagePerImpulse").floatValue = 0;
            serialized.FindProperty("showHealthBar").boolValue = false;
            var surface = serialized.FindProperty("upperSurface"); surface.arraySize = deck.Length;
            for (int i = 0; i < deck.Length; i++) surface.GetArrayElementAtIndex(i).vector2Value = deck[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
            root.SetActive(true); ProjectBuildAssets.SavePrefab(root, "Ramps/" + size);
        }
        finally { Object.DestroyImmediate(root); }
    }

    // Keep the curved launch surface without preserving every antialiased pixel step.
    private static List<Vector2> Simplify(List<Vector2> points, float tolerance)
    {
        var keep = new SortedSet<int> { 0, points.Count - 1 };
        Action<int, int> split = null;
        split = (first, last) =>
        {
            Vector2 a = points[first], delta = points[last] - a;
            float farthest = tolerance * tolerance; int index = -1;
            for (int i = first + 1; i < last; i++)
            {
                Vector2 nearest = a + delta * Mathf.Clamp01(Vector2.Dot(points[i] - a, delta) / Mathf.Max(.000001f, delta.sqrMagnitude));
                float distance = (points[i] - nearest).sqrMagnitude;
                if (distance > farthest) { farthest = distance; index = i; }
            }
            if (index < 0) return;
            keep.Add(index); split(first, index); split(index, last);
        };
        split(0, points.Count - 1); return keep.Select(i => points[i]).ToList();
    }
}
