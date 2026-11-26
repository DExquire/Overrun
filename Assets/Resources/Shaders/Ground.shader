// Arena floor: world-space stone tile grid with per-tile colour variation, grout lines and noisy grass patches.
Shader "Overrun/Ground"
{
    Properties
    {
        _StoneA ("Stone A", Color) = (0.46,0.42,0.48,1)
        _StoneB ("Stone B", Color) = (0.56,0.5,0.52,1)
        _Grout ("Grout", Color) = (0.25,0.22,0.28,1)
        _GrassA ("Grass A", Color) = (0.28,0.42,0.22,1)
        _GrassB ("Grass B", Color) = (0.4,0.52,0.25,1)
        _TileSize ("Tile Size", Float) = 2
        _ShadeColor ("Shade Color", Color) = (0.42,0.36,0.6,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf ToonRamp fullforwardshadows
        #pragma target 3.0

        fixed4 _StoneA, _StoneB, _Grout, _GrassA, _GrassB, _ShadeColor;
        float _TileSize;

        struct Input
        {
            float3 worldPos;
        };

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
            for (int k = 0; k < 4; k++)
            {
                s += a * vnoise(p);
                p = p * 2.07 + 13.7;
                a *= 0.5;
            }
            return s;
        }

        half4 LightingToonRamp (SurfaceOutput s, half3 lightDir, half atten)
        {
            half ndl = dot(s.Normal, lightDir) * 0.5 + 0.5;
            half4 c;
        #ifdef UNITY_PASS_FORWARDADD
            half lit = smoothstep(0.3, 0.7, ndl) * atten;
            c.rgb = s.Albedo * _LightColor0.rgb * lit;
        #else
            half lit = ndl * saturate(atten * 1.15);
            half ramp = smoothstep(0.40, 0.48, lit) * 0.65 + smoothstep(0.66, 0.74, lit) * 0.35;
            half3 shade = lerp(_ShadeColor.rgb, half3(1,1,1), ramp);
            c.rgb = s.Albedo * _LightColor0.rgb * shade;
        #endif
            c.a = s.Alpha;
            return c;
        }

        void surf (Input IN, inout SurfaceOutput o)
        {
            float2 p = IN.worldPos.xz;
            float2 q = p / _TileSize;
            float2 cell = floor(q);
            float2 f = frac(q);
            float h = hash21(cell);
            float3 stone = lerp(_StoneA.rgb, _StoneB.rgb, h);
            float edge = min(min(f.x, 1.0 - f.x), min(f.y, 1.0 - f.y));
            float grout = 1.0 - smoothstep(0.02, 0.05, edge);
            stone = lerp(stone, _Grout.rgb, grout);

            float n = fbm(p * 0.11);
            float grass = smoothstep(0.5, 0.56, n + (vnoise(p * 2.5) - 0.5) * 0.08);
            float3 g = lerp(_GrassA.rgb, _GrassB.rgb, vnoise(p * 0.7));
            float3 col = lerp(stone, g, grass);
            col *= 0.92 + 0.08 * vnoise(p * 7.0);
            o.Albedo = col;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
