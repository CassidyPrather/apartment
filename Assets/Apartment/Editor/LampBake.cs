// Bakes each room lamp on its own, with bounce light, into the same lightmap layout as the
// daylight bake. blender/pack_lamps.py then packs the passes into two textures
// (all lamps together, and each lamp's share of it) that ApartmentNight.cginc adds back with
// the light switches' weights. Lamps therefore light static surfaces with no runtime lights.
//
// Positions are plan inches. Order here = channel order in the shader.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.GlobalIllumination;
using Lightmapping = UnityEditor.Lightmapping;
using RenderSettings = UnityEngine.RenderSettings;
using GI = UnityEngine.Experimental.GlobalIllumination;

public static partial class LampBake
{
    public const string Out = "Reference/live/lamps";      // raw passes, local only

    // dir: 0 = all round, -1 = cone down, 1 = cone up
    struct Bulb
    {
        public Vector3 p; public float power, radius, angle; public int dir; public Vector3 aim;      // aim: plan direction, instead of dir
        public Bulb(float x, float y, float z, float power, float radius, int dir = 0, float angle = 130f)
        { p = new Vector3(x, y, z); this.power = power; this.radius = radius; this.dir = dir; this.angle = angle; aim = Vector3.zero; }
        public static Bulb Aimed(Vector3 p, Vector3 aim, float power, float radius, float angle) => new Bulb(p.x, p.y, p.z, power, radius, -1, angle) { aim = aim };
    }

    // The heads of the ceiling light bar: x along the bar, tilt, compass way of the lean.
    static readonly float[,] Heads = { { -22.3f, 28, 115 }, { -13.2f, 58, 185 }, { -3.6f, 60, 175 }, { 5.6f, 14, 160 }, { 14.6f, 48, 150 }, { 22.6f, 24, 60 } };

    // The two heat lamps burn orange, everything else near white.
    static Color Tint(Bulb b) => b.p.y == 248.8f ? new Color(1.09f, .95f, .79f) : new Color(.955f, .99f, 1.03f);

    static Bulb[] Bar()
    {
        var b = new List<Bulb>();
        for (int i = 0; i < 6; i++)
        {
            float t = Heads[i, 1] * Mathf.Deg2Rad, w = Heads[i, 2] * Mathf.Deg2Rad;
            var aim = new Vector3(Mathf.Sin(w) * Mathf.Sin(t), Mathf.Cos(w) * Mathf.Sin(t), -Mathf.Cos(t));
            var knuckle = new Vector3(68f + Heads[i, 0], 235f + 2.3f * Mathf.Sin(Mathf.PI * Heads[i, 0] / 24f), 103.8f);
            float k = i == 0 ? .85f : 1f;
            b.Add(new Bulb(knuckle.x + aim.x * 5.4f, knuckle.y + aim.y * 5.4f, knuckle.z + aim.z * 5.4f, .01f * k, .04f));   // the frosted shade's own glow
            b.Add(Bulb.Aimed(knuckle + aim * 5f, aim, .87f * k, .035f, 104f));                                                 // its open mouth
            b.Add(Bulb.Aimed(knuckle + aim * 4f, Vector3.back, .42f * k, .05f, 178f));                                         // the glass sends about as much sideways: it lights the walls
        }
        return b.ToArray();
    }

