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
#define APARTMENT_SPOTS 13
uniform float4 _Udon_LampSpots[APARTMENT_SPOTS];      // each glowing bulb: world position, strength
uniform float4 _Udon_LampSpotInfo[APARTMENT_SPOTS];   // which lamp it belongs to (one-hot, all zero = the fifth)
static float3 apartmentSpec = 0;             // the lamps' own highlight
static float apartmentReflection = -1;       // how lit this pixel is next to all lamps on

float3 ApartmentLamps(float2 uv, float3 baked, float3 n, float3 v, float3 f0, float rough, float3 wpos, float3 gn){
    [branch]
    if (_Udon_LampsBaked <= 0) return baked;
    float3 all = UNITY_SAMPLE_TEX2D(_Udon_LampLight, uv).rgb * _Udon_LampsBaked;
    float4 share = UNITY_SAMPLE_TEX2D_SAMPLER(_Udon_LampShare, _Udon_LampLight, uv);
    float rest = saturate(1 - dot(share, 1));
    float3 lit = all * (dot(share, _Udon_LampWeights) + rest * _Udon_LampWeight5);
    // direction: grooves, grain and paint texture catch the light
    float4 dir = UNITY_SAMPLE_TEX2D_SAMPLER(_Udon_LampDir, _Udon_LampLight, uv);
    float3 d = dir.xyz - .5;
    lit *= min(2.2, (dot(n, d) + .5) / max(.12, dir.a));
    // Gloss mirrors the bulbs themselves, from where they really hang. The lamp maps tell whether a bulb
    // reaches this spot: where much less of its light arrives than it would unhindered, it is hidden.
#ifndef SHADER_API_MOBILE       // thirteen bulbs for each pixel is too much for Quest and phones
    [branch]
    if (rough < .85){
        float a = max(.03, rough * rough), nv = saturate(dot(n, v)) + .02;
        float3 dn = fwidth(n); a = min(1, a + min(.3, dot(dn, dn) * .5));      // bumps smaller than a pixel widen the highlight
        float3 tint = lit / max(1e-4, dot(lit, float3(.2126, .7152, .0722)));
        float lum = dot(all, float3(.2126, .7152, .0722)), sum = 0;
        for (int k = 0; k < APARTMENT_SPOTS; k++){
            float4 one = _Udon_LampSpotInfo[k];
            bool five = dot(one, 1) < .5;
            float on = five ? _Udon_LampWeight5 : dot(one, _Udon_LampWeights);
            float3 l = _Udon_LampSpots[k].xyz - wpos;
            float d2 = dot(l, l);
            l *= rsqrt(d2);
            float nl = saturate(dot(n, l));
            [branch]
            if (on * nl > .001){
                float e = _Udon_LampSpots[k].w / d2, got = lum * (five ? rest : dot(one, share));
                float seen = smoothstep(.12, .5, got / max(1e-4, e * saturate(dot(gn, l)) * (k < 6 ? 6 : 1)));
                float3 h = normalize(l + v);
                float wide = min(1, a + .07 * rsqrt(d2)), nh = saturate(dot(n, h)), lh = saturate(dot(l, h));
                float q = nh * nh * (wide * wide - 1) + 1, g = wide * .5;
                float vis = .25 / ((nl * (1 - g) + g) * (nv * (1 - g) + g));
                float fr = pow(1 - lh, 5);
                sum += min(8, on * e * nl * seen * wide * wide / (q * q) * vis * (1 + fr * 20 * (1 - rough)));
            }
        }
        float3 gl = sum * 2.5 * tint * f0 * saturate((.85 - rough) * 8);      // cloth fades out of it instead of stopping at an edge
        apartmentSpec = gl / (1 + .45 * max(gl.r, max(gl.g, gl.b)));      // rolls off, so a flat metal lid keeps its colour
    }
#endif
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
