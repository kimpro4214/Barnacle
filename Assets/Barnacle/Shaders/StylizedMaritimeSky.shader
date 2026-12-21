Shader "Barnacle/StylizedMaritimeSky"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.20, 0.56, 0.88, 1)
        _MidSkyColor ("Mid Sky Color", Color) = (0.50, 0.80, 0.96, 1)
        _HorizonColor ("Horizon Color", Color) = (0.94, 0.93, 0.84, 1)
        _OceanBelowColor ("Below Horizon", Color) = (0.14, 0.44, 0.62, 1)
        _SunColor ("Sun Color", Color) = (1.0, 0.95, 0.78, 1)
        _SunDir ("Sun Direction", Vector) = (0.52, 0.66, 0.54, 0)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dirWS : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _MidSkyColor;
                half4 _HorizonColor;
                half4 _OceanBelowColor;
                half4 _SunColor;
                float4 _SunDir;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dirWS = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 d = normalize(IN.dirWS);
                float h = d.y;

                half3 sky;
                if (h >= 0.0)
                {
                    float t1 = saturate(pow(h, 0.45) * 1.45);
                    float t2 = saturate(pow(h, 1.25));
                    sky = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, t1);
                    sky = lerp(sky, _ZenithColor.rgb, t2);
                }
                else
                {
                    sky = lerp(_HorizonColor.rgb, _OceanBelowColor.rgb, saturate(-h * 4.5));
                }

                float3 sunDir = normalize(_SunDir.xyz);
                float sunDot = max(0.0, dot(d, sunDir));
                half sunGlow = pow(sunDot, 16.0) * 0.35h;
                half sunDisc = smoothstep(0.9965, 0.9985, sunDot);
                sky += _SunColor.rgb * (sunGlow + sunDisc * 1.15h);

                return half4(sky, 1.0h);
            }
            ENDHLSL
        }
    }
}
