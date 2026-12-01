using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using Object = UnityEngine.Object;

public static class TankObstacleBuilder
{
    private const float Ppu = 200f;
    [MenuItem("Tools/Obstacles/Rebuild Tank Prefab")]
    public static void BuildAssets()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Build the tank outside Play Mode.");
        Sprite bodyArt = Import("Tank art/Body", "TankBody", new Rect(0, 0, 1400, 570), new Vector2(725f / 1400, 20f / 570), true);
        Sprite barrelArt = Import("Tank art/Barrel", "TankBarrel", new Rect(0, 0, 631, 111), new Vector2(20f / 631, 29f / 111), false);
        var shell = BuildShell();
        var root = new GameObject("Tank"); root.SetActive(false); root.layer = LayerMask.NameToLayer("Obstacle");
        try
        {
            // Faces approaching players from the right-hand side of the track.
            // No driving AI: the hull settles and tilts through ordinary physics.
            root.transform.localScale = new Vector3(-1, 1, 1);
            var body = root.AddComponent<Rigidbody2D>(); body.bodyType = RigidbodyType2D.Dynamic; body.mass = 2000;
            body.gravityScale = 1f;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var artwork = new GameObject("Body").AddComponent<SpriteRenderer>(); artwork.transform.SetParent(root.transform, false);
            artwork.sprite = bodyArt; artwork.sharedMaterial = ProjectBuildAssets.Get<Material>("Obstacle materials/ObstacleSprites"); artwork.sortingOrder = 3;
            var pivot = new GameObject("Barrel pivot").transform; pivot.SetParent(root.transform, false);
            pivot.localPosition = Pixel(920, 237); pivot.localRotation = Quaternion.Euler(0, 0, 6);
            var barrel = new GameObject("Barrel").AddComponent<SpriteRenderer>(); barrel.transform.SetParent(pivot, false);
            barrel.sprite = barrelArt; barrel.sharedMaterial = artwork.sharedMaterial; barrel.sortingOrder = 2;
            barrel.transform.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(61, 605) * Mathf.Rad2Deg);
            var muzzle = new GameObject("Muzzle").transform; muzzle.SetParent(pivot, false); muzzle.localPosition = new Vector3(3.065f, 0);
            var collider = root.AddComponent<PolygonCollider2D>(); collider.pathCount = 2;
            collider.SetPath(0, new[] { Pixel(84,338), Pixel(150,300), Pixel(438,290), Pixel(1090,291), Pixel(1225,315), Pixel(1350,365),
                Pixel(1369,393), Pixel(1330,408), Pixel(1312,438), Pixel(1263,465), Pixel(1205,510), Pixel(1150,544), Pixel(306,545),
                Pixel(202,492), Pixel(128,446), Pixel(112,407), Pixel(80,407) }.Select(p => (Vector2)p).ToArray());
            collider.SetPath(1, new[] { Pixel(350,211), Pixel(535,177), Pixel(742,177), Pixel(895,205), Pixel(913,215), Pixel(910,264),
                Pixel(838,288), Pixel(458,288), Pixel(348,251) }.Select(p => (Vector2)p).ToArray());
            collider.sharedMaterial = ProjectBuildAssets.Get<PhysicsMaterial2D>("Obstacle physics/ConcreteRoadblock");
            var tank = root.AddComponent<TankObstacle>(); var data = new SerializedObject(tank);
            data.FindProperty("health").floatValue = 550;
            data.FindProperty("healthBarSize").vector2Value = new Vector2(3, .16f);
            data.FindProperty("minimumImpactImpulse").floatValue = 100;
            // Calibrated for a 2000-mass hull so ordinary placement falls
            // do not destroy the tank as soon as it touches the road.
            data.FindProperty("damagePerImpulse").floatValue = .01f;
            data.FindProperty("barrelPivot").objectReferenceValue = pivot; data.FindProperty("muzzle").objectReferenceValue = muzzle;
            data.FindProperty("projectile").objectReferenceValue = shell;
            data.FindProperty("muzzleFlash").objectReferenceValue = ProjectBuildAssets.Get<WarheadExplosion>("Explosions/ExplosionSmall");
            data.ApplyModifiedPropertiesWithoutUndo();
            root.SetActive(true); ProjectBuildAssets.SavePrefab(root, "Obstacles/Tank"); AssetDatabase.SaveAssets();
        }
        finally { Object.DestroyImmediate(root); }
        Debug.Log("TANK BUILT: dynamic obstacle with gravity, aiming barrel, player-damaging shells, existing explosion and audio assets.");
    }

    private static Vector3 Pixel(float x, float y) => new Vector3((x - 725f) / Ppu, (570f - y - 20f) / Ppu);

    private static ObstacleProjectile BuildShell()
    {
        var root = Object.Instantiate(ProjectBuildAssets.Get<GameObject>("Obstacles/ObstacleProjectile")); root.name = "TankShell";
        try
        {
            var shell = root.GetComponent<ObstacleProjectile>(); var data = new SerializedObject(shell);
            data.FindProperty("damageTarget").enumValueIndex = (int)ObstacleProjectile.DamageTarget.Vehicles;
            data.FindProperty("damage").floatValue = 18; data.FindProperty("speed").floatValue = 55;
            data.FindProperty("lifetime").floatValue = 4; data.FindProperty("hitImpulse").floatValue = 65;
            data.FindProperty("impactEffect").objectReferenceValue = ProjectBuildAssets.Get<WarheadExplosion>("Explosions/ExplosionSmall");
            data.FindProperty("launchSound").objectReferenceValue = ProjectBuildAssets.Get<AudioClip>("Weapon audio/Tank launch");
            data.FindProperty("impactSound").objectReferenceValue = ProjectBuildAssets.Get<AudioClip>("Weapon audio/Explosion 2");
            data.ApplyModifiedPropertiesWithoutUndo();
            root.GetComponent<CircleCollider2D>().radius = .055f;
            var line = root.GetComponent<LineRenderer>(); line.positionCount = 2;
            line.SetPositions(new[] { new Vector3(-.22f, 0), new Vector3(.08f, 0) }); line.widthMultiplier = .09f;
            return ProjectBuildAssets.SavePrefab(root, "Obstacles/TankShell").GetComponent<ObstacleProjectile>();
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static Sprite Import(string reference, string name, Rect rect, Vector2 pivot, bool body)
    {
        string path = ProjectBuildAssets.Path(reference); var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = Ppu; importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
        importer.npotScale = TextureImporterNPOTScale.None; importer.maxTextureSize = 2048;
        importer.filterMode = FilterMode.Bilinear; importer.textureCompression = TextureImporterCompression.Uncompressed;
        var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
        settings.spriteMeshType = body ? SpriteMeshType.Tight : SpriteMeshType.FullRect; importer.SetTextureSettings(settings);
        var factories = new SpriteDataProviderFactories(); factories.Init();
        var provider = factories.GetSpriteEditorDataProviderFromObject(importer); provider.InitSpriteEditorDataProvider();
        var existing = provider.GetSpriteRects().FirstOrDefault(r => r.name == name);
        GUID id = existing != null ? existing.spriteID : GUID.Generate();
        provider.SetSpriteRects(new[] { new SpriteRect { name = name, rect = rect, pivot = pivot, alignment = SpriteAlignment.Custom, spriteID = id } });
        provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(new[] { new SpriteNameFileIdPair(name, id) });
        if (body)
        {
            // An L-shaped render mesh excludes the already-painted gun, while
            // retaining the original PNG pixels, turret, antennas and lower hull.
            // Sprite Editor outlines are expressed in pixels about the rect centre.
            var outline = provider.GetDataProvider<ISpriteOutlineDataProvider>();
            outline.SetOutlines(id, new List<Vector2[]> { new[] { new Vector2(-700,-285), new Vector2(700,-285), new Vector2(700,12),
                new Vector2(212,12), new Vector2(212,285), new Vector2(-700,285) } });
        }
        provider.Apply(); importer.SaveAndReimport();
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Single(s => s.name == name);
    }
}
