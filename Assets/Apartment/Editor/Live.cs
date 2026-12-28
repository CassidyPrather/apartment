// The Unity half of blender/live.py: puts one piece at a time into the open scene, right where
// it stands in the Blender scene, and takes pictures from the scan's own camera spots.
// Nothing here builds a scene or touches any other object.

using System.IO;
using System.Linq;
using UdonSharp;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Live
{
    const string Dir = "Assets/Apartment";
    const string ShaderName = "Mochie/Standard Mobile";
    const string DFG = "Assets/Mochie/Unity/Textures/dfg-multiscatter.exr";

    public static Transform Root => EditorSceneManager.GetActiveScene().GetRootGameObjects().First(g => g.name == "apartment").transform;

    // Plan inches (x east, y north, z up) to the apartment root's local space.
    public static Vector3 Plan(float x, float y, float z) => new Vector3(-x, z, -y) * 0.0254f;

    // Refreshes <name>.fbx. A piece already in the scene keeps its object, scripts and wiring and
    // just gets the new mesh; a new one is added at the given spot (plan inches, plan degrees).
    public static string Put(string name, float x = 0, float y = 0, float z = 0, float yaw = 0)
    {
        var path = $"{Dir}/Models/{name}.fbx";
        AssetDatabase.ImportAsset(path);
        var imp = (ModelImporter)AssetImporter.GetAtPath(path);
        imp.importAnimation = imp.importCameras = imp.importLights = imp.importBlendShapes = false;
        imp.animationType = ModelImporterAnimationType.None;
        imp.meshCompression = ModelImporterMeshCompression.Off;
        imp.importNormals = ModelImporterNormals.Import;
        // A piece that brings its own lightmap UVs keeps them: Unity's unwrap can lock up on folded cloth.
        imp.generateSecondaryUV = false;
        imp.SaveAndReimport();
        imp.generateSecondaryUV = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().Any(m => m.uv2.Length == 0);
        imp.secondaryUVMarginMethod = ModelImporterSecondaryUVMarginMethod.Calculate;
        imp.secondaryUVMinLightmapResolution = 20;
        var missing = "";
        foreach (var m in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().Select(m => m.name)
            .Concat(imp.GetExternalObjectMap().Keys.Select(k => k.name)).Distinct())
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>($"{Dir}/Materials/{m}.mat");
            if (mat == null) mat = Surface(m);
            if (mat == null) missing += " " + m;
            else imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m), mat);
        }
        imp.SaveAndReimport();
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        int there = Root.Cast<Transform>().Count(t => t.name == name);
        if (there == 0)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            go.transform.SetParent(Root, false);
            go.transform.localPosition = Plan(x, y, z);
            go.transform.localRotation = Quaternion.Euler(0f, -yaw, 0f);
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, (StaticEditorFlags)~0 & ~StaticEditorFlags.NavigationStatic & ~StaticEditorFlags.OffMeshLinkGeneration);
        }
        // Its old lightmap patch no longer fits the new mesh: light it from the volumes until the next bake.
        foreach (var r in Root.Cast<Transform>().Where(t => t.name == name).SelectMany(t => t.GetComponentsInChildren<MeshRenderer>(true)))
            r.lightmapIndex = -1;
        EditorSceneManager.MarkSceneDirty(Root.gameObject.scene);
        int tris = model.GetComponentsInChildren<MeshFilter>().Sum(f => (int)(f.sharedMesh.triangles.Length / 3));
        return $"{name}: {(there == 0 ? "added" : there + " updated in place")}, {tris} triangles{(missing == "" ? "" : ", no texture set for" + missing)}";
    }

    // The material for a texture set <name>_albedo / _mask / _normal / _emission in Textures.
    // Mask: R metallic, G occlusion, B height, A smoothness.
    public static Material Surface(string name, float alpha = 1f)
    {
        Texture2D Tex(string s) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/Textures/{name}{s}.png");
        if (Tex("_albedo") == null) return null;
        foreach (var s in new[] { "_albedo", "_mask", "_normal", "_emission" })
        {
            if (!(AssetImporter.GetAtPath($"{Dir}/Textures/{name}{s}.png") is TextureImporter t)) continue;
            t.textureType = s == "_normal" ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (s != "_normal") t.sRGBTexture = s != "_mask";
            t.mipmapEnabled = t.streamingMipmaps = true;
            t.anisoLevel = 8;
            t.maxTextureSize = 4096;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
            t.SaveAndReimport();
        }
        var path = $"{Dir}/Materials/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) AssetDatabase.CreateAsset(mat = new Material(Shader.Find(ShaderName)), path);
        mat.SetTexture("_DFG", AssetDatabase.LoadAssetAtPath<Texture>(DFG));
        mat.SetTexture("_NoiseTexSSR", null);
        mat.SetTexture("_WindNoiseTex", null);
        mat.SetInt("_LightVolumesToggle", 1);
        mat.SetInt("_AdditiveLightVolumesToggle", 1);
        mat.SetFloat("_LightVolumeBias", .25f);          // voxels inside furniture bake black
        mat.SetTexture("_MainTex", Tex("_albedo"));
        mat.SetColor("_Color", new Color(1, 1, 1, alpha));
        mat.SetInt("_PrimaryWorkflow", 1);
        mat.SetTexture("_PackedMap", Tex("_mask"));
        mat.SetInt("_SmoothnessToggle", 1);
        mat.SetInt("_MetallicChannel", 0);
        mat.SetInt("_OcclusionChannel", 1);
        mat.SetInt("_RoughnessChannel", 3);
        mat.SetFloat("_PackedMetallicStrength", 1f);
        mat.SetFloat("_PackedRoughnessStrength", 1f);
        mat.SetFloat("_PackedOcclusionStrength", 1f);
        mat.SetTexture("_NormalMap", Tex("_normal"));
        mat.SetFloat("_NormalStrength", 1f);
        bool glows = Tex("_emission") != null;
        mat.SetTexture("_EmissionMap", Tex("_emission"));
        mat.SetColor("_EmissionColor", glows ? Color.white : Color.black);
        mat.globalIlluminationFlags = glows ? MaterialGlobalIlluminationFlags.None : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        mat.shaderKeywords = new string[0];
        if (glows) mat.EnableKeyword("_EMISSION_ON");
        if (Tex("_normal") != null) mat.EnableKeyword("_NORMALMAP_ON");
        if (mat.GetInt("_ReflectionsToggle") == 1) mat.EnableKeyword("_REFLECTIONS_ON");
        if (mat.GetInt("_SpecularHighlightsToggle") == 1) mat.EnableKeyword("_SPECULAR_HIGHLIGHTS_ON");
        mat.EnableKeyword("_WORKFLOW_PACKED_ON");
        if (alpha < 1f)
        {
            mat.SetInt("_BlendMode", 3);
            Mochie.StandardEditor.SetBlendMode(mat);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // One picture. Eye, forward and up are plan metres, as in the scan's poses.
    public static void Shot(string file, Vector3 p, Vector3 f, Vector3 u, float fovY, int w, int h)
    {
        Vector3 V(Vector3 a) => new Vector3(-a.x, a.z, -a.y);
        var go = new GameObject("live_cam") { hideFlags = HideFlags.HideAndDontSave };
        var rt = new RenderTexture(w, h, 24) { antiAliasing = 8 };
        var c = go.AddComponent<Camera>();
        c.enabled = false; c.nearClipPlane = .02f; c.allowHDR = true; c.useOcclusionCulling = false; c.fieldOfView = fovY; c.targetTexture = rt;
        go.transform.SetPositionAndRotation(Root.TransformPoint(V(p)), Quaternion.LookRotation(V(f), V(u)));
        // Forward pictures taken by hand keep old (or no) reflection probes; one small deferred picture refreshes them.
        var small = RenderTexture.GetTemporary(16, 16, 24);
        c.targetTexture = small; c.renderingPath = RenderingPath.DeferredShading; c.Render();
        c.targetTexture = rt; c.renderingPath = RenderingPath.Forward;
        c.Render();
        RenderTexture.active = rt;
        var t = new Texture2D(w, h, TextureFormat.RGB24, false);
        t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
        File.WriteAllBytes(file, t.EncodeToPNG());
        RenderTexture.active = null; RenderTexture.ReleaseTemporary(small);
        Object.DestroyImmediate(t); Object.DestroyImmediate(go); rt.Release();
    }

    internal static bool EnsureProgram(string script)
    {
        string path = $"{Dir}/Scripts/{script}.asset";
        if (AssetDatabase.LoadAssetAtPath<UdonSharpProgramAsset>(path) != null) return false;
        var asset = ScriptableObject.CreateInstance<UdonSharpProgramAsset>();
        asset.sourceCsScript = AssetDatabase.LoadAssetAtPath<MonoScript>($"{Dir}/Scripts/{script}.cs");
        AssetDatabase.CreateAsset(asset, path);
        AssetDatabase.SaveAssets();
        UdonSharpProgramAsset.CompileAllCsPrograms(true);
        return true;
    }
}
