Shader "CycloneGames/UIFramework/Samples/StagePreviewUnlit"
{
    Properties
    {
        [MainColor] _BaseColor ("Base Color", Color) = (0.32, 0.62, 0.95, 1.0)
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    fixed4 _BaseColor;

    struct Attributes
    {
        float4 vertex : POSITION;
        float3 normal : NORMAL;
    };

    struct Varyings
    {
        float4 positionCS : SV_POSITION;
        half shade : TEXCOORD0;
    };

    Varyings Vert(Attributes input)
    {
        Varyings output;
        output.positionCS = UnityObjectToClipPos(input.vertex);
        float3 worldNormal = UnityObjectToWorldNormal(input.normal);
        half light = saturate(dot(worldNormal, normalize(float3(0.4, 0.8, -0.45))) * 0.5 + 0.55);
        output.shade = light;
        return output;
    }

    fixed4 Frag(Varyings input) : SV_Target
    {
        return fixed4(_BaseColor.rgb * input.shade, _BaseColor.a);
    }
    ENDCG

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDCG
        }
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDCG
        }
    }
}
