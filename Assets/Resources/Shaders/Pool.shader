// A backyard swimming pool. Its surface is one flat rectangle; everything below it is worked out by following each line of sight
// down through the water: plaster walls and floor, a shallow end with round steps, a slope to the deep end, a band of mosaic
// tile at the waterline, light that sinks in through the surface (with soft caustics and the shade of the walls), and the color
// deep water takes on. After dark some pools have their lamp on. The mesh carries each spot's place in its own pool (PoolDress.cs).
Shader "SurviveI95/Pool"
{
    Properties
    {
        _Plaster ("Plaster", Color) = (.60, .72, .73, 1)
        _TileA ("Tile", Color) = (.05, .20, .38, 1)
        _TileB ("Tile, the other", Color) = (.16, .42, .55, 1)
        _Ripple ("Ripple", Float) = 1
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
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Plaster, _TileA, _TileB; float _Ripple;
            CBUFFER_END
            TEXTURE3D(_I95Noise); SAMPLER(sampler_I95Noise); float4 _I95Weather; float _I95Night;

            static const float2 Half2 = float2(4.2, 2.4);  // the pool's half length and half width (m)

            struct A { float4 pos : POSITION; float4 at : TEXCOORD1; float2 axis : TEXCOORD2; }; // at: place in the pool, then which pool
            struct V { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 rel : TEXCOORD1; float3 at : TEXCOORD2; float2 axis : TEXCOORD3; half fog : TEXCOORD4; };
            V Vert(A i)
            {
                V o; o.world = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(o.world); o.at = i.at.xyz; o.axis = i.axis;
                o.rel = o.world - _WorldSpaceCameraPos + frac(_WorldSpaceCameraPos / 32.0) * 32.0; o.fog = ComputeFogFactor(o.pos.z); return o;
            }

            float4 N(float3 p) { return SAMPLE_TEXTURE3D(_I95Noise, sampler_I95Noise, p) * 2.0 - 1.0; }
            float3 Hash(float2 c)
            {
                uint n = (uint)(int)c.x * 374761393u + (uint)(int)c.y * 668265263u; n = (n ^ (n >> 13)) * 1274126177u; n ^= n >> 16;
                return float3(n & 1023u, (n >> 10) & 1023u, (n >> 20) & 1023u) / 1023.0;
            }

            // Slow, lazy water: a long swell from the pump's return and finer shivers from the breeze.
            float2 Lean(float2 p, float t) { return N(float3(p.x * .15625, t * .035, p.y * .15625)).xz * .75 + N(float3(p.y * .4375 + .3, t * .07 + .4, p.x * .4375)).zx * .32; }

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

            // How far down the bottom is here (m, negative): level at the shallow end, a slope, level again at the deep end, and three round steps.
            float Bottom(float2 p)
            {
                float y = -lerp(1.05, 2.25, smoothstep(-1.4, 2.2, p.x)); float r = length(p - float2(-Half2.x, 0));
                y = max(y, r < .75 ? -.25 : r < 1.1 ? -.52 : r < 1.45 ? -.79 : -9.0);
                // Walls meet the floor in a curve, as plaster is troweled.
                float2 e = Half2 - abs(p); float edge = min(e.x, e.y); return y + .22 * pow(saturate(1.0 - edge / .3), 2.0);
            }

            // Light on the bottom: gathered into soft lines where the surface above bends it together (how much a patch of light shrinks on its way down).
            half3 Net(float2 p, float t, float deep)
            {
                const float e = .14; float2 s = Lean(p, t), a = (Lean(p + float2(e, 0), t) - s) / e, b = (Lean(p + float2(0, e), t) - s) / e;
                float3 k = (.26 + .20 * deep) * float3(.95, 1.0, 1.05), patch = abs((1.0 + k * a.x) * (1.0 + k * b.y) - k * k * a.y * b.x);
                return min(1.0 / (patch + .22), 3.6) / 1.05;
            }

            half4 Frag(V i) : SV_Target
            {
                float t = _Time.y; half rain = _I95Weather.z; float3 v = normalize(_WorldSpaceCameraPos - i.world); float2 ax = normalize(i.axis), az = float2(-ax.y, ax.x);
                float2 lean = Lean(i.rel.xz, t) * (.085 * _Ripple) + Rings(i.rel.xz, _I95Weather.w, rain) * .5 * saturate(rain * 3.0);
                float3 n = normalize(float3(-lean.x, 1.0, -lean.y));
                Light sun = GetMainLight(); half3 sky = SampleSH(half3(0, 1, 0));

                // ---- down through the water, in the pool's own directions
                float3 down = refract(-v, n, 1.0 / 1.33); if (down.y > -.2) down = normalize(float3(down.x, -.2, down.z));
                float3 d = float3(dot(down.xz, ax), down.y, dot(down.xz, az)); float2 p0 = i.at.xy;
                float2 side = (sign(d.xz) * Half2 - p0) / (abs(d.xz) < 1e-4 ? 1e-4 : d.xz); float wall = max(min(side.x, side.y), 0.0);
                // Walk to the bottom: long strides, then close in on it.
                float a = 0.0, b = min(wall, 2.6 / -d.y); bool hit = false; float step1 = b / 14.0;
                [loop] for (int k = 0; k < 14; k++) { float q = a + step1; if (d.y * q < Bottom(p0 + d.xz * q)) { b = q; hit = true; break; } a = q; }
                if (hit) [unroll] for (int j = 0; j < 5; j++) { float q = (a + b) * .5; if (d.y * q < Bottom(p0 + d.xz * q)) b = q; else a = q; }
                float far = hit ? b : wall; float3 at = float3(p0.x + d.x * far, d.y * far, p0.y + d.z * far);
                float3 face; if (hit) { const float e = .03; float h0 = Bottom(at.xz); face = normalize(float3(h0 - Bottom(at.xz + float2(e, 0)), e, h0 - Bottom(at.xz + float2(0, e)))); } else face = side.x < side.y ? float3(-sign(d.x), 0, 0) : float3(0, 0, -sign(d.z));

                // ---- what's down there: pebbled plaster, and mosaic at the waterline and on the steps' edges
                half3 stone = _Plaster.rgb * (1.0 + N(float3(at.x, at.y * 1.3, at.z) * 1.7).w * .07 + N(at * 9.0).w * .05 * saturate(1.5 - fwidth(p0.x) * 30.0));
                float ring = length(at.xz - float2(-Half2.x, 0)); bool lip = hit && (abs(ring - .72) < .024 || abs(ring - 1.07) < .024 || abs(ring - 1.42) < .024);
                if (!hit && at.y > -.17 || lip)
                {
                    float2 m = float2(side.x < side.y ? at.z : at.x, at.y) / .048; if (lip) m = float2(atan2(at.z, at.x + Half2.x) * ring, ring) / .048; float2 c = floor(m), f = abs(frac(m) - .5); float3 h = Hash(c + i.at.z * 17.0);
                    half3 tile = lerp(_TileA.rgb, _TileB.rgb, h.x) * (.75 + .5 * h.y); half blur = saturate(fwidth(m.x) * .9);
                    stone = lerp(lerp(half3(.62, .66, .66), tile, 1.0 - smoothstep(.41, .47, max(f.x, f.y)) * (1.0 - blur)), stone, 0.0);
                }

                // ---- light on it: sun bent in at the surface, sky from above, shade from the walls
                float3 in3 = refract(-sun.direction, float3(0, 1, 0), 1.0 / 1.33); float3 l = float3(dot(in3.xz, ax), min(in3.y, -.3), dot(in3.xz, az)); float up = at.y / l.y; float2 from = at.xz - l.xz * up; // where that light came in
                float2 off = Half2 - abs(from); half open = smoothstep(-.03, .10, min(off.x, off.y));
                float2 shift = from - p0; float3 inWorld = i.world + float3(ax.x * shift.x + az.x * shift.y, 0, ax.y * shift.x + az.y * shift.y); float2 inRel = i.rel.xz + (inWorld - i.world).xz;
                half shade = MainLightRealtimeShadow(TransformWorldToShadowCoord(inWorld)); half3 beam = sun.color * shade;
                #if defined(_LIGHT_COOKIES)
                beam *= SampleMainLightCookie(inWorld);
                #endif
                half high = saturate(sun.direction.y); half calm = (1.0 - saturate(rain * 1.4)) * saturate(high * 2.5) * saturate(1.15 - fwidth(p0.x) * 5.0);
                half3 net = lerp(1.0, Net(inRel, t, -at.y), calm * .5);
                half lie = saturate(dot(face, -normalize(l))) * .85 + .15; half corner = lerp(.62, 1.0, saturate(min(min(Half2.x - abs(at.x), Half2.y - abs(at.z)) * 1.6 + (hit ? 0.0 : 1.0), 1.0))) * (hit ? 1.0 : lerp(1.0, .72, saturate(-at.y / 2.0)));
                half3 light = beam * (1.0 - .06) * high * lie * open * net * exp(-up * half3(.30, .045, .022)) + sky * corner * (.62 * exp(at.y * -half3(-.30, -.045, -.022)));
                // The lamp in the deep end's wall, in about two pools out of three.
                half lampOn = _I95Night * step(frac(i.at.z * 7.31), .66); half3 lamp = 0;
                if (lampOn > .01) { float3 to = float3(Half2.x - .05, -.85, 0) - at; float r2 = dot(to, to); to *= rsqrt(r2); lamp = half3(.45, .95, 1.0) * (2.6 * lampOn) * (saturate(dot(face, to)) * .8 + .2) * saturate(to.x * 1.4 + .25) / (.6 + r2) ; light += lamp * exp(-sqrt(r2) * half3(.30, .045, .022)); }

                half3 fade = exp(-far * half3(.32, .050, .026)); half3 water = half3(.010, .115, .150) * (sky + beam * high * .5) + half3(.02, .30, .36) * lampOn * .10;
                half3 below = stone * light * fade + water * (1.0 - fade.r);

                // ---- the surface: the sky in it, the sun's glitter
                float nv = saturate(dot(n, v)); half f = .02 + .98 * pow(1.0 - nv, 5.0); float3 r = reflect(-v, n); r.y = abs(r.y);
                half3 above = GlossyEnvironmentReflection(r, .03 + rain * .12, 1.0h); half here = MainLightRealtimeShadow(TransformWorldToShadowCoord(i.world));
                half3 glint = sun.color * here * (pow(saturate(dot(n, normalize(v + sun.direction))), 1400.0) * 40.0 * saturate(high * 4.0));
                // Under the coping the water is in its shade.
                float2 rim = Half2 - abs(p0); half shadeRim = lerp(.72, 1.0, saturate(min(rim.x, rim.y) * 9.0));
                return half4(MixFog((lerp(below, above, f) + glint * (f + .03)) * shadeRim, i.fog), 1);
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
            float4 _Plaster, _TileA, _TileB; float _Ripple;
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
            float4 _Plaster, _TileA, _TileB; float _Ripple;
            CBUFFER_END
            float4 Vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 Frag() : SV_Target { return half4(0, 1, 0, 0); }
            ENDHLSL
        }
    }
}
