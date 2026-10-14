// Procedural arrow stroke shader. Anti-aliasing is analytic (screen-space derivatives), so arrows stay crisp at
// any zoom level without MSAA or textures.
//   TEXCOORD0.xy : position inside the stroke/cap normalised to the half width (length 1 = outer edge)
//   TEXCOORD1.xyz: barycentric coordinates for arrowhead triangles ((1,1,1) for strokes = no edge)
Shader "ArrowCanvas/ArrowStroke"
{
    Properties
    {
        _Tint ("Tint", Color) = (1,1,1,1)
        _Soft ("Softness (0 crisp, 1 glow)", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            fixed4 _Tint;
            half _Soft;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 bary : TEXCOORD1;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 bary : TEXCOORD1;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Tint;
                o.uv = v.uv;
                o.bary = v.bary;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float d = length(i.uv);
                float crisp = saturate((1.0 - d) / max(fwidth(d), 1e-4));
                float soft = saturate(1.0 - d);
                soft *= soft;
                float edge = lerp(crisp, soft, _Soft);

                float b = min(i.bary.x, min(i.bary.y, i.bary.z));
                float crispB = saturate(b / max(fwidth(b), 1e-4));
                float softB = saturate(b * 3.0);
                float edgeB = lerp(crispB, softB, _Soft);

                fixed4 c = i.color;
                c.a *= edge * edgeB;
                return c;
            }
            ENDCG
        }
    }
    Fallback Off
}
