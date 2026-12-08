using UnityEngine;
using UnityEngine.UI;

namespace LangCo.UI
{
    /// <summary>
    /// Nền màn Menu: cây trong ảnh bg_village đung đưa theo NHỊP bài nhạc nền (100 BPM) + bóng mây mờ trôi qua.
    /// Không thêm art mới: shader LangCo/UI/MenuBackground chỉ uốn nhẹ đúng vùng tán lá của ảnh gốc.
    /// Vị trí cây đo trên ảnh thu nhỏ rộng 1600 px (cao 743,6); chỉnh trực tiếp trong Inspector lúc Play nếu cần.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class MenuBackgroundFx : MonoBehaviour
    {
        [System.Serializable]
        public struct Tree
        {
            public string name;
            [Tooltip("Tâm tán lá (px trên ảnh rộng 1600)")] public Vector2 center;
            [Tooltip("Bán kính vùng lắc (px)")] public Vector2 radius;
            [Tooltip("Gốc thân (y px): dưới điểm này đứng yên")] public float baseY;
            [Tooltip("Biên độ lắc ở ngọn (px trên ảnh 1600)")] public float amplitude;
            [Tooltip("Lệch pha nhỏ (radian) để các cây không lắc y hệt nhau")] public float phase;
            public Tree(string n, float cx, float cy, float rx, float ry, float by, float amp, float ph)
            { name = n; center = new Vector2(cx, cy); radius = new Vector2(rx, ry); baseY = by; amplitude = amp; phase = ph; }
        }

        const float RefW = 1600f, RefH = 743.6f;

        [Header("Đung đưa theo nhạc")]
        [Tooltip("Nhịp bài \"Nhạc nền game chuẩn\" (đo được 100 BPM, nhịp đầu ở giây 0)")]
        public float bpm = 100f;
        [Tooltip("Số nhịp cho 1 lần lắc qua rồi lại (4 = sang trái 2 nhịp, sang phải 2 nhịp)")]
        public float beatsPerSway = 4f;
        [Tooltip("Nhân chung biên độ lắc của mọi cây")]
        public float swayScale = 2.5f;

        public Tree[] trees =
        {
            new Tree("Khế trái",       52, 318,  56, 64, 405, 2.2f, 0.00f),
            new Tree("Khế sau đình",  510,  32,  60, 45, 100, 1.8f, 0.30f),
            new Tree("Cây đa",        655,  25, 105, 40,  70, 1.5f, 0.45f),
            new Tree("Tre",           795,  45,  25, 72, 115, 3.0f, 0.15f),
            new Tree("Cau cảnh",     1112, 122,  40, 38, 160, 2.4f, 0.35f),
            new Tree("Chuối",        1490, 205,  80, 78, 300, 3.0f, 0.20f),
            new Tree("Chuối non",    1578, 225,  20, 30, 262, 2.6f, 0.40f),
            new Tree("Khế phải",     1320, 440,  60, 52, 530, 2.0f, 0.50f),
            new Tree("Bưởi",         1548, 530,  58, 55, 630, 2.0f, 0.25f),
        };

        [Header("Bóng mây")]
        [Tooltip("Cỡ đám mây: càng lớn mây càng nhỏ")] public float cloudScale = 1.6f;
        [Tooltip("Tốc độ trôi (theo bề ngang ảnh / giây)")] public Vector2 cloudSpeed = new Vector2(0.018f, 0.004f);
        [Range(0f, 1f)] public float cloudStrength = 0.5f;
        public Color cloudColor = new Color(0.58f, 0.5f, 0.52f, 1f);

        Image image;
        Material mat;
        readonly Vector4[] treeData = new Vector4[12];
        readonly Vector4[] treeInfo = new Vector4[12];
        static readonly int TreesId = Shader.PropertyToID("_Trees"), TreeInfoId = Shader.PropertyToID("_TreeInfo"),
                            TreeCountId = Shader.PropertyToID("_TreeCount"), SwayId = Shader.PropertyToID("_SwayPhase"),
                            CloudParamsId = Shader.PropertyToID("_CloudParams"), CloudColorId = Shader.PropertyToID("_CloudColor"),
                            CloudTimeId = Shader.PropertyToID("_CloudTime"), AspectId = Shader.PropertyToID("_Aspect");

        void Awake()
        {
            image = GetComponent<Image>();
            var shader = Resources.Load<Shader>("Shaders/LangCoMenuBackground");
            if (shader == null || image.sprite == null) { enabled = false; return; }
            mat = new Material(shader) { name = "MenuBackground (runtime)" };
            image.material = mat;
        }

        void OnDestroy() { if (mat != null) Destroy(mat); }

        void Update()
        {
            if (mat == null) return;
            int n = Mathf.Min(trees.Length, treeData.Length);
            for (int i = 0; i < n; i++)
            {
                var t = trees[i];
                treeData[i] = new Vector4(t.center.x / RefW, 1f - t.center.y / RefH, t.radius.x / RefW, t.radius.y / RefH);
                treeInfo[i] = new Vector4(1f - t.baseY / RefH, t.phase, t.amplitude * swayScale / RefW, 0f);
            }
            mat.SetVectorArray(TreesId, treeData);
            mat.SetVectorArray(TreeInfoId, treeInfo);
            mat.SetInt(TreeCountId, n);

            // Pha lắc theo thời gian trong bài nhạc (khớp nhịp, kể cả khi nhạc lặp lại); không có nhạc thì theo đồng hồ
            float t0 = AudioManager.MusicTime;
            float time = t0 >= 0f ? t0 : Time.unscaledTime;
            float beats = time * bpm / 60f;
            mat.SetFloat(SwayId, beats / Mathf.Max(0.5f, beatsPerSway) * Mathf.PI * 2f);

            var tex = image.sprite.texture;
            mat.SetFloat(AspectId, tex != null ? (float)tex.width / tex.height : 2f);
            mat.SetVector(CloudParamsId, new Vector4(cloudScale, cloudSpeed.x * cloudScale, cloudSpeed.y * cloudScale, cloudStrength));
            mat.SetColor(CloudColorId, cloudColor);
            mat.SetFloat(CloudTimeId, Time.unscaledTime);
        }
    }
}
