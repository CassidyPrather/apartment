#ifndef APARTMENT_NIGHT_INCLUDED
#define APARTMENT_NIGHT_INCLUDED
// Apartment world addition (not part of Mochie): the day/night switch dims the baked
// lightmap and reflections at runtime (Udon can't swap lightmaps). Set by the
// DayNight UdonSharp script with VRCShader.SetGlobal*. Unset globals are 0, so
// _Udon_ApartmentNight = 0 means plain day lighting.
// Mochie's per-material Light Volume settings (its bundled LightVolumes.cginc declared
// them; the package's own include doesn't).
float3 lightVolumeL0;
float3 lightVolumeL1r;
float3 lightVolumeL1g;
float3 lightVolumeL1b;
float3 lvSpec;
int _LightVolumesToggle;
float _LightVolumeStrength;
int _AdditiveLightVolumesToggle;
float _AdditiveLightVolumeStrength;
int _LightVolumeSpecularity;
float _LightVolumeSpecularityStrength;
float _LightVolumeBias;

uniform float _Udon_ApartmentNight;          // 0 = day, 1 = night
uniform float4 _Udon_ApartmentNightTint;     // rgb multiplier on baked light at full night

// Room lamps, baked one at a time with bounce light and packed (LampBake.cs, lamps.py):
// all lamps together, the share of it each of the first four gives (the fifth has the rest),
// and the way it mostly comes from (as Unity's directional lightmaps: rgb direction, a the
// level to divide by). The light switches set the weights.
UNITY_DECLARE_TEX2D(_Udon_LampLight);
UNITY_DECLARE_TEX2D_NOSAMPLER(_Udon_LampShare);
UNITY_DECLARE_TEX2D_NOSAMPLER(_Udon_LampDir);
uniform float4 _Udon_LampWeights;            // lamps 1-4, 0 = off
uniform float _Udon_LampWeight5;
uniform float _Udon_LampsBaked;              // strength; 0 = no lamp maps in this scene
static float3 apartmentSpec = 0;             // the lamps' own highlight
static float apartmentReflection = -1;       // how lit this pixel is next to all lamps on

float3 ApartmentLamps(float2 uv, float3 baked, float3 n, float3 v, float3 f0, float rough){
    [branch]
    if (_Udon_LampsBaked <= 0) return baked;
    float3 all = UNITY_SAMPLE_TEX2D(_Udon_LampLight, uv).rgb * _Udon_LampsBaked;
    float4 share = UNITY_SAMPLE_TEX2D_SAMPLER(_Udon_LampShare, _Udon_LampLight, uv);
    float rest = saturate(1 - dot(share, 1));
    float3 lit = all * (dot(share, _Udon_LampWeights) + rest * _Udon_LampWeight5);
    // direction: grooves, grain and paint texture catch the light, and gloss gets a highlight
    float4 dir = UNITY_SAMPLE_TEX2D_SAMPLER(_Udon_LampDir, _Udon_LampLight, uv);
    float3 d = dir.xyz - .5;
    float focus = saturate(length(d) * 2);
    float3 l = d / max(1e-3, length(d));
    lit *= min(2.2, (dot(n, d) + .5) / max(.12, dir.a));
    float3 h = normalize(l + v);
    float a2 = max(.0016, rough * rough * rough * rough), nh = saturate(dot(n, h)), lh = saturate(dot(l, h));
    float q = nh * nh * (a2 - 1) + 1;
    apartmentSpec = lit * f0 * focus * focus * saturate(dot(n, l) * 4) * min(12, a2 / (q * q * max(.1, lh * lh) * (rough * 4 + 2)));
    float3 col = baked + lit;
    // The probes are baked with every lamp on, so reflections follow how much of that is left.
    apartmentReflection = min(2, dot(col, float3(.2126, .7152, .0722)) / max(.02, dot(all, float3(.2126, .7152, .0722))));
    return col;
}

float3 ApartmentNightDim(float3 baked){
    return lerp(baked, baked * _Udon_ApartmentNightTint.rgb, saturate(_Udon_ApartmentNight));
}

float3 ApartmentReflectionDim(float3 refl, float3 light){
    if (_Udon_LampsBaked <= 0) return ApartmentNightDim(refl);
    // moving things have no lamp map: judge by how lit they are
    return refl * (apartmentReflection >= 0 ? apartmentReflection : saturate(dot(light, float3(.2126, .7152, .0722)) * 1.6));
}
#endif
