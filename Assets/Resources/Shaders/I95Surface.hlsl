// The game's own surface: Unity's standard lit surface, plus what a photo and one shine number can't give.
//  - procedural noise (a small 3D picture made in code by SurfaceKit): fine bumps, uneven shine and uneven color at any scale
//  - car paint: a clear coat over metal flakes, reflecting the road below the horizon and the sky above it
//  - skin: light that enters, spreads and leaves again (a pre-integrated scattering table), and glows through thin parts
//  - a rim of light where a surface turns away from you (Fresnel)
//  - rain: a wet film, puddles in the low places, ripples from the drops, and a mirrored picture of the scene in them
// It keeps Unity's own list of per-material numbers, so the shadow and depth passes can be Unity's and batching still works.
// Four of those numbers that the standard surface doesn't use here are given new jobs just below.
#ifndef I95_SURFACE_INCLUDED
#define I95_SURFACE_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#if defined(LOD_FADE_CROSSFADE)
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
#endif

#define _GrainBump   _SpecColor.x            // how deep the noise's bumps are
#define _GrainFreq   _SpecColor.y            // noise tiles per meter (or per UV unit)
#define _GrainShine  _SpecColor.z            // how much it varies the shine
#define _GrainColor  _SpecColor.w            // how much it varies the color
#define _WetTakes    _Parallax               // 0 stays dry, up to 1 a road that holds puddles
#define _RimAmount   _DetailAlbedoMapScale   // the rim of light

TEXTURE3D(_I95Noise);   SAMPLER(sampler_I95Noise);    // rgb: the noise's slope, a: its value
TEXTURE2D(_I95SkinLut); SAMPLER(sampler_I95SkinLut);
TEXTURE2D(_I95Planar);  SAMPLER(sampler_I95Planar);   // the scene seen in a mirror lying on the road
TEXTURE2D(_I95Roof);    SAMPLER(sampler_I95Roof);     // height of whatever is highest, seen from above: what keeps rain off
float4 _I95Weather;     // x wet film, y how full the puddles are, z rain falling now, w seconds
float4 _I95PlanarPlane; // the mirror's plane: xyz normal, w offset
float4 _I95PlanarOn;    // x 1 while this camera has the mirror picture
float4x4 _I95RoofFrom;  // world to roof picture
float4 _I95RoofRange;   // x lowest height, y height span, z 1 when there is a picture, w 1 when depth runs backward
float _I95Night;        // 0 day, 1 after dark
float4 _I95Gfx;         // x noise, y rim, z skin scattering, w car paint: 1 on, 0 off (for comparing)

#define NOISE_WRAP 32.0 // meters; every noise size used divides this, so nothing jumps as the camera moves

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float4 tangentOS  : TANGENT;
    float2 texcoord   : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float2 uv         : TEXCOORD0;
    float3 positionWS : TEXCOORD1;
    float3 normalWS   : TEXCOORD2;
    half4  tangentWS  : TEXCOORD3;
    float3 noisePos   : TEXCOORD4;
    half   fogFactor  : TEXCOORD5;
    half3  vertexSH   : TEXCOORD6;
    float4 positionCS : SV_POSITION;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

Varyings SurfaceVertex(Attributes input)
{
    Varyings o = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
    VertexNormalInputs n = GetVertexNormalInputs(input.normalOS, input.tangentOS);
    o.positionCS = p.positionCS; o.positionWS = p.positionWS;
    o.normalWS = n.normalWS; o.tangentWS = half4(n.tangentWS, input.tangentOS.w * GetOddNegativeScale());
    o.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);
#if defined(_NOISE_OBJECT)
    // Sticks to a thing that moves, in its own meters.
    float3 size = float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21), length(UNITY_MATRIX_M._m02_m12_m22));
    o.noisePos = input.positionOS.xyz * size;
#elif defined(_NOISE_UV)
    o.noisePos = float3(o.uv, 0.0); // people: their skin bends, so the noise follows the picture on it
