Shader "BoatGame/UI_FrostedGlass"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (0.08, 0.14, 0.22, 0.72)
        _BlurSize ("Frost Blur Size", Range(0, 0.015)) = 0.0045
        _SheenStrength ("Glass Sheen", Range(0, 0.4)) = 0.14
        _BorderStrength ("Inner Rim Highlight", Range(0, 0.5)) = 0.22

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
            };

            sampler2D _MainTex;
            sampler2D _CameraOpaqueTexture;
            fixed4 _Color;
            float _BlurSize;
            float _SheenStrength;
            float _BorderStrength;

            float Hash(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 19.19);
                return frac(p.x * p.y);
            }

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.texcoord = IN.texcoord;
                OUT.screenPos = ComputeScreenPos(OUT.vertex);
                OUT.color = IN.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                // Sprite mask (alpha = rounded rect shape, green/blue channels carry subtle rim info if present)
                fixed4 spriteSample = tex2D(_MainTex, IN.texcoord);
                float maskAlpha = spriteSample.a;

                // Subtle 9-tap frosted backdrop blur when _CameraOpaqueTexture is available
                float2 suv = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                fixed3 bgBlur = fixed3(0.06, 0.12, 0.20);
                float2 b = float2(_BlurSize, _BlurSize * 1.777);
                bgBlur  = tex2D(_CameraOpaqueTexture, suv).rgb * 0.24;
                bgBlur += tex2D(_CameraOpaqueTexture, suv + float2( b.x, 0)).rgb * 0.12;
                bgBlur += tex2D(_CameraOpaqueTexture, suv + float2(-b.x, 0)).rgb * 0.12;
                bgBlur += tex2D(_CameraOpaqueTexture, suv + float2(0,  b.y)).rgb * 0.12;
                bgBlur += tex2D(_CameraOpaqueTexture, suv + float2(0, -b.y)).rgb * 0.12;
                bgBlur += tex2D(_CameraOpaqueTexture, suv + float2( b.x,  b.y)).rgb * 0.07;
                bgBlur += tex2D(_CameraOpaqueTexture, suv + float2(-b.x,  b.y)).rgb * 0.07;
                bgBlur += tex2D(_CameraOpaqueTexture, suv + float2( b.x, -b.y)).rgb * 0.07;
                bgBlur += tex2D(_CameraOpaqueTexture, suv + float2(-b.x, -b.y)).rgb * 0.07;

                // Subtle acrylic micro-frost grain + top-to-bottom glass sheen
                float grain = (Hash(IN.vertex.xy) - 0.5) * 0.025;
                float sheen = saturate(IN.texcoord.y) * _SheenStrength;

                // Crisp luminous rim from sprite edge
                float rim = saturate(1.0 - spriteSample.r) * _BorderStrength;

                fixed3 glassRgb = lerp(bgBlur, IN.color.rgb, saturate(IN.color.a + 0.18)) + sheen + grain + rim;
                fixed outAlpha = saturate(IN.color.a * maskAlpha + rim * maskAlpha);

                return fixed4(glassRgb, outAlpha);
            }
            ENDCG
        }
    }
}
