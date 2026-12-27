// Doors, drawers and avatars take their light from the Light Volumes. On PC the television adds its own
// to those through a material in LTCGI's package, which has to be handed the saved atlas: a fresh
// checkout or an update of the package has it empty, and then everything that moves is near black by
// day. This hands it over before each VRChat build, or from Apartment > Link Light Volume Atlas.

using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using VRC.SDKBase.Editor.BuildPipeline;
using VRCLightVolumes;

public class LightAtlas : IVRCSDKBuildRequestedCallback
{
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

    public int callbackOrder => 69;     // after LTCGI's own (68)

    public bool OnBuildRequested(VRCSDKRequestedBuildType type)
    {
        if (type == VRCSDKRequestedBuildType.Scene) Link();
        return true;
    }

    [MenuItem("Apartment/Link Light Volume Atlas")]
    public static void Link()
    {
        var manager = Object.FindObjectOfType<LightVolumeManager>();
        if (manager == null) return;
        Texture3D atlas = manager.LightVolumeAtlasBase;
        if (atlas == null || !AssetDatabase.Contains(atlas))
        {
            string scene = manager.gameObject.scene.path;
            var saved = AssetDatabase.LoadAssetAtPath<Texture3D>(scene.Substring(0, scene.Length - ".unity".Length) + "/VRCLightVolumes/LightVolumeAtlas.asset");
            if (saved == null) { Debug.LogError("[LightAtlas] there is no saved Light Volume atlas: pack it before building, or everything that moves is black"); return; }
            manager.LightVolumeAtlasBase = atlas = saved;
        }
        // The manager hands the atlas to each material that adds to it.
        typeof(LightVolumeManager).GetMethod("EditorRefreshAtlasPostProcessors", Any)?.Invoke(manager, null);
        Material[] adds = manager.AtlasPostProcessorMaterials.Where(m => m != null).ToArray();
        for (int i = 0; i < adds.Length; i++)
        {
            string slot = manager.AtlasPostProcessorTextureNames[i];
            if (i == 0 && adds[i].GetTexture(slot) != atlas) adds[i].SetTexture(slot, atlas);
            EditorUtility.SetDirty(adds[i]);
            AssetDatabase.SaveAssetIfDirty(adds[i]);
        }
        UdonSharpEditor.UdonSharpEditorUtility.CopyProxyToUdon(manager);
        Debug.Log($"[LightAtlas] linked {AssetDatabase.GetAssetPath(atlas)} to {adds.Length} materials: " + string.Join(", ", adds.Select((m, i) => $"{m.name} {(m.GetTexture(manager.AtlasPostProcessorTextureNames[i]) ? "ok" : "EMPTY")}")));
    }
}