#else
    // Far from the world's middle a position is only good to a few millimeters, so measure from the camera.
    o.noisePos = p.positionWS - _WorldSpaceCameraPos + frac(_WorldSpaceCameraPos / NOISE_WRAP) * NOISE_WRAP;
#endif
#if !defined(_FOG_FRAGMENT)
    o.fogFactor = ComputeFogFactor(p.positionCS.z);
#endif
    o.vertexSH = SampleSHVertex(n.normalWS);
    return o;
}

half4 NoiseAt(float3 p) { half4 n = SAMPLE_TEXTURE3D(_I95Noise, sampler_I95Noise, p); n.xyz = n.xyz * 2.0 - 1.0; n.w = n.w * 2.0 - 1.0; return n; }

// Bends a normal by a slope that lies in the world.
float3 Bend(float3 n, float3 slope) { return normalize(n - (slope - n * dot(slope, n))); }

// ---------------------------------------------------------------- rain

float3 Hash3(float2 c) // three random numbers for a grid cell, the same way the scene builder makes them
{
    uint n = (uint)(int)c.x * 374761393u + (uint)(int)c.y * 668265263u; n = (n ^ (n >> 13)) * 1274126177u; n ^= n >> 16;
    return float3(n & 1023u, (n >> 10) & 1023u, (n >> 20) & 1023u) / 1023.0;
}

// Rings spreading from drops: three sizes of grid, one drop at a time in each cell, somewhere new every time.
half2 Ripples(float2 p, float t, half rain)
{
    half2 slope = 0;
    [unroll] for (int k = 0; k < 3; k++)
    {
        float cells = 2.0 + k; float2 q = p * cells, c = floor(q), f = q - c;
        c = fmod(c + 4096.0 * cells, NOISE_WRAP * cells);
        float3 h = Hash3(c + k * 71); float clock = t * (1.1 + .5 * h.z) + h.x * 7.0, life = frac(clock);
        float3 w = Hash3(c + floor(clock) * 13.0 + k * 31);
        float2 to = f - (.3 + .4 * w.xy); float d = length(to), ring = d - life * .42;
        half wave = sin(ring * 70.0) * smoothstep(.09, 0.0, abs(ring)) * (1.0 - life) * (1.0 - life) * smoothstep(.5, .38, d);
        slope += half2(to / max(d, 1e-3)) * wave * step(w.z, rain * 1.15);
    }
    return slope;
}

// 1 under open sky, 0 under a bridge or a canopy.
half OpenSky(float3 positionWS)
{
    if (_I95RoofRange.z < .5) return 1.0;
    float3 at = mul(_I95RoofFrom, float4(positionWS, 1.0)).xyz;
    float2 edge = abs(at.xy - .5);
    if (max(edge.x, edge.y) > .495) return 1.0;
    // A few taps, so the edge of the dry patch under a bridge is soft, as wind makes it.
    half open = 0; const float2 step2 = float2(1.0, -1.0) * (1.2 / 512.0);
    [unroll] for (int k = 0; k < 4; k++)
    {
        float raw = SAMPLE_TEXTURE2D_LOD(_I95Roof, sampler_PointClamp, at.xy + (k == 0 ? step2.xx : k == 1 ? step2.xy : k == 2 ? step2.yx : step2.yy), 0).r;
        if (_I95RoofRange.w < .5) raw = 1.0 - raw;
        open += positionWS.y > _I95RoofRange.x + raw * _I95RoofRange.y - 3.6 ? .25 : 0.0; // lower than this is a car passing, not a roof
    }
    return open;
}

struct Wet { half film; half puddle; };

