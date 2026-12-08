// Procedural arrow stroke shader (URP first, Built-In fallback). Anti-aliasing is analytic (screen-space derivatives), so arrows stay crisp at
// any zoom level without MSAA or textures.
//   TEXCOORD0.xy : position inside the stroke/cap/disc normalised to its radius (length 1 = outer edge)
//   TEXCOORD0.z  : per-vertex softness (0 crisp, 1 soft) - lets drop shadows batch with the arrows themselves
//   TEXCOORD0.w  : 1 = apply "pill" shading (slightly brighter centre, darker rim), 0 = flat colour
//   TEXCOORD1.xyz: arrowhead triangles: distance (world units) to each of the three edges; large for non-triangles.
//                  Lets the head be anti-aliased exactly and have rounded corners (_HeadRound).
//   TEXCOORD2.xy : world-space "dome" normal of rounded shapes (length ~1 at the rim) for the top-left candy gloss.
Shader "ArrowCanvas/ArrowStroke"
{
    Properties
    {
        _Tint ("Tint", Color) = (1,1,1,1)
        _Soft ("Softness (0 crisp, 1 glow)", Range(0,1)) = 0
        _HeadRound ("Arrowhead corner radius (cells)", Float) = 0.085
    }
    // Universal Render Pipeline (used when the project's URP asset is assigned).
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            Name "ArrowStroke"
            // No LightMode tag: URP draws it in its unlit (SRPDefaultUnlit) pass.

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Soft;
                float _HeadRound;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
                float3 edges : TEXCOORD1;
                float2 dome : TEXCOORD2;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
                float3 edges : TEXCOORD1;
                float2 dome : TEXCOORD2;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color * _Tint;
                o.uv = v.uv;
                o.edges = v.edges;
                o.dome = v.dome;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float soft = max(_Soft, i.uv.z);
                float d = length(i.uv.xy);
                float crisp = saturate((1.0 - d) / max(fwidth(d), 1e-4));
                float softE = saturate(1.0 - d);
                softE *= softE;
                float edge = lerp(crisp, softE, soft);

                float3 e = i.edges;
                float d1 = min(e.x, min(e.y, e.z));
                float d3 = max(e.x, max(e.y, e.z));
                float d2 = e.x + e.y + e.z - d1 - d3;
                float r = _HeadRound;
                float sd = (d2 >= r) ? d1 : r - length(max(float2(r, r) - float2(d1, d2), 0.0));
                float crispT = saturate(sd / max(fwidth(sd), 1e-4));
                float softT = saturate(sd / 0.22);
                float edgeT = lerp(crispT, softT, soft);

                half4 c = i.color;
                if (i.uv.w > 0.5 && soft < 0.5)
                {
                    float rim = max(d, 1.0 - saturate(sd / 0.14));
                    float rim3 = rim * rim * rim;
                    c.rgb *= (half)lerp(1.06, 0.8, rim3);
                    float lit = dot(i.dome, float2(-0.447, 0.894));
                    float g = saturate(1.0 - abs(lit - 0.42) / 0.3);
                    g *= g * (1.0 - rim3);
                    c.rgb = lerp(c.rgb, (half3)1.0, (half)(g * 0.4));
                }
                c.a *= (half)(edge * edgeT);
                return c;
            }
            ENDHLSL
        }
    }

    // Built-In pipeline fallback (only if no URP asset is assigned): keeps the arrows visible instead of magenta.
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
            float _HeadRound;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float4 uv : TEXCOORD0;
                float3 edges : TEXCOORD1;
                float2 dome : TEXCOORD2;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float4 uv : TEXCOORD0;
                float3 edges : TEXCOORD1;
                float2 dome : TEXCOORD2;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Tint;
                o.uv = v.uv;
                o.edges = v.edges;
                o.dome = v.dome;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float soft = max(_Soft, i.uv.z);

                // Round shapes (strokes, caps, discs): radial distance, 1 at the edge.
                float d = length(i.uv.xy);
                float crisp = saturate((1.0 - d) / max(fwidth(d), 1e-4));
                float softE = saturate(1.0 - d);
                softE *= softE;
                float edge = lerp(crisp, softE, soft);

                // Triangles: signed inside distance with rounded corners (two nearest edges blend into an arc).
                float3 e = i.edges;
                float d1 = min(e.x, min(e.y, e.z));
                float d3 = max(e.x, max(e.y, e.z));
                float d2 = e.x + e.y + e.z - d1 - d3;
                float r = _HeadRound;
                float sd = (d2 >= r) ? d1 : r - length(max(float2(r, r) - float2(d1, d2), 0.0));
                float crispT = saturate(sd / max(fwidth(sd), 1e-4));
                float softT = saturate(sd / 0.22);
                float edgeT = lerp(crispT, softT, soft);

                fixed4 c = i.color;
                // Candy shading for solid shapes: slightly brighter middle, darker rim, and a soft glossy highlight on
                // the side facing a top-left light.
                if (i.uv.w > 0.5 && soft < 0.5)
                {
                    float rim = max(d, 1.0 - saturate(sd / 0.14));
                    float rim3 = rim * rim * rim;
                    c.rgb *= lerp(1.06, 0.8, rim3);
                    float lit = dot(i.dome, float2(-0.447, 0.894));
                    float g = saturate(1.0 - abs(lit - 0.42) / 0.3);
                    g *= g * (1.0 - rim3);
                    c.rgb = lerp(c.rgb, 1.0, g * 0.4);
                }
                c.a *= edge * edgeT;
                return c;
            }
            ENDCG
        }
    }
    Fallback Off
}
