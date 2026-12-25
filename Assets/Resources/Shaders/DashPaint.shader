// Flat colored shapes, letters and pictures drawn onto a dashboard screen or a phone (Game/DashPaint.cs).
Shader "Hidden/SurviveI95/DashPaint"
{
    Properties { _MainTex ("Picture or letters", 2D) = "white" {} _Letters ("Letters (alpha only)", Float) = 0 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float _Letters;
            struct Attributes { float4 position : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 position : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes a) { Varyings v; v.position = UnityObjectToClipPos(a.position.xyz); v.color = a.color; v.uv = a.uv; return v; }
            half4 frag(Varyings v) : SV_Target
            {
                half4 t = tex2D(_MainTex, v.uv);
                return half4(v.color.rgb * lerp(t.rgb, half3(1, 1, 1), _Letters), v.color.a * t.a);
            }
            ENDHLSL
        }
    }
}
