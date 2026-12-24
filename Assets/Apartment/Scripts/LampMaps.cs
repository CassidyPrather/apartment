// Hands the baked lamp light (LampBake) to the apartment's shader and lets each light
// switch fade its own lamp's part. Local only: the switches carry the synced state.

using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class LampMaps : UdonSharpBehaviour
{
    public Texture light;                  // all lamps together
    public Texture share;                  // how much of it each lamp gives
    public Texture direction;              // where it mostly comes from
    public float strength = 1f;            // exposure of the lamp light
    public float[] weights = new float[5];

    int weightsId, weight5Id;
    bool ready;

    void Start() => Prepare();

    void Prepare()
    {
        if (ready) return;
        ready = true;
        weightsId = VRCShader.PropertyToID("_Udon_LampWeights");
        weight5Id = VRCShader.PropertyToID("_Udon_LampWeight5");
        VRCShader.SetGlobalTexture(VRCShader.PropertyToID("_Udon_LampLight"), light);
        VRCShader.SetGlobalTexture(VRCShader.PropertyToID("_Udon_LampShare"), share);
        VRCShader.SetGlobalTexture(VRCShader.PropertyToID("_Udon_LampDir"), direction);
        VRCShader.SetGlobalFloat(VRCShader.PropertyToID("_Udon_LampsBaked"), strength);
        Push();
    }

    public void SetWeight(int lamp, float w)
    {
        weights[lamp] = w;
        Prepare();
        Push();
    }

    void Push()
    {
        VRCShader.SetGlobalVector(weightsId, new Vector4(weights[0], weights[1], weights[2], weights[3]));
        VRCShader.SetGlobalFloat(weight5Id, weights[4]);
    }
}