Wet WetSurface(inout SurfaceData s, inout float3 normalWS, float3 geoNormal, float3 positionWS, float3 np, float2 uv)
{
    Wet w; w.film = 0; w.puddle = 0;
    // Over 1: ground that's hosed down every evening, damp after dark even without rain.
    half damp = saturate(_WetTakes - 1.0) * _I95Night, wetNow = max(_I95Weather.x, damp), fullNow = max(_I95Weather.y, damp * .72);
    UNITY_BRANCH if (wetNow > .003 && _WetTakes > .001)
    {
    half open = max(OpenSky(positionWS), damp * .8); // the hose reaches under a canopy, rain doesn't
    half up = saturate(geoNormal.y);
    half reach = min(1.0, _WetTakes * 2.0) * open;
    w.film = wetNow * reach * lerp(.45, 1.0, up * up); // walls get less than the ground
    #if defined(_KIND_PAINT)
        // Beads on waxed paint: rounded bumps, more of them on top.
        half4 bead = NoiseAt(np * 8.0);
        half on = smoothstep(.12, .34, bead.w) * w.film * (.35 + .65 * up);
        normalWS = Bend(normalWS, TransformObjectToWorldDir(bead.xyz, false) * on * .55);
    #else
        if (_WetTakes > .55 && up > .9)
        {
            // Water lies where the ground is low: broad unevenness, finer dips, and the ruts tires press into a lane.
            half low = NoiseAt(np * float3(.0625, .0625, .0625)).w * .75 + NoiseAt(np * .25 + .37).w * .45;
            #if defined(_KIND_ROAD)
                float across = frac(uv.x * (7.0 / 3.66)) - .5; // the lane pictures run one per 7 m from the lanes' left edge
                half2 rut = half2(across - .246, across + .246) / .1; low += .3 * (exp(-rut.x * rut.x) + exp(-rut.y * rut.y)) - .06;
            #endif
            half level = lerp(1.25, .24, fullNow) - damp * .34;
            w.puddle = smoothstep(level, level + .16, low) * open * saturate((up - .97) * 60.0 + .5);
        }
        half porous = saturate(1.0 - s.metallic * 1.5) * saturate((.75 - s.smoothness) * 2.0);
        s.albedo *= lerp(1.0, .5, max(w.film, w.puddle) * porous);          // a wet, open-pored surface goes dark
        s.smoothness = lerp(s.smoothness, max(s.smoothness, .74 + .12 * damp), w.film * .85);
        s.smoothness = lerp(s.smoothness, .965, w.puddle);
        normalWS = normalize(lerp(normalWS, geoNormal, max(w.puddle, w.film * .35)));
        half2 ring = up > .9 && _I95Weather.z > .01 ? Ripples(np.xz, _I95Weather.w, _I95Weather.z) : 0;
        normalWS = Bend(normalWS, float3(ring.x, 0.0, ring.y) * (w.puddle * .42 + w.film * .07));
    #endif
    }
    return w;
}

// What the mirrored picture adds in place of the plain sky the standard reflection shows.
half3 PlanarInstead(BRDFData brdf, float3 positionWS, float3 normalWS, half3 viewWS, float2 screenUV, Wet w)
{
#if !defined(_KIND_PAINT) && !defined(_KIND_SKIN)
    half much = max(w.puddle, w.film * .8) * _I95PlanarOn.x;
    float off = dot(_I95PlanarPlane.xyz, positionWS) + _I95PlanarPlane.w;
    much *= saturate(1.6 - abs(off) * 1.1); // only what lies in the mirror's plane
    half3 add = 0;
    UNITY_BRANCH if (much > .01)
    {
    float2 uv = screenUV + (normalWS.xz - _I95PlanarPlane.xz) * float2(.10, .16);
    half lod = (1.0 - w.puddle) * 4.2 + brdf.perceptualRoughness * 1.5;
    // On rough wet asphalt a light smears toward you, not sideways: a few taps up and down.
    half3 seen = SAMPLE_TEXTURE2D_LOD(_I95Planar, sampler_I95Planar, uv, lod).rgb * .4;
    half stretch = lerp(.075, .004, w.puddle);
    seen += SAMPLE_TEXTURE2D_LOD(_I95Planar, sampler_I95Planar, uv + float2(0, stretch), lod).rgb * .2;
    seen += SAMPLE_TEXTURE2D_LOD(_I95Planar, sampler_I95Planar, uv - float2(0, stretch), lod).rgb * .2;
    seen += SAMPLE_TEXTURE2D_LOD(_I95Planar, sampler_I95Planar, uv + float2(0, stretch * 2.2), lod).rgb * .1;
    seen += SAMPLE_TEXTURE2D_LOD(_I95Planar, sampler_I95Planar, uv - float2(0, stretch * 2.2), lod).rgb * .1;
    half nv = saturate(dot(normalWS, viewWS));
    half fresnel = Pow4(1.0 - nv);
    half3 sky = GlossyEnvironmentReflection(reflect(-viewWS, normalWS), positionWS, brdf.perceptualRoughness, 1.0h, screenUV);
    add = (seen * (1.0 + 1.5 * saturate(_WetTakes - 1.0) * _I95Night) - sky) * EnvironmentBRDFSpecular(brdf, fresnel) * much; // a hosed lot shows its lights a little more than it should: it's what people remember
    }
    return add;
#else
    return 0;
#endif
}