    static readonly (string name, Bulb[] bulbs)[] Lamps =
    {
        ("dining_table_light", Bar()),
        ("dining_door_light", new[] { new Bulb(38f, 155f, 101f, 2.6f, .12f, -1, 178f), new Bulb(38f, 155f, 101.5f, .05f, .1f) }),
        ("hall_light", new[] { new Bulb(229f, 183.5f, 101f, 1.3f, .12f, -1, 178f), new Bulb(229f, 183.5f, 101.5f, .025f, .1f) }),
        ("bath_light", new[] { new Bulb(179f, 214.1f, 79.6f, .5f, .05f), new Bulb(179f, 222.66f, 79.6f, .5f, .05f), new Bulb(179f, 231.22f, 79.6f, .5f, .05f), new Bulb(179f, 239.78f, 79.6f, .5f, .05f), new Bulb(219.2f, 248.8f, 106.2f, .65f, .06f, -1, 150f), new Bulb(225.6f, 248.8f, 106.2f, .65f, .06f, -1, 150f), new Bulb(219.2f, 248.8f, 104f, .03f, .06f), new Bulb(225.6f, 248.8f, 104f, .03f, .06f) }),
        ("bedroom_lamp", new[] { new Bulb(261.5f, 40.1f, 73f, 3.2f, .12f, 1, 150f), new Bulb(261.5f, 40.1f, 70f, .5f, .12f) }),
    };

    // Where the bulbs' highlights come from: world position and brightness, then which lamp
    // (one-hot, all zero = the fifth). The shader's array holds 13.
    static readonly Vector4[] Spots =
    {
        new Vector4(-1.4513f,3.0427f,-7.1201f,0.35f),
        new Vector4(-1.6602f,3.0911f,-6.9777f,0.6f),
        new Vector4(-1.9733f,3.0952f,-7.0126f,0.6f),
        new Vector4(-2.2547f,3.0307f,-7.1785f,0.6f),
        new Vector4(-2.5686f,3.072f,-7.1406f,0.6f),
        new Vector4(-2.8098f,3.0385f,-7.2035f,0.6f),
        new Vector4(-1.1582f,3.1547f,-4.7244f,3.6f),
        new Vector4(-6.9799f,3.1547f,-5.5931f,1.4f),
        new Vector4(-5.4559f,2.4262f,-6.5258f,0.55f),
        new Vector4(-5.4559f,2.4262f,-6.7867f,0.55f),
        new Vector4(-5.4559f,2.4262f,-7.0476f,0.55f),
        new Vector4(-5.4559f,2.4262f,-7.3085f,0.55f),
        new Vector4(-7.9705f,2.225f,-1.2222f,2.2f),
    };
    static readonly Vector4[] SpotLamps =
    {
        new Vector4(1f,0f,0f,0f),
        new Vector4(1f,0f,0f,0f),
        new Vector4(1f,0f,0f,0f),
        new Vector4(1f,0f,0f,0f),
        new Vector4(1f,0f,0f,0f),
        new Vector4(1f,0f,0f,0f),
        new Vector4(0f,1f,0f,0f),
        new Vector4(0f,0f,1f,0f),
        new Vector4(0f,0f,0f,1f),
        new Vector4(0f,0f,0f,1f),
        new Vector4(0f,0f,0f,1f),
        new Vector4(0f,0f,0f,1f),
        new Vector4(0f,0f,0f,0f),
    };

    static int at = -1;
    static string status = "idle";
    static System.Action restore;
    static GameObject rig;
    static double started;
    public static string Status => status + (Lightmapping.isRunning ? $" {Lightmapping.buildProgress:P0}" : "");

    static void InverseSquare(Light[] requests, NativeArray<LightDataGI> output)
    {
        for (int i = 0; i < requests.Length; i++)
        {
            var l = requests[i]; var d = new LightDataGI();
            switch (l.type)
            {
                case UnityEngine.LightType.Point:
                    var pl = new GI.PointLight(); LightmapperUtils.Extract(l, ref pl); d.Init(ref pl); break;
                case UnityEngine.LightType.Spot:
                    var sl = new GI.SpotLight(); LightmapperUtils.Extract(l, ref sl); d.Init(ref sl); break;
                case UnityEngine.LightType.Directional:
                    var dl = new GI.DirectionalLight(); LightmapperUtils.Extract(l, ref dl); d.Init(ref dl); break;
                case UnityEngine.LightType.Rectangle:
                    var rl = new GI.RectangleLight(); LightmapperUtils.Extract(l, ref rl); d.Init(ref rl); break;
                default: d.InitNoBake(l.GetInstanceID()); break;
            }
            d.falloff = FalloffType.InverseSquared;
            output[i] = d;
        }
    }

