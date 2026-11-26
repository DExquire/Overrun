// Procedural evening skybox: zenith/horizon gradient, sun disc + glow, fbm cloud bands, faint stars.
// Colours come from globals set by SkyController (_Overrun*).
Shader "Overrun/Sky"
{
    Properties
    {
        _CloudScale ("Cloud Scale", Float) = 1.6
        _CloudSpeed ("Cloud Speed", Float) = 0.01
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _OverrunZenith;
            float4 _OverrunHorizon;
            float4 _OverrunSunColor;
            float4 _OverrunSunDir;
            float _CloudScale;
            float _CloudSpeed;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float a = hash21(i);
                float b = hash21(i + float2(1, 0));
                float c = hash21(i + float2(0, 1));
                float d = hash21(i + float2(1, 1));
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float fbm(float2 p)
            {
                float s = 0.0;
                float a = 0.5;
                for (int k = 0; k < 5; k++)
                {
                    s += a * vnoise(p);
                    p = p * 2.03 + 17.1;
                    a *= 0.5;
                }
                return s;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 sun = normalize(_OverrunSunDir.xyz);
                float h = d.y;

                float t = pow(saturate(1.0 - max(h, 0.0)), 3.0);
                float3 col = lerp(_OverrunZenith.rgb, _OverrunHorizon.rgb, t);
                if (h < 0.0)
                {
                    float3 below = _OverrunHorizon.rgb * 0.6 + _OverrunZenith.rgb * 0.1;
                    col = lerp(_OverrunHorizon.rgb, below, saturate(-h * 3.0));
                }

                float sd = saturate(dot(d, sun));
                col += _OverrunSunColor.rgb * (pow(sd, 8.0) * 0.4 + pow(sd, 64.0) * 0.6);
                col += _OverrunSunColor.rgb * smoothstep(0.9993, 0.9997, sd) * 4.0;

                if (h > 0.0)
                {
                    float2 sp = d.xz / (h + 0.05) * 60.0;
                    float st = hash21(floor(sp));
                    col += step(0.996, st) * smoothstep(0.25, 0.7, h) * 0.6;

                    float2 uv = d.xz / (h + 0.12) * _CloudScale + _Time.y * _CloudSpeed * float2(1.0, 0.4);
                    float n = fbm(uv);
                    float band = smoothstep(0.0, 0.22, h) * (1.0 - smoothstep(0.35, 0.85, h));
                    float c = smoothstep(0.55, 0.8, n) * (band * 0.85 + 0.15);
                    float3 cloudCol = lerp(_OverrunHorizon.rgb * 1.05, float3(0.9, 0.7, 0.8), 0.3) + _OverrunSunColor.rgb * pow(sd, 4.0) * 0.6;
                    col = lerp(col, cloudCol, c * 0.8);
                }
                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