// ---------------------------------------------------------------- lighting

// The sky picture has nothing below the horizon; a real car's side mirrors the road there. That dark line is what makes paint look like paint.
half3 SkyOverRoad(half3 r, float3 positionWS, half rough, float2 screenUV, half3 sunColor)
{
    half3 sky = GlossyEnvironmentReflection(r, positionWS, rough, 1.0h, screenUV);
    half3 road = (SampleSH(half3(0, 1, 0)) + sunColor * .5) * .085;
    return lerp(road, sky, smoothstep(-.10 - rough * .4, .05 + rough * .4, r.y));
}

struct SkinAt { half curve; half thin; float3 soft; };

half3 SkinLight(BRDFData brdf, Light light, float3 n, half3 v, SkinAt k)
{
    half nl = dot(k.soft, light.direction);
    half3 spread = SAMPLE_TEXTURE2D_LOD(_I95SkinLut, sampler_LinearClamp, float2(nl * .5 + .5, k.curve), 0).rgb;
    // Red light travels furthest, so the edge of a shadow on skin is warm.
    half3 shade = pow(max(light.shadowAttenuation, 1e-3), half3(.62, .95, 1.05));
    half3 c = brdf.diffuse * spread * shade;
    // Light behind an ear or a nostril comes through red.
    half through = pow(saturate(dot(v, -normalize(light.direction + n * .35))), 5.0) * k.thin * light.shadowAttenuation;
    c += brdf.diffuse * half3(1.0, .28, .14) * through * 1.6;
    // Two layers of shine: the skin itself and the thin oil on it.
    half snl = saturate(dot(n, light.direction)) * light.shadowAttenuation;
    c += brdf.specular * DirectBRDFSpecular(brdf, n, light.direction, v) * snl;
    BRDFData oil = brdf; oil.roughness = max(brdf.roughness * .6, HALF_MIN_SQRT); oil.roughness2 = oil.roughness * oil.roughness; oil.roughness2MinusOne = oil.roughness2 - 1.0; oil.normalizationTerm = oil.roughness * 4.0 + 2.0;
    c += brdf.specular * DirectBRDFSpecular(oil, n, light.direction, v) * snl * .06;
    return c * light.color * light.distanceAttenuation;
}

half3 PaintCoat(Light light, BRDFData coat, float3 n, half3 v, half mask)
{
    return light.color * (light.distanceAttenuation * light.shadowAttenuation * saturate(dot(n, light.direction)) * kDielectricSpec.r * mask) * DirectBRDFSpecular(coat, n, light.direction, v);
}

half4 SurfaceFragment(Varyings input, bool front : SV_IsFrontFace) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
#ifdef LOD_FADE_CROSSFADE
    LODFadeCrossFade(input.positionCS);
#endif
    SurfaceData s;
    InitializeStandardLitSurfaceData(input.uv, s);
