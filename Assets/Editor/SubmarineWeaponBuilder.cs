using System;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

public static class SubmarineWeaponBuilder
{
    private static string TorpedoPath => ProjectBuildAssets.Path("Warheads/Torpedo");
    private static string ArtPath => ProjectBuildAssets.Path("Warhead art/Torpedo");

    [MenuItem("Tools/Vehicles/Build War Submarine Torpedo")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Build submarine weapons outside Play Mode.");

        var bomb = ProjectBuildAssets.Get<VehicleWarhead>("Warheads/Bomb");
        var launch = ProjectBuildAssets.Get<AudioClip>("Weapon audio/Torpedo launch");
        string submarinePath = ProjectBuildAssets.Path("Vehicles/War Submarine");
        if (bomb == null || launch == null || string.IsNullOrEmpty(submarinePath))
            throw new InvalidOperationException("Missing bomb, torpedo launch sound or War Submarine prefab.");

        Sprite sprite = ImportArt();
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(TorpedoPath);
        bool isNew = existing == null;
        var root = isNew ? UnityEngine.Object.Instantiate(bomb.gameObject) : PrefabUtility.LoadPrefabContents(TorpedoPath);
        VehicleWarhead torpedo;
        try
        {
            root.name = "Torpedo";
            var art = root.GetComponent<SpriteRenderer>(); art.sprite = sprite; art.flipX = false;
            var projectile = root.GetComponent<VehicleWarhead>();
            var data = new SerializedObject(projectile);
            data.FindProperty("flight").enumValueIndex = (int)VehicleWarhead.Flight.GuidedTorpedo;
            data.FindProperty("launchSound").objectReferenceValue = launch;
            data.FindProperty("fallingSound").objectReferenceValue = null;
            var bombData = new SerializedObject(bomb);
            foreach (string field in new[] { "explosionPrefab", "explosionSound" })
                data.FindProperty(field).objectReferenceValue = bombData.FindProperty(field).objectReferenceValue;
            foreach (string field in new[] { "explosionScale", "explosionVolume" })
                data.FindProperty(field).floatValue = bombData.FindProperty(field).floatValue;
            if (isNew)
            {
                data.FindProperty("launchSpeed").floatValue = 5f;
                data.FindProperty("poweredSpeed").floatValue = 20f;
                data.FindProperty("acceleration").floatValue = 25f;
                data.FindProperty("turnRate").floatValue = 90f;
                data.FindProperty("steeringResponseTime").floatValue = .25f;
                data.FindProperty("lifetime").floatValue = 15f;
                var body = root.GetComponent<Rigidbody2D>(); body.gravityScale = 0f;
                var collider = root.GetComponent<CircleCollider2D>();
                collider.radius = .14f; collider.offset = new Vector2(.78f, 0f);
            }
            data.ApplyModifiedPropertiesWithoutUndo();
            torpedo = ProjectBuildAssets.SavePrefab(root, "Warheads/Torpedo").GetComponent<VehicleWarhead>();
        }
        finally
        {
            if (isNew) UnityEngine.Object.DestroyImmediate(root);
            else PrefabUtility.UnloadPrefabContents(root);
        }

        root = PrefabUtility.LoadPrefabContents(submarinePath);
        try
        {
            var submarine = root.GetComponent<Submarine>();
            if (submarine == null || submarine.Body == null)
                throw new InvalidOperationException("War Submarine needs its Submarine component and hull body.");
            var weapons = root.GetComponent<VehicleWeapons>();
            if (weapons == null) weapons = root.AddComponent<VehicleWeapons>();
            var release = submarine.Body.transform.Find("Torpedo release point");
            if (release == null)
            {
                release = new GameObject("Torpedo release point").transform;
                release.SetParent(submarine.Body.transform, false);
                // Outside the bow, aligned with the center of the lower hull.
                // This empty transform is freely adjustable in the prefab.
                release.localPosition = new Vector3(7.85f, -.52666664f, 0f);
            }
            var data = new SerializedObject(weapons); var primary = data.FindProperty("primary");
            bool empty = primary.FindPropertyRelative("projectile").objectReferenceValue == null;
            primary.FindPropertyRelative("projectile").objectReferenceValue = torpedo;
            primary.FindPropertyRelative("releasePoint").objectReferenceValue = release;
            if (empty) primary.FindPropertyRelative("reloadTime").floatValue = 1.5f;
            data.ApplyModifiedPropertiesWithoutUndo();
            ProjectBuildAssets.SavePrefab(root, "Vehicles/War Submarine");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        Debug.Log("War Submarine equipped: left-click underwater torpedo, bomb explosion visual/sound, no mounted projectile. Existing vehicle and weapon tuning preserved.");
    }

    private static Sprite ImportArt()
    {
        var importer = AssetImporter.GetAtPath(ArtPath) as TextureImporter;
        if (importer == null) throw new InvalidOperationException("Missing torpedo sprite: " + ArtPath);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = 1000f;
        importer.mipmapEnabled = false; importer.alphaIsTransparency = true;
        importer.maxTextureSize = 4096; importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.filterMode = FilterMode.Bilinear; importer.wrapMode = TextureWrapMode.Clamp;
        var factories = new SpriteDataProviderFactories(); factories.Init();
        var provider = factories.GetSpriteEditorDataProviderFromObject(importer); provider.InitSpriteEditorDataProvider();
        var rects = provider.GetSpriteRects();
        if (rects.Length != 1) throw new InvalidOperationException("Expected the supplied single torpedo sprite slice.");
        rects[0].pivot = new Vector2(.5f, .5f); rects[0].alignment = SpriteAlignment.Custom;
        provider.SetSpriteRects(rects);
        provider.Apply(); importer.SaveAndReimport();
        return AssetDatabase.LoadAllAssetsAtPath(ArtPath).OfType<Sprite>().Single();
    }
}
