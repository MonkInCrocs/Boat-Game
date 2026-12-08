Shader "BoatGame/URP_SailingWater"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.06, 0.36, 0.48, 1)
        _DeepColor ("Deep Color", Color) = (0.02, 0.12, 0.24, 1)
        _FoamColor ("Crest Foam Color", Color) = (0.85, 0.93, 0.98, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.88
        _FresnelPower ("Fresnel Power", Range(1, 8)) = 4.0
        _Wave1 ("Wave 1 (dir.xy, amp, len)", Vector) = (0.8, 0.6, 0.45, 55)
        _Wave2 ("Wave 2 (dir.xy, amp, len)", Vector) = (-0.5, 0.86, 0.24, 32)
        _Wave3 ("Wave 3 (dir.xy, amp, len)", Vector) = (0.3, -0.95, 0.10, 18)
        _SimTime ("Simulation Time", Float) = 0
        _TideOffset ("Tide Height Offset", Float) = 0
        _WindChopScale ("Wind Chop Scale", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float waveHeight : TEXCOORD2;
                float fogCoord : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                half _Smoothness;
                half _FresnelPower;
                float4 _Wave1;
                float4 _Wave2;
                float4 _Wave3;
                float _SimTime;
                float _TideOffset;
                float _WindChopScale;
                float4x4 _BoatInvMatrix;
                float4 _BoatMaskParams;
            CBUFFER_END

            void EvalWave(float4 wave, float speed, float2 xz, float t, inout float height, inout float2 grad)
            {
                float2 d = normalize(wave.xy);
                float amp = wave.z;
                float len = max(0.1, wave.w);
                float k = 6.2831853 / len;
                float phase = k * dot(d, xz) - speed * t;
                height += amp * sin(phase);
                float dH = amp * k * cos(phase);
                grad += d * dH;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);

                float h = _TideOffset;
                float2 grad = float2(0, 0);
                EvalWave(_Wave1, 3.6, posWS.xz, _SimTime, h, grad);
                EvalWave(_Wave2, 2.5, posWS.xz, _SimTime, h, grad);
                EvalWave(_Wave3, 1.8, posWS.xz, _SimTime, h, grad);

                posWS.y = h;
                float3 normalWS = normalize(float3(-grad.x, 1.0, -grad.y));

                OUT.positionWS = posWS;
                OUT.normalWS = normalWS;
                OUT.waveHeight = h - _TideOffset;
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.fogCoord = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float2 SampleRippleGrad(float2 xz, float t)
            {
                float2 p1 = xz * 0.28 + float2(0.35, 0.22) * t;
                float2 p2 = xz * 0.65 - float2(0.28, 0.41) * t;
                float e = 0.15;
                float n1 = ValueNoise(p1) * 0.65 + ValueNoise(p2) * 0.35;
                float nx = ValueNoise(p1 + float2(e, 0)) * 0.65 + ValueNoise(p2 + float2(e, 0)) * 0.35;
                float nz = ValueNoise(p1 + float2(0, e)) * 0.65 + ValueNoise(p2 + float2(0, e)) * 0.35;
                return float2(nx - n1, nz - n1) / e;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Discard water pixels inside the active boat's hull footprint to prevent cockpit clipping
                if (_BoatMaskParams.x > 0.01)
                {
                    float3 lp = mul(_BoatInvMatrix, float4(IN.positionWS, 1.0)).xyz;
                    if (lp.y >= _BoatMaskParams.z && lp.y <= _BoatMaskParams.w)
                    {
                        float nz = lp.z / _BoatMaskParams.y;
                        if (abs(nz) < 1.0)
                        {
                            // Taper beam smoothly toward bow (+z) and stern (-z)
                            float taper = nz > 0.0 ? sqrt(saturate(1.0 - nz * nz)) : lerp(1.0, 0.72, -nz);
                            float halfBeam = _BoatMaskParams.x * taper;
                            if (abs(lp.x) < halfBeam)
                                discard;
                        }
                    }
                }

                float dist = length(GetWorldSpaceViewDir(IN.positionWS));
                float detailFade = 1.0 - smoothstep(35.0, 240.0, dist);
                float2 rippleGrad = SampleRippleGrad(IN.positionWS.xz, _SimTime) * 0.12 * detailFade;

                float3 N = normalize(IN.normalWS + float3(-rippleGrad.x, 0.0, -rippleGrad.y));
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));

                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);

                float NdotL = saturate(dot(N, L));
                float fresnel = pow(1.0 - saturate(dot(N, V)), _FresnelPower);
                float specTight = pow(saturate(dot(N, H)), 320.0) * 0.75;
                float specBroad = pow(saturate(dot(N, H)), 48.0) * 0.05;

                // Smooth deep-to-shallow ocean gradient + sky reflection at grazing angles
                float crestFactor = saturate((IN.waveHeight + 0.55) / 1.15);
                half3 waterCol = lerp(_DeepColor.rgb, _ShallowColor.rgb, crestFactor * 0.65);
                half3 skyCol = half3(0.46, 0.66, 0.82);
                half3 baseCol = lerp(waterCol, skyCol, fresnel * 0.65);

                half3 litCol = baseCol * (mainLight.color * NdotL * 0.75 + half3(0.28, 0.36, 0.44))
                             + mainLight.color * (specTight + specBroad);

                litCol = MixFog(litCol, IN.fogCoord);
                return half4(litCol, 1.0);
            }
            ENDHLSL
        }
    }
}
