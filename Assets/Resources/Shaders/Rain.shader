// Falling rain (Game/Gfx/RainFall.cs): each streak is a thin strip along the way its drop moves past the eye.
Shader "Hidden/SurviveI95/Rain"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+50" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float4 _RainMove, _RainShift, _RainCarSize; float _RainHard; float4x4 _RainCar;
            TEXTURE2D(_I95Roof); float4x4 _I95RoofFrom; float4 _I95RoofRange;
            static const float3 Box = float3(32.0, 16.0, 32.0); // meters around the eye; each divides the wrap of 1024

            struct A { float4 spot : POSITION; float3 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 color : TEXCOORD1; };

            V Vert(A i)
            {
                V o = (V)0; float3 eye = _WorldSpaceCameraPos;
                // Drops hang in a grid that repeats through the world, so they stay put as the camera drives through them.
                float3 at = frac(i.spot.xyz + _RainShift.xyz / Box - frac(eye / Box)) - .5; at = at * Box + eye;
                float3 way = _RainMove.xyz; float speed = length(way); way /= max(speed, .01);
                float3 to = at - eye; float d = length(to);
                float len = clamp(speed * _RainMove.w, .12, .9), wide = max(.0016, d * .00055); // never thinner than about a pixel
                float3 side = normalize(cross(way, to / max(d, .01)));
                float3 world = at + way * (len * (i.uv.y - .5)) + side * (wide * (i.uv.x - .5) * 2.0);
                float show = step(i.uv.z, lerp(.25, 1.0, _RainHard)) * smoothstep(.5, 1.6, d) * smoothstep(16.0, 11.0, d);
                // Not in the car, and not under a roof.
                float3 c = mul(_RainCar, float4(at, 1.0)).xyz;
                if (_RainCarSize.w > .5 && abs(c.x) < _RainCarSize.x && c.y > -.2 && c.y < _RainCarSize.y && abs(c.z) < _RainCarSize.z) show = 0;
                if (_I95RoofRange.z > .5)
                {
                    float3 r = mul(_I95RoofFrom, float4(at, 1.0)).xyz;
                    if (all(abs(r.xy - .5) < .495)) { float raw = SAMPLE_TEXTURE2D_LOD(_I95Roof, sampler_PointClamp, r.xy, 0).r; if (_I95RoofRange.w < .5) raw = 1.0 - raw; if (at.y < _I95RoofRange.x + raw * _I95RoofRange.y - .3) show = 0; }
                }
                o.pos = show > .001 ? TransformWorldToHClip(world) : float4(2, 2, 2, 0); o.uv = i.uv.xy;
                half3 light = SampleSH(half3(0, 1, 0)) * .75 + SampleSH(half3(0, 0, 0)) * .25;
                #if defined(_ADDITIONAL_LIGHTS)
                if (show > .001)
                {
                    float4 clip = TransformWorldToHClip(at); InputData inputData = (InputData)0; inputData.positionWS = at; inputData.normalizedScreenSpaceUV = saturate(clip.xy / max(clip.w, .01) * float2(.5, _ProjectionParams.x * .5) + .5);
                    uint count = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light l = GetAdditionalPerObjectLight(lightIndex, at); light += l.color * min(l.distanceAttenuation, 2.0) * (.10 + .5 * pow(saturate(dot(-l.direction, -to / d) * .5 + .5), 6.0));
                    LIGHT_LOOP_END
                }
                #endif
                o.color = half4(light * 1.25, .30) * show; return o;
            }

            half4 Frag(V i) : SV_Target
            {
                half a = (1.0 - abs(i.uv.x * 2.0 - 1.0)) * smoothstep(0.0, .3, i.uv.y) * smoothstep(1.0, .55, i.uv.y);
                return half4(i.color.rgb * .30, i.color.a * .35) * a * 1.6;
            }
            ENDHLSL
        }
    }
}
