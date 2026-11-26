// Unlit additive glow (tracers, flashes, portals, telegraphs). Vertex colour * _Color, optional soft edges.
Shader "Overrun/Additive"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _SoftV ("Soft Across (V)", Range(0,1)) = 0
        _SoftR ("Soft Radial", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            float4 _Color;
            float _SoftV;
            float _SoftR;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_FOG_COORDS(1)
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                o.uv = v.uv;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = i.color;
                float across = saturate(1.0 - abs(i.uv.y * 2.0 - 1.0));
                c.a *= lerp(1.0, across, _SoftV);
                float2 d = i.uv * 2.0 - 1.0;
                c.a *= lerp(1.0, saturate(1.0 - dot(d, d)), _SoftR);
                UNITY_APPLY_FOG_COLOR(i.fogCoord, c, fixed4(0,0,0,0));
                return c;
            }
            ENDCG
        }
    }
    FallBack Off
}
