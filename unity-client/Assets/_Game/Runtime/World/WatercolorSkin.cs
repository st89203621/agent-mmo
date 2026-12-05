using System.Collections.Generic;
using UnityEngine;

namespace Lunhui
{
    /// <summary>
    /// 把下载来的 CC0 模型（Quaternius / Kenney）自带的 Standard 材质统一换成水彩
    /// 着色器，保留各自的贴图与底色，让怪物、Boss、宠物与场景落在同一套渲染语言上。
    /// 主角与古风仙子已有专用着色器，名字以 Lunhui/ 开头，这里不碰。
    /// </summary>
    public static class WatercolorSkin
    {
        private static Shader watercolor;
        private static readonly Dictionary<int, Material> converted = new Dictionary<int, Material>();

        public static void Apply(GameObject root)
        {
            if (root == null) return;
            if (watercolor == null) watercolor = Shader.Find("Lunhui/Watercolor");
            if (watercolor == null) return;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i];
                if (renderer is ParticleSystemRenderer || renderer is LineRenderer || renderer is TrailRenderer) continue;
                var source = renderer.sharedMaterials;
                var result = new Material[source.Length];
                bool changed = false;
                for (int m = 0; m < source.Length; m++)
                {
                    result[m] = Convert(source[m]);
                    if (result[m] != source[m]) changed = true;
                }
                if (changed) renderer.sharedMaterials = result;
            }
        }

        private static Material Convert(Material source)
        {
            if (source == null || source.shader == watercolor) return source;
            if (source.shader != null && source.shader.name.StartsWith("Lunhui/")) return source;
            // 半透明材质（Standard _Mode 2 淡入淡出 / 3 透明）换成不透明水彩会糊成一块，保留原样。
            if (source.HasProperty("_Mode"))
            {
                int mode = source.GetInt("_Mode");
                if (mode == 2 || mode == 3) return source;
            }

            int key = source.GetInstanceID();
            if (converted.TryGetValue(key, out var cached) && cached != null) return cached;

            var material = new Material(watercolor)
            {
                name = source.name + " (watercolor)",
                mainTexture = source.mainTexture,
                color = source.color
            };
            if (source.HasProperty("_Mode") && source.GetInt("_Mode") == 1 && source.HasProperty("_Cutoff"))
                material.SetFloat("_Cutoff", source.GetFloat("_Cutoff"));
            // Standard 的自发光是「颜色 × 发光贴图」，水彩 shader 只加一个常数。
            // 有发光贴图的模型（焰角小鬼）整只会被冲成纯白，所以只在没有发光贴图时搬运。
            bool hasEmissionMap = source.HasProperty("_EmissionMap") && source.GetTexture("_EmissionMap") != null;
            if (!hasEmissionMap && source.HasProperty("_EmissionColor"))
            {
                Color emission = source.GetColor("_EmissionColor");
                if (emission.maxColorComponent > 0) material.SetColor("_EmissionColor", emission);
            }
            converted[key] = material;
            return material;
        }
    }
}