    // Bakes every lamp in turn; poll Status. Needs the scene's lighting already set up.
    public static string Run(float texelsPerMetre, int size, int indirect)
    {
        if (Lightmapping.isRunning) return "a bake is already running";
        Directory.CreateDirectory(Out);
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        MovingFronts();
        var undo = new List<System.Action>();
        var ls = Lightmapping.lightingSettings;
        float r0 = ls.lightmapResolution; int s0 = ls.lightmapMaxSize, i0 = ls.indirectSampleCount;
        var d0 = ls.directionalityMode; ls.directionalityMode = LightmapsMode.CombinedDirectional; undo.Add(() => ls.directionalityMode = d0);
        // Pale rooms live on bounced light: many bounces, and no extra occlusion on top of the real one.
        int b0 = ls.maxBounces; bool ao0 = ls.ao; ls.maxBounces = 10; ls.ao = false; undo.Add(() => { ls.maxBounces = b0; ls.ao = ao0; });
        ls.lightmapResolution = texelsPerMetre; ls.lightmapMaxSize = size; ls.indirectSampleCount = indirect;
        undo.Add(() => { ls.lightmapResolution = r0; ls.lightmapMaxSize = s0; ls.indirectSampleCount = i0; });
        foreach (var l in Object.FindObjectsOfType<Light>()) { var k = l; k.enabled = false; undo.Add(() => { if (k) k.enabled = true; }); }
        foreach (var p in Object.FindObjectsOfType<ReflectionProbe>()) { var k = p; k.enabled = false; undo.Add(() => { if (k) k.enabled = true; }); }
        // daylight volumes keep their own bake
        foreach (var c in Object.FindObjectsOfType<MonoBehaviour>().Where(m => m != null && m.name.StartsWith("volume_")))
        {
            var so = new SerializedObject(c); var b = so.FindProperty("Bake");
            if (b == null || !b.boolValue) continue;
            b.boolValue = false; so.ApplyModifiedPropertiesWithoutUndo();
            var k = c; undo.Add(() => { var o = new SerializedObject(k); o.FindProperty("Bake").boolValue = true; o.ApplyModifiedPropertiesWithoutUndo(); });
        }
        Color a = RenderSettings.ambientSkyColor, e = RenderSettings.ambientEquatorColor, g = RenderSettings.ambientGroundColor;
        RenderSettings.ambientSkyColor = RenderSettings.ambientEquatorColor = RenderSettings.ambientGroundColor = Color.black;
        undo.Add(() => { RenderSettings.ambientSkyColor = a; RenderSettings.ambientEquatorColor = e; RenderSettings.ambientGroundColor = g; });
        GI.Lightmapping.SetDelegate(InverseSquare);
        undo.Add(GI.Lightmapping.ResetDelegate);
        restore = () => undo.ForEach(u => u());
        at = -1;
        started = EditorApplication.timeSinceStartup;
        Lightmapping.bakeCompleted += Next;
        Next();
        return Status;
    }

