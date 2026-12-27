// Quest and iPhone get the same scene as the PC, made lighter while it is being built: fewer
// triangles, and thinner leaves on the ficus. No model, material or scene file is changed. How large
// each texture is there stands in its own import settings, under Android and iPhone.
// The first build works it all out, which takes some minutes; Library/Simplified keeps it for the next.

using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

public class PhoneBuild : IProcessSceneWithReport
{
    const float Error = .004f;                      // metres a surface may move

    public int callbackOrder => -1000;              // before Unity joins still parts into large meshes

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        var target = EditorUserBuildSettings.activeBuildTarget;
        if (target != BuildTarget.Android && target != BuildTarget.iOS) return;
        WithoutTelevisionLight(scene);
        var filters = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MeshFilter>(true))
            .Where(f => f.sharedMesh != null && f.GetComponent<MeshRenderer>() != null && AssetDatabase.GetAssetPath(f.sharedMesh).StartsWith("Assets/Apartment/")).ToArray();
        if (filters.Length == 0) return;
        var meshes = filters.Select(f => f.sharedMesh).Distinct().ToArray();
        var made = Lighter(meshes);
        var to = new Dictionary<Mesh, Mesh>();
        for (int i = 0; i < meshes.Length; i++) to[meshes[i]] = made[i];
        foreach (var f in filters) f.sharedMesh = to[f.sharedMesh];
        Debug.Log($"[PhoneBuild] {meshes.Sum(Triangles)} triangles made {made.Sum(Triangles)}");
    }

    // The television's light on the room is too dear there, so the Light Volumes are read as they were baked.
    static void WithoutTelevisionLight(Scene scene)
    {
        T[] All<T>() where T : Component => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();
        var manager = All<VRCLightVolumes.LightVolumeManager>().FirstOrDefault();
        var tv = All<pi.LTCGI.LTCGI_Controller>().FirstOrDefault();
        if (manager == null || tv == null) return;
        manager.LightVolumeAtlas = manager.LightVolumeAtlasBase;
        manager.AtlasPostProcessorTargets = new RenderTexture[0];
        manager.AtlasPostProcessorMaterials = new Material[0];
        manager.AtlasPostProcessorTextureNames = new string[0];
        UdonSharpEditor.UdonSharpEditorUtility.CopyProxyToUdon(manager);
        // A volume that only says where the television reaches is no light by itself.
        foreach (var adapter in tv.GetComponents<pi.LTCGI.LVAdapter.LV_LTCGI_Adapter>())
            foreach (int id in adapter.LTCGIEnabledLightVolumeIDs)
            {
                var volume = manager.LightVolumeInstances[id];
                volume.Intensity = 0;
                UdonSharpEditor.UdonSharpEditorUtility.CopyProxyToUdon(volume);
                volume.gameObject.SetActive(false);
            }
        foreach (var t in All<Transform>()) if (t != null && t.name == "LTCGI_USharpVideoAdapter") Object.DestroyImmediate(t.gameObject);
        Debug.Log($"[PhoneBuild] left out {tv.name}; the light comes from {manager.LightVolumeAtlas}");
        Object.DestroyImmediate(tv.gameObject);
    }

    static long Triangles(Mesh m) => Enumerable.Range(0, m.subMeshCount).Sum(s => (long)m.GetIndexCount(s)) / 3;

    static Mesh[] Lighter(Mesh[] meshes)
    {
        Mesh[] made = Simplify.Copy(meshes, _ => Error, 2);
        foreach (Mesh m in made) if (m.name == "ficus") Simplify.Thin(m, 4, .14f, 1.7f);
        return made;
    }
}
