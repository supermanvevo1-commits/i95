// Fog with light in it. For each spot on the screen a ray is walked from the eye into the scene; at every step the air there is
// lit by the sun (with its shadows and the clouds' shadows, so beams show between buildings and under bridges), by the sky, and
// by the lamps and headlights around it. Worked out at half size, smoothed without smearing over edges, and laid over the picture.
Shader "Hidden/SurviveI95/VolumetricFog"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        float EyeDepth(float2 uv) { return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams); }
        ENDHLSL

        Pass
        {
            Name "March"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment March
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE3D(_I95Noise); SAMPLER(sampler_I95Noise);
            float4 _FogAir;    // x thickness everywhere (per m), y extra near the ground, z how fast that thins with height (per m), w ground height
            float4 _FogLook;   // x how far the walk goes (m), y how patchy, z lamp gain, w sun gain
            float4 _FogDrift;  // xyz how far the wind has carried the patches (m), w how many steps
            float4 _FogTint;   // what the mist itself looks like

            // Mist throws light mostly onward: bright toward the sun, faint away from it.
            float Phase(float c, float g) { float g2 = g * g; return (1.0 - g2) / (12.566 * pow(max(1.0 + g2 - 2.0 * g * c, 1e-3), 1.5)); }

            half3 Lamps(float3 at, float3 ray, float2 uv)
            {
                half3 sum = 0;
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0; inputData.positionWS = at; inputData.normalizedScreenSpaceUV = uv;
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalPerObjectLight(lightIndex, at);
                    sum += l.color * (l.distanceAttenuation / (1.0 + .9 * l.distanceAttenuation)) * (Phase(dot(ray, l.direction), .55) + .035);
                LIGHT_LOOP_END
                #endif
                return sum;
            }

            half4 March(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float raw = SampleSceneDepth(uv);
                float3 end = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP), eye = _WorldSpaceCameraPos;
                float3 ray = end - eye; float far = length(ray); ray /= max(far, 1e-3);
                #if UNITY_REVERSED_Z
                if (raw <= 0.0) far = 1e5;
                #endif
                float reach = min(far, _FogLook.x);
                int steps = (int)_FogDrift.w;
                // Each spot starts its walk a little differently, so the steps blur into each other instead of showing as shells.
                float jitter = InterleavedGradientNoise(input.positionCS.xy, 0);
                Light sun = GetMainLight();
                float phase = Phase(dot(ray, sun.direction), .72) * .75 + Phase(dot(ray, sun.direction), .1) * .25;
                half3 sky = unity_FogColor.rgb * .85 + SampleSH(half3(0, 1, 0)) * .15; // thick mist is about as bright as the horizon
                float3 lit = 0; float through = 1.0, was = 0.0; half3 lamps = 0;
                [loop] for (int i = 0; i < steps; i++)
                {
                    // Short steps near the eye, long ones far off.
                    float t = (i + 1.0) / steps, to = reach * t * t; float len = to - was; float d = was + len * jitter; was = to;
                    float3 at = eye + ray * d; float up = max(at.y - _FogAir.w, 0.0);
                    float low = _FogAir.y * exp(-up * _FogAir.z);
                    if (_FogLook.y > .01 && low > 1e-5)
                    {
                        float3 q = (at - _FogDrift.xyz) * float3(.0156, .05, .0156);
                        float n = SAMPLE_TEXTURE3D_LOD(_I95Noise, sampler_I95Noise, q, 0).a + SAMPLE_TEXTURE3D_LOD(_I95Noise, sampler_I95Noise, q * 3.1 + .4, 0).a * .5 - .75;
                        low *= saturate(1.0 + n * 3.0 * _FogLook.y);
                    }
                    float thick = _FogAir.x + low;
                    half shade = 1.0;
                    #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                    shade = MainLightRealtimeShadow(TransformWorldToShadowCoord(at));
                    #endif
                    half3 beam = sun.color * shade;
                    #if defined(_LIGHT_COOKIES)
                    beam *= SampleMainLightCookie(at);
                    #endif
                    float3 here = beam * (phase * _FogLook.w) + sky;
                    if ((i & 1) == 0) lamps = _FogLook.z > .01 && d < 110.0 ? Lamps(at, ray, uv) * _FogLook.z : 0; // every other step is enough: a gas station has forty of them
                    here += lamps;
                    float dim = exp(-thick * len);
                    lit += through * (1.0 - dim) * here * _FogTint.rgb; through *= dim;
                }
                return half4(min(lit, 60.0), through);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Smooth"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Smooth
            float4 _FogWay; // one step across or down, in screen fractions
            half4 Smooth(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord; float mid = EyeDepth(uv); half4 sum = 0; float total = 0;
                [unroll] for (int i = -5; i <= 5; i++)
                {
                    float2 at = uv + _FogWay.xy * i; float w = exp(-i * i * .07) * saturate(1.0 - abs(EyeDepth(at) - mid) / (mid * .06 + .4)) + (i == 0 ? 1e-3 : 0);
                    sum += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, at, 0) * w; total += w;
                }
                return sum / total;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Lay over"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Lay
            TEXTURE2D(_FogPicture); float4 _FogPicture_TexelSize;
            half4 Lay(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord; half4 c = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv, 0);
                // The four nearest fog spots, trusting those as far away as this one, so mist never leaks round an edge.
                float mid = EyeDepth(uv); float2 size = _FogPicture_TexelSize.zw, p = uv * size - .5, f = frac(p); p = floor(p);
                half4 fog = 0; float total = 0;
                [unroll] for (int i = 0; i < 4; i++)
                {
                    float2 o = float2(i & 1, i >> 1), at = (p + o + .5) / size; float2 b = lerp(1.0 - f, f, o);
                    float w = b.x * b.y * (saturate(1.0 - abs(EyeDepth(at) - mid) / (mid * .08 + .4)) + 1e-3);
                    fog += SAMPLE_TEXTURE2D_LOD(_FogPicture, sampler_PointClamp, at, 0) * w; total += w;
                }
                fog /= total;
                return half4(c.rgb * fog.a + fog.rgb, c.a);
            }
            ENDHLSL
        }
    }
}
