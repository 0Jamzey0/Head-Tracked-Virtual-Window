// Our own surface shader: draws an evenly spaced 3D grid on any wall and darkens it with depth.
// Grid lines that come together, and light that fades, are two strong depth cues for the eye.
Shader "VirtualWindow/GridDepth"
{
    Properties
    {
        _Color ("Wall colour", Color) = (0.1, 0.13, 0.2, 1)
        _LineColor ("Line colour", Color) = (0.3, 0.8, 1, 1)
        _Cell ("Cell size (m)", Float) = 0.05
        _LineWidth ("Line width (m)", Float) = 0.0012
        _FadeDepth ("Depth where it is darkest (m)", Float) = 1.2
        _Glow ("Line glow", Range(0,2)) = 0.6
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Lambert fullforwardshadows
        #pragma target 3.0
        fixed4 _Color, _LineColor;
        float _Cell, _LineWidth, _FadeDepth, _Glow;
        struct Input { float3 worldPos; float3 worldNormal; };

        // 1 on a grid line, 0 between lines, with a soft edge one pixel wide.
        float LineMask(float coordinate)
        {
            float distanceToLine = abs(frac(coordinate / _Cell + 0.5) - 0.5) * _Cell;
            float soft = fwidth(coordinate) + 1e-6;
            return 1 - smoothstep(_LineWidth * 0.5, _LineWidth * 0.5 + soft, distanceToLine);
        }

        void surf (Input IN, inout SurfaceOutput o)
        {
            float3 lines = float3(LineMask(IN.worldPos.x), LineMask(IN.worldPos.y), LineMask(IN.worldPos.z));
            lines *= step(abs(IN.worldNormal), 0.5);   // skip the axis that the wall faces
            float grid = saturate(max(lines.x, max(lines.y, lines.z)));
            float fade = lerp(1, 0.25, saturate(IN.worldPos.z / _FadeDepth));
            o.Albedo = lerp(_Color.rgb, _LineColor.rgb, grid) * fade;
            o.Emission = _LineColor.rgb * grid * _Glow * fade;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
