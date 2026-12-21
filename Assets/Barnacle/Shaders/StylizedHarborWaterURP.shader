Shader "Barnacle/StylizedHarborWaterURP"
{
    Properties
    {
        _ShallowColor ("Shallow Turquoise", Color) = (0.14, 0.78, 0.80, 0.62)
        _DeepColor ("Deep Harbor Blue", Color) = (0.06, 0.34, 0.56, 0.82)
        _FoamColor ("Foam & Sparkle", Color) = (0.94, 0.98, 1.0, 0.85)
        _WaveSpeed ("Wave Speed", Float) = 0.85
        _WaveScale ("Wave Scale", Float) = 0.14
        _DockCenter ("Shallow Harbor Center", Vector) = (-4.0, 0.0, 2.0, 0.0)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posWS : TEXCOORD0;
                float fogFactor : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                float _WaveSpeed;
                float _WaveScale;
                float4 _DockCenter;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float t = _Time.y * _WaveSpeed;
                float wave = sin(posWS.x * 0.28 + t * 1.4) * 0.045 + cos(posWS.z * 0.24 - t * 1.1) * 0.045;
                posWS.y += wave;
                OUT.posWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 p = IN.posWS;
                float t = _Time.y * _WaveSpeed;

                // Stylized coastal depth gradient from shallow pier/cove out to deep ocean
                float distFromShore = length(p.xz - _DockCenter.xz);
                float depth01 = saturate((distFromShore - 14.0) / 72.0);
                half4 baseCol = lerp(_ShallowColor, _DeepColor, depth01);

                // Animated stylized caustic / ripple wave crests
                float r1 = sin(p.x * _WaveScale * 6.0 + p.z * _WaveScale * 3.0 + t * 1.8);
                float r2 = cos(p.x * _WaveScale * 4.5 - p.z * _WaveScale * 5.2 - t * 1.4);
                float ripple = (r1 + r2) * 0.5;
                half foamMask = smoothstep(0.76, 0.94, ripple) * 0.26h;

                // Crisp Fresnel sky reflection & sun specular sparkle
                float3 viewDir = normalize(_WorldSpaceCameraPos - p);
                float3 n = normalize(float3(
                    cos(p.x * 0.55 + t * 1.5) * 0.08,
                    1.0,
                    sin(p.z * 0.48 - t * 1.2) * 0.08));
                half fresnel = pow(1.0h - saturate(abs(dot(n, viewDir))), 3.5h);

                Light mainLight = GetMainLight();
                float3 halfVec = normalize(mainLight.direction + viewDir);
                half spec = pow(saturate(dot(n, halfVec)), 48.0h) * 0.65h;

                half3 rgb = baseCol.rgb + _FoamColor.rgb * (foamMask + spec + fresnel * 0.22h);
                rgb = MixFog(rgb, IN.fogFactor);
                half alpha = saturate(baseCol.a + foamMask * 0.35h + fresnel * 0.14h);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