    static void Next()
    {
        if (at >= 0)
        {
            var maps = LightmapSettings.lightmaps;
            for (int m = 0; m < maps.Length; m++)
                File.Copy(AssetDatabase.GetAssetPath(maps[m].lightmapColor), $"{Out}/{at}_{m}.exr", true);
            for (int m = 0; m < maps.Length; m++)
                File.Copy(AssetDatabase.GetAssetPath(maps[m].lightmapDir), $"{Out}/{at}_{m}_dir.png", true);
            File.WriteAllText($"{Out}/{at}_layout.txt", string.Join("\n", Object.FindObjectsOfType<MeshRenderer>()
                .Where(r => r.lightmapIndex >= 0 && r.lightmapIndex < 65000)
                .Select(r => $"{GlobalObjectId.GetGlobalObjectIdSlow(r)} {r.lightmapIndex} {r.lightmapScaleOffset:F5}").OrderBy(s => s)));
            Debug.Log($"[LampBake] {Lamps[at].name}: {maps.Length} map(s), {EditorApplication.timeSinceStartup - started:F0} s so far");
        }
        if (rig != null) Object.DestroyImmediate(rig);
        if (++at >= Lamps.Length)
        {
            Lightmapping.bakeCompleted -= Next;
            restore?.Invoke(); restore = null; at = -1;
            status = "done";
            return;
        }
        rig = new GameObject("lamp_bake_rig");
        foreach (var b in Lamps[at].bulbs)
        {
            var go = new GameObject("bulb");
            go.transform.SetParent(rig.transform);
            go.transform.position = Live.Root.TransformPoint(Live.Plan(b.p.x, b.p.y, b.p.z));
            var l = go.AddComponent<Light>();
            l.type = b.dir == 0 ? UnityEngine.LightType.Point : UnityEngine.LightType.Spot;
            if (b.dir != 0)
            {
                go.transform.rotation = Quaternion.LookRotation(b.aim != Vector3.zero ? Live.Root.TransformDirection(Live.Plan(b.aim.x, b.aim.y, b.aim.z)) : Vector3.up * b.dir, Vector3.forward);
                l.spotAngle = b.angle; l.innerSpotAngle = b.angle * .55f;
            }
            l.lightmapBakeType = LightmapBakeType.Baked;
            l.color = Tint(b);     // near white: the scan's own white balance
            l.intensity = b.power; l.range = 20f; l.bounceIntensity = 1f;
            l.shadows = LightShadows.Soft; l.shadowRadius = b.radius;
        }
        status = $"baking {Lamps[at].name} ({at + 1}/{Lamps.Length})";
        if (!Lightmapping.BakeAsync()) { status = "bake refused to start"; Lightmapping.bakeCompleted -= Next; restore?.Invoke(); Object.DestroyImmediate(rig); at = -1; }
    }

    // Doors and drawers spend nearly all their time shut, flush with baked frames: they get
    // baked light for that pose too. They don't cast, or cupboards would open onto black.
    public static int MovingFronts()
    {
        int n = 0;
        foreach (var r in Live.Root.GetComponentsInChildren<MeshRenderer>(true))
        {
            string N = r.name;
            if (N == "kitchen_cabinets") r.scaleInLightmap = 1.2f;
            if (N.EndsWith("_contents") || !(N.StartsWith("kitchen_cabinets_") || N.StartsWith("dresser_") || N.StartsWith("vanity_") || (N.StartsWith("door_") && (N.Contains("_leaf") || N.StartsWith("door_closet_sliding_"))))) continue;
            var f = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
            if (f.HasFlag(StaticEditorFlags.BatchingStatic)) continue;                 // a fixed part
            GameObjectUtility.SetStaticEditorFlags(r.gameObject, f | StaticEditorFlags.ContributeGI);
            if (!N.StartsWith("door_")) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveGI = ReceiveGI.Lightmaps; r.scaleInLightmap = N.StartsWith("door_") ? 1f : 2f;
            n++;
        }
        return n;
    }

    // Reflections as at night with every lamp on; the shader scales them to the light there is.
    public static string Probes(float strength)
    {
        Preview(true, strength);
        var paths = new List<(ReflectionProbe, string)>();
        foreach (var p in Object.FindObjectsOfType<ReflectionProbe>())
        {
            // Kept as custom textures: every lightmap bake deletes the scene's own probe files.
            Directory.CreateDirectory("Assets/Apartment/Lightmaps/Probes");
            var path = $"Assets/Apartment/Lightmaps/Probes/{p.name}.exr";
            p.resolution = 256;
            if (Lightmapping.BakeReflectionProbe(p, path)) paths.Add((p, path));
        }
        AssetDatabase.Refresh();
        foreach (var (p, path) in paths)
        {
            p.mode = UnityEngine.Rendering.ReflectionProbeMode.Custom;
            p.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(path);
        }
        EditorSceneManager.MarkSceneDirty(Live.Root.gameObject.scene);
        return $"{paths.Count(q => q.Item1.customBakedTexture != null)} probes";
    }

