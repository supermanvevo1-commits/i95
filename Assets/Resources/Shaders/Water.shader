// Water, two kinds in one. Pools: clear, blue over a pale tiled floor, with caustics, the net of bright lines sunlight makes as
// the surface bends it onto the bottom. They form in the water, so that is where they are; rain breaks them up. Ponds and canals
// (_Clear 0): dark, with wind ripples and the sky in them. Rings spread where rain lands on either.
Shader "SurviveI95/Water"
{
    Properties
    {
        _BaseColor ("Deep color", Color) = (.1, .22, .22, 1)
        _Floor ("Floor color", Color) = (.62, .84, .88, 1)
        _Clear ("Clear, like a pool", Range(0, 1)) = 0
        _Depth ("Depth (m)", Float) = 1.4
        _Wave ("Wave height", Float) = .5
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _Floor; float _Clear, _Depth, _Wave;
            CBUFFER_END
            TEXTURE3D(_I95Noise); SAMPLER(sampler_I95Noise); float4 _I95Weather;

            struct A { float4 pos : POSITION; };
            struct V { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 rel : TEXCOORD1; half fog : TEXCOORD2; };
            V Vert(A i)
            {
                V o; o.world = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(o.world);
                o.rel = o.world - _WorldSpaceCameraPos + frac(_WorldSpaceCameraPos / 32.0) * 32.0; o.fog = ComputeFogFactor(o.pos.z); return o;
            }

            float4 N(float3 p) { float4 n = SAMPLE_TEXTURE3D(_I95Noise, sampler_I95Noise, p); return n * 2.0 - 1.0; }
            float3 Hash(float2 c)
            {
                uint n = (uint)(int)c.x * 374761393u + (uint)(int)c.y * 668265263u; n = (n ^ (n >> 13)) * 1274126177u; n ^= n >> 16;
                return float3(n & 1023u, (n >> 10) & 1023u, (n >> 20) & 1023u) / 1023.0;
            }

            float2 Rings(float2 p, float t, half rain)
            {
                float2 slope = 0;
                [unroll] for (int k = 0; k < 2; k++)
                {
                    float cells = 2.0 + k; float2 q = p * cells, c = floor(q), f = q - c; c = fmod(c + 4096.0 * cells, 32.0 * cells);
                    float3 h = Hash(c + k * 71.0); float clock = t * (.8 + .4 * h.z) + h.x * 7.0, life = frac(clock); float3 w = Hash(c + floor(clock) * 13.0 + k * 31.0);
                    float2 to = f - (.3 + .4 * w.xy); float d = length(to), ring = d - life * .42;
                    slope += to / max(d, 1e-3) * (sin(ring * 60.0) * smoothstep(.1, 0.0, abs(ring)) * (1.0 - life) * (1.0 - life) * smoothstep(.5, .38, d) * step(w.z, rain * 1.15));
                }
                return slope;
            }

            // How the surface over a spot leans, in moving waves of two sizes.
            float2 Lean(float2 p, float t) { return N(float3(p.x * .1875, t * .06, p.y * .1875)).xz + N(float3(p.y * .375 + .3, t * .10 + .4, p.x * .375)).zx * .45; }

            // Caustics from the light itself: each bit of surface bends its light a little to one side on the way down, so on the floor the
            // light is spread where neighboring rays part and piled up in lines where they cross. How much a small patch of light shrinks is
            // worked out from how the lean changes across it. Colors bend by slightly different amounts, so the lines have faint colored edges.
            half3 Net(float2 p, float t, float bend)
            {
                const float e = .12; float2 s = Lean(p, t), a = (Lean(p + float2(e, 0), t) - s) / e, b = (Lean(p + float2(0, e), t) - s) / e;
                float3 k = bend * float3(.93, 1.0, 1.07), patch = abs((1.0 + k * a.x) * (1.0 + k * b.y) - k * k * a.y * b.x);
                return min(1.0 / (patch + .09), 9.0);
            }

            half4 Frag(V i) : SV_Target
            {
                float t = _Time.y; float3 v = normalize(_WorldSpaceCameraPos - i.world); half rain = _I95Weather.z;
                float2 slope = N(float3(i.rel.x * .25 + t * .02, t * .05, i.rel.z * .25)).xz * .6 + N(float3(i.rel.x - t * .06, .5 + t * .09, i.rel.z + t * .03)).xz * .4;
                slope = slope * (.10 * _Wave) + Rings(i.rel.xz, _I95Weather.w, rain) * .5 * saturate(rain * 3.0);
                float3 n = normalize(float3(-slope.x, 1.0, -slope.y));
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world), i.world, half4(1, 1, 1, 1)); half3 beam = sun.color * (sun.shadowAttenuation * sun.distanceAttenuation);
                half3 sky = SampleSH(half3(0, 1, 0));

                // What comes up from below: the floor seen through bent light, losing its red on the way.
                half3 below = _BaseColor.rgb * (sky + beam * saturate(sun.direction.y) * .6);
                UNITY_BRANCH if (_Clear > .01)
                {
                    float3 down = refract(-v, n, 1.0 / 1.33); float deep = _Depth; float2 at = i.rel.xz + down.xz / max(-down.y, .25) * deep; float path = deep / max(-down.y, .25);
                    float2 tile = abs(frac(at * 3.3) - .5); half grout = 1.0 - .10 * smoothstep(.46, .49, max(tile.x, tile.y)) * saturate(1.0 - fwidth(at.x) * 5.0);
                    // The sun's own slant carries the net sideways on its way down.
                    float3 in2 = refract(-sun.direction, float3(0, 1, 0), 1.0 / 1.33); float2 lit = at - in2.xz / max(-in2.y, .3) * deep * .5;
                    float calm = 1.0 - saturate(rain * 1.4);
                    half3 net = lerp(1.0, Net(lit, t, .62), calm * saturate(sun.direction.y * 2.0) * saturate(1.2 - fwidth(at.x) * 4.0)); // evens out in rain, low sun and far away
                    half3 floorLit = _Floor.rgb * grout * (sky * .85 + beam * saturate(sun.direction.y) * net * .85);
                    half3 fade = exp(-path * half3(.42, .085, .05)); half3 water = half3(.03, .30, .42) * (sky + beam * .35 * saturate(sun.direction.y));
                    below = lerp(below, lerp(water, floorLit, fade), _Clear);
                }

                float nv = saturate(dot(n, v)); half f = .02 + .98 * pow(1.0 - nv, 5.0);
                float3 r = reflect(-v, n); r.y = abs(r.y); half3 above = GlossyEnvironmentReflection(r, .04 + rain * .12, 1.0h);
                float3 h = normalize(v + sun.direction); half3 glint = beam * (pow(saturate(dot(n, h)), 900.0) * 60.0 * saturate(sun.direction.y * 4.0));
                half3 lamps = 0;
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0; inputData.positionWS = i.world; inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.pos); uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalPerObjectLight(lightIndex, i.world); lamps += l.color * l.distanceAttenuation * (pow(saturate(dot(n, normalize(v + l.direction))), 300.0) * 6.0 + .04 * _BaseColor.rgb);
                LIGHT_LOOP_END
                #endif
                half3 c = lerp(below, above, f) + glint * (f + .04) + lamps;
                return half4(MixFog(c, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _Floor; float _Clear, _Depth, _Wave;
            CBUFFER_END
            float4 Vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode" = "DepthNormals" } ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _Floor; float _Clear, _Depth, _Wave;
            CBUFFER_END
            float4 Vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 Frag() : SV_Target { return half4(0, 1, 0, 0); }
            ENDHLSL
        }
    }
}
