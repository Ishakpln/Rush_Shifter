using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

public static class FamilyCarPrefabBuilder
{
    public static string PrefabPath => ProjectBuildAssets.Path("Vehicles/Family Car");
    private const float Ppu = 350f;
    private const float TireRadius = 147f / Ppu;

    private static Vector2 Pixel(float x, float y) => new Vector2((x - 1086f) / Ppu, (362f - y) / Ppu);

    [MenuItem("Tools/Vehicles/Build Family Car from Hill Car")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Build Family Car outside Play Mode.");
        AssetDatabase.Refresh();
        Sprite chassis = ImportChassis();
        Sprite tire = ImportWheel();
        GameObject baseline = ProjectBuildAssets.Get<GameObject>("Vehicles/Hill Car");
        var root = (GameObject)PrefabUtility.InstantiatePrefab(baseline);
        try
        {
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            root.name = "FamilyCar";
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;
            Car car = root.GetComponent<Car>();
            Rigidbody2D body = car.Body;
            body.name = "Chassis";
            body.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            body.transform.localScale = Vector3.one;
            body.mass = 50f;
            foreach (var collider in body.GetComponents<Collider2D>()) UnityEngine.Object.DestroyImmediate(collider);
            var renderer = body.GetComponent<SpriteRenderer>();
            renderer.sprite = chassis;
            renderer.flipX = false;
            renderer.sortingOrder = 0;
            // Follow the wagon silhouette and leave both wheel arches open.
            var hull = body.gameObject.AddComponent<PolygonCollider2D>();
            hull.SetPath(0, new[] {
                Pixel(49,449), Pixel(76,408), Pixel(149,302), Pixel(200,287), Pixel(267,208),
                Pixel(327,137), Pixel(351,80), Pixel(388,65), Pixel(861,65), Pixel(889,84),
                Pixel(907,118), Pixel(1053,135), Pixel(1296,141), Pixel(1347,166), Pixel(1511,301),
                Pixel(1872,322), Pixel(2034,347), Pixel(2106,379), Pixel(2134,417), Pixel(2134,490),
                Pixel(2110,550), Pixel(2058,590), Pixel(1932,606), Pixel(1928,566), Pixel(1913,510),
                Pixel(1876,457), Pixel(1820,427), Pixel(1769,419), Pixel(1712,430), Pixel(1662,464),
                Pixel(1624,516), Pixel(1604,570), Pixel(1602,607), Pixel(738,607), Pixel(733,567),
                Pixel(717,513), Pixel(683,466), Pixel(632,432), Pixel(576,419), Pixel(520,431),
                Pixel(472,463), Pixel(439,511), Pixel(421,565), Pixel(417,603), Pixel(184,603),
                Pixel(123,591), Pixel(80,557), Pixel(53,509)
            });
            var joints = body.GetComponents<WheelJoint2D>().OrderBy(j => j.anchor.x).ToArray();
            if (joints.Length != 2) throw new InvalidOperationException("Hill Car must provide exactly two suspension joints.");
            for (int i = 0; i < joints.Length; i++)
            {
                WheelJoint2D joint = joints[i];
                Rigidbody2D wheel = joint.connectedBody;
                wheel.name = i == 0 ? "Rear Wheel" : "Front Wheel";
                Vector2 hub = Pixel(i == 0 ? 574 : 1767, 583);
                wheel.transform.SetLocalPositionAndRotation(hub, Quaternion.identity);
                float scale = TireRadius / (600f / tire.pixelsPerUnit);
                wheel.transform.localScale = new Vector3(scale, scale, 1f);
                var art = wheel.GetComponent<SpriteRenderer>();
                art.sprite = tire; art.flipX = false; art.sortingOrder = 1;
                var circle = wheel.GetComponent<CircleCollider2D>();
                circle.offset = Vector2.zero;
                circle.radius = 600f / tire.pixelsPerUnit;
                joint.autoConfigureConnectedAnchor = false;
                joint.anchor = hub;
                joint.connectedAnchor = Vector2.zero;
                joint.enableCollision = false;
                joint.useMotor = false;
                var motor = joint.motor; motor.motorSpeed = 0f; joint.motor = motor;
            }
            foreach (var part in root.GetComponentsInChildren<Rigidbody2D>())
            {
                part.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                part.interpolation = RigidbodyInterpolation2D.Interpolate;
            }
            var settings = new SerializedObject(car);
            settings.FindProperty("vehicleName").stringValue = "Family Car";
            // Garage icons and previews capture the assembled prefab directly.
            settings.FindProperty("previewSprite").objectReferenceValue = null;
            var wheels = settings.FindProperty("wheels"); wheels.arraySize = 2;
            for (int i = 0; i < joints.Length; i++) wheels.GetArrayElementAtIndex(i).objectReferenceValue = joints[i];
            settings.ApplyModifiedPropertiesWithoutUndo();
            Physics2D.SyncTransforms();
            ProjectBuildAssets.SavePrefab(root, "Vehicles/Family Car");
            AssetDatabase.SaveAssets();
            Debug.Log("Family Car built: 50 chassis mass, two 5-mass wheels, Hill Car drivetrain and prepared engine sounds. Rebuilding resets Family Car to these defaults.");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    private static void Configure(TextureImporter importer, float ppu)
    {
        importer.textureType = TextureImporterType.Sprite;
        importer.spritePixelsPerUnit = ppu;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        importer.maxTextureSize = 4096;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
    }

    private static Sprite ImportChassis()
    {
        string path = ProjectBuildAssets.Path("Family Car art/Chassis");
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        Configure(importer, Ppu);
        // Preserve the existing sprite ID instead of breaking references to the
        // newly supplied image. Keep all other authored slices as well.
        var factories = new SpriteDataProviderFactories(); factories.Init();
        var provider = factories.GetSpriteEditorDataProviderFromObject(importer); provider.InitSpriteEditorDataProvider();
        var entries = provider.GetSpriteRects().ToList();
        var main = entries.OrderByDescending(e => e.rect.width * e.rect.height).First();
        var image = new Texture2D(2, 2); image.LoadImage(File.ReadAllBytes(path));
        main.rect = new Rect(0, 0, image.width, image.height);
        UnityEngine.Object.DestroyImmediate(image);
        main.pivot = Vector2.one * .5f; main.alignment = SpriteAlignment.Custom;
        provider.SetSpriteRects(entries.ToArray());
        provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(entries.Select(e => new SpriteNameFileIdPair(e.name, e.spriteID)));
        provider.Apply(); importer.SaveAndReimport();
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Single(s => s.name == main.name);
    }

    private static Sprite ImportWheel()
    {
        string path = ProjectBuildAssets.Path("Family Car art/Wheel");
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        Configure(importer, 1300f);
        importer.spriteImportMode = SpriteImportMode.Single;
        var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Center;
        settings.spritePivot = Vector2.one * .5f;
        importer.SetTextureSettings(settings); importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
