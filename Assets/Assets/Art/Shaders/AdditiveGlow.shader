// Additive flames, plus round halos that always face the camera when _Halo is 1.
Shader "SkySurvivor/AdditiveGlow"
{
    Properties { [HDR] _Color ("Color", Color) = (1, 0.55, 0.18, 1) [Toggle] _Halo ("Round halo", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            half4 _Color;
            half _Halo;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half alpha : TEXCOORD1; };
            v2f vert (appdata_full v)
            {
                v2f o;
                if (_Halo > 0.5)
                {
                    float3 center = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
                    float size = length(float3(unity_ObjectToWorld[0].x, unity_ObjectToWorld[1].x, unity_ObjectToWorld[2].x));
                    float3 view = mul(UNITY_MATRIX_V, float4(center, 1)).xyz + float3(v.vertex.xy * size, 0);
                    o.pos = mul(UNITY_MATRIX_P, float4(view, 1));
                    o.alpha = 1;
                }
                else
                {
                    o.pos = UnityObjectToClipPos(v.vertex);
                    o.alpha = v.color.a;
                }
                o.uv = v.texcoord.xy * 2 - 1;
                return o;
            }
            half4 frag (v2f i) : SV_Target
            {
                half a = i.alpha;
                if (_Halo > 0.5) { half r = saturate(1 - length(i.uv)); a = r * r * r; }
                return half4(_Color.rgb * a, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
