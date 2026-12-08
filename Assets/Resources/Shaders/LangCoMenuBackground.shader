// Nền màn Menu: cây trong ảnh đung đưa theo nhịp nhạc (uốn nhẹ đúng vùng tán lá, không vẽ thêm gì)
// + bóng mây mờ trôi ngang mặt đất. Dùng cho UI Image (Canvas). Điều khiển bởi LangCo.UI.MenuBackgroundFx.
Shader "LangCo/UI/MenuBackground"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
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

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _MainTex;
            fixed4 _Color;

            // Cây: (tâm u, tâm v, bán kính u, bán kính v) và (v gốc thân, lệch pha, biên độ u, 0) — toạ độ UV của ảnh
            #define MAX_TREES 12
            float4 _Trees[MAX_TREES];
            float4 _TreeInfo[MAX_TREES];
            int _TreeCount;
            float _SwayPhase;     // radian, do script tính theo thời gian nhạc

            // Bóng mây
            float4 _CloudParams;  // x: tỉ lệ, y: tốc độ u, z: tốc độ v, w: độ tối tối đa
            float4 _CloudColor;   // màu bóng (nhân)
            float _CloudTime;
            float _Aspect;        // rộng / cao của ảnh

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), u.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), u.x), u.y);
            }
            float fbm(float2 p)
            {
                float s = 0.0, a = 0.5;
                for (int k = 0; k < 4; k++) { s += a * vnoise(p); p = p * 2.03 + 17.1; a *= 0.5; }
                return s;
            }

            // 1 = lá (xanh / xanh vàng) hoặc quả (vàng đậm, ít xanh dương); 0 = mái ngói đỏ, rơm, tường, đất
            float Foliage(float3 c)
            {
                float leaf = saturate(min(c.g - 0.90 * c.r, c.g - 1.25 * c.b) * 25.0);
                float fruit = saturate((c.r - 0.70) * 12.0) * saturate((c.g - 0.50) * 12.0) * saturate((0.20 - c.b) * 15.0);
                return max(leaf, fruit);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float2 off = 0;
                for (int t = 0; t < MAX_TREES; t++)
                {
                    if (t >= _TreeCount) break;
                    float4 e = _Trees[t];
                    float4 info = _TreeInfo[t];
                    float2 d = (uv - e.xy) / e.zw;
                    float r = length(d);
                    float inside = 1.0 - smoothstep(0.55, 1.0, r);                 // mềm dần ra mép vùng
                    float top = e.y + e.w;
                    float h = saturate((uv.y - info.x) / max(1e-4, top - info.x)); // 0 ở gốc thân → 1 ở ngọn
                    float w = inside * h * h;
                    off.x += info.z * sin(_SwayPhase + info.y) * w;
                    off.y += info.z * 0.18 * sin(2.0 * (_SwayPhase + info.y)) * w; // tán lá nhún nhẹ
                }
                // Chỉ thay điểm ảnh LÁ/QUẢ bằng lá/quả (06/12): trước đây vùng uốn kéo lệch cả mái nhà, đất sát tán cây
                // → mái "đè" lên cây / cây đè lên mái. Giờ mái, tường, đất đứng yên; tán cây lắc bên trong viền của nó.
                fixed4 orig = tex2D(_MainTex, uv);
                fixed4 bent = tex2D(_MainTex, uv - off);
                float m = Foliage(orig.rgb) * Foliage(bent.rgb);
                fixed4 col = lerp(orig, bent, m) * i.color;

                // Bóng mây trôi
                float2 cp = float2(uv.x * _Aspect, uv.y) * _CloudParams.x + _CloudParams.yz * _CloudTime;
                float n = fbm(cp);
                float shade = smoothstep(0.42, 0.70, n) * _CloudParams.w;
                col.rgb = lerp(col.rgb, col.rgb * _CloudColor.rgb, shade);
                return col;
            }
            ENDCG
        }
    }
}
