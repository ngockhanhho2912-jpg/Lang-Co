// Lớp phủ khu đất: NHÂN màu map bên dưới với màu đỉnh (1 = giữ nguyên, nhỏ hơn = tối đi).
// Map gốc có mọi khu sáng; khu "mua được" / "khoá" nhân với tỉ lệ đo từ map tối cũ của bạn -> đúng tông cũ.
Shader "LangCo/ZoneMultiply"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend DstColor Zero
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // alpha = độ mạnh: 0 -> không đổi (trắng), 1 -> nhân đủ màu
                return half4(lerp(half3(1, 1, 1), i.color.rgb, i.color.a), 1);
            }
            ENDHLSL
        }
    }
}
