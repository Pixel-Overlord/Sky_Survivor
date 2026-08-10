/*
 * Daylight coming down through a hole in the roof.
 *
 * Additive rather than alpha blended, which is the difference between something
 * that looks like light and something that looks like pale plastic: adding to
 * what is behind it can only ever brighten, so it never reads as a solid object
 * sitting in the tunnel.
 *
 * Alpha comes from the mesh's vertex colours - CaveShaftMesh fades the cone out
 * along its length so the beam has no bottom edge. Cull is off because the
 * player flies through these, and depth writing is off so two overlapping
 * shafts do not punch holes in each other.
 *
 * Fog is applied towards black rather than towards the fog colour. Fogging an
 * additive surface towards grey would make distant shafts brighter than near
 * ones, which is backwards.
 */
Shader "Sky Survivor/Cave Light Shaft"
{
    Properties
    {
        _Color ("Tint", Color) = (0.82, 0.90, 1.0, 1.0)
        _Strength ("Strength", Range(0, 4)) = 0.8
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha One
        ZWrite Off
        Cull Off
        Lighting Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma target 2.0

            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                UNITY_FOG_COORDS(0)
            };

            fixed4 _Color;
            half _Strength;

            v2f vert (appdata v)
            {
                v2f o;

                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;

                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // Alpha comes from the mesh alone. The tint is a colour, not an
                // opacity - taking its alpha too would silently re-fade a beam
                // that a material inherited from an older transparent shader.
                fixed4 c;
                c.rgb = _Color.rgb * i.color.rgb * _Strength;
                c.a = i.color.a;

                UNITY_APPLY_FOG_COLOR(i.fogCoord, c, fixed4(0, 0, 0, 0));
                return c;
            }
            ENDCG
        }
    }

    FallBack Off
}