#if defined(_METALLICSPECGLOSSMAP) && defined(_GLTF_MR)
    // glTF keeps roughness in green and metal in blue.
    half4 mr = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, input.uv);
    s.metallic = mr.b * _Metallic; s.smoothness = 1.0 - saturate(mr.g * (1.0 - _Smoothness));
    #if !defined(_OCCLUSIONMAP)
    s.occlusion = lerp(1.0, mr.r, _OcclusionStrength); // and, in our own pictures, how open to the sky a spot is in red
    #endif
#endif

    // ---- normal
    float3 geo = normalize(input.normalWS) * (front ? 1.0 : -1.0); // the inside of a collar or a hood is lit from its own side
    float3 tangent = input.tangentWS.xyz, bitangent = input.tangentWS.w * cross(geo, tangent);
    float3 n = geo;
    // Glass set into a wall is flat: neither the wall's plaster nor the noise's bumps carry over onto it.
    half glass = 0;
#if defined(_METALLICSPECGLOSSMAP) && !defined(_KIND_PAINT)
    glass = smoothstep(.70, .86, s.smoothness);
    #if defined(_NORMALMAP) && defined(_DETAIL)
    s.normalTS = normalize(lerp(s.normalTS, SampleNormal(input.uv, TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), _BumpScale), glass));
    #endif
#endif
#if defined(_NORMALMAP) || defined(_DETAIL)
    n = normalize(TransformTangentToWorld(s.normalTS, half3x3(tangent, bitangent, geo)));
#endif
    half3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);

    // ---- procedural noise: a fine layer and one eight times broader
    float3 np = input.noisePos * _GrainFreq;
    half4 fine = NoiseAt(np), broad = NoiseAt(np.zxy * .125 + .31);
#if defined(_NOISE_UV)
    broad *= .3; // cloth and skin are even over a hand's width
#endif
    half grain = _I95Gfx.x * (1.0 - glass);
    half3 slope = (fine.xyz + broad.yzx * .5) * (_GrainBump * grain);
#if defined(_NOISE_OBJECT)
    slope = TransformObjectToWorldDir(slope, false);
#elif defined(_NOISE_UV)
    slope = tangent * slope.x + bitangent * slope.y;
#endif
    float3 coatN = n;
#if defined(_KIND_PAINT)
    // The coat ripples very slightly (orange peel); the flakes under it each face their own way.
    half4 flake = NoiseAt(input.noisePos * 64.0);
    coatN = Bend(n, slope);
    n = Bend(n, TransformObjectToWorldDir(flake.yzx, false) * (.22 * grain * s.metallic));
#else
    n = Bend(n, slope);
#endif
    half uneven = (broad.w + fine.w * .5) * grain;
    s.smoothness = saturate(s.smoothness + uneven * _GrainShine);
    s.albedo *= 1.0 + uneven * _GrainColor;

    // ---- rain
    Wet wet = WetSurface(s, n, geo, input.positionWS, input.noisePos, input.uv);
#if defined(_KIND_PAINT)
    coatN = lerp(coatN, n, wet.film);
#endif

    InputData d = (InputData)0;
    d.positionWS = input.positionWS; d.positionCS = input.positionCS; d.normalWS = n; d.viewDirectionWS = v;
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    d.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
#endif
    d.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
    d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
    d.bakedGI = SampleSHPixel(input.vertexSH, n);
    d.shadowMask = half4(1, 1, 1, 1);
#if defined(_DBUFFER)
    ApplyDecalToSurfaceData(input.positionCS, s, d); n = d.normalWS;
#endif

    BRDFData brdf; InitializeBRDFData(s, brdf);
    AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(d, s);
    uint layers = GetMeshRenderingLayer();
    Light sun = GetMainLight(d, d.shadowMask, ao);
    const BRDFData none = (BRDFData)0;
    half nv = saturate(dot(coatN, v));

    // ---- light from all around
    half3 color;
