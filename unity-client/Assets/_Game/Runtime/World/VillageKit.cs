using System.Collections.Generic;
using UnityEngine;

namespace Lunhui
{
    /// <summary>
    /// Quaternius CC0 套件（Medieval Village / Stylized Nature）的运行时装载。
    /// 导入材质一律换成项目统一的水彩着色器，保留原贴图；房屋按 2 单位网格拼装，
    /// 墙体外表面落在网格线上，屋顶原点对齐墙顶。
    /// </summary>
    public static class VillageKit
    {
        private const string Root = "Art/MapExpansion/";
        private const string Village = "QuaterniusVillage";
        private const string Nature = "QuaterniusNature";
        private const float Module = 2f;
        private const float WallHeight = 3.12f;
        private const float WallOuter = .31f;

        private static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
        // 套件自带的植被贴图偏深绿，与奶油色调的主城不搭；默认整体提亮到水彩亮色。
        private static readonly Dictionary<string, Color> tints = new Dictionary<string, Color>
        {
            { "Leaves", new Color(1.35f, 1.6f, 1.05f) },
            { "Leaves_NormalTree", new Color(1.35f, 1.6f, 1.05f) },
            { "Leaves_TwistedTree", new Color(1.4f, 1.6f, 1.1f) },
            { "Leaves_Pine", new Color(1.15f, 1.4f, 1.05f) },
            { "Grass", new Color(1.4f, 1.65f, 1.05f) },
            { "Flowers", new Color(1.3f, 1.3f, 1.3f) }
        };
        private static Shader watercolor;

        private static readonly Dictionary<char, string> Walls = new Dictionary<char, string>
        {
            { 'W', "Wall_Plaster_Straight" },
            { 'B', "Wall_Plaster_Straight_Base" },
            { 'G', "Wall_Plaster_WoodGrid" },
            { 'D', "Wall_Plaster_Door_Round" },
            { 'N', "Wall_Plaster_Window_Wide_Round" },
            { 'M', "Wall_Plaster_Window_Thin_Round" },
            { 'S', "Wall_UnevenBrick_Straight" },
            { 'K', "Wall_UnevenBrick_Window_Wide_Round" },
            { 'O', "Wall_UnevenBrick_Door_Round" }
        };

        private static readonly Dictionary<string, string> FallbackTextures = new Dictionary<string, string>
        {
            { "MI_Vine", "T_VineLeaf" },
            { "MI_WindowGlass", "T_WindowGradient" }
        };

        /// <summary>按导入材质名整体改色（屋顶、灰泥等），需在搭建前调用。</summary>
        public static void Tint(string materialName, Color color) => tints[materialName] = color;

        public static Transform Prop(Transform parent, string folder, string asset, Vector3 position, float yaw, float scale)
        {
            GameObject prefab = Resources.Load<GameObject>(Root + folder + "/" + asset);
            if (prefab == null)
            {
                Debug.LogWarning("KIT missing " + folder + "/" + asset);
                return null;
            }
            Transform prop = Object.Instantiate(prefab, parent, false).transform;
            prop.name = asset;
            prop.localPosition = position;
            prop.localRotation = Quaternion.Euler(0f, yaw, 0f) * prop.localRotation;
            // 村庄套件 FBX 的根节点带 100 倍缩放（网格数据是厘米），覆盖成 1 会把模型压到 1/100。
            prop.localScale = prop.localScale * scale;
            foreach (Renderer renderer in prop.GetComponentsInChildren<Renderer>(true))
            {
                Material[] source = renderer.sharedMaterials;
                for (int i = 0; i < source.Length; i++) source[i] = Material(source[i]);
                renderer.sharedMaterials = source;
            }
            return prop;
        }

        public static Transform NatureProp(Transform parent, string asset, Vector3 position, float yaw, float scale)
            => Prop(parent, Nature, asset, position, yaw, scale);

