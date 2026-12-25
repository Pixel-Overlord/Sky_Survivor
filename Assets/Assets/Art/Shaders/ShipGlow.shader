// Unlit light strips, rings and engine cores. Colour comes from the vertices.
Shader "SkySurvivor/ShipGlow"
{
    Properties { _Intensity ("Intensity", Float) = 1 }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            half _Intensity;
            struct v2f { float4 pos : SV_POSITION; half4 color : COLOR; };
            v2f vert (appdata_full v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.color = v.color; return o; }
            half4 frag (v2f i) : SV_Target { return half4(i.color.rgb * _Intensity, 1); }
            ENDCG
        }
    }
    Fallback Off
}
