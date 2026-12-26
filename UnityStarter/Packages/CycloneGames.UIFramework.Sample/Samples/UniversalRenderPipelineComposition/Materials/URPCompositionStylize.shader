Shader "CycloneGames/UIFramework/Samples/URPCompositionStylize"
{
    Properties
    {
        [MainTexture] _MainTex ("Source", 2D) = "white" {}
        [MainColor] _TintColor ("Tint", Color) = (0.94, 0.96, 1.0, 1.0)
        _Vignette ("Vignette Strength", Range(0.0, 2.0)) = 0.55
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _TintColor;
            float _Vignette;

            struct Attributes
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = UnityObjectToClipPos(input.vertex);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.color = input.color * _TintColor;
                return output;
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                fixed4 color = tex2D(_MainTex, input.uv) * input.color;
                float2 offset = input.uv - 0.5;
                float vignette = saturate(1.0 - _Vignette * dot(offset, offset) * 4.0);
                color.rgb *= vignette;
                return color;
            }
            ENDCG
        }
    }
}
