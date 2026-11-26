// Stylized toon surface shader: half-lambert two-step ramp, tinted shade colour, rim light, hit flash.
Shader "Overrun/Toon"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _ShadeColor ("Shade Color", Color) = (0.45,0.38,0.62,1)
        _RimColor ("Rim Color", Color) = (1,0.78,0.6,1)
        _RimPower ("Rim Power", Range(0.5,8)) = 3
        _RimStrength ("Rim Strength", Range(0,1)) = 0.35
        _Emission ("Emission", Color) = (0,0,0,0)
        _Flash ("Flash", Range(0,1)) = 0
        _FlashColor ("Flash Color", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf ToonRamp fullforwardshadows addshadow
        #pragma target 3.0

        fixed4 _Color;
        fixed4 _ShadeColor;
        fixed4 _RimColor;
        half _RimPower;
        half _RimStrength;
        fixed4 _Emission;
        half _Flash;
        fixed4 _FlashColor;

        struct Input
        {
            float3 viewDir;
        };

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
            fixed3 col = _Color.rgb;
            o.Albedo = col * (1.0 - _Flash * 0.5);
            half rim = 1.0 - saturate(dot(normalize(IN.viewDir), o.Normal));
            o.Emission = _Emission.rgb + _RimColor.rgb * pow(rim, _RimPower) * _RimStrength * col + _FlashColor.rgb * _Flash;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
