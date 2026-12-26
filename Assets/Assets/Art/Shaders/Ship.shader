// Ship paint: colours come from the mesh's vertices. Uses the same globals as CaveRock,
// so nearby crystals tint the hull without real-time lights.
Shader "SkySurvivor/Ship"
{
    Properties { _Brightness ("Brightness", Range(0.5, 2)) = 1 }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #define GLOWS 12
            half _Brightness;
            float4 _CaveGlows[GLOWS];
            half4 _CaveGlowColor, _CaveAmbient;
            float4 _CaveBounds;
            float4 _CaveBeacon;             // xyz position, w range
            half4 _CaveBeaconColor;
            half _CaveShipLight;

            struct v2f { float4 pos : SV_POSITION; float3 world : TEXCOORD0; half3 normal : TEXCOORD1; half4 color : COLOR; };

            v2f vert (appdata_full v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.color = v.color;
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                half3 n = normalize(i.normal);
                half inside = smoothstep(_CaveBounds.x, _CaveBounds.x + 170, i.world.z) * (1 - smoothstep(_CaveBounds.y - 150, _CaveBounds.y, i.world.z));

                // A soft key light from above and behind keeps the ship readable in every cave.
                half key = saturate(dot(n, normalize(half3(-0.45, 0.8, -0.5))));
                half3 light = lerp(half3(0.42, 0.47, 0.55), _CaveAmbient.rgb * 1.6 + 0.05, inside) * (0.75 + 0.25 * n.y);
                light += key * lerp(half3(0.8, 0.77, 0.7), half3(0.5, 0.52, 0.56), inside);

                light *= lerp(1, _CaveShipLight, inside);

                for (int k = 0; k < GLOWS; k++)
                {
                    float3 g = _CaveGlows[k].xyz - i.world;
                    float d = length(g);
                    half a = saturate(1 - d / max(_CaveGlows[k].w * 1.3, 0.01));
                    light += _CaveGlowColor.rgb * (a * a * saturate(dot(n, g / max(d, 0.01)) * 0.8 + 0.2)) * 0.9;
                }

                float3 b = _CaveBeacon.xyz - i.world;
                float bd = length(b);
                half ba = saturate(1 - bd / max(_CaveBeacon.w, 0.01));
                light += _CaveBeaconColor.rgb * (ba * ba * (0.3 + 0.7 * saturate(dot(n, b / max(bd, 0.01)))));

                half3 toEye = normalize(_WorldSpaceCameraPos - i.world);
                half rim = pow(1 - saturate(dot(n, toEye)), 4) * 0.25;
                return half4((i.color.rgb * light + rim * (_CaveGlowColor.rgb * inside + 0.3)) * _Brightness, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