#if defined(_KIND_PAINT)
    half mask = _ClearCoatMask * _I95Gfx.w;
    BRDFData coat = (BRDFData)0; coat.perceptualRoughness = 1.0 - lerp(_ClearCoatSmoothness, .97, wet.film);
    coat.roughness = max(coat.perceptualRoughness * coat.perceptualRoughness, HALF_MIN_SQRT); coat.roughness2 = max(coat.roughness * coat.roughness, HALF_MIN);
    coat.normalizationTerm = coat.roughness * 4.0 + 2.0; coat.roughness2MinusOne = coat.roughness2 - 1.0;
    half fc = kDielectricSpec.x + kDielectricSpec.a * Pow4(1.0 - nv) * (1.0 - nv); // Schlick
    half3 under = SkyOverRoad(reflect(-v, n), input.positionWS, brdf.perceptualRoughness, d.normalizedScreenSpaceUV, sun.color);
    color = EnvironmentBRDF(brdf, d.bakedGI, under, Pow4(1.0 - saturate(dot(n, v))));
    half3 mirror = SkyOverRoad(reflect(-v, coatN), input.positionWS, coat.perceptualRoughness, d.normalizedScreenSpaceUV, sun.color);
    color = (color * (1.0 - fc * mask) + mirror * (fc * mask)) * ao.indirectAmbientOcclusion;
#else
    color = GlobalIllumination(brdf, none, 0.0, d.bakedGI, ao.indirectAmbientOcclusion, input.positionWS, n, v, d.normalizedScreenSpaceUV);
    color += PlanarInstead(brdf, input.positionWS, n, v, d.normalizedScreenSpaceUV, wet) * ao.indirectAmbientOcclusion;
#endif

    // ---- lamps and the sun
#if defined(_KIND_SKIN)
    SkinAt k; k.curve = saturate(length(fwidth(geo)) / max(length(fwidth(input.positionWS)), 1e-5) * .010); // 1 at a bend of 1 cm
    k.thin = smoothstep(.25, .9, k.curve); k.soft = normalize(lerp(n, geo, .55)); // scattering blurs the fine bumps out of the shading, not out of the shine
    bool skin = _I95Gfx.z > .5;
    #define SHADE(l) (skin ? SkinLight(brdf, l, n, v, k) : LightingPhysicallyBased(brdf, l, n, v))
#elif defined(_KIND_PAINT)
    #define SHADE(l) (LightingPhysicallyBased(brdf, l, n, v) * (1.0 - fc * mask) + PaintCoat(l, coat, coatN, v, mask))
#else
    #define SHADE(l) LightingPhysicallyBased(brdf, l, n, v)
#endif
#ifdef _LIGHT_LAYERS
    if (IsMatchingLightLayer(sun.layerMask, layers))
#endif
        color += SHADE(sun);
#if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = d; // the name Unity's light loop looks for
    uint pixelLightCount = GetAdditionalLightsCount();
    #if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
    {
        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
        Light light = GetAdditionalLight(lightIndex, d, d.shadowMask, ao);
        #ifdef _LIGHT_LAYERS
        if (IsMatchingLightLayer(light.layerMask, layers))
        #endif
            color += SHADE(light);
    }
    #endif
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light light = GetAdditionalLight(lightIndex, d, d.shadowMask, ao);
        #ifdef _LIGHT_LAYERS
        if (IsMatchingLightLayer(light.layerMask, layers))
        #endif
            color += SHADE(light);
    LIGHT_LOOP_END
#endif

    // ---- the rim: sky light, and the sun when it's behind
    half edge = Pow4(1.0 - saturate(dot(lerp(geo, coatN, .5), v))) * _RimAmount * _I95Gfx.y;
    if (edge > .002)
    {
        half3 back = sun.color * (sun.shadowAttenuation * saturate(.35 - dot(v, sun.direction) * .65) * saturate(dot(n, sun.direction) + .45));
        color += (SampleSH(n) * .55 + back * .5) * lerp(half3(1, 1, 1), s.albedo * 2.0, .35) * edge * ao.indirectAmbientOcclusion;
    }

    color += s.emission;
    color = MixFog(color, d.fogCoord);
    return half4(min(color, HALF_MAX), OutputAlpha(s.alpha, IsSurfaceTypeTransparent()));
}

#endif
