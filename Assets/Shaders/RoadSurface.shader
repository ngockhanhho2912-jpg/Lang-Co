// Mặt đường trên map — dùng nguyên art ô đường của bạn (Assets/UI/Shop/Duong/Đường.png).
// - _MainTex: mặt đường KHÔNG viền, lặp đúng 1 ô; trải theo toạ độ lưới nên ô liền nhau ráp liền mạch.
// - _EdgeTex + _EdgeMask: ô CÓ viền của bạn (bờ suối / viền gạch). Mask RGBA = phần viền của từng cạnh.
//   Viền chỉ hiện ở cạnh giáp ô không cùng loại (tra bảng _Occ) -> ghép nhiều ô thì mất viền bên trong.
//   Góc lõm lấy viền của cạnh rồi uốn tròn quanh góc.
// - _Variation: trộn nhẹ 1 mẫu lệch nửa ô + sáng tối theo vùng để mảng lớn không lặp đều từng ô (0 = tắt).
Shader "LangCo/RoadSurface"
{
    Properties
    {
        _MainTex ("Mặt đường (không viền)", 2D) = "white" {}
        _EdgeTex ("Ô có viền", 2D) = "white" {}
        _EdgeMask ("Mask viền từng cạnh (RGBA)", 2D) = "black" {}
        _HasEdge ("Có viền (0/1)", Float) = 0
        _EdgeBand ("Bề rộng dải viền (phần ô)", Float) = 0.18
        _Occ ("Bảng ô đường (do code tạo)", 2D) = "black" {}
        _OccSize ("Kích thước bảng", Float) = 256
        _Type ("Mã loại đường", Float) = 1
        _Variation ("Chống lặp", Range(0, 1)) = 0.5
        _Scramble ("Chống lặp mạnh: trộn lớp xoay lệch (0 = tắt)", Range(0, 1)) = 0
        _Tint ("Sáng tối theo vùng", Range(0, 0.2)) = 0.04
        _ColumnCount ("Số cột gạch mỗi ô (0 = tắt lệch cột)", Float) = 0
        _Round ("Bo tròn góc (phần ô, 0 = góc vuông) — suối", Range(0, 0.5)) = 0
        _Flow ("Dòng chảy: tốc độ (ô / giây, 0 = đứng yên) — suối", Range(0, 1)) = 0
        _Glint ("Vệt sáng lấp lánh trôi theo dòng", Range(0, 0.5)) = 0.14
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_EdgeTex); SAMPLER(sampler_EdgeTex);
            TEXTURE2D(_EdgeMask); SAMPLER(sampler_EdgeMask);
            TEXTURE2D(_Occ); SAMPLER(sampler_Occ);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _HasEdge, _EdgeBand, _OccSize, _Type, _Variation, _Tint, _ColumnCount, _Scramble, _Round, _Flow, _Glint;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 grid : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 grid : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.grid = v.grid; // (a, b) theo lưới map
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }

            // Ô (cell + d) có cùng loại đường không. Bảng lệch +1 ô để ô -1 vẫn nằm trong bảng.
            bool Same(float2 cell, float2 d)
            {
                float2 uv = (cell + d + 1.5) / _OccSize;
                float v = SAMPLE_TEXTURE2D_LOD(_Occ, sampler_Occ, uv, 0).r * 255.0;
                return abs(v - _Type) < 0.5;
            }

            // ---------- Dòng chảy (suối) ----------
            // Hướng chảy của 1 ô nước (trong toạ độ lưới a, b): dọc theo các ô nước kề nhau, luôn chảy về phía +a / +b
            // (xuống phía người xem). Ô ngoài suối = 0 (không góp hướng).
            float2 CellDir(float2 cc)
            {
                if (!Same(cc, float2(0, 0))) return float2(0, 0);
                float da = (Same(cc, float2(1, 0)) || Same(cc, float2(-1, 0))) ? 1.0 : 0.0;
                float db = (Same(cc, float2(0, 1)) || Same(cc, float2(0, -1))) ? 1.0 : 0.0;
                float2 d = float2(da, db);
                return dot(d, d) > 0.0 ? normalize(d) : float2(0.7071, 0.7071);
            }

            // Hướng chảy tại điểm g: nội suy song tuyến từ tâm 4 ô quanh đó -> chỗ rẽ uốn mượt, không có mối nối giữa các ô.
            float2 FlowDir(float2 g)
            {
                float2 p = g - 0.5, c0 = floor(p), t = p - c0;
                float2 d = lerp(lerp(CellDir(c0), CellDir(c0 + float2(1, 0)), t.x),
                                lerp(CellDir(c0 + float2(0, 1)), CellDir(c0 + float2(1, 1)), t.x), t.y);
                return dot(d, d) > 1e-4 ? normalize(d) : float2(0.7071, 0.7071);
            }

            half3 BaseColor(float2 gg, float2 dx, float2 dy)
            {
                float2 uv = float2(gg.y, -gg.x);
                half3 c = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, uv, dx, dy).rgb;
                if (_Variation > 0.0)
                {
                    half3 t2 = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, uv + float2(0.5, 0.5), dx, dy).rgb;
                    c = lerp(c, t2, smoothstep(0.3, 0.7, Noise(gg * 0.45 + 3.1)) * _Variation);
                }
                return c;
            }

            // Mặt nước trôi theo hướng chảy (kỹ thuật flow map 2 pha: mỗi pha trôi 1 đoạn rồi quay lại, 2 pha lệch nhau
            // nửa chu kỳ và trộn chéo -> trôi liên tục, không bị kéo dãn) + vệt sáng mảnh trôi theo dòng.
            half3 FlowColor(float2 g, float2 dx, float2 dy)
            {
                const float K = 0.6;                         // quãng trôi mỗi chu kỳ (ô)
                float2 dir = FlowDir(g);
                float t = _Time.y * _Flow / K;
                float ph0 = frac(t), ph1 = frac(t + 0.5);
                float w = abs(ph0 - 0.5) * 2.0;              // pha 0 mờ dần khi sắp quay lại
                half3 c0 = BaseColor(g - dir * ph0 * K, dx, dy);
                half3 c1 = BaseColor(g - dir * ph1 * K + float2(0.37, 0.21), dx, dy);
                half3 col = lerp(c0, c1, w);
                // vệt sáng: nhiễu kéo dài dọc dòng, trôi cùng tốc độ
                float2 perp = float2(-dir.y, dir.x);
                float along = dot(g, dir) - _Time.y * _Flow * 1.4, across = dot(g, perp);
                float n = Noise(float2(along * 2.2, across * 9.0)) * 0.6 + Noise(float2(along * 4.7 + 7.3, across * 17.0)) * 0.4;
                col += smoothstep(0.62, 0.86, n) * _Glint;
                return col;
            }

            // Toạ độ dọc cạnh: gần đầu mà cạnh vuông góc không lộ -> lật đối xứng qua mép dải viền.
            float RemapAlong(float t, bool startExposed, bool endExposed)
            {
                if (!startExposed && t < _EdgeBand) t = 2.0 * _EdgeBand - t;
                if (!endExposed && t > 1.0 - _EdgeBand) t = 2.0 * (1.0 - _EdgeBand) - t;
                return t;
            }

            // Viền của 1 cạnh (kênh mask ch) tại uv; giữ cạnh nào viền đậm nhất.
            // Luôn lấy mẫu (không nằm trong if) để mipmap đúng trên mọi máy.
            void TakeEdge(float2 uv, int ch, bool exposed, inout float w, inout half3 ec)
            {
                float4 m = SAMPLE_TEXTURE2D(_EdgeMask, sampler_EdgeMask, uv);
                half3 e = SAMPLE_TEXTURE2D(_EdgeTex, sampler_EdgeTex, uv).rgb;
                float cw = (ch == 0 ? m.r : ch == 1 ? m.g : ch == 2 ? m.b : m.a) * (exposed ? 1.0 : 0.0);
                if (cw > w) { w = cw; ec = e; }
            }

            // Lấy viền 1 cạnh theo khoảng cách r tới cạnh đó (dùng cho góc lõm).
            // side 0: cạnh b=0 (x=0, kênh R)   side 3: cạnh b=1 (x=1, kênh A)
            void CornerEdge(float r, bool leftSide, inout float w, inout half3 ec)
            {
                float2 uv = float2(leftSide ? r : 1.0 - r, 0.5);
                float4 m = SAMPLE_TEXTURE2D_LOD(_EdgeMask, sampler_EdgeMask, uv, 0);
                float cw = leftSide ? m.r : m.a;
                if (cw > w)
                {
                    w = cw;
                    ec = SAMPLE_TEXTURE2D_LOD(_EdgeTex, sampler_EdgeTex, uv, 0).rgb;
                }
            }

            // ---------- Bo tròn (suối): đường bậc thang chéo -> dải uốn cong ----------
            // Góc lồi (2 cạnh kề đều lộ) cắt cung tròn bán kính _Round; góc lõm đắp 1 cung nước vào ô trống chéo.
            // Mọi viền bờ tính theo KHOẢNG CÁCH tới bờ cong d (0 ở mép, tăng dần vào trong) rồi tra mask cạnh 0 tại x = d.

            float OccAt(float2 cell, float2 d)
            {
                float2 uv = (cell + d + 1.5) / _OccSize;
                return SAMPLE_TEXTURE2D_LOD(_Occ, sampler_Occ, uv, 0).r * 255.0;
            }
            bool Empty(float2 cell, float2 d) { return OccAt(cell, d) < 0.5; }

            // Khoảng cách tới 1 cạnh lộ: v = khoảng cách vuông góc, u0/u1 = khoảng cách tới 2 đầu cạnh.
            // Đầu nào có cung đắp (góc lõm của ô bên kia) thì bờ uốn vào ô đó -> khoảng cách tính tới cung.
            float SideDist(float v, float u0, float u1, bool fil0, bool fil1, float R)
            {
                float d = v;
                if (fil0 && u0 < R) d = length(float2(u0 - R, v + R)) - R;
                if (fil1 && u1 < R) d = length(float2(u1 - R, v + R)) - R;
                return d;
            }

            // Góc lồi: q = khoảng cách tới 2 cạnh của góc. Trong ô vuông R x R quanh góc -> bờ là cung tròn.
            float OuterCorner(float2 q, float R)
            {
                return (q.x < R && q.y < R) ? R - length(q - R) : 10.0;
            }

            // Trả về khoảng cách tới bờ cong (âm = ngoài bờ, không vẽ) cho ô c tại f.
            float RoundDist(float2 c, float2 f, float R)
            {
                bool me = Same(c, float2(0, 0));
                bool a0 = Same(c, float2(-1, 0)), a1 = Same(c, float2(1, 0));
                bool b0 = Same(c, float2(0, -1)), b1 = Same(c, float2(0, 1));
                if (me)
                {
                    float d = 10.0;
                    // 4 cạnh (cạnh a0: x = f.x, dọc theo b; cạnh b0: x = f.y, dọc theo a)
                    if (!a0) d = min(d, SideDist(f.x, f.y, 1.0 - f.y, Empty(c, float2(-1, 0)) && Same(c, float2(-1, -1)), Empty(c, float2(-1, 0)) && Same(c, float2(-1, 1)), R));
                    if (!a1) d = min(d, SideDist(1.0 - f.x, f.y, 1.0 - f.y, Empty(c, float2(1, 0)) && Same(c, float2(1, -1)), Empty(c, float2(1, 0)) && Same(c, float2(1, 1)), R));
                    if (!b0) d = min(d, SideDist(f.y, f.x, 1.0 - f.x, Empty(c, float2(0, -1)) && Same(c, float2(-1, -1)), Empty(c, float2(0, -1)) && Same(c, float2(1, -1)), R));
                    if (!b1) d = min(d, SideDist(1.0 - f.y, f.x, 1.0 - f.x, Empty(c, float2(0, 1)) && Same(c, float2(-1, 1)), Empty(c, float2(0, 1)) && Same(c, float2(1, 1)), R));
                    // góc lồi
                    if (!a0 && !b0) d = min(d, OuterCorner(float2(f.x, f.y), R));
                    if (!a1 && !b0) d = min(d, OuterCorner(float2(1.0 - f.x, f.y), R));
                    if (!a0 && !b1) d = min(d, OuterCorner(float2(f.x, 1.0 - f.y), R));
                    if (!a1 && !b1) d = min(d, OuterCorner(float2(1.0 - f.x, 1.0 - f.y), R));
                    // góc lõm: ô chéo trống -> bờ là cung đắp trong ô chéo; ô chéo là loại đường khác -> góc nhọn
                    float2 q;
                    q = float2(f.x, f.y);
                    if (a0 && b0 && !Same(c, float2(-1, -1))) d = min(d, Empty(c, float2(-1, -1)) ? length(q + R) - R : length(q));
                    q = float2(1.0 - f.x, f.y);
                    if (a1 && b0 && !Same(c, float2(1, -1))) d = min(d, Empty(c, float2(1, -1)) ? length(q + R) - R : length(q));
                    q = float2(f.x, 1.0 - f.y);
                    if (a0 && b1 && !Same(c, float2(-1, 1))) d = min(d, Empty(c, float2(-1, 1)) ? length(q + R) - R : length(q));
                    q = float2(1.0 - f.x, 1.0 - f.y);
                    if (a1 && b1 && !Same(c, float2(1, 1))) d = min(d, Empty(c, float2(1, 1)) ? length(q + R) - R : length(q));
                    return d;
                }
                // Ô trống: chỉ vẽ cung đắp ở góc có 2 ô kề (vuông góc) là suối
                float dd = -1.0;
                float2 qq;
                qq = float2(f.x, f.y);             if (a0 && b0 && qq.x < R && qq.y < R) dd = max(dd, length(qq - R) - R);
                qq = float2(1.0 - f.x, f.y);       if (a1 && b0 && qq.x < R && qq.y < R) dd = max(dd, length(qq - R) - R);
                qq = float2(f.x, 1.0 - f.y);       if (a0 && b1 && qq.x < R && qq.y < R) dd = max(dd, length(qq - R) - R);
                qq = float2(1.0 - f.x, 1.0 - f.y); if (a1 && b1 && qq.x < R && qq.y < R) dd = max(dd, length(qq - R) - R);
                return dd;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 g = i.grid;
                float2 c = floor(g);
                float2 f = g - c;

                // Mặt đường: uv = (b, -a) khớp hướng ô gốc (u: đỉnh trên -> phải, v: đỉnh trên -> trái)
                float2 uv = float2(g.y, -g.x);
                float2 dx = ddx(uv), dy = ddy(uv);
                // Gạch: mỗi cột gạch trên map lệch dọc 1 đoạn ngẫu nhiên -> cột vẫn liền, nhưng không lặp theo ô
                float2 suv = uv;
                if (_ColumnCount > 0.5) suv.y += Hash(float2(floor(uv.x * _ColumnCount), 19.7));
                half3 col = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, suv, dx, dy).rgb;
                if (_Variation > 0.0)
                {
                    half3 t2 = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, suv + float2(0.5, 0.5), dx, dy).rgb;
                    col = lerp(col, t2, smoothstep(0.3, 0.7, Noise(g * 0.45 + 3.1)) * _Variation);
                }
                // Chống lặp mạnh (vân tự nhiên như đất): trộn mềm 2 lớp cùng ảnh nhưng xoay lệch + đổi tỉ lệ,
                // trọng số theo nhiễu vùng -> mảng lớn không còn chu kỳ lặp từng ô. Ảnh lặp liền nên xoay vẫn không có mối nối.
                if (_Scramble > 0.0)
                {
                    float2 r1 = float2(0.8192 * uv.x - 0.5735 * uv.y, 0.5735 * uv.x + 0.8192 * uv.y) * 1.13 + float2(0.37, 0.11);
                    float2 r2 = float2(0.4226 * uv.x + 0.9063 * uv.y, -0.9063 * uv.x + 0.4226 * uv.y) * 0.87 + float2(0.71, 0.53);
                    half3 t1 = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, r1, ddx(r1), ddy(r1)).rgb;
                    half3 t3 = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, r2, ddx(r2), ddy(r2)).rgb;
                    float n1 = smoothstep(0.3, 0.7, Noise(g * 0.37 + 5.3));
                    float n2 = smoothstep(0.3, 0.7, Noise(g * 0.29 + 11.7));
                    col = lerp(col, t1, n1 * _Scramble);
                    col = lerp(col, t3, n2 * _Scramble * 0.8);
                }
                if (_Flow > 0.0) col = FlowColor(g, dx, dy); // suối: mặt nước trôi theo dòng (bờ cát bên dưới vẫn đứng yên)
                col *= 1.0 + (Noise(g * 0.8 + 17.0) - 0.5) * 2.0 * _Tint;

                if (_Round > 0.001)
                {
                    float d = RoundDist(c, f, _Round);
                    // bờ: tra mask + ô có viền của cạnh 0 theo khoảng cách d (luôn lấy mẫu, không nằm trong if)
                    float2 euv = float2(saturate(d), 0.5);
                    float wm = SAMPLE_TEXTURE2D_LOD(_EdgeMask, sampler_EdgeMask, euv, 0).r * _HasEdge;
                    half3 ecol = SAMPLE_TEXTURE2D_LOD(_EdgeTex, sampler_EdgeTex, euv, 0).rgb;
                    col = lerp(col, ecol, wm);
                    // khử răng cưa theo khoảng cách tới bờ cong (~1 pixel màn hình)
                    float pxr = max(fwidth(g.x), fwidth(g.y)) * 1.25;
                    return half4(col, saturate(d / pxr));
                }

                if (_HasEdge > 0.5)
                {
                    bool a0 = Same(c, float2(-1, 0)), a1 = Same(c, float2(1, 0));
                    bool b0 = Same(c, float2(0, -1)), b1 = Same(c, float2(0, 1));
                    // Toạ độ trong 1 ô: x = b, y = 1 - a (mask/ô viền không lặp, kẹp mép).
                    // Ở đầu cạnh mà cạnh vuông góc KHÔNG lộ (đường chạy tiếp sang ô bên), phần góc của
                    // ô viền không được dùng: lấy đối xứng đoạn viền thẳng ngay cạnh -> bờ nối liền, không thò góc.
                    float tA = RemapAlong(f.x, !a0, !a1); // dọc cạnh b=0 / b=1
                    float tB = RemapAlong(f.y, !b0, !b1); // dọc cạnh a=0 / a=1
                    float w = 0.0;
                    half3 ec = col;
                    TakeEdge(float2(f.y, 1.0 - tA), 0, !b0, w, ec); // cạnh trên-trái
                    TakeEdge(float2(tB, 1.0 - f.x), 1, !a0, w, ec); // cạnh trên-phải
                    TakeEdge(float2(tB, 1.0 - f.x), 2, !a1, w, ec); // cạnh dưới-trái
                    TakeEdge(float2(f.y, 1.0 - tA), 3, !b1, w, ec); // cạnh dưới-phải

                    // góc lõm: 2 cạnh kề đều có đường nhưng ô chéo thì không
                    if (a0 && b0 && !Same(c, float2(-1, -1))) CornerEdge(length(f), true, w, ec);
                    if (a1 && b0 && !Same(c, float2(1, -1))) CornerEdge(length(float2(1.0 - f.x, f.y)), true, w, ec);
                    if (a0 && b1 && !Same(c, float2(-1, 1))) CornerEdge(length(float2(f.x, 1.0 - f.y)), false, w, ec);
                    if (a1 && b1 && !Same(c, float2(1, 1))) CornerEdge(length(1.0 - f), false, w, ec);

                    col = lerp(col, ec, w);
                }

                // Khử răng cưa mép ngoài: mép chéo isometric vẽ cứng sẽ vỡ thành bậc 2 pixel -> nhìn như hàng chấm.
                // Ở cạnh lộ ra (ô bên cạnh không cùng loại), mờ dần alpha trong đúng ~1 pixel màn hình.
                float alpha = 1.0;
                {
                    bool ea0 = !Same(c, float2(-1, 0)), ea1 = !Same(c, float2(1, 0));
                    bool eb0 = !Same(c, float2(0, -1)), eb1 = !Same(c, float2(0, 1));
                    // dùng toạ độ lưới g (liên tục) — f nhảy 1->0 ở mép ô làm fwidth sai
                    float px = max(fwidth(g.x), fwidth(g.y)) * 1.25;
                    if (ea0) alpha = min(alpha, saturate(f.x / px));
                    if (ea1) alpha = min(alpha, saturate((1.0 - f.x) / px));
                    if (eb0) alpha = min(alpha, saturate(f.y / px));
                    if (eb1) alpha = min(alpha, saturate((1.0 - f.y) / px));
                }
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
