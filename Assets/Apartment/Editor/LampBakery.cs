// The same one-lamp-at-a-time bake as LampBake.Run, on the graphics card with Bakery, and the daylight as pass 5.
// Bake the daylight last: whatever pass runs last is what the scene keeps as its own (day) lightmap.
// The scene's Unity sun and window lights are only the recipe for that pass and stay switched off,
// because a baked light without Unity's own bake shines live.
// Bakery is a paid asset that isn't in the repo: without it this file compiles to nothing.
#if BAKERY_INCLUDED
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class LampBake
{
    const string BakeryOut = "BakeryLightmaps", GroupPath = "Assets/BakeryLightmaps/apartment_lamps.asset";
    const float Day = 1.35f;      // how much brighter than the scene's recipe lights the daylight pass is baked
    static int last;
    static float gain;

    // Every baked surface shares one square map of the given size. Passes from..to are baked; poll Status.
    public static string RunBakery(int size, int samples, int bounceSamples, float gain_, int from = 0, int to = 5)
    {
        if (ftRenderLightmap.bakeInProgress || Lightmapping.isRunning) return "a bake is already running";
        // An editor started from a tool that sets this can't launch Bakery's programs, and Bakery then "finishes" with no maps.
        System.Environment.SetEnvironmentVariable("NoDefaultCurrentDirectoryInExePath", null);
        Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "frender"));      // otherwise Bakery stops on a question
        Directory.CreateDirectory(Out);
        Directory.CreateDirectory("Assets/" + BakeryOut);
        MovingFronts();
        var hardware = AssetDatabase.LoadAssetAtPath<ftGlobalStorage>("Assets/Bakery/ftGlobalStorage.asset");
        hardware.foundCompatibleSetup = hardware.runsRTX9 = hardware.runsOIDN2 = hardware.runsOptix7 = true;
        hardware.runsRTX6 = false;                       // tested 2026-12-23: its old ray tracer fails on this driver
        hardware.gpuName_2 = SystemInfo.graphicsDeviceName;
        EditorUtility.SetDirty(hardware);

        var group = AssetDatabase.LoadAssetAtPath<BakeryLightmapGroup>(GroupPath);
        if (group == null) AssetDatabase.CreateAsset(group = ScriptableObject.CreateInstance<BakeryLightmapGroup>(), GroupPath);
        group.resolution = size; group.mode = BakeryLightmapGroup.ftLMGroupMode.PackAtlas;
        EditorUtility.SetDirty(group); AssetDatabase.SaveAssets();
        foreach (var root in new[] { Live.Root.gameObject, GameObject.Find("lighting") })
        {
            var sel = root.GetComponent<BakeryLightmapGroupSelector>();
            if (sel == null) sel = root.AddComponent<BakeryLightmapGroupSelector>();
            sel.lmgroupAsset = group;
        }

        var s = ftRenderLightmap.FindRenderSettingsStorage();
        s.renderSettingsRTXMode = true;
        s.renderSettingsDenoiserType = (int)ftGlobalStorage.DenoiserType.OpenImageDenoise2;
        s.renderSettingsRenderDirMode = (int)ftRenderLightmap.RenderDirMode.DominantDirection;
        s.renderSettingsUserRenderMode = (int)ftRenderLightmap.RenderMode.FullLighting;
        s.renderSettingsBounces = 7;
        s.renderSettingsGISamples = bounceSamples;
        // Small pieces of work, so the desktop gets its turn on the card. Only 32, 128, 512 or 1024: Bakery's window rounds anything
        // else down when it repaints, then reads the probes into too small a buffer and takes Unity down with it (2026-12-24).
        s.renderSettingsTileSize = 128;
        s.renderSettingsPriority = 1;
        s.renderSettingsUnwrapUVs = false; s.renderSettingsForceDisableUnwrapUVs = false;     // the models bring their own
        s.renderSettingsUnloadScenes = false;
        s.renderSettingsSamplesWarning = s.renderSettingsPrefabWarning = s.renderSettingsOverwriteWarning = false;
        s.renderSettingsExportTerrainAsHeightmap = false;
        s.renderSettingsOutPath = BakeryOut;
        EditorUtility.SetDirty(s);

        last = samples; gain = gain_; at = from - 1; first = from; stop = to;
        started = EditorApplication.timeSinceStartup;
        Roof(true);
        BakeryNext();
        EditorApplication.update -= BakeryWatch;
        EditorApplication.update += BakeryWatch;      // Bakery's own finished event only came through for the first bake
        return status;
    }

    // By name, not by the field: a script reload forgets the field, and a left-over rig would light the next lamp too.
    static void ClearRigs()
    {
        foreach (var t in Object.FindObjectsOfType<Transform>(true).Where(t => t.name == "lamp_bake_rig" && t.gameObject.scene.IsValid()).ToArray())
            if (t) Object.DestroyImmediate(t.gameObject);
    }

    static int first, stop;
    static double begun;

    static void BakeryNext()
    {
        ClearRigs();
        if (++at > stop) { Roof(false); status = "done"; at = -1; return; }
        rig = new GameObject("lamp_bake_rig");
        if (at == Lamps.Length) Daylight(); else Bulbs();
        status = $"Bakery: {Pass} ({at + 1}/{stop + 1})";
        begun = EditorApplication.timeSinceStartup;
        File.Delete($"Assets/{BakeryOut}/apartment_lamps_final.hdr");      // so an old map can't pass for a new one
        // Bakery packs the map differently every time; every lamp after the first has to reuse the first one's geometry.
        var store = ftRenderLightmap.FindRenderSettingsStorage();
        store.renderSettingsForceRebuildGeometry = at == first;
        ftRenderLightmap.RenderLightmap();
        ftRenderLightmap.instance.LoadRenderSettings();
        ftRenderLightmap.instance.RenderButton(false);
    }

    static string Pass => at < Lamps.Length ? Lamps[at].name : "daylight";

    static void Bulbs()
    {
        foreach (var b in Lamps[at].bulbs)
        {
            var go = new GameObject("bulb");
            go.transform.SetParent(rig.transform);
            go.transform.position = Live.Root.TransformPoint(Live.Plan(b.p.x, b.p.y, b.p.z));
            var l = go.AddComponent<BakeryPointLight>();
            if (b.dir != 0)
            {
                go.transform.rotation = Quaternion.LookRotation(b.aim != Vector3.zero ? Live.Root.TransformDirection(Live.Plan(b.aim.x, b.aim.y, b.aim.z)) : Vector3.up * b.dir, Vector3.forward);
                l.projMode = BakeryPointLight.ftLightProjectionMode.Cone;
                l.angle = b.angle; l.innerAngle = 55f;
            }
            l.color = new Color(.955f, .99f, 1.03f);
            l.intensity = b.power * gain;
            l.realisticFalloff = true; l.falloffMinRadius = .02f; l.cutoff = 20f;
            l.shadowSpread = b.radius; l.samples = last;
        }
    }

    static void Daylight()
    {
        foreach (var l in Object.FindObjectsOfType<Light>(true).Where(l => l.gameObject.scene == Live.Root.gameObject.scene && l.transform.root != rig.transform))
        {
            var go = new GameObject(l.name);
            go.transform.SetParent(rig.transform);
            go.transform.SetPositionAndRotation(l.transform.position, l.transform.rotation);
            if (l.type == UnityEngine.LightType.Directional)
            {
                var sun = go.AddComponent<BakeryDirectLight>();
                sun.color = l.color; sun.intensity = l.intensity * Day; sun.shadowSpread = .01f; sun.samples = last; sun.bakeToIndirect = true;
            }
            else if (l.type == UnityEngine.LightType.Rectangle)
            {
                // The blinds are closed cloth-white vinyl that daylight soaks through, which the baker can't do: the window
                // itself, then the glow the blinds pass on into the room, then a wash back over the blinds.
                Window(go.transform, l, 0f, false, 2f);
                Window(go.transform, l, .32f, false, 3.5f);
                Window(go.transform, l, .34f, true, 1.1f);
            }
        }
        // Open sky over the yard, as one big soft panel above the hedges.
        var sky = new GameObject("yard_sky");
        sky.transform.SetParent(rig.transform);
        sky.transform.position = Live.Root.TransformPoint(Live.Plan(-75, 156, 260));
        sky.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
        var panel = sky.AddComponent<Light>();
        panel.type = UnityEngine.LightType.Rectangle; panel.areaSize = new Vector2(130, 330) * .0254f * 1.2f; panel.color = new Color(.80f, .90f, 1f); panel.intensity = 3.5f;
        panel.lightmapBakeType = LightmapBakeType.Baked;
        var glow = sky.AddComponent<BakeryLightMesh>();
        glow.color = panel.color; glow.intensity = panel.intensity; glow.cutoff = 60f; glow.samples = 256; glow.samples2 = 16; glow.selfShadow = false;
    }

    static void Window(Transform at, Light l, float into, bool back, float share)
    {
        var go = new GameObject("window");
        go.transform.SetParent(at, false);
        go.transform.localPosition = Vector3.forward * into;
        if (back) go.transform.localRotation = Quaternion.Euler(0, 180, 0);
        var area = go.AddComponent<Light>();
        area.type = UnityEngine.LightType.Rectangle; area.areaSize = l.areaSize * .92f; area.color = l.color; area.intensity = l.intensity * share;
        area.lightmapBakeType = LightmapBakeType.Baked;
        var win = go.AddComponent<BakeryLightMesh>();
        win.color = l.color; win.intensity = l.intensity * share * Day; win.cutoff = 30f; win.samples = 512; win.samples2 = 16; win.selfShadow = false;
    }

    // A lid over the whole flat while it bakes: the walls run up past the ceiling and the sun drew a bright line along the join.
    static void Roof(bool on)
    {
        foreach (var t in Object.FindObjectsOfType<Transform>(true).Where(t => t.name == "lamp_bake_roof" && t.gameObject.scene.IsValid()).ToArray())
            if (t) Object.DestroyImmediate(t.gameObject);
        if (!on) return;
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "lamp_bake_roof";
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.position = Live.Root.TransformPoint(Live.Plan(138, 145, 111.5f));
        go.transform.localScale = new Vector3(310, 4, 320) * .0254f * 1.2f;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI);
        var so = new SerializedObject(go.GetComponent<MeshRenderer>());
        so.FindProperty("m_ScaleInLightmap").floatValue = 0; so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void BakeryWatch()
    {
        if (at < 0) { EditorApplication.update -= BakeryWatch; return; }
        if (ftRenderLightmap.bakeInProgress || EditorApplication.timeSinceStartup < begun + 2) return;
        if (ftRenderLightmap.userCanceled) { StopBakery(); return; }
        string made = $"Assets/{BakeryOut}/apartment_lamps_final.hdr";
        if (!File.Exists(made)) { StopBakery(); status = "failed: no map came out, see the console"; return; }
        foreach (var old in Directory.GetFiles(Out, at + "_*")) File.Delete(old);
        File.Copy(made, $"{Out}/{at}_0.hdr", true);
        File.Copy($"Assets/{BakeryOut}/apartment_lamps_dir.tga", $"{Out}/{at}_0_dir.tga", true);
        File.WriteAllText($"{Out}/{at}_layout.txt", string.Join("\n", Object.FindObjectsOfType<MeshRenderer>()
            .Where(r => r.lightmapIndex >= 0 && r.lightmapIndex < 65000)
            .Select(r => $"{GlobalObjectId.GetGlobalObjectIdSlow(r)} {r.lightmapIndex} {r.lightmapScaleOffset:F5}").OrderBy(q => q)));
        Debug.Log($"[LampBake] {Pass}: Bakery, {EditorApplication.timeSinceStartup - started:F0} s so far");
        BakeryNext();
    }

    public static string StopBakery()
    {
        EditorApplication.update -= BakeryWatch;
        ftRenderLightmap.userCanceled = true;
        ClearRigs(); Roof(false);
        at = -1; status = "cancelled";
        return status;
    }

    // Takes everything of Bakery's out of the scene, so the project opens cleanly without it.
    public static string CleanBakery()
    {
        int n = 0;
        foreach (var c in Object.FindObjectsOfType<BakeryLightmapGroupSelector>(true)) { Object.DestroyImmediate(c); n++; }
        foreach (var c in Object.FindObjectsOfType<ftLightmapsStorage>(true).Where(c => c.gameObject.scene.IsValid()).ToArray()) { Object.DestroyImmediate(c.gameObject); n++; }
        EditorSceneManager.MarkSceneDirty(Live.Root.gameObject.scene);
        return $"{n} Bakery objects removed";
    }
}
#endif
