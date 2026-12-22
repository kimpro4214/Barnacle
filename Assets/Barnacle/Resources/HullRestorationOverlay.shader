Shader "Barnacle/RestorationDirt"
{
    Properties
    {
        _DirtMask("Shell coverage", 2D) = "black" {}
        _BoundsMin("Surface minimum", Vector) = (0,0,0,0)
        _BoundsInv("Surface inverse size", Vector) = (1,1,1,0)
        _MaskResolution("Face resolution", Float) = 24
        _DirtColor("Dirt color", Color) = (.20,.235,.16,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" }
        Pass
        {
            Name "WeatheredSurface"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_DirtMask); SAMPLER(sampler_DirtMask);
            CBUFFER_START(UnityPerMaterial)
                float4 _BoundsMin, _BoundsInv, _DirtColor;
                float _MaskResolution;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 local : TEXCOORD0; float3 normalOS : TEXCOORD1; float3 normalWS : TEXCOORD2; float3 positionWS : TEXCOORD3; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.local = v.positionOS.xyz;
                o.normalOS = v.normalOS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 p = saturate((i.local-_BoundsMin.xyz)*_BoundsInv.xyz);
                float3 n = normalize(i.normalOS);
                float3 a = abs(n);
                float face; float2 uv;
                if (a.x >= a.y && a.x >= a.z) { face = n.x >= 0 ? 0 : 1; uv = p.zy; }
                else if (a.y >= a.z) { face = n.y >= 0 ? 2 : 3; uv = p.xz; }
                else { face = n.z >= 0 ? 4 : 5; uv = p.xy; }
                float2 cell = float2(fmod(face,3),floor(face/3));
                float2 atlas = (cell*_MaskResolution + uv*(_MaskResolution-1)+.5)/(_MaskResolution*float2(3,2));
                half coverage = SAMPLE_TEXTURE2D(_DirtMask,sampler_DirtMask,atlas).r;
                half grain = frac(sin(dot(floor(i.local*9),float3(12.9898,78.233,41.7)))*43758.5453);
                half streak = sin(i.local.y*5.8 + sin(i.local.z*2.4)*2.1)*.5+.5;
                half dirty = smoothstep(.02,.88,coverage + (grain-.5)*.10*coverage);
                clip(dirty-.008);
                half3 color = _DirtColor.rgb * (.70 + grain*.25 + streak*.22);
                half3 normalWS = normalize(i.normalWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 illumination = SampleSH(normalWS) + sun.color * saturate(dot(normalWS,sun.direction))*sun.shadowAttenuation*.65;
                return half4(color * max(illumination,.25h),dirty*.96);
            }
            ENDHLSL
        }
    }
}