    public static string Cancel()
    {
        Lightmapping.bakeCompleted -= Next;
        Lightmapping.Cancel();
        restore?.Invoke(); restore = null;
        if (rig != null) Object.DestroyImmediate(rig);
        at = -1; status = "cancelled";
        return status;
    }

    // Imports the packed maps, puts the LampMaps script in the scene and links the switches.
    public static string Link(float strength)
    {
        if (Live.EnsureProgram("LampMaps")) return "created the LampMaps program; run again once UdonSharp has compiled";
        var maps = Object.FindObjectOfType<LampMaps>();
        if (maps == null) maps = UdonSharpEditor.UdonSharpUndo.AddComponent<LampMaps>(GameObject.Find("lights_and_night"));
        maps.light = Import("lamp_light.exr", TextureImporterFormat.RGB9E5);      // BC6H tinted the small patches pink and green
        maps.share = Import("lamp_share.png", TextureImporterFormat.BC7);
        maps.direction = Import("lamp_dir.png", TextureImporterFormat.BC7);
        maps.strength = strength;
        maps.spots = Spots; maps.spotLamps = SpotLamps;
        UdonSharpEditor.UdonSharpEditorUtility.CopyProxyToUdon(maps);
        int n = 0;
        foreach (var s in Object.FindObjectsOfType<LightSwitch>())
        {
            int i = System.Array.FindIndex(Lamps, l => l.name + "_switch" == s.name);
            if (i < 0) continue;
            s.lampMaps = maps; s.lamp = i; n++;
            UdonSharpEditor.UdonSharpEditorUtility.CopyProxyToUdon(s);
        }
        EditorSceneManager.MarkSceneDirty(maps.gameObject.scene);
        Preview(true, strength);
        return $"{n} switches linked";
    }

    static Texture2D Import(string file, TextureImporterFormat format)
    {
        var path = "Assets/Apartment/Lightmaps/" + file;
        AssetDatabase.ImportAsset(path);
        var t = (TextureImporter)AssetImporter.GetAtPath(path);
        t.sRGBTexture = false; t.alphaIsTransparency = false; t.maxTextureSize = 4096;
        t.wrapMode = TextureWrapMode.Clamp; t.mipmapEnabled = false; t.npotScale = TextureImporterNPOTScale.None;
        t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Standalone", overridden = true, maxTextureSize = 4096, format = format, compressionQuality = 100 });
        t.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // Shows the scene as at night with the lamps on (or plain day) in the editor's own views.
    public static string Preview(bool night, float strength, float w = 1f)
    {
        var maps = Object.FindObjectOfType<LampMaps>();
        if (maps == null) return "no LampMaps";
        Shader.SetGlobalTexture("_Udon_LampLight", maps.light);
        Shader.SetGlobalTexture("_Udon_LampShare", maps.share);
        Shader.SetGlobalTexture("_Udon_LampDir", maps.direction);
        Shader.SetGlobalFloat("_Udon_LampsBaked", strength);
        Shader.SetGlobalVectorArray("_Udon_LampSpots", Spots);
        Shader.SetGlobalVectorArray("_Udon_LampSpotInfo", SpotLamps);
        Shader.SetGlobalVector("_Udon_LampWeights", Vector4.one * w);
        Shader.SetGlobalFloat("_Udon_LampWeight5", w);
        Shader.SetGlobalFloat("_Udon_ApartmentNight", night ? 1f : 0f);
        Shader.SetGlobalVector("_Udon_ApartmentNightTint", new Vector4(.022f, .027f, .042f, 1f));
        return "preview set";
    }
}
