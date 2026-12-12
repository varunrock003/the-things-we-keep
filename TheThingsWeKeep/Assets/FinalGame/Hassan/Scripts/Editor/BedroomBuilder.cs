using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds everything in Assets/FinalGame/Hassan in one go: import settings, materials,
/// the prefabs and the Bedroom_Hassan test scene.
/// </summary>
/// <remarks>
/// Run it from <b>Tools > Hassan > Build Bedroom (All)</b>. It overwrites what it made last time,
/// so any hand edits to the scene or prefabs get lost on a rebuild. It never touches shared
/// scripts, other scenes or project settings.
/// Batch mode: <c>-executeMethod BedroomBuilder.BuildAllBatch</c>.
/// </remarks>
public static class BedroomBuilder
{
    public const string Root = "Assets/FinalGame/Hassan";
    const string MatDir = Root + "/Materials";
    const string GenMatDir = Root + "/Materials/Generated";
    const string PrefabDir = Root + "/Prefabs";
    const string SceneDir = Root + "/Scenes";
    const string SettingsDir = Root + "/Settings";
    const string ModelDir = Root + "/Models";
    const string TexDir = Root + "/Textures";
    const string AudioDir = Root + "/Audio";
    public const string ScenePath = SceneDir + "/Bedroom_Hassan.unity";

    const float SpiritHeight = 1.1f;

    static readonly Dictionary<string, Material> matCache = new Dictionary<string, Material>();


    [MenuItem("Tools/Hassan/Build Bedroom (All)")]
    public static void BuildAllMenu()
    {
        if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Build Bedroom",
                "Rebuild Bedroom_Hassan.unity and Hassan's prefabs? Manual changes to them will be lost.",
                "Rebuild", "Cancel"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        BuildAll();
    }

    /// <summary>Entry point for batch mode.</summary>
    public static void BuildAllBatch()
    {
        BuildAll();
    }

    /// <summary>Runs every build step in order.</summary>
    public static void BuildAll()
    {
        matCache.Clear();
        EnsureFolders();
        ConfigureImports();
        AssetDatabase.Refresh();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var fxPrefab = BuildMemoryFX();
        var spiritPrefab = BuildSpiritEffects();
        var audioPrefab = BuildHouseAudio();
        var hudPrefab = BuildHUD();
        var boxPrefab = BuildMusicBox();
        var roomPrefab = BuildRoom(boxPrefab, fxPrefab);

        BuildScene(scene, roomPrefab, spiritPrefab, audioPrefab, hudPrefab);
        AssetDatabase.SaveAssets();
        Debug.Log("[BedroomBuilder] Done: " + ScenePath);
    }

