// Tinted canopy glass with brighter edges.
Shader "SkySurvivor/ShipGlass"
{
    Properties { _Color ("Tint", Color) = (0.12, 0.3, 0.36, 0.4) _Edge ("Edge", Color) = (0.6, 0.8, 0.85, 0.7) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            half4 _Color, _Edge;
            struct v2f { float4 pos : SV_POSITION; float3 world : TEXCOORD0; half3 normal : TEXCOORD1; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.world = mul(unity_ObjectToWorld, v.vertex).xyz; o.normal = UnityObjectToWorldNormal(v.normal); return o; }
            half4 frag (v2f i) : SV_Target
            {
                half f = pow(1 - saturate(abs(dot(normalize(i.normal), normalize(_WorldSpaceCameraPos - i.world)))), 3);
                return lerp(_Color, _Edge, f);
            }
            ENDCG
        }
    }
    Fallback Off
}
