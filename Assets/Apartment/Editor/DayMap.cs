// The scene's baked daylight, kept as plain files in Lightmaps/ (day_light.hdr, day_dir.png, day_layout.txt) so that
// it shows for everyone. Unity can only store which object uses which part of a lightmap for a bake it made
// itself, and Bakery stores it in a component of its own, which is missing in a project without Bakery.
// This puts the maps on when the scene opens, when Play starts and when the world is built.

using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public class DayMap : IProcessSceneWithReport
{
    const string Dir = "Assets/Apartment/Lightmaps/", LightPath = Dir + "day_light.hdr", DirPath = Dir + "day_dir.png", LayoutPath = Dir + "day_layout.txt";
    const string SceneName = "apartment";

    public int callbackOrder => 1000;                              // after Bakery's own step, if it is there
    public void OnProcessScene(Scene scene, BuildReport report) => Apply(scene);

    static DayMap()
    {
        EditorSceneManager.sceneOpened += (s, m) => { Apply(s); Soon(); };
        Soon();
    }

    // Unity can load its own (empty) lighting data a moment after the scene opens, so look again a little later.
    static void Soon()
    {
        double until = EditorApplication.timeSinceStartup + 3;
        void Look()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorApplication.update -= Look; return; }
            if (LightmapSettings.lightmaps.Length == 0) Apply(SceneManager.GetActiveScene());
            if (EditorApplication.timeSinceStartup > until) EditorApplication.update -= Look;
        }
        EditorApplication.update += Look;
    }

    // Every object's place in the scene, by names; the second of two brothers with one name gets "#1".
    static IEnumerable<(string, MeshRenderer)> Renderers(Scene scene)
    {
        var level = new Dictionary<string, int>();
        foreach (var root in scene.GetRootGameObjects())
            foreach (var x in Walk(root.transform, "", level)) yield return x;
    }

    static IEnumerable<(string, MeshRenderer)> Walk(Transform t, string above, Dictionary<string, int> brothers)
    {
        brothers.TryGetValue(t.name, out int n); brothers[t.name] = n + 1;
        string path = above + "/" + t.name + (n > 0 ? "#" + n : "");
        var r = t.GetComponent<MeshRenderer>();
        if (r != null) yield return (path, r);
        var level = new Dictionary<string, int>();
        foreach (Transform c in t)
            foreach (var x in Walk(c, path, level)) yield return x;
    }

    // After a bake: copies the daylight pass out of the raw maps and writes down who uses which part of it.
    public static string Keep()
    {
        string raw = LampBake.Out + "/5_0";
        File.Copy(raw + ".hdr", LightPath, true);
        var tga = File.ReadAllBytes(raw + "_dir.tga");
        int w = tga[12] | tga[13] << 8, h = tga[14] | tga[15] << 8, bytes = tga[16] / 8, at = 18 + tga[0];
        var px = new Color32[w * h];
        bool down = (tga[17] & 32) != 0;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = at + (y * w + x) * bytes;
                px[(down ? h - 1 - y : y) * w + x] = new Color32(tga[i + 2], tga[i + 1], tga[i], bytes == 4 ? tga[i + 3] : (byte)255);
            }
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
        tex.SetPixels32(px); File.WriteAllBytes(DirPath, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
        var scene = SceneManager.GetActiveScene();
        var lines = Renderers(scene).Where(x => x.Item2.lightmapIndex >= 0 && x.Item2.lightmapIndex < 65000).Select(x =>
        {
            var v = x.Item2.lightmapScaleOffset;
            return string.Format(CultureInfo.InvariantCulture, "{0:F7} {1:F7} {2:F7} {3:F7} {4}", v.x, v.y, v.z, v.w, x.Item1);
        }).OrderBy(l => l.Substring(l.IndexOf('/')), System.StringComparer.Ordinal).ToArray();
        File.WriteAllText(LayoutPath, string.Join("\n", lines) + "\n");
        AssetDatabase.Refresh();
        foreach (var path in new[] { LightPath, DirPath })
        {
            var t = (TextureImporter)AssetImporter.GetAtPath(path);
            t.textureType = path == LightPath ? TextureImporterType.Lightmap : TextureImporterType.DirectionalLightmap;
            t.wrapMode = TextureWrapMode.Clamp; t.mipmapEnabled = true; t.maxTextureSize = 4096;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
            t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Standalone", overridden = true, maxTextureSize = 4096, format = path == LightPath ? TextureImporterFormat.RGB9E5 : TextureImporterFormat.BC7, compressionQuality = 100 });
            t.SaveAndReimport();
        }
        // the light probes too, out of the folder that isn't in the repo
        var probes = Lightmapping.lightingDataAsset;
        string from = probes == null ? "" : AssetDatabase.GetAssetPath(probes);
        if (from != "" && !from.StartsWith(Dir))
        {
            AssetDatabase.DeleteAsset(Dir + "probes.asset");
            string error = AssetDatabase.MoveAsset(from, Dir + "probes.asset");
            if (error != "") Debug.LogWarning("[DayMap] light probes: " + error);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        return $"{lines.Length} objects kept; " + Apply(scene);
    }

    public static string Apply(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded || !scene.name.ToLowerInvariant().Contains(SceneName) || !File.Exists(LayoutPath)) return "nothing to do";
        var light = AssetDatabase.LoadAssetAtPath<Texture2D>(LightPath);
        var dir = AssetDatabase.LoadAssetAtPath<Texture2D>(DirPath);
        if (light == null) return "no day map";
        var places = new Dictionary<string, Vector4>();
        foreach (var line in File.ReadAllLines(LayoutPath))
        {
            int cut = line.IndexOf('/');
            if (cut < 0) continue;
            var f = line.Substring(0, cut).Trim().Split(' ').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
            places[line.Substring(cut)] = new Vector4(f[0], f[1], f[2], f[3]);
        }
        LightmapSettings.lightmapsMode = LightmapsMode.CombinedDirectional;
        LightmapSettings.lightmaps = new[] { new LightmapData { lightmapColor = light, lightmapDir = dir } };
        int n = 0;
        foreach (var (path, r) in Renderers(scene))
            if (places.TryGetValue(path, out var v)) { r.lightmapIndex = 0; r.lightmapScaleOffset = v; n++; }
            else if (r.lightmapIndex >= 0 && r.lightmapIndex < 65000) r.lightmapIndex = -1;
        if (n < places.Count) Debug.LogWarning($"[DayMap] {places.Count - n} of {places.Count} objects in day_layout.txt aren't in the scene any more. They were moved or renamed: bake again.");
        return $"{n} of {places.Count} objects have their daylight";
    }
}
