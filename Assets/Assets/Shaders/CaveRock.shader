/*
 * Rock surface for the cave.
 *
 * A surface shader rather than anything hand written, because that gets the
 * scene's exponential squared fog, the forward light passes and shadow receiving
 * for free - and the fog is doing half the work of making the tunnel feel deep.
 *
 * Three texture samples total: the noise map twice at different scales so the
 * tiling does not read, and one normal map. Both textures are generated at run
 * time by CaveTextures, so nothing here depends on an imported asset.
 *
 * Vertex colour arrives from CaveTunnelMesh carrying baked occlusion - dark in
 * the crevices and towards the floor. Multiplying it in costs nothing and does
 * more for the sense of depth than another real time light would.
 */
Shader "Sky Survivor/Cave Rock"
{
    Properties
    {
        _ColorLit ("Lit Rock", Color) = (0.52, 0.49, 0.46, 1)
        _ColorDeep ("Deep Rock", Color) = (0.12, 0.11, 0.13, 1)
        _MainTex ("Noise (generated)", 2D) = "white" {}
        _BumpMap ("Normal (generated)", 2D) = "bump" {}
        _NormalStrength ("Normal Strength", Range(0, 3)) = 1.4
        _DetailScale ("Detail Tiling", Range(1, 16)) = 5
        _Glossiness ("Smoothness", Range(0, 1)) = 0.12
        _Occlusion ("Vertex Occlusion", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        sampler2D _MainTex;
        sampler2D _BumpMap;

        struct Input
        {
            float2 uv_MainTex;
            float4 color : COLOR;
        };

        fixed4 _ColorLit;
        fixed4 _ColorDeep;
        half _NormalStrength;
        half _DetailScale;
        half _Glossiness;
        half _Occlusion;

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            // The same map twice at coprime-ish scales: the broad pass gives the
            // large patches of light and dark rock, the fine one the grain. Two
            // different frequencies is what stops a 256 pixel texture looking
            // like a 256 pixel texture on a wall this size.
            half broad = tex2D(_MainTex, IN.uv_MainTex).r;
            half fine = tex2D(_MainTex, IN.uv_MainTex * _DetailScale).r;

            half blend = saturate(broad * 0.7 + fine * 0.5 - 0.1);

            fixed3 rock = lerp(_ColorDeep.rgb, _ColorLit.rgb, blend);

            // Baked occlusion from the mesh, dialled by _Occlusion so it can be
            // turned off while tuning the geometry.
            half ao = lerp(1.0, IN.color.r, _Occlusion);

            o.Albedo = rock * ao;
            o.Normal = UnpackScaleNormal(tex2D(_BumpMap, IN.uv_MainTex * _DetailScale), _NormalStrength);
            o.Occlusion = ao;
            o.Smoothness = _Glossiness * blend;
            o.Metallic = 0;
        }
        ENDCG
    }

    FallBack "Diffuse"
}