        /// <summary>
        /// 拼一栋房：cellsX/cellsZ 是每边的墙模块数（每块 2 单位宽），
        /// front/back/left/right 用 Walls 里的字母描述每块墙的类型。
        /// </summary>
        public static Transform House(Transform parent, Vector3 origin, float yaw, int cellsX, int cellsZ,
            string roof, string front, string back, string left, string right)
        {
            var host = new GameObject("Village house").transform;
            host.SetParent(parent, false);
            host.localPosition = origin;
            host.localRotation = Quaternion.Euler(0f, yaw, 0f);
            for (int i = 0; i < cellsX; i++)
            {
                float x = -cellsX * Module * .5f + Module * .5f + i * Module;
                Wall(host, front, i, new Vector3(x, 0f, -cellsZ * Module * .5f + WallOuter), 0f);
                Wall(host, back, i, new Vector3(x, 0f, cellsZ * Module * .5f - WallOuter), 180f);
            }
            for (int j = 0; j < cellsZ; j++)
            {
                float z = -cellsZ * Module * .5f + Module * .5f + j * Module;
                Wall(host, left, j, new Vector3(-cellsX * Module * .5f + WallOuter, 0f, z), 90f);
                Wall(host, right, j, new Vector3(cellsX * Module * .5f - WallOuter, 0f, z), -90f);
            }
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Prop(host, Village, "Corner_Exterior_Wood",
                        new Vector3(sx * cellsX * Module * .5f, 0f, sz * cellsZ * Module * .5f), 0f, 1f);
            Prop(host, Village, roof, new Vector3(0f, WallHeight, 0f), 0f, 1f);
            // 山墙：屋顶只有瓦面，两端必须用 Roof_Front 封住，否则能直接看进阁楼。
            string gable = "Roof_Front_Brick" + cellsX * 2;
            float gableInset = .33f;
            Prop(host, Village, gable, new Vector3(0f, WallHeight, -cellsZ * Module * .5f + gableInset), 0f, 1f);
            Prop(host, Village, gable, new Vector3(0f, WallHeight, cellsZ * Module * .5f - gableInset), 180f, 1f);
            for (int i = 0; i < cellsX; i++)
                for (int j = 0; j < cellsZ; j++)
                    Prop(host, Village, "Floor_Brick",
                        new Vector3(-cellsX * Module * .5f + Module * .5f + i * Module, .02f, -cellsZ * Module * .5f + Module * .5f + j * Module), 0f, 1f);
            return host;
        }

        private static void Wall(Transform house, string pattern, int index, Vector3 position, float yaw)
        {
            if (string.IsNullOrEmpty(pattern) || index >= pattern.Length) return;
            if (!Walls.TryGetValue(pattern[index], out string asset)) return;
            Prop(house, Village, asset, position, yaw, 1f);
        }

        private static Material Material(Material source)
        {
            if (source == null) return null;
            if (cache.TryGetValue(source.name, out Material cached) && cached != null) return cached;
            if (watercolor == null) watercolor = Shader.Find("Lunhui/Watercolor");
            var material = new Material(watercolor) { name = "kit-" + source.name, enableInstancing = true };
            Texture texture = source.mainTexture;
            // 玻璃/藤蔓的材质在 FBX 里没绑贴图，贴图是套件里单独的文件。
            if (texture == null && FallbackTextures.TryGetValue(source.name, out string fallback))
                texture = Resources.Load<Texture2D>(Root + Village + "/" + fallback);
            material.mainTexture = texture;
            material.color = texture != null ? source.color : Flat(source.name);
            if (tints.TryGetValue(source.name, out Color tint)) material.color = tint;
            if (Foliage(source.name))
            {
                material.SetFloat("_Cutoff", .5f);
                material.SetFloat("_CullMode", 0f);
            }
            cache[source.name] = material;
            return material;
        }

        private static bool Foliage(string name)
            => name.Contains("Leaf") || name.Contains("Leaves") || name == "Flowers" || name == "Grass" || name.Contains("Vine");

        private static Color Flat(string name)
        {
            if (name.Contains("Glass")) return new Color(.62f, .74f, .8f);
            if (name.Contains("Metal")) return new Color(.24f, .22f, .22f);
            return Color.white;
        }
    }
}