    /// <summary>Builds a Linux player of the test scene. I use it for the auto test and FPS numbers.</summary>
    public static void BuildTestPlayerBatch()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-bedroomPlayerOut");
        string output = i >= 0 ? args[i + 1] : "Builds/BedroomTest/BedroomTest.x86_64";
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = output,
            target = BuildTarget.StandaloneLinux64,
            options = BuildOptions.None
        });
        Debug.Log("[BedroomBuilder] Player build: " + report.summary.result + " -> " + output);
    }


    static void EnsureFolders()
    {
        foreach (var dir in new[] { MatDir, GenMatDir, MatDir + "/FX", PrefabDir, SceneDir, SettingsDir })
        {
            if (AssetDatabase.IsValidFolder(dir)) continue;
            string parent = Path.GetDirectoryName(dir).Replace('\\', '/');
            AssetDatabase.CreateFolder(parent, Path.GetFileName(dir));
        }
    }

    static void ConfigureImports()
    {
        // Normal maps, plus alpha for the symbol and FX textures.
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ModelDir, TexDir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) continue;
            bool changed = false;
            if (path.Contains("_nor_gl") && ti.textureType != TextureImporterType.NormalMap)
            {
                ti.textureType = TextureImporterType.NormalMap;
                changed = true;
            }
            if ((path.Contains("/Symbols/") || path.Contains("/FX/")) && (!ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Clamp))
            {
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.mipmapEnabled = true;
                changed = true;
            }
            if (changed) ti.SaveAndReimport();
        }

        // Long loops stay compressed. Short sounds get decompressed so they play instantly.
        foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioDir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var ai = AssetImporter.GetAtPath(path) as AudioImporter;
            if (ai == null) continue;
            bool longClip = path.Contains("bgm") || path.Contains("ambience") || path.Contains("melody") || path.Contains("loop");
            var s = ai.defaultSampleSettings;
            var want = longClip ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            if (s.loadType != want || ai.forceToMono != true)
            {
                s.loadType = want;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = longClip ? 0.6f : 0.8f;
                ai.defaultSampleSettings = s;
                ai.forceToMono = true;
                ai.SaveAndReimport();
            }
        }

        // Swap the FBX materials for URP ones made here.
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { ModelDir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var mi = AssetImporter.GetAtPath(path) as ModelImporter;
            if (mi == null) continue;
            string folder = Path.GetDirectoryName(path).Replace('\\', '/');
            bool changed = false;
            if (mi.importAnimation) { mi.importAnimation = false; changed = true; }
            if (mi.importCameras || mi.importLights) { mi.importCameras = false; mi.importLights = false; changed = true; }
            if (!mi.isReadable) { mi.isReadable = true; changed = true; } // surface placement reads vertices
            var names = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().Select(m => m.name)
                .Concat(mi.GetExternalObjectMap().Keys.Where(k => k.type == typeof(Material)).Select(k => k.name))
                .Distinct().ToList();
            foreach (string matName in names)
            {
                Material mat = ModelMaterial(folder, matName);
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), matName);
                if (mi.GetExternalObjectMap().TryGetValue(id, out var existing) && existing == mat) continue;
                mi.AddRemap(id, mat);
                changed = true;
            }
            if (changed) mi.SaveAndReimport();
        }
    }

    static Material ModelMaterial(string folder, string matName)
    {
        string path = GenMatDir + "/M_" + matName + ".mat";
        if (matName.EndsWith("_glass"))
            return SaveMat(path, LitTransparent(new Color(0.85f, 0.92f, 1f, 0.12f), 0.95f));
        Texture2D diff = FindTex(folder, matName + "_diff_1k");
        Texture2D nor = FindTex(folder, matName + "_nor_gl_1k");
        float smooth = matName.Contains("mirror") ? 0.75f : matName.Contains("pillow") || matName.Contains("bed") ? 0.15f : 0.4f;
        return SaveMat(path, Lit(Color.white, diff, nor, smooth, 0f));
    }

    static Texture2D FindTex(string folder, string baseName)
    {
        foreach (var ext in new[] { ".jpg", ".png" })
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/" + baseName + ext);
            if (t != null) return t;
        }
        return null;
    }


    static Shader LitShader => Shader.Find("Universal Render Pipeline/Lit");
    static Shader UnlitShader => Shader.Find("Universal Render Pipeline/Unlit");
    static Shader ParticleShader => Shader.Find("Universal Render Pipeline/Particles/Unlit");

    static Material Lit(Color color, Texture2D baseMap = null, Texture2D normal = null, float smooth = 0.4f, float metal = 0f, Vector2? tiling = null)
    {
        var m = new Material(LitShader);
        m.SetColor("_BaseColor", color);
        if (baseMap != null) m.SetTexture("_BaseMap", baseMap);
        if (normal != null)
        {
            m.SetTexture("_BumpMap", normal);
            m.EnableKeyword("_NORMALMAP");
        }
        if (tiling.HasValue)
        {
            m.SetTextureScale("_BaseMap", tiling.Value);
            m.SetTextureScale("_BumpMap", tiling.Value);
        }
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", metal);
        return m;
    }

    static Material WithEmission(Material m, Color hdr)
    {
        m.SetColor("_EmissionColor", hdr);
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        return m;
    }

    static void MakeTransparent(Material m)
    {
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
    }

    static Material LitTransparent(Color color, float smooth)
    {
        var m = Lit(color, null, null, smooth, 0f);
        MakeTransparent(m);
        return m;
    }

    static Material UnlitTransparent(Texture2D tex, Color color)
    {
        var m = new Material(UnlitShader);
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", color);
        MakeTransparent(m);
        return m;
    }

    static Material UnlitOpaque(Texture2D tex, Color color)
    {
        var m = new Material(UnlitShader);
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", color);
        return m;
    }

    /// <summary>Additive particle material. HDR colours make it bloom.</summary>
    static Material ParticleAdditive(Texture2D tex, Color hdr)
    {
        var m = new Material(ParticleShader);
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", hdr);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 2f); // Additive
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.One);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        return m;
    }

    static Material SaveMat(string path, Material m)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
        {
            existing.shader = m.shader;
            existing.CopyPropertiesFromMaterial(m);
            existing.shaderKeywords = m.shaderKeywords;
            existing.renderQueue = m.renderQueue;
            existing.SetOverrideTag("RenderType", m.GetTag("RenderType", false));
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(m);
            return existing;
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Material Mat(string name, System.Func<Material> make)
    {
        if (matCache.TryGetValue(name, out var cached) && cached != null) return cached;
        var m = SaveMat(MatDir + "/" + name + ".mat", make());
        matCache[name] = m;
        return m;
    }

    static Texture2D Tex(string rel) => AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/" + rel);
    static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/" + name + ".wav");

    static Texture2D[] SymbolIcons() => new[]
    {
        Tex("Symbols/symbol_moon.png"), Tex("Symbols/symbol_star.png"), Tex("Symbols/symbol_sun.png"),
        Tex("Symbols/symbol_heart.png"), Tex("Symbols/symbol_cloud.png")
    };

    static Material MFloor => Mat("Mat_Bedroom_WoodFloor", () => Lit(new Color(0.92f, 0.86f, 0.8f), Tex("wood_floor/wood_floor_diff_1k.jpg"), Tex("wood_floor/wood_floor_nor_gl_1k.jpg"), 0.45f, 0f, new Vector2(3.7f, 3.1f)));
    static Material MWall(Vector2 tiling)
    {
        string key = "Mat_Bedroom_Wall_" + Mathf.RoundToInt(tiling.x * 10) + "x" + Mathf.RoundToInt(tiling.y * 10);
        return Mat("Generated/" + key, () => Lit(new Color(1f, 0.93f, 0.8f), Tex("plastered_wall_04/plastered_wall_04_diff_1k.jpg"), Tex("plastered_wall_04/plastered_wall_04_nor_gl_1k.jpg"), 0.12f, 0f, tiling));
    }
    static Material MTrim => Mat("Mat_Bedroom_TrimPaint", () => Lit(new Color(0.95f, 0.91f, 0.82f), null, null, 0.4f));
    static Material MDoor => Mat("Mat_Bedroom_DoorPaint", () => Lit(new Color(0.93f, 0.88f, 0.78f), null, Tex("wood_floor/wood_floor_nor_gl_1k.jpg"), 0.35f, 0f, new Vector2(0.6f, 1.2f)));
    static Material MBrass => Mat("Mat_Bedroom_Brass", () => Lit(new Color(0.85f, 0.64f, 0.3f), null, null, 0.72f, 1f));
    static Material MDarkWood => Mat("Mat_MusicBox_Wood", () => Lit(new Color(0.62f, 0.36f, 0.26f), Tex("wood_floor/wood_floor_diff_1k.jpg"), Tex("wood_floor/wood_floor_nor_gl_1k.jpg"), 0.65f, 0f, new Vector2(0.25f, 0.25f)));
    static Material MVelvet => Mat("Mat_MusicBox_Velvet", () => Lit(new Color(0.45f, 0.08f, 0.12f), null, null, 0.2f));
    static Material MBlanket => Mat("Mat_Bedroom_Blanket", () => Lit(new Color(1f, 0.92f, 0.88f), Tex("fabric_pattern_07/fabric_pattern_07_col_1_1k.jpg"), Tex("fabric_pattern_07/fabric_pattern_07_nor_gl_1k.jpg"), 0.15f, 0f, new Vector2(2f, 1f)));
    static Material MCurtain => Mat("Mat_Bedroom_Curtain", () => Lit(new Color(0.95f, 0.72f, 0.66f), Tex("fabric_pattern_07/fabric_pattern_07_col_1_1k.jpg"), Tex("fabric_pattern_07/fabric_pattern_07_nor_gl_1k.jpg"), 0.1f, 0f, new Vector2(0.6f, 3f)));
    static Material MRug => Mat("Mat_Bedroom_Rug", () => Lit(new Color(0.78f, 0.5f, 0.45f), Tex("fabric_pattern_07/fabric_pattern_07_col_1_1k.jpg"), Tex("fabric_pattern_07/fabric_pattern_07_nor_gl_1k.jpg"), 0.05f, 0f, new Vector2(4f, 3f)));
    static Material MCeramic => Mat("Mat_Lamp_Ceramic", () => Lit(new Color(0.55f, 0.72f, 0.78f), null, null, 0.8f));
    static Material MShade => Mat("Mat_Lamp_Shade", () => WithEmission(Lit(new Color(1f, 0.93f, 0.8f), Tex("fabric_pattern_07/fabric_pattern_07_col_1_1k.jpg"), null, 0.1f, 0f, new Vector2(1f, 0.5f)), new Color(0.08f, 0.06f, 0.04f)));
    static Material MGlass => Mat("Mat_Bedroom_WindowGlass", () => LitTransparent(new Color(0.8f, 0.88f, 1f, 0.12f), 0.95f));
    static Material MSky => Mat("Mat_Bedroom_EveningSky", () => UnlitOpaque(Tex("FX/window_evening_sky.png"), new Color(1.25f, 1.15f, 1.1f)));
    static Material MDecal => Mat("Mat_Symbol_Decal", () => UnlitTransparent(Tex("Symbols/symbol_moon.png"), Color.white));
    static Material MSlot => Mat("Mat_MusicBox_Slot", () => UnlitTransparent(Tex("Symbols/symbol_slot_empty.png"), new Color(0.3f, 0.25f, 0.2f, 0.5f)));
    static Material MToyRed => Mat("Mat_Toy_Red", () => Lit(new Color(0.78f, 0.2f, 0.16f), null, null, 0.55f));
    static Material MToyBlue => Mat("Mat_Toy_Blue", () => Lit(new Color(0.22f, 0.42f, 0.75f), null, null, 0.55f));
    static Material MToyYellow => Mat("Mat_Toy_Yellow", () => Lit(new Color(0.95f, 0.78f, 0.25f), null, null, 0.55f));
    static Material MBedWood => Mat("Mat_Bedroom_BedWood", () => Lit(new Color(0.95f, 0.72f, 0.55f), Tex("wood_floor/wood_floor_diff_1k.jpg"), Tex("wood_floor/wood_floor_nor_gl_1k.jpg"), 0.5f, 0f, new Vector2(0.4f, 0.4f)));
    static Material MSheet => Mat("Mat_Bedroom_Sheet", () => Lit(new Color(0.97f, 0.95f, 0.9f), null, Tex("fabric_pattern_07/fabric_pattern_07_nor_gl_1k.jpg"), 0.12f, 0f, new Vector2(3f, 3f)));
    static Material MQuilt => Mat("Mat_Bedroom_Quilt", () => Lit(new Color(0.72f, 0.82f, 0.98f), Tex("fabric_pattern_07/fabric_pattern_07_col_1_1k.jpg"), Tex("fabric_pattern_07/fabric_pattern_07_nor_gl_1k.jpg"), 0.12f, 0f, new Vector2(1.5f, 0.6f)));
    static Material MSpiritCore => Mat("Mat_Spirit_Core", () => WithEmission(Lit(new Color(0.75f, 0.95f, 1f), null, null, 0.9f), new Color(0.45f, 1.6f, 2.2f)));

    static Material PSoft(string name, Color hdr) => Mat("FX/" + name, () => ParticleAdditive(Tex("FX/fx_soft_dot.png"), hdr));
    static Material PSpark(string name, Color hdr) => Mat("FX/" + name, () => ParticleAdditive(Tex("FX/fx_sparkle.png"), hdr));


    static GameObject Node(string name, Transform parent, Vector3 localPos, Vector3? euler = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        if (euler.HasValue) go.transform.localEulerAngles = euler.Value;
        return go;
    }

    static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat,
        Vector3? euler = null, bool collider = false, ShadowCastingMode shadows = ShadowCastingMode.On)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        if (euler.HasValue) go.transform.localEulerAngles = euler.Value;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = shadows;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static GameObject Box(string name, Transform parent, Vector3 center, Vector3 size, Material mat, bool collider = true,
        ShadowCastingMode shadows = ShadowCastingMode.On)
        => Prim(PrimitiveType.Cube, name, parent, center, size, mat, null, collider, shadows);

    static GameObject Quad(string name, Transform parent, Vector3 pos, Vector3 euler, Vector2 size, Material mat)
    {
        var q = Prim(PrimitiveType.Quad, name, parent, pos, new Vector3(size.x, size.y, 1f), mat, euler, false, ShadowCastingMode.Off);
        q.GetComponent<Renderer>().receiveShadows = false;
        return q;
    }

    /// <summary>Wall slab with the plaster tiled at the same size on every wall.</summary>
    static GameObject Wall(string name, Transform parent, Vector3 center, Vector3 size)
    {
        float along = Mathf.Max(size.x, size.z);
        var tiling = new Vector2(Mathf.Max(0.2f, Mathf.Round(along / 1.6f * 10f) / 10f), Mathf.Max(0.2f, Mathf.Round(size.y / 1.6f * 10f) / 10f));
        return Box(name, parent, center, size, MWall(tiling));
    }

    static string ModelPath(string model) => ModelDir + "/" + model + "/" + model + ".fbx";

    /// <summary>Spawns a model, turns and scales it, then stands it on <paramref name="pos"/>.</summary>
    static GameObject PlaceModel(string model, Transform parent, Vector3 pos, float yaw, float scale = 1f, string name = null, bool collider = true)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath(model));
        if (asset == null) { Debug.LogError("Model not found: " + model); return new GameObject(model + "_MISSING"); }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
        go.name = name ?? model;
        go.transform.localScale = go.transform.localScale * scale;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * asset.transform.localRotation; // keep the FBX root rotation
        go.transform.localPosition = Vector3.zero;
        Bounds b = WorldBounds(go);
        Vector3 target = parent.TransformPoint(pos);
        go.transform.position += new Vector3(target.x - b.center.x, target.y - b.min.y, target.z - b.center.z);
        foreach (var r in go.GetComponentsInChildren<Renderer>())
            if (r.sharedMaterials.Any(m => m != null && m.name.EndsWith("_glass")))
                r.shadowCastingMode = ShadowCastingMode.Off;
        if (collider) AddBoxCollider(go);
        GameObjectUtility.SetStaticEditorFlags(go, 0);
        return go;
    }

    static Bounds WorldBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>().Where(r => !(r is ParticleSystemRenderer)).ToArray();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static void AddBoxCollider(GameObject go)
    {
        var t = go.transform;
        bool first = true;
        Bounds local = default;
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = t.InverseTransformPoint(mf.transform.TransformPoint(corner));
                if (first) { local = new Bounds(p, Vector3.zero); first = false; }
                else local.Encapsulate(p);
            }
        }
        var bc = go.AddComponent<BoxCollider>();
        bc.center = local.center;
        bc.size = local.size;
    }

    /// <summary>
    /// Height of the top of <paramref name="go"/> at a point, so things can stand on furniture.
    /// It raycasts down onto temporary mesh colliders and keeps the highest hit.
    /// </summary>
    static float TopY(GameObject go, Vector3 world, float radius)
    {
        var temp = new List<MeshCollider>();
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            if (mf.sharedMesh != null)
            {
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                temp.Add(mc);
            }
        Physics.SyncTransforms();
        float best = float.NegativeInfinity;
        for (int ix = -1; ix <= 1; ix++)
            for (int iz = -1; iz <= 1; iz++)
            {
                var origin = new Vector3(world.x + ix * radius * 0.5f, 10f, world.z + iz * radius * 0.5f);
                foreach (var hit in Physics.RaycastAll(origin, Vector3.down, 20f))
                    if (hit.collider is MeshCollider hc && temp.Contains(hc) && hit.point.y > best)
                        best = hit.point.y;
            }
        foreach (var mc in temp) Object.DestroyImmediate(mc);
        return float.IsNegativeInfinity(best) ? WorldBounds(go).max.y : best;
    }

    /// <summary>Material for my own artwork. The models only came with a placeholder poster.</summary>
    static Material ArtMat(string name, string tex) => Mat(name, () => Lit(Color.white, Tex(tex), null, 0.25f));

    /// <summary>Swaps every "_artwork" material under <paramref name="go"/> for <paramref name="art"/>.</summary>
    static void SetArtwork(GameObject go, Material art)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            var mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] != null && mats[i].name.Contains("_artwork")) { mats[i] = art; changed = true; }
            if (changed) r.sharedMaterials = mats;
        }
    }

    static void NoCollider(GameObject go)
    {
        foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
    }


    static void Set(Object target, string prop, object value)
    {
        var so = new SerializedObject(target);
        var p = so.FindProperty(prop);
        if (p == null) { Debug.LogError("Property not found: " + target.GetType().Name + "." + prop); return; }
        switch (value)
        {
            case null: p.objectReferenceValue = null; break;
            case Object o: p.objectReferenceValue = o; break;
            case float f: p.floatValue = f; break;
            case int i when p.propertyType == SerializedPropertyType.Enum: p.enumValueIndex = i; break;
            case int i: p.intValue = i; break;
            case bool b: p.boolValue = b; break;
            case string s: p.stringValue = s; break;
            case Color c: p.colorValue = c; break;
            case Vector3 v: p.vector3Value = v; break;
            case Bounds bo: p.boundsValue = bo; break;
            case Object[] arr:
                p.arraySize = arr.Length;
                for (int k = 0; k < arr.Length; k++) p.GetArrayElementAtIndex(k).objectReferenceValue = arr[k];
                break;
            default: Debug.LogError("Unsupported value for " + prop); break;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static AudioSource Source2D(GameObject go, float volume = 1f)
    {
        var a = go.AddComponent<AudioSource>();
        a.playOnAwake = false;
        a.spatialBlend = 0f;
        a.volume = volume;
        return a;
    }

    static PossessableObject Possessable(GameObject go, string objectName, string verbName)
    {
        var p = go.AddComponent<PossessableObject>();
        p.objectName = objectName;
        p.verbName = verbName;
        p.onVerbUsed = new UnityEvent();
        return p;
    }

    static GameObject SavePrefab(GameObject go, string name)
    {
        string path = PrefabDir + "/" + name + ".prefab";
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }


    static ParticleSystem Particles(string name, Transform parent, Material mat, bool loop, bool world, int maxParticles)
    {
        var go = Node(name, parent, Vector3.zero);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = loop;
        main.playOnAwake = loop;
        main.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
        main.maxParticles = maxParticles;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.1f;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.sortMode = ParticleSystemSortMode.YoungestInFront;
        return ps;
    }

    static ParticleSystem.MinMaxGradient FadeGradient(Color a, Color b, float peak = 0.15f)
    {
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, peak), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
        return new ParticleSystem.MinMaxGradient(g);
    }

    static ParticleSystem.MinMaxCurve Curve(params float[] timeValue)
    {
        var keys = new List<Keyframe>();
        for (int i = 0; i < timeValue.Length; i += 2) keys.Add(new Keyframe(timeValue[i], timeValue[i + 1]));
        return new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(keys.ToArray()));
    }


    static GameObject BuildMemoryFX()
    {
        var root = new GameObject("PF_MemoryRecoveryFX");
        var gold = new Color(1f, 0.82f, 0.45f);
        var white = new Color(1f, 0.97f, 0.85f);

        var flash = Particles("Flash", root.transform, PSoft("FX_Memory_Flash", new Color(3f, 2.3f, 1.2f, 1f)), false, true, 2);
        {
            var m = flash.main; m.duration = 1f; m.startLifetime = 0.9f; m.startSpeed = 0f; m.startSize = 2.4f; m.startColor = gold;
            var e = flash.emission; e.rateOverTime = 0f; e.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            var s = flash.sizeOverLifetime; s.enabled = true; s.size = Curve(0f, 0.25f, 0.25f, 1f, 1f, 1.3f);
            var c = flash.colorOverLifetime; c.enabled = true; c.color = FadeGradient(white, gold, 0.1f);
        }
        var ring = Particles("Ring", root.transform, Mat("FX/FX_Memory_Ring", () => ParticleAdditive(Tex("FX/fx_soft_ring.png"), new Color(2.5f, 1.9f, 0.9f, 1f))), false, true, 2);
        {
            var m = ring.main; m.duration = 1f; m.startLifetime = 1.1f; m.startSpeed = 0f; m.startSize = 3.2f; m.startColor = gold;
            var e = ring.emission; e.rateOverTime = 0f; e.SetBursts(new[] { new ParticleSystem.Burst(0.05f, 1) });
            var s = ring.sizeOverLifetime; s.enabled = true; s.size = Curve(0f, 0.08f, 1f, 1f);
            var c = ring.colorOverLifetime; c.enabled = true; c.color = FadeGradient(white, gold, 0.05f);
        }
        var sparks = Particles("Sparks", root.transform, PSpark("FX_Memory_Sparks", new Color(2.6f, 2f, 1f, 1f)), false, true, 80);
        {
            var m = sparks.main; m.duration = 1f; m.startLifetime = new ParticleSystem.MinMaxCurve(1f, 1.8f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3f); m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            m.startColor = new ParticleSystem.MinMaxGradient(gold, white); m.gravityModifier = -0.08f;
            var e = sparks.emission; e.rateOverTime = 0f; e.SetBursts(new[] { new ParticleSystem.Burst(0f, 60) });
            var sh = sparks.shape; sh.radius = 0.12f;
            var lv = sparks.limitVelocityOverLifetime; lv.enabled = true; lv.limit = 0.4f; lv.dampen = 0.12f;
            var c = sparks.colorOverLifetime; c.enabled = true; c.color = FadeGradient(white, gold, 0.02f);
            var s = sparks.sizeOverLifetime; s.enabled = true; s.size = Curve(0f, 1f, 1f, 0.2f);
        }
        var motes = Particles("FloatingMotes", root.transform, PSoft("FX_Memory_Motes", new Color(2.2f, 1.7f, 0.8f, 1f)), true, true, 90);
        {
            var m = motes.main; m.playOnAwake = false; m.duration = 1f; m.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3.2f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.12f); m.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
            m.startColor = new ParticleSystem.MinMaxGradient(gold, white);
            var e = motes.emission; e.rateOverTime = 24f;
            var sh = motes.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.55f; sh.rotation = new Vector3(90f, 0f, 0f);
            var v = motes.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(0f, 0f); v.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            v.y = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            var n = motes.noise; n.enabled = true; n.strength = 0.25f; n.frequency = 0.6f;
            var c = motes.colorOverLifetime; c.enabled = true; c.color = FadeGradient(white, gold, 0.2f);
        }
        var lightGo = Node("Glow", root.transform, new Vector3(0f, 0.2f, 0f));
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Point; light.color = new Color(1f, 0.8f, 0.5f); light.range = 4.5f; light.intensity = 0f;
        light.shadows = LightShadows.None; light.enabled = false;

        var audio = Source2D(root, 0.9f);
        var fx = root.AddComponent<MemoryRecoveryFX>();
        Set(fx, "flash", flash); Set(fx, "ring", ring); Set(fx, "sparks", sparks); Set(fx, "motes", motes);
        Set(fx, "glowLight", light); Set(fx, "audioSource", audio); Set(fx, "recoveredClip", Clip("memory_recovered"));
        return SavePrefab(root, "PF_MemoryRecoveryFX");
    }


    static GameObject BuildSpiritEffects()
    {
        var root = new GameObject("PF_SpiritEffects");
        var cyan = new Color(0.55f, 0.92f, 1f);
        var white = new Color(0.92f, 1f, 1f);

        var core = Prim(PrimitiveType.Sphere, "Core", root.transform, Vector3.zero, Vector3.one * 0.26f, MSpiritCore, null, false, ShadowCastingMode.Off);
        core.GetComponent<Renderer>().receiveShadows = false;

        var halo = Particles("Halo", root.transform, PSoft("FX_Spirit_Halo", new Color(0.9f, 1.8f, 2.3f, 1f)), true, false, 8);
        {
            var m = halo.main; m.startLifetime = 0.9f; m.startSpeed = 0f; m.startSize = 0.95f; m.startColor = new Color(0.55f, 0.92f, 1f, 0.45f);
            var e = halo.emission; e.rateOverTime = 6f;
            var sh = halo.shape; sh.enabled = false;
            var s = halo.sizeOverLifetime; s.enabled = true; s.size = Curve(0f, 0.8f, 1f, 1.15f);
            var c = halo.colorOverLifetime; c.enabled = true; c.color = FadeGradient(white, cyan, 0.3f);
        }
        var aura = Particles("AuraWisps", root.transform, PSpark("FX_Spirit_Wisps", new Color(1.1f, 2f, 2.6f, 1f)), true, true, 60);
        {
            var m = aura.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.7f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f); m.startColor = new ParticleSystem.MinMaxGradient(cyan, white);
            var e = aura.emission; e.rateOverTime = 18f;
            var sh = aura.shape; sh.radius = 0.2f; sh.radiusThickness = 0.2f;
            var v = aura.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.Local;
            v.orbitalY = new ParticleSystem.MinMaxCurve(1.2f, 1.2f);
            v.x = new ParticleSystem.MinMaxCurve(0f, 0f); v.z = new ParticleSystem.MinMaxCurve(0f, 0f); v.y = new ParticleSystem.MinMaxCurve(0.12f, 0.12f);
            var n = aura.noise; n.enabled = true; n.strength = 0.2f; n.frequency = 1.2f;
            var c = aura.colorOverLifetime; c.enabled = true; c.color = FadeGradient(white, cyan, 0.2f);
            var s = aura.sizeOverLifetime; s.enabled = true; s.size = Curve(0f, 0.6f, 0.3f, 1f, 1f, 0.1f);
        }

        var trailGo = Node("Trail", root.transform, Vector3.zero);
        var trail = trailGo.AddComponent<TrailRenderer>();
        trail.sharedMaterial = Mat("FX/FX_Spirit_Trail", () => ParticleAdditive(Tex("FX/fx_trail.png"), new Color(0.8f, 1.6f, 2.1f, 1f)));
        trail.time = 0.55f;
        trail.minVertexDistance = 0.04f;
        trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.22f), new Keyframe(1f, 0f));
        var tg = new Gradient();
        tg.SetKeys(new[] { new GradientColorKey(white, 0f), new GradientColorKey(cyan, 1f) },
            new[] { new GradientAlphaKey(0.55f, 0f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = tg;
        trail.textureMode = LineTextureMode.Stretch;
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.receiveShadows = false;

        var lightGo = Node("SpiritLight", root.transform, Vector3.zero);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Point; light.color = new Color(0.5f, 0.88f, 1f); light.range = 3f; light.intensity = 1.6f; light.shadows = LightShadows.None;

        var burst = Particles("PossessBurst", root.transform, PSpark("FX_Spirit_Burst", new Color(1.2f, 2.2f, 2.8f, 1f)), false, true, 50);
        {
            var m = burst.main; m.duration = 0.5f; m.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.2f); m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            m.startColor = new ParticleSystem.MinMaxGradient(cyan, white);
            var e = burst.emission; e.rateOverTime = 0f; e.SetBursts(new[] { new ParticleSystem.Burst(0f, 36) });
            var lv = burst.limitVelocityOverLifetime; lv.enabled = true; lv.limit = 0.3f; lv.dampen = 0.2f;
            var c = burst.colorOverLifetime; c.enabled = true; c.color = FadeGradient(white, cyan, 0.02f);
        }
        var release = Particles("ReleaseBurst", root.transform, PSoft("FX_Spirit_Release", new Color(0.9f, 1.8f, 2.4f, 1f)), false, true, 40);
        {
            var m = release.main; m.duration = 0.5f; m.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.7f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.6f); m.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            m.startColor = new ParticleSystem.MinMaxGradient(cyan, white);
            var e = release.emission; e.rateOverTime = 0f; e.SetBursts(new[] { new ParticleSystem.Burst(0f, 26) });
            var sh = release.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.15f; sh.rotation = new Vector3(90f, 0f, 0f);
            var c = release.colorOverLifetime; c.enabled = true; c.color = FadeGradient(white, cyan, 0.02f);
        }
        var objAura = Particles("PossessedObjectAura", root.transform, PSpark("FX_Spirit_ObjectAura", new Color(1f, 2f, 2.6f, 1f)), true, true, 40);
        {
            var m = objAura.main; m.playOnAwake = false; m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.3f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.1f); m.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
            m.startColor = new ParticleSystem.MinMaxGradient(cyan, white);
            var e = objAura.emission; e.rateOverTime = 20f;
            var sh = objAura.shape; sh.radius = 0.3f; sh.radiusThickness = 0f;
            var v = objAura.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(0f, 0f); v.z = new ParticleSystem.MinMaxCurve(0f, 0f); v.y = new ParticleSystem.MinMaxCurve(0.2f, 0.2f);
            var c = objAura.colorOverLifetime; c.enabled = true; c.color = FadeGradient(white, cyan, 0.25f);
        }

        var tetherGo = Node("Tether", root.transform, Vector3.zero);
        var tether = tetherGo.AddComponent<LineRenderer>();
        tether.sharedMaterial = Mat("FX/FX_Spirit_Tether", () => ParticleAdditive(Tex("FX/fx_trail.png"), new Color(1.2f, 2.2f, 2.8f, 1f)));
        tether.positionCount = 2;
        tether.useWorldSpace = true;
        tether.widthMultiplier = 0.12f;
        tether.textureMode = LineTextureMode.Stretch;
        tether.startColor = white; tether.endColor = cyan;
        tether.shadowCastingMode = ShadowCastingMode.Off;
        tether.receiveShadows = false;
        tether.enabled = false;

        var audio = Source2D(root, 0.7f);
        var fx = root.AddComponent<SpiritEffects>();
        Set(fx, "core", core.transform); Set(fx, "coreRenderer", core.GetComponent<Renderer>()); Set(fx, "glowLight", light);
        Set(fx, "aura", aura); Set(fx, "halo", halo); Set(fx, "trail", trail); Set(fx, "possessBurst", burst); Set(fx, "releaseBurst", release);
        Set(fx, "objectAura", objAura); Set(fx, "tether", tether); Set(fx, "sfxSource", audio);
        Set(fx, "possessClip", Clip("spirit_possess")); Set(fx, "releaseClip", Clip("spirit_release"));
        return SavePrefab(root, "PF_SpiritEffects");
    }


    static GameObject BuildHouseAudio()
    {
        var root = new GameObject("PF_HouseAudio");
        var music = Source2D(Node("Music", root.transform, Vector3.zero), 0f);
        var ambience = Source2D(Node("Ambience", root.transform, Vector3.zero), 0f);
        music.loop = ambience.loop = true;
        music.priority = 64;
        var ctrl = root.AddComponent<HouseAudioController>();
        Set(ctrl, "musicSource", music); Set(ctrl, "ambienceSource", ambience);
        Set(ctrl, "musicClip", Clip("bgm_nostalgic_loop")); Set(ctrl, "ambienceClip", Clip("ambience_room_loop"));

        Source2D(root, 0.8f);
        var sfx = root.AddComponent<SfxPlayer>();
        Set(sfx, "possessClip", Clip("spirit_possess")); Set(sfx, "releaseClip", Clip("spirit_release"));
        Set(sfx, "interactClip", Clip("interact_click")); Set(sfx, "incorrectClip", Clip("puzzle_incorrect"));
        Set(sfx, "successClip", Clip("puzzle_success")); Set(sfx, "memoryClip", Clip("memory_recovered"));
        Set(sfx, "doorClip", Clip("door_open"));
        return SavePrefab(root, "PF_HouseAudio");
    }

    static GameObject BuildHUD()
    {
        var root = new GameObject("PF_BedroomHUD");
        var hud = root.AddComponent<BedroomHUD>();
        Set(hud, "symbolIcons", SymbolIcons());
        return SavePrefab(root, "PF_BedroomHUD");
    }


    static GameObject BuildMusicBox()
    {
        var root = new GameObject("PF_MusicBox");
        var body = Node("Body", root.transform, Vector3.zero);
        const float w = 0.32f, h = 0.13f, d = 0.22f;
        var wood = MDarkWood; var brass = MBrass;

        Box("Base", body.transform, new Vector3(0f, 0.012f + h / 2f, 0f), new Vector3(w, h, d), wood, false);
        Box("TrimBottom", body.transform, new Vector3(0f, 0.016f, 0f), new Vector3(w + 0.012f, 0.012f, d + 0.012f), brass, false);
        Box("TrimTop", body.transform, new Vector3(0f, 0.012f + h - 0.004f, 0f), new Vector3(w + 0.008f, 0.008f, d + 0.008f), brass, false);
        for (int i = 0; i < 4; i++)
        {
            float x = (i % 2 == 0 ? -1 : 1) * (w / 2f - 0.02f), z = (i < 2 ? -1 : 1) * (d / 2f - 0.02f);
            Prim(PrimitiveType.Sphere, "Foot" + i, body.transform, new Vector3(x, 0.012f, z), Vector3.one * 0.026f, brass);
        }
        // Front plate with the three slots and the dial.
        float fz = -d / 2f - 0.002f;
        Box("FrontPlate", body.transform, new Vector3(-0.035f, 0.012f + h * 0.52f, fz + 0.001f), new Vector3(0.21f, 0.075f, 0.004f), brass, false);
        var slots = new Renderer[3];
        for (int i = 0; i < 3; i++)
        {
            float x = -0.1f + i * 0.065f;
            Prim(PrimitiveType.Cylinder, "SlotBezel" + i, body.transform, new Vector3(x, 0.012f + h * 0.52f, fz - 0.002f), new Vector3(0.058f, 0.002f, 0.058f), MVelvet, new Vector3(90f, 0f, 0f));
            slots[i] = Quad("Slot" + i, body.transform, new Vector3(x, 0.012f + h * 0.52f, fz - 0.0045f), Vector3.zero, new Vector2(0.05f, 0.05f), MSlot).GetComponent<Renderer>();
        }
        var knob = Node("DialKnob", body.transform, new Vector3(0.112f, 0.012f + h * 0.52f, fz - 0.003f));
        Prim(PrimitiveType.Cylinder, "DialRing", knob.transform, Vector3.zero, new Vector3(0.07f, 0.004f, 0.07f), brass, new Vector3(90f, 0f, 0f));
        for (int i = 0; i < 5; i++)
        {
            float a = i * 72f * Mathf.Deg2Rad;
            Box("Notch" + i, knob.transform, new Vector3(Mathf.Sin(a) * 0.03f, Mathf.Cos(a) * 0.03f, -0.004f), new Vector3(0.004f, 0.008f, 0.003f), MVelvet, false);
        }
        var dial = Quad("DialWindow", body.transform, new Vector3(0.112f, 0.012f + h * 0.52f, fz - 0.0075f), Vector3.zero, new Vector2(0.046f, 0.046f), MSlot).GetComponent<Renderer>();

        // Lid hinges at the back.
        var hinge = Node("LidHinge", body.transform, new Vector3(0f, 0.012f + h, d / 2f));
        Box("Lid", hinge.transform, new Vector3(0f, 0.018f, -d / 2f), new Vector3(w + 0.01f, 0.036f, d + 0.01f), wood, false);
        Box("LidTrim", hinge.transform, new Vector3(0f, 0.003f, -d / 2f), new Vector3(w + 0.016f, 0.008f, d + 0.016f), brass, false);
        Prim(PrimitiveType.Cylinder, "LidInlay", hinge.transform, new Vector3(0f, 0.037f, -d / 2f), new Vector3(0.12f, 0.002f, 0.08f), brass);
        Quad("LidLining", hinge.transform, new Vector3(0f, -0.001f, -d / 2f), new Vector3(-90f, 0f, 0f), new Vector2(w - 0.02f, d - 0.02f), MVelvet);

        // Inside: velvet, cylinder, comb and the dancer.
        Box("InnerVelvet", body.transform, new Vector3(0f, 0.012f + h - 0.012f, 0f), new Vector3(w - 0.02f, 0.004f, d - 0.02f), MVelvet, false);
        var cylinder = Prim(PrimitiveType.Cylinder, "PinnedCylinder", body.transform, new Vector3(-0.05f, 0.012f + h - 0.002f, 0.055f), new Vector3(0.04f, 0.07f, 0.04f), brass, new Vector3(0f, 0f, 90f));
        Box("Comb", body.transform, new Vector3(-0.05f, 0.012f + h - 0.004f, 0.02f), new Vector3(0.13f, 0.004f, 0.03f), brass, false);
        var dancer = Node("Dancer", body.transform, new Vector3(0.07f, 0.012f + h - 0.02f, 0.0f));
        Prim(PrimitiveType.Cylinder, "Stand", dancer.transform, new Vector3(0f, 0.01f, 0f), new Vector3(0.006f, 0.01f, 0.006f), brass);
        Prim(PrimitiveType.Cylinder, "Skirt", dancer.transform, new Vector3(0f, 0.025f, 0f), new Vector3(0.04f, 0.004f, 0.04f), Mat("Mat_MusicBox_Dancer", () => Lit(new Color(1f, 0.75f, 0.8f), null, null, 0.4f)));
        Prim(PrimitiveType.Capsule, "Body", dancer.transform, new Vector3(0f, 0.04f, 0f), new Vector3(0.014f, 0.016f, 0.014f), Mat("Mat_MusicBox_Dancer", null));
        Prim(PrimitiveType.Sphere, "Head", dancer.transform, new Vector3(0f, 0.062f, 0f), Vector3.one * 0.013f, MCeramic);

        var key = Node("WindKey", body.transform, new Vector3(w / 2f + 0.006f, 0.012f + h * 0.5f, 0.03f));
        Prim(PrimitiveType.Cylinder, "Shaft", key.transform, new Vector3(0.008f, 0f, 0f), new Vector3(0.008f, 0.008f, 0.008f), brass, new Vector3(0f, 0f, 90f));
        Box("Handle", key.transform, new Vector3(0.018f, 0f, 0f), new Vector3(0.004f, 0.05f, 0.016f), brass, false);

        var fxAnchor = Node("FXAnchor", root.transform, new Vector3(0f, 0.22f, 0f));
        var collider = root.AddComponent<BoxCollider>();
        collider.center = new Vector3(0f, 0.09f, 0f);
        collider.size = new Vector3(w + 0.04f, 0.18f, d + 0.04f);

        var sfx = Source2D(root, 0.9f);
        var melody = Source2D(root, 1f);
        melody.spatialBlend = 0.25f;
        melody.priority = 32;

        Possessable(root, "Music Box", "Press symbol");
        root.AddComponent<MusicBoxPuzzle>();
        var ctrl = root.AddComponent<MusicBoxController>();
        Set(ctrl, "possessMessage", "Grandmother's music box. Its lid is locked by a dial of five symbols.");
        Set(ctrl, "symbolIcons", SymbolIcons());
        Set(ctrl, "emptySlotIcon", Tex("Symbols/symbol_slot_empty.png"));
        Set(ctrl, "slotRenderers", slots);
        Set(ctrl, "dialRenderer", dial);
        Set(ctrl, "dialKnob", knob.transform);
        Set(ctrl, "lidHinge", hinge.transform);
        Set(ctrl, "cylinder", cylinder.transform);
        Set(ctrl, "cylinderAxis", Vector3.up);
        Set(ctrl, "windKey", key.transform);
        Set(ctrl, "dancer", dancer.transform);
        Set(ctrl, "shakeTarget", body.transform);
        Set(ctrl, "fxAnchor", fxAnchor.transform);
        Set(ctrl, "sfxSource", sfx);
        Set(ctrl, "melodySource", melody);
        Set(ctrl, "melodyClip", Clip("musicbox_melody"));
        Set(ctrl, "turnClip", Clip("symbol_select"));
        Set(ctrl, "pressClip", Clip("interact_click"));
        Set(ctrl, "wrongClip", Clip("puzzle_incorrect"));
        Set(ctrl, "solvedClip", Clip("puzzle_success"));
        return SavePrefab(root, "PF_MusicBox");
    }


    static GameObject BuildRoom(GameObject boxPrefab, GameObject fxPrefab)
    {
        var root = new GameObject("PF_BedroomRoom");
        var t = root.transform;

        // Inside is x -3 to 3, z -2.5 to 2.5 and 2.7 m high. The front (-z) is open for the camera.
        var arch = Node("Architecture", t, Vector3.zero).transform;
        Box("Floor", arch, new Vector3(0f, -0.05f, 0f), new Vector3(6.3f, 0.1f, 5.3f), MFloor);
        const float H = 2.7f, T = 0.15f;
        Wall("BackWall", arch, new Vector3(0f, H / 2f, 2.5f + T / 2f), new Vector3(6.3f, H, T));
        // Right wall has the window at z -0.9 to 0.5, y 0.9 to 2.1.
        float rx = 3f + T / 2f;
        Wall("RightWall_Back", arch, new Vector3(rx, H / 2f, (0.5f + 2.65f) / 2f), new Vector3(T, H, 2.15f));
        Wall("RightWall_Front", arch, new Vector3(rx, H / 2f, (-2.65f - 0.9f) / 2f), new Vector3(T, H, 1.75f));
        Wall("RightWall_UnderWindow", arch, new Vector3(rx, 0.45f, -0.2f), new Vector3(T, 0.9f, 1.4f));
        Wall("RightWall_OverWindow", arch, new Vector3(rx, (2.1f + H) / 2f, -0.2f), new Vector3(T, H - 2.1f, 1.4f));
        // Left wall has the doorway at z -1.9 to -0.9, 2.1 m high.
        float lx = -3f - T / 2f;
        Wall("LeftWall_Back", arch, new Vector3(lx, H / 2f, (-0.9f + 2.65f) / 2f), new Vector3(T, H, 3.55f));
        Wall("LeftWall_Front", arch, new Vector3(lx, H / 2f, (-2.65f - 1.9f) / 2f), new Vector3(T, H, 0.75f));
        Wall("LeftWall_OverDoor", arch, new Vector3(lx, (2.1f + H) / 2f, -1.4f), new Vector3(T, H - 2.1f, 1.0f));
        // Invisible ceiling so the evening sun only comes in through the window.
        Box("CeilingShadowCaster", arch, new Vector3(0f, H + 0.05f, 0f), new Vector3(6.3f, 0.1f, 5.3f), MTrim, false, ShadowCastingMode.ShadowsOnly);
        Box("Baseboard_Back", arch, new Vector3(0f, 0.06f, 2.49f), new Vector3(6f, 0.12f, 0.025f), MTrim, false);
        Box("Baseboard_Right", arch, new Vector3(2.99f, 0.06f, 0f), new Vector3(0.025f, 0.12f, 5f), MTrim, false);
        Box("Baseboard_LeftBack", arch, new Vector3(-2.99f, 0.06f, 0.8f), new Vector3(0.025f, 0.12f, 3.4f), MTrim, false);
        Box("Baseboard_LeftFront", arch, new Vector3(-2.99f, 0.06f, -2.2f), new Vector3(0.025f, 0.12f, 0.6f), MTrim, false);
        Box("CrownMoulding_Back", arch, new Vector3(0f, H - 0.04f, 2.48f), new Vector3(6f, 0.08f, 0.04f), MTrim, false);
        Box("CrownMoulding_Right", arch, new Vector3(2.98f, H - 0.04f, 0f), new Vector3(0.04f, 0.08f, 5f), MTrim, false);
        Box("CrownMoulding_Left", arch, new Vector3(-2.98f, H - 0.04f, 0f), new Vector3(0.04f, 0.08f, 5f), MTrim, false);
        Box("FrontEdge_Floor", arch, new Vector3(0f, 0.005f, -2.62f), new Vector3(6.3f, 0.11f, 0.06f), MDarkWood, false);

        BuildWindow(arch);
        var door = BuildDoor(t);

        var furn = Node("Furniture", t, Vector3.zero).transform;
        var nightstand = PlaceModel("ClassicNightstand_01", furn, new Vector3(-0.98f, 0f, 2.26f), 180f, 1f, "Nightstand");
        var dresser = PlaceModel("painted_wooden_cabinet", furn, new Vector3(1.85f, 0f, 2.17f), 180f, 1f, "Dresser");
        var shelves = PlaceModel("painted_wooden_shelves", furn, new Vector3(-2.8f, 0f, 1.45f), 90f, 1f, "Bookshelf");
        PlaceModel("vintage_wooden_drawer_01", furn, new Vector3(-2.56f, 0f, 0.1f), 90f, 0.85f, "ChestOfDrawers");
        PlaceModel("Rockingchair_01", furn, new Vector3(2.15f, 0f, -1.55f), -40f, 1f, "RockingChair");
        PlaceModel("wicker_basket_02", furn, new Vector3(2.62f, 0f, -0.35f), -70f, 1.1f, "WickerBasket");
        PlaceModel("ornate_mirror_01", furn, new Vector3(1.85f, 1.48f, 2.485f), 180f, 1f, "Mirror", false);
        var smallPicture = PlaceModel("hanging_picture_frame_01", furn, new Vector3(-2.985f, 1.45f, 1.45f), 90f, 0.6f, "SmallPicture", false);
        SetArtwork(smallPicture, ArtMat("Mat_Art_Meadow", "Art/painting_meadow.png"));

        float bedTop = BuildBed(furn, new Vector3(0.2f, 0f, 1.455f));

        float standTop = TopY(nightstand, new Vector3(-0.98f, 0f, 2.26f), 0.2f);
        PlaceModel("alarm_clock_01", furn, new Vector3(-0.8f, standTop, 2.22f), 200f, 1f, "AlarmClock", false);

        float dresserTop = TopY(dresser, new Vector3(1.85f, 0f, 2.17f), 0.3f);
        var photo = PlaceModel("standing_picture_frame_01", furn, new Vector3(2.32f, dresserTop, 2.25f), 160f, 1f, "FamilyPhoto", false);
        SetArtwork(photo, ArtMat("Mat_Art_FamilyPhoto", "Art/photo_family_sepia.png"));

        float shelfTop = TopY(shelves, new Vector3(-2.8f, 0f, 1.45f), 0.15f);
        PlaceModel("book_encyclopedia_set_01", furn, new Vector3(-2.8f, shelfTop, 1.45f), 90f, 0.75f, "Books", false);

        Box("Rug", furn, new Vector3(-0.35f, 0.006f, -0.55f), new Vector3(2.6f, 0.012f, 1.8f), MRug, false).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        var blocks = Node("ToyBlocks", furn, new Vector3(0.45f, 0f, -1.15f)).transform;
        Box("Block_Red", blocks, new Vector3(0f, 0.05f, 0f), Vector3.one * 0.1f, MToyRed);
        Box("Block_Blue", blocks, new Vector3(0.13f, 0.05f, 0.04f), Vector3.one * 0.1f, MToyBlue).transform.localEulerAngles = new Vector3(0f, 25f, 0f);
        Box("Block_Yellow", blocks, new Vector3(0.06f, 0.15f, 0.02f), Vector3.one * 0.1f, MToyYellow).transform.localEulerAngles = new Vector3(0f, -15f, 0f);
        Prim(PrimitiveType.Sphere, "Ball", furn, new Vector3(1.55f, 0.09f, -1.05f), Vector3.one * 0.18f, MToyRed, null, true);

        var inter = Node("Interactables", t, Vector3.zero).transform;
        var roomSfx = Source2D(root, 0.8f);

        var lamp = BuildLamp(inter, new Vector3(-1.08f, standTop, 2.26f), out SymbolClue moonClue);
        var diary = BuildDiary(inter, new Vector3(0.6f, bedTop, 1.02f));
        var painting = BuildPainting(inter, new Vector3(2.995f, 1.98f, 1.5f), out SymbolClue starClue);
        var toy = BuildToy(inter, new Vector3(-0.95f, 0.012f, -0.7f), out SymbolClue sunClue);

        var box = (GameObject)PrefabUtility.InstantiatePrefab(boxPrefab, inter);
        box.name = "MusicBox";
        box.transform.localPosition = new Vector3(1.78f, dresserTop, 2.1f);
        box.transform.localEulerAngles = new Vector3(0f, -8f, 0f);

        var fx = (GameObject)PrefabUtility.InstantiatePrefab(fxPrefab, t);
        fx.name = "MemoryRecoveryFX";
        fx.transform.localPosition = box.transform.localPosition + Vector3.up * 0.4f;
        Set(box.GetComponent<MusicBoxController>(), "memoryFx", fx.GetComponent<MemoryRecoveryFX>());

        foreach (var clue in new[] { moonClue, starClue, sunClue })
        {
            Set(clue, "sfxSource", roomSfx);
            Set(clue, "revealClip", Clip("symbol_reveal"));
        }

        var objectives = root.AddComponent<BedroomObjectives>();
        Set(objectives, "diary", diary);
        Set(objectives, "clues", new Object[] { moonClue, starClue, sunClue });
        Set(objectives, "puzzle", box.GetComponent<MusicBoxPuzzle>());
        Set(objectives, "roomBounds", new Bounds(new Vector3(0f, 1.3f, 0f), new Vector3(5.9f, 3f, 4.9f)));

        var controller = root.AddComponent<BedroomRoomController>();
        Set(controller, "puzzle", box.GetComponent<MusicBoxPuzzle>());
        Set(controller, "objectives", objectives);
        Set(controller, "verbs", new Object[] { diary, painting, toy, box.GetComponent<MusicBoxController>() });
        Set(controller, "lamp", lamp);
        Set(controller, "clues", new Object[] { moonClue, starClue, sunClue });
        Set(controller, "door", door);

        string path = PrefabDir + "/PF_BedroomRoom.prefab";
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    /// <summary>Builds a kid's single bed and returns the height of the top of the duvet.</summary>
    static float BuildBed(Transform parent, Vector3 centre)
    {
        var bed = Node("Bed", parent, centre).transform;
        const float halfW = 0.55f, headZ = 0.985f, footZ = -0.985f;
        var wood = MBedWood;
        Box("Headboard", bed, new Vector3(0f, 0.6f, headZ), new Vector3(1.1f, 0.8f, 0.05f), wood, false);
        Box("HeadboardRail", bed, new Vector3(0f, 1.03f, headZ), new Vector3(1.18f, 0.06f, 0.08f), wood, false);
        Box("Footboard", bed, new Vector3(0f, 0.4f, footZ), new Vector3(1.1f, 0.5f, 0.05f), wood, false);
        Box("FootboardRail", bed, new Vector3(0f, 0.67f, footZ), new Vector3(1.18f, 0.05f, 0.08f), wood, false);
        for (int side = -1; side <= 1; side += 2)
        {
            Prim(PrimitiveType.Cylinder, "HeadPost", bed, new Vector3(side * halfW, 0.55f, headZ), new Vector3(0.07f, 0.55f, 0.07f), wood);
            Prim(PrimitiveType.Sphere, "HeadFinial", bed, new Vector3(side * halfW, 1.13f, headZ), Vector3.one * 0.09f, wood);
            Prim(PrimitiveType.Cylinder, "FootPost", bed, new Vector3(side * halfW, 0.36f, footZ), new Vector3(0.07f, 0.36f, 0.07f), wood);
            Prim(PrimitiveType.Sphere, "FootFinial", bed, new Vector3(side * halfW, 0.75f, footZ), Vector3.one * 0.08f, wood);
            Box("SideRail", bed, new Vector3(side * halfW, 0.3f, 0f), new Vector3(0.05f, 0.16f, 1.95f), wood, false);
            Box("DuvetDrape", bed, new Vector3(side * 0.56f, 0.47f, -0.3f), new Vector3(0.02f, 0.3f, 1.35f), MBlanket, false);
        }
        Box("Mattress", bed, new Vector3(0f, 0.47f, 0f), new Vector3(1.02f, 0.2f, 1.9f), MSheet, false);
        Box("Duvet", bed, new Vector3(0f, 0.6f, -0.3f), new Vector3(1.12f, 0.07f, 1.35f), MBlanket, false);
        Box("DuvetFold", bed, new Vector3(0f, 0.625f, 0.4f), new Vector3(1.12f, 0.06f, 0.16f), MSheet, false);
        float top = 0.635f;
        PlaceModel("throw_pillows_01", bed, new Vector3(0f, 0.565f, 0.68f), 180f, 0.85f, "Pillows", false);
        var quilt = Box("FoldedQuilt", bed, new Vector3(0f, top + 0.03f, -0.72f), new Vector3(1.0f, 0.06f, 0.4f), MQuilt, false);
        quilt.transform.localEulerAngles = new Vector3(0f, 3f, 0f);
        var col = bed.gameObject.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.38f, 0f);
        col.size = new Vector3(1.2f, 0.76f, 2.0f);
        return centre.y + top;
    }

    static void BuildWindow(Transform arch)
    {
        var win = Node("Window", arch, Vector3.zero).transform;
        Box("Sill", win, new Vector3(2.93f, 0.88f, -0.2f), new Vector3(0.2f, 0.05f, 1.6f), MTrim, false);
        Box("FrameTop", win, new Vector3(2.98f, 2.13f, -0.2f), new Vector3(0.06f, 0.07f, 1.56f), MTrim, false);
        Box("FrameLeft", win, new Vector3(2.98f, 1.5f, -0.93f), new Vector3(0.06f, 1.3f, 0.07f), MTrim, false);
        Box("FrameRight", win, new Vector3(2.98f, 1.5f, 0.53f), new Vector3(0.06f, 1.3f, 0.07f), MTrim, false);
        Box("BarVertical", win, new Vector3(3.075f, 1.5f, -0.2f), new Vector3(0.04f, 1.2f, 0.035f), MTrim, false, ShadowCastingMode.On);
        Box("BarHorizontal", win, new Vector3(3.075f, 1.55f, -0.2f), new Vector3(0.04f, 0.035f, 1.4f), MTrim, false, ShadowCastingMode.On);
        Quad("Glass", win, new Vector3(3.07f, 1.5f, -0.2f), new Vector3(0f, 90f, 0f), new Vector2(1.4f, 1.2f), MGlass);
        Quad("EveningSky", win, new Vector3(3.17f, 1.5f, -0.2f), new Vector3(0f, 90f, 0f), new Vector2(1.6f, 1.4f), MSky);
        // A few offset strips read as pleated curtains from the camera.
        Prim(PrimitiveType.Cylinder, "CurtainRod", win, new Vector3(2.9f, 2.42f, -0.2f), new Vector3(0.03f, 1.25f, 0.03f), MBrass, new Vector3(90f, 0f, 0f));
        for (int side = 0; side < 2; side++)
        {
            float zStart = side == 0 ? -1.42f : 0.42f;
            for (int i = 0; i < 5; i++)
            {
                float z = zStart + i * 0.11f;
                float x = 2.9f - (i % 2) * 0.035f;
                var strip = Box("Curtain" + (side == 0 ? "L" : "R") + i, win, new Vector3(x, 1.4f, z), new Vector3(0.03f, 2.0f, 0.13f), MCurtain, false);
                strip.transform.localEulerAngles = new Vector3(0f, (i % 2 == 0 ? 12f : -12f), 0f);
            }
        }
    }

    static BedroomDoor BuildDoor(Transform t)
    {
        var doorRoot = Node("Doorway", t, Vector3.zero).transform;
        Box("JambBack", doorRoot, new Vector3(-2.98f, 1.06f, -0.86f), new Vector3(0.05f, 2.12f, 0.08f), MTrim, false);
        Box("JambFront", doorRoot, new Vector3(-2.98f, 1.06f, -1.94f), new Vector3(0.05f, 2.12f, 0.08f), MTrim, false);
        Box("Head", doorRoot, new Vector3(-2.98f, 2.14f, -1.4f), new Vector3(0.05f, 0.08f, 1.16f), MTrim, false);
        Box("Threshold", doorRoot, new Vector3(-3.075f, 0.01f, -1.4f), new Vector3(0.16f, 0.02f, 1.0f), MDarkWood, false);
        // Hinged at the back jamb so it swings out into the hallway.
        var hinge = Node("DoorHinge", doorRoot, new Vector3(-3.13f, 0f, -0.92f)).transform;
        Box("DoorLeaf", hinge, new Vector3(0f, 1.03f, -0.48f), new Vector3(0.045f, 2.05f, 0.95f), MDoor, true);
        Box("PanelUpper", hinge, new Vector3(0.028f, 1.5f, -0.48f), new Vector3(0.01f, 0.7f, 0.7f), MDoor, false);
        Box("PanelLower", hinge, new Vector3(0.028f, 0.55f, -0.48f), new Vector3(0.01f, 0.7f, 0.7f), MDoor, false);
        Prim(PrimitiveType.Sphere, "Knob", hinge, new Vector3(0.05f, 1.0f, -0.86f), Vector3.one * 0.06f, MBrass);
        Prim(PrimitiveType.Sphere, "KnobOutside", hinge, new Vector3(-0.05f, 1.0f, -0.86f), Vector3.one * 0.06f, MBrass);

        var door = doorRoot.gameObject.AddComponent<BedroomDoor>();
        var src = Source2D(doorRoot.gameObject, 0.8f);
        Set(door, "hinge", hinge);
        Set(door, "openAngle", 95f);
        Set(door, "sfxSource", src);
        Set(door, "openClip", Clip("door_open"));
        return door;
    }

    static LampRevealVerb BuildLamp(Transform parent, Vector3 pos, out SymbolClue moonClue)
    {
        var lamp = Node("BedsideLamp", parent, pos);
        var t = lamp.transform;
        Prim(PrimitiveType.Cylinder, "Base", t, new Vector3(0f, 0.012f, 0f), new Vector3(0.14f, 0.012f, 0.14f), MBrass);
        Prim(PrimitiveType.Sphere, "Body", t, new Vector3(0f, 0.1f, 0f), new Vector3(0.15f, 0.17f, 0.15f), MCeramic);
        Prim(PrimitiveType.Cylinder, "Stem", t, new Vector3(0f, 0.24f, 0f), new Vector3(0.018f, 0.07f, 0.018f), MBrass);
        var shade = Prim(PrimitiveType.Cylinder, "Shade", t, new Vector3(0f, 0.36f, 0f), new Vector3(0.3f, 0.09f, 0.3f), MShade, null, false, ShadowCastingMode.Off);
        Prim(PrimitiveType.Cylinder, "ShadeTrim", t, new Vector3(0f, 0.272f, 0f), new Vector3(0.305f, 0.004f, 0.305f), MBrass, null, false, ShadowCastingMode.Off);
        var lightGo = Node("LampLight", t, new Vector3(0f, 0.34f, 0f));
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.78f, 0.52f);
        light.range = 4.5f;
        light.intensity = 0f;
        light.shadows = LightShadows.Soft;
        light.shadowStrength = 0.8f;
        light.enabled = false;
        var collider = lamp.AddComponent<BoxCollider>();
        collider.center = new Vector3(0f, 0.22f, 0f);
        collider.size = new Vector3(0.32f, 0.44f, 0.32f);

        // Glow paint moon on the wall behind the lamp.
        var clueGo = Node("MoonClue", t, Vector3.zero);
        var decal = Quad("MoonDecal", clueGo.transform, Vector3.zero, Vector3.zero, new Vector2(0.34f, 0.34f), MDecal);
        decal.transform.position = new Vector3(pos.x + 0.05f, 1.62f, 2.488f);
        decal.transform.eulerAngles = new Vector3(0f, 0f, -12f);
        moonClue = SymbolClueOn(clueGo, BedroomSymbol.Moon, decal, "Moon",
            "In the lamplight, a crescent moon painted in glowing ink appears on the wall.", new Color(1.2f, 1.6f, 2.2f, 1f), 0.4f);

        Possessable(lamp, "Bedside Lamp", "Reveal");
        var switchSrc = Source2D(lamp, 0.9f);
        var buzzSrc = Source2D(lamp, 0f);
        buzzSrc.loop = true;
        var verb = lamp.AddComponent<LampRevealVerb>();
        Set(verb, "lampLight", light);
        Set(verb, "hiddenMessage", decal);
        Set(verb, "shadeRenderer", shade.GetComponent<Renderer>());
        Set(verb, "onIntensity", 4f);
        Set(verb, "fadeTime", 0.8f);
        Set(verb, "debugResetKey", false);
        Set(verb, "switchSource", switchSrc);
        Set(verb, "switchOnClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/lamp_switch_on.wav"));
        Set(verb, "switchOffClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/lamp_switch_off.wav"));
        Set(verb, "buzzSource", buzzSrc);
        Set(verb, "buzzVolume", 0.18f);
        buzzSrc.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/lamp_buzz_loop.wav");
        UnityEventTools.AddPersistentListener(verb.onRevealed, moonClue.Discover);
        UnityEventTools.AddPersistentListener(verb.onReset, moonClue.HideClue);
        return verb;
    }

    static SymbolClue SymbolClueOn(GameObject go, BedroomSymbol symbol, GameObject decal, string iconName, string message, Color glow, float delay)
    {
        var mat = Mat("Mat_Symbol_" + iconName, () => UnlitTransparent(Tex("Symbols/symbol_" + iconName.ToLower() + ".png"), Color.white));
        decal.GetComponent<Renderer>().sharedMaterial = mat;
        var clue = go.AddComponent<SymbolClue>();
        Set(clue, "symbol", (int)symbol);
        Set(clue, "discoveryMessage", message);
        Set(clue, "decal", decal.GetComponent<Renderer>());
        Set(clue, "glowColor", glow);
        Set(clue, "revealDelay", delay);
        return clue;
    }

    static DiaryReadVerb BuildDiary(Transform parent, Vector3 pos)
    {
        var diary = Node("Diary", parent, pos);
        var closed = Node("Closed", diary.transform, Vector3.zero);
        var open = Node("Open", diary.transform, Vector3.zero);
        var closedModel = PlaceModel("binder_notebook", closed.transform, Vector3.zero, 0f, 0.55f, "Notebook", false);
        var openModel = PlaceModel("binder_notebook", open.transform, Vector3.zero, 0f, 0.55f, "Notebook", false);
        // The FBX has an open and a closed notebook side by side, so keep one in each and re-centre.
        foreach (var r in closedModel.GetComponentsInChildren<Renderer>()) if (r.name == "binder_notebook") r.gameObject.SetActive(false);
        foreach (var r in openModel.GetComponentsInChildren<Renderer>()) if (r.name == "binder_notebook_closed") r.gameObject.SetActive(false);
        Recentre(closedModel, diary.transform.position);
        Recentre(openModel, diary.transform.position);
        diary.transform.localEulerAngles = new Vector3(0f, 18f, 0f);
        var col = diary.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.02f, 0f);
        col.size = new Vector3(0.3f, 0.05f, 0.25f);

        // Gold motes until the diary has been read.
        var glow = Particles("UnreadGlow", diary.transform, PSoft("FX_Diary_Glow", new Color(2f, 1.6f, 0.8f, 1f)), true, true, 20);
        {
            var m = glow.main; m.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2f); m.startSpeed = 0.05f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f); m.startColor = new Color(1f, 0.85f, 0.5f, 0.8f);
            var e = glow.emission; e.rateOverTime = 5f;
            var sh = glow.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(0.22f, 0.02f, 0.16f);
            var v = glow.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(0f, 0f); v.z = new ParticleSystem.MinMaxCurve(0f, 0f); v.y = new ParticleSystem.MinMaxCurve(0.15f, 0.15f);
            var c = glow.colorOverLifetime; c.enabled = true; c.color = FadeGradient(Color.white, new Color(1f, 0.8f, 0.4f), 0.3f);
        }

        Possessable(diary, "Leena's Diary", "Read");
        var src = Source2D(diary, 0.9f);
        var verb = diary.AddComponent<DiaryReadVerb>();
        Set(verb, "possessMessage", "Leena's childhood diary. The pages still smell of pencil shavings.");
        Set(verb, "sfxSource", src);
        Set(verb, "useClip", Clip("diary_page"));
        Set(verb, "closedVisual", closed);
        Set(verb, "openVisual", open);
        Set(verb, "unreadGlow", glow.gameObject);
        var so = new SerializedObject(verb);
        var pages = so.FindProperty("pages");
        pages.arraySize = 2;
        pages.GetArrayElementAtIndex(0).FindPropertyRelative("heading").stringValue = "Grandma's music box";
        pages.GetArrayElementAtIndex(0).FindPropertyRelative("body").stringValue =
            "Grandma's music box won't open for just anybody. She says it only sings if you tell it about one whole night, from beginning to end.\n\n" +
            "She hid the night all around my room so I would never forget it:\n" +
            "one where my bedside lamp keeps watch,\n" +
            "one behind her painting by the window,\n" +
            "and one that my wooden elephant is sitting on.";
        pages.GetArrayElementAtIndex(1).FindPropertyRelative("heading").stringValue = "How the night goes";
        pages.GetArrayElementAtIndex(1).FindPropertyRelative("body").stringValue =
            "First comes the one that rises when Grandma tucks me in and turns my light down low.\n\n" +
            "Then the tiny ones I make wishes on through the window, once it is properly dark.\n\n" +
            "And last, the one that peeks through the curtains and tells me the night is over.\n\n" +
            "Grandma hums the song the whole way through. I never want to forget it.";
        so.ApplyModifiedPropertiesWithoutUndo();
        return verb;
    }

    static void Recentre(GameObject model, Vector3 anchor)
    {
        Bounds b = WorldBounds(model);
        model.transform.position += new Vector3(anchor.x - b.center.x, anchor.y - b.min.y, anchor.z - b.center.z);
    }

    static PaintingTiltVerb BuildPainting(Transform parent, Vector3 nailPos, out SymbolClue starClue)
    {
        // Root sits at the nail. Local +z faces into the room.
        var painting = Node("Painting", parent, nailPos, new Vector3(0f, -90f, 0f));
        var pivot = Node("SwingPivot", painting.transform, Vector3.zero);
        var model = PlaceModel("hanging_picture_frame_01", pivot.transform, Vector3.zero, 0f, 1f, "Frame", false);
        SetArtwork(model, ArtMat("Mat_Art_GrandmotherSea", "Art/painting_grandmother_sea.png"));
        Bounds b = WorldBounds(model);
        // Hang the frame just under the nail, flat on the wall.
        Vector3 topCentre = new Vector3(b.center.x, b.max.y, b.center.z);
        model.transform.position += painting.transform.position - topCentre + Vector3.down * 0.03f + painting.transform.forward * 0.014f;
        Prim(PrimitiveType.Cylinder, "Nail", painting.transform, new Vector3(0f, 0f, 0.01f), new Vector3(0.012f, 0.012f, 0.012f), MBrass, new Vector3(90f, 0f, 0f));
        var col = painting.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, -0.45f, 0.01f);
        col.size = new Vector3(0.6f, 0.86f, 0.03f);

        // Star drawn on the wall, only visible once the frame swings.
        var clueGo = Node("StarClue", painting.transform, Vector3.zero);
        var decal = Quad("StarDecal", clueGo.transform, new Vector3(-0.14f, -0.64f, 0.002f), new Vector3(0f, 180f, 8f), new Vector2(0.17f, 0.17f), MDecal);
        starClue = SymbolClueOn(clueGo, BedroomSymbol.Star, decal, "Star",
            "Behind the painting, a small star has been drawn on the wall in a child's hand.", new Color(1.9f, 1.6f, 0.9f, 1f), 0f);

        Possessable(painting, "Grandmother's Painting", "Tilt");
        var src = Source2D(painting, 0.9f);
        var verb = painting.AddComponent<PaintingTiltVerb>();
        Set(verb, "possessMessage", "Grandmother's painting of the sea. It hangs a little crooked on its nail.");
        Set(verb, "swingPivot", pivot.transform);
        Set(verb, "clue", starClue);
        Set(verb, "sfxSource", src);
        Set(verb, "useClip", Clip("painting_tilt"));
        return verb;
    }

    static ToyNudgeVerb BuildToy(Transform parent, Vector3 pos, out SymbolClue sunClue)
    {
        var toy = Node("WoodenElephant", parent, pos);
        var visual = Node("Visual", toy.transform, Vector3.zero);
        PlaceModel("carved_wooden_elephant", visual.transform, Vector3.zero, 30f, 3.2f, "Elephant", false);
        var col = toy.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.15f, 0f);
        col.size = new Vector3(0.36f, 0.3f, 0.25f);

        var clueGo = Node("SunClue", toy.transform, Vector3.zero);
        var decal = Quad("SunDecal", clueGo.transform, new Vector3(0f, 0.004f, 0f), new Vector3(90f, 0f, 0f), new Vector2(0.3f, 0.3f), MDecal);
        sunClue = SymbolClueOn(clueGo, BedroomSymbol.Sun, decal, "Sun",
            "Under the elephant, a little sun has been carved into the floorboard.", new Color(2.2f, 1.6f, 0.7f, 1f), 0f);

        Possessable(toy, "Wooden Elephant", "Nudge");
        var src = Source2D(toy, 0.9f);
        var verb = toy.AddComponent<ToyNudgeVerb>();
        Set(verb, "possessMessage", "Leena's wooden elephant, worn smooth from years of hugging.");
        Set(verb, "toyVisual", visual.transform);
        Set(verb, "moveOffset", new Vector3(0.55f, 0f, 0.12f));
        Set(verb, "clue", sunClue);
        Set(verb, "sfxSource", src);
        Set(verb, "useClip", Clip("toy_roll"));
        return verb;
    }


    static void BuildScene(UnityEngine.SceneManagement.Scene scene, GameObject roomPrefab, GameObject spiritPrefab,
        GameObject audioPrefab, GameObject hudPrefab)
    {
        var room = (GameObject)PrefabUtility.InstantiatePrefab(roomPrefab);
        room.name = "PF_BedroomRoom";

        // Bit of hallway for the test scene only. The house has the real one.
        var hall = new GameObject("TestHallway").transform;
        Box("HallFloor", hall, new Vector3(-4.45f, -0.05f, -1.2f), new Vector3(2.6f, 0.1f, 2.9f), MFloor);
        Wall("HallBackWall", hall, new Vector3(-4.45f, 1.35f, 0.3f), new Vector3(2.6f, 2.7f, 0.15f));
        Box("HallBaseboard", hall, new Vector3(-4.45f, 0.06f, 0.215f), new Vector3(2.6f, 0.12f, 0.025f), MTrim, false);

        var sunGo = new GameObject("EveningSun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.66f, 0.42f);
        sun.intensity = 2.4f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.9f;
        sunGo.transform.rotation = Quaternion.LookRotation(new Vector3(-0.86f, -0.36f, 0.36f));

        var fillGo = new GameObject("RoomFill");
        fillGo.transform.position = new Vector3(0f, 2.4f, 0.1f);
        var fill = fillGo.AddComponent<Light>();
        fill.type = LightType.Point;
        fill.color = new Color(1f, 0.84f, 0.68f);
        fill.range = 7.5f;
        fill.intensity = 1.6f;
        fill.shadows = LightShadows.None;

        var hallLightGo = new GameObject("HallwayLight");
        hallLightGo.transform.position = new Vector3(-4.5f, 2.2f, -1.2f);
        var hallLight = hallLightGo.AddComponent<Light>();
        hallLight.type = LightType.Point;
        hallLight.color = new Color(1f, 0.85f, 0.7f);
        hallLight.range = 3.5f;
        hallLight.intensity = 0.8f;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.42f, 0.44f, 0.56f);
        RenderSettings.ambientEquatorColor = new Color(0.4f, 0.33f, 0.3f);
        RenderSettings.ambientGroundColor = new Color(0.2f, 0.16f, 0.13f);
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.skybox = null;
        RenderSettings.fog = false;

        // Post-processing is on so the effects get bloom.
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 38f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 60f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.06f, 0.05f, 0.07f);
        camGo.AddComponent<AudioListener>();
        camGo.transform.position = new Vector3(0.1f, 6.2f, -7.4f);
        camGo.transform.rotation = Quaternion.LookRotation(new Vector3(-0.1f, 0.9f, 0.55f) - camGo.transform.position);
        var camData = cam.GetUniversalAdditionalCameraData();
        camData.renderPostProcessing = true;
        camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

        var volumeGo = new GameObject("PostProcessVolume");
        var volume = volumeGo.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = BuildVolumeProfile();

        // Spirit with the shared movement and possession scripts, plus my effects.
        var spirit = new GameObject("Spirit");
        spirit.transform.position = new Vector3(-5f, SpiritHeight, -1.4f);
        var move = spirit.AddComponent<SpiritMovement>();
        move.moveSpeed = 3f;
        move.minX = -5.6f; move.maxX = 2.75f; move.minZ = -2.4f; move.maxZ = 2.3f;
        var possession = spirit.AddComponent<PossessionController>();
        possession.possessionRange = 1.6f;
        possession.onPossessed = new UnityEvent();
        possession.onReleased = new UnityEvent();
        possession.objectsInRoom = room.GetComponentsInChildren<PossessableObject>(true);
        var fx = (GameObject)PrefabUtility.InstantiatePrefab(spiritPrefab, spirit.transform);
        fx.transform.localPosition = Vector3.zero;

        PrefabUtility.InstantiatePrefab(audioPrefab);
        PrefabUtility.InstantiatePrefab(hudPrefab);
        new GameObject("BedroomAutoTest").AddComponent<BedroomAutoTest>();

        // No lightmaps. This only bakes the ambient probe so builds look like the Editor.
        var lighting = new LightingSettings { bakedGI = false, realtimeGI = false };
        string lightingPath = SettingsDir + "/Bedroom_Hassan_Lighting.lighting";
        AssetDatabase.DeleteAsset(lightingPath);
        AssetDatabase.CreateAsset(lighting, lightingPath);
        Lightmapping.lightingSettings = lighting;

        EditorSceneManager.SaveScene(scene, ScenePath);
        try { Lightmapping.Bake(); }
        catch (System.Exception e) { Debug.LogWarning("Environment lighting bake skipped: " + e.Message); }
        EditorSceneManager.SaveScene(scene, ScenePath);
    }

    static VolumeProfile BuildVolumeProfile()
    {
        string path = SettingsDir + "/Bedroom_PostProcess.asset";
        AssetDatabase.DeleteAsset(path);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);

        var bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(1f);
        bloom.intensity.Override(0.85f);
        bloom.scatter.Override(0.65f);
        bloom.tint.Override(new Color(1f, 0.95f, 0.88f));
        var tone = profile.Add<Tonemapping>(true);
        tone.mode.Override(TonemappingMode.Neutral);
        var color = profile.Add<ColorAdjustments>(true);
        color.postExposure.Override(0.25f);
        color.contrast.Override(8f);
        color.saturation.Override(6f);
        var wb = profile.Add<WhiteBalance>(true);
        wb.temperature.Override(8f);
        var vignette = profile.Add<Vignette>(true);
        vignette.intensity.Override(0.28f);
        vignette.smoothness.Override(0.45f);
        vignette.color.Override(new Color(0.12f, 0.06f, 0.04f));

        foreach (var c in profile.components)
            AssetDatabase.AddObjectToAsset(c, profile);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        return profile;
    }
}
