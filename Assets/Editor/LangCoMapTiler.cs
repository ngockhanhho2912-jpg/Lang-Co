using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LangCo.EditorTools
{
    /// <summary>
    /// Cắt ảnh map lớn (ArtSource/map_bg.png, ngoài thư mục Assets) thành các mảnh 2048px
    /// để điện thoại hiển thị đúng độ nét (điện thoại không nhận texture quá lớn).
    /// Mỗi mảnh có viền 8px chép từ mảnh bên cạnh nên chỗ ghép không lộ đường nối.
    /// </summary>
    public static class LangCoMapTiler
    {
        public const string SourcePath = "ArtSource/map_bg.png"; // tính từ thư mục project
        const string TileDir = "Assets/UI/HUD/MapTiles";
        const string StampPath = TileDir + "/_source.txt";
        const string MeshAssetPath = TileDir + "/map_tiles_mesh.asset";
        const string SpriteUnlitShader = "Universal Render Pipeline/2D/Sprite-Unlit-Default";

        const int Pad = 8;
        const int TileSize = 2048;
        const int Stride = TileSize - 2 * Pad; // phần hiển thị của mỗi mảnh

        /// <summary>Số pixel ảnh nguồn cho 1 đơn vị world. 300 => map rộng ~38 đơn vị.</summary>
        public const float PixelsPerUnit = 300f;

        public struct Tile
        {
            public string name;
            public Mesh mesh;
            public Material material;
        }

        public static bool HasSource => File.Exists(SourcePath);

        /// <summary>Cắt (nếu ảnh nguồn đổi) và trả về các mảnh map. Kích thước map (pixel) trả qua out.</summary>
        public static List<Tile> Build(out int width, out int height)
        {
            EnsureFolder(TileDir);

            var info = new FileInfo(SourcePath);
            string stamp = $"{info.Length}|{info.LastWriteTimeUtc.Ticks}|{TileSize}|{Pad}";
            bool upToDate = File.Exists(StampPath) && File.ReadAllText(StampPath).Split('\n')[0] == stamp;

            int cols, rows;
            if (upToDate)
            {
                var parts = File.ReadAllText(StampPath).Split('\n')[1].Split('x');
                width = int.Parse(parts[0]);
                height = int.Parse(parts[1]);
                cols = CeilDiv(width, Stride);
                rows = CeilDiv(height, Stride);
            }
            else
            {
                Slice(out width, out height, out cols, out rows);
                File.WriteAllText(StampPath, stamp + "\n" + width + "x" + height);
                AssetDatabase.Refresh();
            }

            return CreateAssets(width, height, cols, rows);
        }

        static void Slice(out int width, out int height, out int cols, out int rows)
        {
            EditorUtility.DisplayProgressBar("Làng Cổ", "Đang đọc ảnh map...", 0f);
            try
            {
                var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!src.LoadImage(File.ReadAllBytes(SourcePath)))
                    throw new IOException("Không đọc được " + SourcePath);
                width = src.width;
                height = src.height;
                var px = src.GetPixels32(); // gốc ở góc dưới trái
                Object.DestroyImmediate(src);

                cols = CeilDiv(width, Stride);
                rows = CeilDiv(height, Stride);

                foreach (var old in Directory.GetFiles(TileDir, "map_tile_*.png"))
                    AssetDatabase.DeleteAsset(old.Replace('\\', '/'));

                int done = 0, total = cols * rows;
                for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    EditorUtility.DisplayProgressBar("Làng Cổ", $"Đang cắt map ({done + 1}/{total})...", (float)done / total);
                    VisibleRect(c, r, width, height, out int x0, out int y0, out int w, out int h);
                    int tw = w + 2 * Pad, th = h + 2 * Pad;
                    var tile = new Color32[tw * th];
                    for (int ty = 0; ty < th; ty++)
                    {
                        int sy = Mathf.Clamp(y0 - Pad + ty, 0, height - 1) * width;
                        int row = ty * tw;
                        for (int tx = 0; tx < tw; tx++)
                            tile[row + tx] = px[sy + Mathf.Clamp(x0 - Pad + tx, 0, width - 1)];
                    }
                    var tex = new Texture2D(tw, th, TextureFormat.RGBA32, false);
                    tex.SetPixels32(tile);
                    File.WriteAllBytes($"{TileDir}/{TileName(r, c)}.png", tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                    done++;
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        static List<Tile> CreateAssets(int width, int height, int cols, int rows)
        {
            var shader = Shader.Find(SpriteUnlitShader);

            // Dùng lại mesh cũ (cập nhật tại chỗ) thay vì xoá file rồi tạo lại: nếu lần dựng scene
            // bị lỗi giữa chừng thì scene Game cũ vẫn trỏ đúng mesh, map không bị mất mảnh.
            var oldMeshes = new Dictionary<string, Mesh>();
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(MeshAssetPath))
                if (o is Mesh m && !oldMeshes.ContainsKey(m.name)) oldMeshes[m.name] = m;

            var tiles = new List<Tile>();
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                string name = TileName(r, c);
                string texPath = $"{TileDir}/{name}.png";
                ConfigureTexture(texPath);
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

                VisibleRect(c, r, width, height, out int x0, out int y0, out int w, out int h);
                int tw = w + 2 * Pad, th = h + 2 * Pad;

                // Lưới 4 đỉnh, toạ độ world (tâm map ở gốc). UV bỏ phần viền đệm.
                float left = (x0 - width * 0.5f) / PixelsPerUnit, right = (x0 + w - width * 0.5f) / PixelsPerUnit;
                float bottom = (y0 - height * 0.5f) / PixelsPerUnit, top = (y0 + h - height * 0.5f) / PixelsPerUnit;
                float u0 = (float)Pad / tw, u1 = (float)(Pad + w) / tw;
                float v0 = (float)Pad / th, v1 = (float)(Pad + h) / th;
                bool isNew = !oldMeshes.TryGetValue(name, out var mesh);
                if (isNew) mesh = new Mesh { name = name };
                mesh.Clear();
                mesh.vertices = new[] { new Vector3(left, bottom), new Vector3(left, top), new Vector3(right, top), new Vector3(right, bottom) };
                mesh.uv = new[] { new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0) };
                mesh.colors32 = new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) };
                mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                mesh.RecalculateBounds();
                if (isNew)
                {
                    if (AssetDatabase.LoadAssetAtPath<Object>(MeshAssetPath) == null) AssetDatabase.CreateAsset(mesh, MeshAssetPath);
                    else AssetDatabase.AddObjectToAsset(mesh, MeshAssetPath);
                }
                else EditorUtility.SetDirty(mesh);

                string matPath = $"{TileDir}/{name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(shader);
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                mat.shader = shader;
                mat.mainTexture = tex;
                EditorUtility.SetDirty(mat);

                tiles.Add(new Tile { name = name, mesh = mesh, material = mat });
            }
            AssetDatabase.SaveAssets();
            return tiles;
        }

        static void ConfigureTexture(string path)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti == null) return;
            ti.textureType = TextureImporterType.Default;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.mipmapEnabled = true;               // zoom xa không bị nhiễu
            ti.filterMode = FilterMode.Trilinear;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.alphaSource = TextureImporterAlphaSource.None; // ảnh nền đục -> nén nhẹ hơn
            ti.maxTextureSize = TileSize;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
        }

        static void VisibleRect(int c, int r, int width, int height, out int x0, out int y0, out int w, out int h)
        {
            x0 = c * Stride;
            y0 = r * Stride;
            w = Mathf.Min(Stride, width - x0);
            h = Mathf.Min(Stride, height - y0);
        }

        static string TileName(int r, int c) => $"map_tile_{r}_{c}";
        static int CeilDiv(int a, int b) => (a + b - 1) / b;

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
