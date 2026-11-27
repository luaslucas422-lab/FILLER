// FILLER - retro PS1-style lit shader for URP (Forward renderer).
//  - vertex snapping (the wobbly "jitter" look)
//  - affine texture warping (textures swim a little)
//  - per-vertex lighting incl. flashlights (additional lights)
//  - fog
// Built for Quest: cheap, single pass, single-pass-instanced stereo friendly.
Shader "FILLER/PS1 Lit"
{
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1,1,1,1)
        _Emission ("Emission", Color) = (0,0,0,0)
        _SnapResolution ("Vertex Snap Grid (lower = wobblier)", Float) = 180
        _Affine ("Affine Warp", Range(0,1)) = 0.6
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _Emission;
                float _SnapResolution;
                float _Affine;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uvw        : TEXCOORD0;
                half3  light      : TEXCOORD1;
                float  fog        : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert (Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                float4 cs = TransformWorldToHClip(posWS);

                // snap to a low-res grid in screen space
                float2 grid = float2(_SnapResolution, _SnapResolution * 0.75);
                cs.xy = round(cs.xy / cs.w * grid) / grid * cs.w;
                o.positionCS = cs;

                // affine texture mapping: multiply by w here, divide in the fragment
                float2 uv = TRANSFORM_TEX(v.uv, _BaseMap);
                float w = lerp(1.0, cs.w, _Affine);
                o.uvw = float3(uv * w, w);

                // per-vertex lighting
                float3 nWS = TransformObjectToWorldNormal(v.normalOS);
                Light mainLight = GetMainLight();
                half3 col = SampleSH(nWS) + mainLight.color * saturate(dot(nWS, mainLight.direction));
                #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                int count = GetAdditionalLightsCount();
                for (int i = 0; i < count; i++)
                {
                    Light l = GetAdditionalLight(i, posWS);
                    col += l.color * l.distanceAttenuation * saturate(dot(nWS, l.direction) * 0.8 + 0.2);
                }
                #endif
                o.light = col;
                o.fog = ComputeFogFactor(cs.z);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.uvw.xy / i.uvw.z;
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor;
                half3 c = tex.rgb * i.light + _Emission.rgb;
                // 15-bit colour banding like the old hardware
                c = floor(c * 31.0 + 0.5) / 31.0;
                c = MixFog(c, i.fog);
                return half4(c, 1);
            }
            ENDHLSL
        }

        // depth for URP's depth prepass / depth texture
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert (Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }
            half frag (Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Unlit"
}
