// Single-pass, flat-shaded cave shader. All lighting comes from globals set by CaveDirector,
// so glowing crystals and the headlight cost no real-time lights (important on phones).
Shader "SkySurvivor/CaveRock"
{
    Properties
    {
        _Color ("Rock Color", Color) = (0.3, 0.4, 0.55, 1)
        [HDR] _Emission ("Glow Color", Color) = (0, 0, 0, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            #define GLOWS 12
            fixed4 _Color;
            half4 _Emission;
            float4 _CaveGlows[GLOWS];     // xyz position, w range (0 = unused)
            half4 _CaveGlowColor, _CaveAmbient, _CaveFogColor, _CaveExitColor, _CaveHazeColor;
            float4 _CaveHeadlight;          // xyz position, w range
            float4 _CaveBeamFrom;           // ship lamp: xyz position, w range
            float4 _CaveBeamDirection;
            half4 _CaveBeamColor;           // black when the cave has no lamp
            float4 _CaveBeacon;             // xyz position, w range
            half4 _CaveBeaconColor;
            float4 _CaveBounds;             // x entry z, y exit z, z fog distance, w haze distance

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                fixed4 color : COLOR;
            };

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
                float z = i.world.z;
                half fromExit = exp(-max(0, _CaveBounds.y - z) / 130);
                half dayIn = 1 - smoothstep(_CaveBounds.x - 5, _CaveBounds.x + 170, z);
                half dayOut = smoothstep(_CaveBounds.y - 150, _CaveBounds.y, z);
                half day = saturate(dayIn + dayOut);

                half3 sun = saturate(dot(n, normalize(_WorldSpaceLightPos0.xyz))) * half3(1, 0.93, 0.8);
                half3 sky = lerp(half3(0.2, 0.22, 0.27), half3(0.5, 0.6, 0.75), n.y * 0.5 + 0.5);
                half3 light = lerp(_CaveAmbient.rgb * (0.7 + 0.45 * n.y + 0.25 * n.x), sun + sky, day);
                light += _CaveExitColor.rgb * fromExit * (0.55 + 0.45 * n.y * n.y);

                float3 d = _CaveHeadlight.xyz - i.world;
                float dist = length(d);
                half a = saturate(1 - dist / max(_CaveHeadlight.w, 0.01));
                light += a * a * (0.25 + 0.75 * saturate(dot(n, d / max(dist, 0.01)))) * half3(0.42, 0.4, 0.36) * (1 - day);

                // Bright core with a soft edge, so the lamp shows where the ship is heading.
                float3 m = i.world - _CaveBeamFrom.xyz;
                float md = max(length(m), 0.01);
                half cone = dot(m / md, _CaveBeamDirection.xyz);
                cone = smoothstep(0.89, 0.975, cone) * 0.6 + smoothstep(0.96, 0.995, cone) * 0.8;
                half reach = saturate(1 - md / max(_CaveBeamFrom.w, 0.01));
                light += _CaveBeamColor.rgb * (cone * reach * (0.35 + 0.65 * saturate(dot(n, -m / md))));

                for (int k = 0; k < GLOWS; k++)
                {
                    float3 g = _CaveGlows[k].xyz - i.world;
                    float gd = length(g);
                    half ga = saturate(1 - gd / max(_CaveGlows[k].w, 0.01));
                    light += _CaveGlowColor.rgb * (ga * ga * (0.35 + 0.65 * saturate(dot(n, g / max(gd, 0.01)))));
                }

                float3 b = _CaveBeacon.xyz - i.world;
                float bd = length(b);
                half ba = saturate(1 - bd / max(_CaveBeacon.w, 0.01));
                light += _CaveBeaconColor.rgb * (ba * ba * (0.3 + 0.7 * saturate(dot(n, b / max(bd, 0.01)))));

                half3 c = _Color.rgb * (i.color.rgb * i.color.rgb) * light;

                // Crystals: each facet gets its own brightness, with pale edges like cut glass.
                half3 toEye = normalize(_WorldSpaceCameraPos - i.world);
                half facet = saturate(dot(n, normalize(half3(-0.4, 0.75, -0.5))) * 0.6 + 0.4);
                half edge = pow(1 - saturate(dot(n, toEye)), 3);
                c += _Emission.rgb * (0.12 + 0.95 * facet * facet * i.color.r) + dot(_Emission.rgb, half3(0.1, 0.2, 0.2)) * edge;

                float view = distance(_WorldSpaceCameraPos, i.world);
                half inFog = 1 - exp(-pow(view / max(_CaveBounds.z, 1), 2));
                half3 fogCol = lerp(_CaveFogColor.rgb, _CaveExitColor.rgb, fromExit * 0.85 * saturate(1 - view / 650));
                half haze = 1 - exp(-pow(view / max(_CaveBounds.w, 1), 2));
                c = lerp(lerp(c, fogCol, inFog), lerp(c, _CaveHazeColor.rgb, haze), day);
                return half4(c, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
