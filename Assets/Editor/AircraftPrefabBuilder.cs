using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

// Builds from the supplied art and clips; rebuilding preserves existing heli
// tuning and adds/updates only its weapon mounts.
public static class AircraftPrefabBuilder
{
    private static string BigExplosionSheet => ProjectBuildAssets.Path("Explosion art/Big sheet");
    private static string SmallExplosionSheet => ProjectBuildAssets.Path("Explosion art/Small sheet");
    [MenuItem("Tools/Vehicles/Rebuild Aircraft and Weapons")]
    public static void BuildAssets()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Build aircraft outside Play Mode.");
        AssetDatabase.Refresh();
        Material sprites = MakeMaterial("Materials/Aircraft sprites", ProjectAssets.Current.SpriteUnlit, 1);
        Material glow = MakeMaterial("Materials/Jet flame", ProjectBuildAssets.Get<Shader>("Shaders/Lightning glow"), 1.6f);
        Material blast = MakeMaterial("Materials/Explosion", ProjectBuildAssets.Get<Shader>("Shaders/Lightning glow"), 2f);
        Sprite chassis = ImportSprite(ProjectBuildAssets.Path("Aircraft art/Jet chassis"), 200, new Vector2(.5f, .5f), "SuperJetChassis");
        Sprite front = ImportSprite(ProjectBuildAssets.Path("Aircraft art/Front gear"), 200, new Vector2(.5f, .5f));
        Sprite rear = ImportSprite(ProjectBuildAssets.Path("Aircraft art/Rear gear"), 200, new Vector2(.5f, .5f));
        Sprite[] flames = Enumerable.Range(1, 6).Select(i => ImportSprite(ProjectBuildAssets.Path("Afterburner art/" + i), 200, new Vector2(0, .5f))).ToArray();
        Sprite[] explosions = Enumerable.Range(1, 8).Select(i => ImportSprite(ProjectBuildAssets.Path("Explosion art/Frame " + i), 100, new Vector2(.5f, .5f))).ToArray();
        var explosion = BuildExplosion(explosions, blast);
        var bigExplosion = BuildExplosion(ImportExplosionSheet(BigExplosionSheet, 4, 3), blast, "ExplosionBig");
        var smallExplosion = BuildExplosion(ImportExplosionSheet(SmallExplosionSheet, 4, 2), blast, "ExplosionSmall");
        var missile = BuildWarhead("Missile", ProjectBuildAssets.Path("Warhead art/Missile"), VehicleWarhead.Flight.GuidedMissile, 120, 2.5f, 1.5f, explosion, sprites, flames, glow);
        var hellfire = BuildWarhead("Hellfire", ProjectBuildAssets.Path("Warhead art/Hellfire"), VehicleWarhead.Flight.GuidedMissile, 100, 2.2f, 1.4f, explosion, sprites, flames, glow);
        var hydra = BuildWarhead("Hydra", ProjectBuildAssets.Path("Warhead art/Hydra"), VehicleWarhead.Flight.StraightRocket, 45, 1.5f, 1.1f, smallExplosion, sprites, flames, glow);
        var bomb = BuildWarhead("Bomb", ProjectBuildAssets.Path("Warhead art/Bomb"), VehicleWarhead.Flight.GravityBomb, 200, 4f, 3f, bigExplosion, sprites, flames, glow);
        GameObject gear = BuildGear(chassis, front, rear, sprites);
        BuildJet(chassis, flames, gear, missile, bomb, sprites, glow);
        EquipHelicopter(hellfire, hydra);
        AssetDatabase.SaveAssets();
        Debug.Log("AIRCRAFT BUILT: SuperJet, garage-only gear, Missile, Bomb, Hellfire, Hydra and three explosion effects. Add SuperJet.prefab to StageController's vehicles if it is not already listed.");
    }

    [MenuItem("Tools/Vehicles/Rebuild Warhead Afterburners")]
    public static void RebuildWarheadAfterburners()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Build afterburners outside Play Mode.");
        var frames = Enumerable.Range(1, 6).Select(i => AssetDatabase.LoadAllAssetsAtPath(
            ProjectBuildAssets.Path("Afterburner art/" + i)).OfType<Sprite>().Single()).ToArray();
        var material = ProjectBuildAssets.Get<Material>("Materials/Jet flame");
        if (material == null) throw new InvalidOperationException("Missing jet flame material.");
        foreach (string name in new[] { "Missile", "Hellfire", "Hydra" })
        {
            string path = ProjectBuildAssets.Path("Warheads/" + name);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                ConfigureWarheadAfterburner(root, frames, material);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Warhead afterburners rebuilt for Missile, Hellfire and Hydra. Existing flight, damage, audio and explosion settings preserved.");
    }

    private static void ConfigureWarheadAfterburner(GameObject root, Sprite[] frames, Material material)
    {
        var body = root.GetComponent<SpriteRenderer>();
        var child = root.transform.Find("Afterburner");
        if (child == null) { child = new GameObject("Afterburner").transform; child.SetParent(root.transform, false); }
        child.gameObject.layer = root.layer;
        var renderer = child.GetComponent<SpriteRenderer>();
        if (renderer == null) renderer = child.gameObject.AddComponent<SpriteRenderer>();
        renderer.sprite = frames[0]; renderer.sharedMaterial = material; renderer.flipX = true;
        renderer.sortingLayerID = body.sortingLayerID; renderer.sortingOrder = body.sortingOrder - 1; renderer.enabled = false;
        var animation = root.GetComponent<WarheadAfterburner>();
        bool isNew = animation == null;
        if (isNew) animation = root.AddComponent<WarheadAfterburner>();
        Ref(animation, "afterburner", renderer); Frames(animation, "frames", frames);
        if (isNew)
        {
            var settings = new SerializedObject(animation);
            settings.FindProperty("size").vector2Value = new Vector2(body.sprite.bounds.size.x * .7f, body.sprite.bounds.size.y * .55f);
            settings.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    [MenuItem("Tools/Vehicles/Rebuild Weapon Explosions")]
    public static void RebuildWeaponExplosions()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Build explosions outside Play Mode.");
        var blast = ProjectBuildAssets.Get<Material>("Materials/Explosion");
        if (blast == null) throw new InvalidOperationException("Missing explosion material.");
        var original = ProjectBuildAssets.Get<WarheadExplosion>("Explosions/Explosion");
        if (original == null) throw new InvalidOperationException("Missing original missile explosion.");
        var big = BuildExplosion(ImportExplosionSheet(BigExplosionSheet, 4, 3), blast, "ExplosionBig");
        var small = BuildExplosion(ImportExplosionSheet(SmallExplosionSheet, 4, 2), blast, "ExplosionSmall");
        foreach (string name in new[] { "Bomb", "Hydra", "Missile", "Hellfire" })
        {
            string path = ProjectBuildAssets.Path("Warheads/" + name);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Ref(root.GetComponent<VehicleWarhead>(), "explosionPrefab", name == "Bomb" ? big : name == "Hydra" ? small : original);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Weapon explosions rebuilt: bomb uses big, Hydra uses small, Missile/Hellfire use original. Aircraft and projectile tuning preserved.");
    }

    [MenuItem("Tools/Vehicles/Rebuild SuperJet Garage Landing Gear")]
    public static void RebuildJetLandingGear()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Build landing gear outside Play Mode.");
        var chassis = AssetDatabase.LoadAllAssetsAtPath(ProjectBuildAssets.Path("Aircraft art/Jet chassis")).OfType<Sprite>().Single(s => s.name == "SuperJetChassis");
        var front = AssetDatabase.LoadAllAssetsAtPath(ProjectBuildAssets.Path("Aircraft art/Front gear")).OfType<Sprite>().Single();
        var rear = AssetDatabase.LoadAllAssetsAtPath(ProjectBuildAssets.Path("Aircraft art/Rear gear")).OfType<Sprite>().Single();
        BuildGear(chassis, front, rear, ProjectBuildAssets.Get<Material>("Materials/Aircraft sprites"));
        AssetDatabase.SaveAssets();
        Debug.Log("SuperJet garage landing gear rebuilt at the current fuselage sprite scale. Aircraft tuning and artwork imports were preserved.");
    }

    private static Sprite ImportSprite(string path, float ppu, Vector2 pivot, string additionalName = null)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer == null) throw new InvalidOperationException("Missing aircraft art: " + path);
        var image = new Texture2D(2, 2); image.LoadImage(File.ReadAllBytes(path));
        Rect rect = new Rect(0, 0, image.width, image.height); UnityEngine.Object.DestroyImmediate(image);
        importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = ppu; importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp; importer.filterMode = FilterMode.Bilinear;
        importer.maxTextureSize = 4096; importer.textureCompression = TextureImporterCompression.Uncompressed;
        var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings); settings.spriteMeshType = SpriteMeshType.FullRect; importer.SetTextureSettings(settings);
        var factories = new SpriteDataProviderFactories(); factories.Init();
        var provider = factories.GetSpriteEditorDataProviderFromObject(importer); provider.InitSpriteEditorDataProvider();
        var previous = provider.GetSpriteRects().ToList();
        string name = additionalName ?? (previous.Count > 0 ? previous[0].name : Path.GetFileNameWithoutExtension(path));
        SpriteRect entry = previous.FirstOrDefault(s => s.name == name);
        if (entry == null) { entry = new SpriteRect { name = name, spriteID = GUID.Generate() }; previous.Add(entry); }
        entry.rect = rect; entry.pivot = pivot; entry.alignment = SpriteAlignment.Custom;
        provider.SetSpriteRects(previous.ToArray());
        provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(previous.Select(s => new SpriteNameFileIdPair(s.name, s.spriteID)));
        provider.Apply(); importer.SaveAndReimport();
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Single(s => s.name == name);
    }

    private static Material MakeMaterial(string id, Shader shader, float glow)
    {
        string path = ProjectBuildAssets.Path(id);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(shader); ProjectBuildAssets.Create(mat, id); }
        if (mat.HasProperty("_GlowIntensity")) mat.SetFloat("_GlowIntensity", glow);
        EditorUtility.SetDirty(mat); return mat;
    }
    private static SpriteRenderer Picture(Transform parent, string name, Sprite sprite, Vector2 position, Material material, int order = 0, bool flip = false)
    {
        var part = new GameObject(name); part.transform.SetParent(parent, false); part.transform.localPosition = position;
        var renderer = part.AddComponent<SpriteRenderer>(); renderer.sprite = sprite; renderer.sharedMaterial = material;
        renderer.sortingOrder = order; renderer.flipX = flip; return renderer;
    }
    private static void Ref(UnityEngine.Object target, string field, UnityEngine.Object value)
    {
        var data = new SerializedObject(target); data.FindProperty(field).objectReferenceValue = value; data.ApplyModifiedPropertiesWithoutUndo();
    }
    private static void Number(UnityEngine.Object target, string field, float value)
    {
        var data = new SerializedObject(target); data.FindProperty(field).floatValue = value; data.ApplyModifiedPropertiesWithoutUndo();
    }
    private static void Frames(UnityEngine.Object target, string field, Sprite[] frames)
    {
        var data = new SerializedObject(target); var array = data.FindProperty(field); array.arraySize = frames.Length;
        for (int i = 0; i < frames.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Sprite[] ImportExplosionSheet(string path, int columns, int rows)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) throw new InvalidOperationException("Missing explosion sheet: " + path);
        importer.GetSourceTextureWidthAndHeight(out int width, out int height);
        if (width % columns != 0 || height % rows != 0) throw new InvalidOperationException("Explosion sheet does not fit its frame grid: " + path);
        importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = 100; importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp; importer.filterMode = FilterMode.Bilinear;
        importer.maxTextureSize = 4096; importer.textureCompression = TextureImporterCompression.Uncompressed;
        var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect; importer.SetTextureSettings(settings);
        var factories = new SpriteDataProviderFactories(); factories.Init();
        var provider = factories.GetSpriteEditorDataProviderFromObject(importer); provider.InitSpriteEditorDataProvider();
        var previous = provider.GetSpriteRects();
        int cellWidth = width / columns, cellHeight = height / rows;
        var frames = new SpriteRect[columns * rows];
        for (int i = 0; i < frames.Length; i++)
        {
            string name = Path.GetFileNameWithoutExtension(path) + "_" + i;
            var entry = previous.FirstOrDefault(s => s.name == name) ?? new SpriteRect { name = name, spriteID = GUID.Generate() };
            entry.rect = new Rect(i % columns * cellWidth, height - (i / columns + 1) * cellHeight, cellWidth, cellHeight);
            entry.pivot = new Vector2(.5f, .5f); entry.alignment = SpriteAlignment.Custom;
            frames[i] = entry;
        }
        provider.SetSpriteRects(frames);
        provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(frames.Select(s => new SpriteNameFileIdPair(s.name, s.spriteID)));
        provider.Apply(); importer.SaveAndReimport();
        var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s => s.name);
        return frames.Select(f => sprites[f.name]).ToArray();
    }

    private static WarheadExplosion BuildExplosion(Sprite[] frames, Material material, string name = "Explosion")
    {
        var root = new GameObject(name); root.SetActive(false);
        try
        {
            var renderer = root.AddComponent<SpriteRenderer>(); renderer.sprite = frames[0]; renderer.sharedMaterial = material; renderer.sortingOrder = 50;
            var effect = root.AddComponent<WarheadExplosion>(); Frames(effect, "frames", frames);
            root.SetActive(true); return ProjectBuildAssets.SavePrefab(root, "Explosions/" + name).GetComponent<WarheadExplosion>();
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }
    private static VehicleWarhead BuildWarhead(string name, string image, VehicleWarhead.Flight flight, float damage, float radius, float explosionScale, WarheadExplosion explosion, Material material, Sprite[] flames, Material glow)
    {
        Sprite art = ImportSprite(image, name == "Bomb" ? 1000 : 650, new Vector2(.5f,.5f));
        var root = new GameObject(name); root.SetActive(false);
        try
        {
            var renderer = root.AddComponent<SpriteRenderer>(); renderer.sprite = art; renderer.sharedMaterial = material; renderer.flipX = true; renderer.sortingOrder = 8;
            var body = root.AddComponent<Rigidbody2D>(); body.mass = flight == VehicleWarhead.Flight.GravityBomb ? 8 : 2;
            body.gravityScale = flight == VehicleWarhead.Flight.GravityBomb ? 1 : 0; body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous; body.angularDamping = .2f;
            var collider = root.AddComponent<CircleCollider2D>(); collider.isTrigger = true; collider.radius = name == "Bomb" ? .11f : .085f;
            var projectile = root.AddComponent<VehicleWarhead>(); var data = new SerializedObject(projectile); data.FindProperty("flight").enumValueIndex = (int)flight; data.ApplyModifiedPropertiesWithoutUndo();
            Number(projectile,"damage",damage); Number(projectile,"blastRadius",radius); Number(projectile,"explosionScale",explosionScale); Ref(projectile,"explosionPrefab",explosion);
            Number(projectile,"poweredSpeed",name == "Missile" || name == "Hellfire" ? 50 : name == "Hydra" ? 45 : 90);
            Number(projectile,"acceleration",name == "Hellfire" ? 220 : 300);
            Number(projectile,"turnRate",240); Number(projectile,"launchSpeed",flight == VehicleWarhead.Flight.GravityBomb ? 0 : 35);
            string explosionClip = name == "Bomb" ? "1" : name == "Hydra" ? "2" : "3";
            Ref(projectile,"explosionSound",ProjectBuildAssets.Get<AudioClip>("Weapon audio/Explosion " + explosionClip));
            Ref(projectile,"launchSound",name == "Bomb" ? null : ProjectBuildAssets.Get<AudioClip>("Weapon audio/Launch " + (name == "Hydra" ? "1" : "2")));
            Ref(projectile,"fallingSound",name == "Bomb" ? ProjectBuildAssets.Get<AudioClip>("Weapon audio/Bomb falling") : null);
            if (flight != VehicleWarhead.Flight.GravityBomb) ConfigureWarheadAfterburner(root, flames, glow);
            root.SetActive(true); return ProjectBuildAssets.SavePrefab(root, "Warheads/" + name).GetComponent<VehicleWarhead>();
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }
    private static GameObject BuildGear(Sprite chassis, Sprite front, Sprite rear, Material material)
    {
        var root = new GameObject("Garage landing gear");
        try
        {
            // Stations and tire sizes follow the source pixels, so changing the
            // fuselage PPU cannot leave gear floating under the nose or tail.
            float ppu = chassis.pixelsPerUnit;
            float floor = -chassis.rect.height * .455f;
            GearWheel(root.transform, "Front landing gear", front, material,
                new Vector2(chassis.rect.width * .275f, floor + 47f) / ppu,
                new Vector2(55f, 46f), 47f, ppu);
            GearWheel(root.transform, "Rear landing gear", rear, material,
                new Vector2(-chassis.rect.width * .12f, floor + 57f) / ppu,
                new Vector2(97f, 55f), 57f, ppu);
            return ProjectBuildAssets.SavePrefab(root, "Aircraft/Garage gear");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }
    private static void GearWheel(Transform parent, string name, Sprite sprite, Material material,
        Vector2 axle, Vector2 axlePixels, float radiusPixels, float chassisPpu)
    {
        var part = new GameObject(name + " physics"); part.transform.SetParent(parent, false); part.transform.localPosition = axle;
        var body = part.AddComponent<Rigidbody2D>(); body.mass = 5f;
        body.constraints = RigidbodyConstraints2D.FreezeRotation; // Garage tires stay locked.
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        var tire = part.AddComponent<CircleCollider2D>(); tire.radius = radiusPixels / chassisPpu;
        Vector2 hub = (axlePixels - sprite.pivot) / chassisPpu; hub.x = -hub.x;
        var art = Picture(part.transform, name, sprite, -hub, material, -3, true);
        art.transform.localScale = Vector3.one * (sprite.pixelsPerUnit / chassisPpu);
    }
    private static AudioSource Audio(Transform parent, string name)
    {
        var part = new GameObject(name); part.transform.SetParent(parent,false); var source = part.AddComponent<AudioSource>();
        source.playOnAwake = false; source.loop = true; source.spatialBlend = 0; source.dopplerLevel = 0; return source;
    }
    private static void BuildJet(Sprite chassis, Sprite[] frames, GameObject gear, VehicleWarhead missile, VehicleWarhead bomb, Material sprites, Material glow)
    {
        var root = new GameObject("SuperJet"); root.SetActive(false);
        try
        {
            var plane = root.AddComponent<Plane>();
            var renderer = Picture(root.transform,"Fuselage",chassis,Vector2.zero,sprites,0,true);
            var body = renderer.gameObject.AddComponent<Rigidbody2D>(); body.mass = 180; body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous; body.angularDamping = .05f;
            var hull = renderer.gameObject.AddComponent<PolygonCollider2D>(); hull.SetPath(0, Hull(chassis));
            var physics = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(ProjectBuildAssets.Path("Physics/Airframe"));
            if (physics == null) { physics = new PhysicsMaterial2D("Airframe") { friction = .05f, bounciness = .02f }; ProjectBuildAssets.Create(physics,"Physics/Airframe"); }
            hull.sharedMaterial = physics;
            Ref(plane,"body",body); Number(plane,"airborneDragCoefficient",0);
            var name = new SerializedObject(plane); name.FindProperty("vehicleName").stringValue = "SuperJet"; name.ApplyModifiedPropertiesWithoutUndo();
            var flame = Picture(body.transform,"Afterburner",frames[0],new Vector2(-5.53f,-.43f),glow,-1,true); flame.enabled = false;
            var visuals = root.AddComponent<PlaneVisuals>(); Ref(visuals,"afterburner",flame); Frames(visuals,"afterburnerFrames",frames); Ref(visuals,"garageLandingGearPrefab",gear);
            var audio = root.AddComponent<PlaneAudio>();
            Ref(audio,"idleSound",ProjectBuildAssets.Get<AudioClip>("Aircraft audio/Idle"));
            Ref(audio,"afterburnerSound",ProjectBuildAssets.Get<AudioClip>("Aircraft audio/Afterburner"));
            Ref(audio,"idleSource",Audio(body.transform,"Jet idle audio")); Ref(audio,"afterburnerSource",Audio(body.transform,"Jet afterburner audio"));
            var weapons = root.AddComponent<VehicleWeapons>();
            Mount(weapons,"primary",body.transform,"Missile hardpoint",missile,new Vector2(.5f,-1.03f),1.1f);
            Mount(weapons,"secondary",body.transform,"Bomb bay",bomb,new Vector2(-1f,-1.08f),1.5f);
            root.SetActive(true); ProjectBuildAssets.SavePrefab(root,"Vehicles/SuperJet");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }
    private static Vector2[] Hull(Sprite sprite)
    {
        var image = new Texture2D(2,2); image.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite)));
        var pixels = image.GetPixels32(); var points = new List<Vector2>();
        for (int y=0;y<image.height;y+=6)
        {
            int first=image.width,last=-1;
            for(int x=0;x<image.width;x++) if(pixels[y*image.width+x].a>96) { first=Mathf.Min(first,x);last=x; }
            if(last<first) continue;
            points.Add(new Vector2((image.width*.5f-first)/sprite.pixelsPerUnit,(y-image.height*.5f)/sprite.pixelsPerUnit));
            points.Add(new Vector2((image.width*.5f-last)/sprite.pixelsPerUnit,(y-image.height*.5f)/sprite.pixelsPerUnit));
        }
        UnityEngine.Object.DestroyImmediate(image); return ObstacleFractureGeometry.ConvexHull(points).ToArray();
    }
    private static void Mount(VehicleWeapons weapons, string field, Transform body, string label, VehicleWarhead projectile, Vector2 releasePoint, float reload)
    {
        Transform old = body.Find(label); if(old!=null) UnityEngine.Object.DestroyImmediate(old.gameObject);
        var mount = new GameObject(label); mount.transform.SetParent(body,false);
        var release = new GameObject("Release point"); release.transform.SetParent(mount.transform,false); release.transform.localPosition = releasePoint;
        var data = new SerializedObject(weapons); var slot = data.FindProperty(field);
        slot.FindPropertyRelative("projectile").objectReferenceValue = projectile;
        slot.FindPropertyRelative("releasePoint").objectReferenceValue = release.transform;
        slot.FindPropertyRelative("reloadTime").floatValue = reload;
        data.ApplyModifiedPropertiesWithoutUndo();
    }
    private static void EquipHelicopter(VehicleWarhead hellfire, VehicleWarhead hydra)
    {
        string path = ProjectBuildAssets.Path("Vehicles/Attack Heli");
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var heli = root.GetComponent<Helicopter>(); var weapons = root.GetComponent<VehicleWeapons>(); if(weapons==null) weapons=root.AddComponent<VehicleWeapons>();
            Mount(weapons,"primary",heli.Body.transform,"Hellfire hardpoint",hellfire,new Vector2(-.5f,-1.08f),1f);
            Mount(weapons,"secondary",heli.Body.transform,"Hydra hardpoint",hydra,new Vector2(1.55f,-.8f),.2f);
            PrefabUtility.SaveAsPrefabAsset(root,path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
}
