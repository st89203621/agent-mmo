using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Lunhui.Prototype
{
    /// <summary>
    /// Quaternius CC0 素材（Medieval Village / Stylized Nature）导入诊断与预览。
    /// 运行时由 RealmEnvironment 直接按材质名回查贴图，因此这里只需要确认
    /// 材质名与贴图文件名对得上，以及各模块的真实尺寸。
    /// </summary>
    public static class QuaterniusArtSetup
    {
        private const string Root = "Assets/_Game/Resources/Art/MapExpansion/";
        private static readonly string[] Folders = { "QuaterniusNature", "QuaterniusVillage" };

        [MenuItem("Lunhui/Diagnose Quaternius Art")]
        public static void Diagnose()
        {
            var report = new StringBuilder();
            foreach (string folder in Folders)
            {
                report.AppendLine("== " + folder);
                string dir = Root + folder;
                string[] textures = Directory.GetFiles(dir, "*.png").Select(Path.GetFileNameWithoutExtension).ToArray();
                report.AppendLine("textures: " + string.Join(",", textures));
                foreach (string path in Directory.GetFiles(dir, "*.fbx").OrderBy(p => p, System.StringComparer.Ordinal))
                {
                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (asset == null) { report.AppendLine("MISSING " + path); continue; }
                    var instance = Object.Instantiate(asset);
                    Bounds bounds = default;
                    bool first = true;
                    var names = new List<string>();
                    foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
                    {
                        if (first) { bounds = renderer.bounds; first = false; }
                        else bounds.Encapsulate(renderer.bounds);
                        foreach (var material in renderer.sharedMaterials)
                            if (material != null && !names.Contains(material.name))
                                names.Add(material.name + (material.mainTexture ? "=" + material.mainTexture.name : "=<no tex>"));
                    }
                    Object.DestroyImmediate(instance);
                    report.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "{0,-38} min({1:0.00},{2:0.00},{3:0.00}) size({4:0.00},{5:0.00},{6:0.00}) mats[{7}]",
                        Path.GetFileNameWithoutExtension(path), bounds.min.x, bounds.min.y, bounds.min.z,
                        bounds.size.x, bounds.size.y, bounds.size.z, string.Join(" | ", names)));
                }
            }
            string outPath = "C:/Users/Administrator/AppData/Local/Temp/quaternius_diag.txt";
            File.WriteAllText(outPath, report.ToString());
            Debug.Log("QDIAG written " + outPath);
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        [MenuItem("Lunhui/Preview Quaternius Kit")]
        public static void Preview()
        {
            string outDir = "C:/Users/Administrator/AppData/Local/Temp/quaternius_preview";
            Directory.CreateDirectory(outDir);
            Probe();
            var root = new GameObject("PreviewRoot").transform;

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.SetParent(root, false);
            ground.transform.localScale = new Vector3(8f, 1f, 8f);
            var groundMaterial = new Material(Shader.Find("Lunhui/Watercolor"));
            groundMaterial.color = new Color(.58f, .7f, .45f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = groundMaterial;

            VillageKit.House(root, new Vector3(-7f, 0f, 0f), 0f, 2, 2, "Roof_RoundTiles_4x4", "DN", "WN", "NN", "WN");
            VillageKit.House(root, new Vector3(6f, 0f, 0f), 0f, 3, 4, "Roof_RoundTiles_6x8", "WDW", "WNW", "NNNN", "WNWN");
            VillageKit.NatureProp(root, "CommonTree_1", new Vector3(-16f, 0f, 4f), 0f, .6f);
            VillageKit.NatureProp(root, "Bush_Common_Flowers", new Vector3(-2f, 0f, 6f), 40f, 1f);
            VillageKit.NatureProp(root, "Rock_Medium_1", new Vector3(0f, 0f, 7f), 20f, .7f);
            VillageKit.NatureProp(root, "Grass_Common_Tall", new Vector3(-3f, 0f, 4f), 0f, 1f);
            VillageKit.NatureProp(root, "Flower_3_Group", new Vector3(2f, 0f, 5f), 0f, 1f);
            VillageKit.Prop(root, "QuaterniusVillage", "Prop_Crate", new Vector3(-3f, 0f, -3f), 20f, 1f);
            VillageKit.Prop(root, "QuaterniusVillage", "Prop_Wagon", new Vector3(12f, 0f, -4f), 30f, 1f);

            var camGo = new GameObject("PreviewCam");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 46f;
            cam.nearClipPlane = .1f;
            cam.farClipPlane = 300f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.62f, .78f, .9f);
            var lightGo = new GameObject("PreviewLight");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.color = new Color(1f, .97f, .9f);
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(43f, -33f, 0f);

            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            rt.Create();
            cam.targetTexture = rt;
            Dump(root);
            try
            {
                Shoot(cam, rt, new Vector3(-1f, 7f, -19f), new Vector3(0f, 2.5f, 0f), outDir + "/house_front.png");
                Shoot(cam, rt, new Vector3(18f, 6f, -14f), new Vector3(4f, 2.5f, 0f), outDir + "/house_side.png");
                Shoot(cam, rt, new Vector3(-14f, 4f, -10f), new Vector3(-7f, 2.2f, 0f), outDir + "/house_close.png");
                Shoot(cam, rt, new Vector3(0f, 3f, -9f), new Vector3(0f, 1.2f, 3f), outDir + "/nature.png");
                Debug.Log("QPREVIEW done -> " + outDir);
            }
            finally
            {
                cam.targetTexture = null;
                rt.Release();
                Object.DestroyImmediate(root.gameObject);
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(lightGo);
            }
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        [MenuItem("Lunhui/Render Town")]
        public static void RenderTown()
        {
            string outDir = "C:/Users/Administrator/AppData/Local/Temp/town_render";
            Directory.CreateDirectory(outDir);
            var host = new GameObject("Realm");
            var environment = host.AddComponent<Lunhui.RealmEnvironment>();
            environment.SetRealm(0);

            var camGo = new GameObject("TownCam");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 60f;
            cam.nearClipPlane = .1f;
            cam.farClipPlane = 400f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.62f, .78f, .9f);
            var lightGo = new GameObject("TownLight");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.color = new Color(1f, .97f, .9f);
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(43f, -33f, 0f);

            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            rt.Create();
            cam.targetTexture = rt;
            try
            {
                Shoot(cam, rt, new Vector3(0f, 1.7f, -3f), new Vector3(0f, 2.2f, 20f), outDir + "/street.png");
                Shoot(cam, rt, new Vector3(-6f, 2.2f, 2f), new Vector3(-18f, 2.4f, 8f), outDir + "/house_a.png");
                Shoot(cam, rt, new Vector3(6f, 2.2f, 4f), new Vector3(18f, 2.4f, 12f), outDir + "/house_b.png");
                Shoot(cam, rt, new Vector3(0f, 2.4f, 100f), new Vector3(0f, 3f, 121f), outDir + "/hall.png");
                Shoot(cam, rt, new Vector3(0f, 34f, -26f), new Vector3(0f, 0f, 40f), outDir + "/overview.png");
                Debug.Log("QTOWN done -> " + outDir);
            }
            finally
            {
                cam.targetTexture = null;
                rt.Release();
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(lightGo);
            }
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        [MenuItem("Lunhui/Render Realms")]
        public static void RenderRealms()
        {
            string outDir = "C:/Users/Administrator/AppData/Local/Temp/realm_render";
            Directory.CreateDirectory(outDir);
            var host = new GameObject("Realm");
            var environment = host.AddComponent<Lunhui.RealmEnvironment>();

            var camGo = new GameObject("RealmCam");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 60f;
            cam.nearClipPlane = .1f;
            cam.farClipPlane = 400f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.62f, .78f, .9f);
            var lightGo = new GameObject("RealmLight");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.color = new Color(1f, .97f, .9f);
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(43f, -33f, 0f);

            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            rt.Create();
            cam.targetTexture = rt;
            try
            {
                for (int realm = 0; realm < 7; realm++)
                {
                    environment.SetRealm(realm);
                    Shoot(cam, rt, new Vector3(0f, 1.7f, -3f), new Vector3(0f, 2.2f, 20f), outDir + "/realm" + realm + "_street.png");
                    Shoot(cam, rt, new Vector3(0f, 34f, -26f), new Vector3(0f, 0f, 40f), outDir + "/realm" + realm + "_overview.png");
                }
                Debug.Log("QREALM done -> " + outDir);
            }
            finally
            {
                cam.targetTexture = null;
                rt.Release();
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(lightGo);
            }
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static void Probe()
        {
            string[] names = { "Art/MapExpansion/QuaterniusNature/Bush_Common", "Art/MapExpansion/QuaterniusVillage/Prop_Crate" };
            foreach (string name in names)
            {
                var res = Resources.Load<GameObject>(name);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Resources/" + name + ".fbx");
                Debug.Log("QPROBE " + name + " resources=" + (res != null ? res.name : "<null>") +
                          " assetdb=" + (asset != null ? asset.name : "<null>") +
                          " type=" + AssetDatabase.GetMainAssetTypeAtPath("Assets/_Game/Resources/" + name + ".fbx"));
            }
            int registered = 0;
            foreach (string path in AssetDatabase.GetAllAssetPaths())
                if (path.Contains("QuaterniusVillage") && path.EndsWith(".fbx")) registered++;
            Debug.Log("QPROBE village fbx registered=" + registered);
            string[] found = AssetDatabase.FindAssets("t:GameObject", new[] { Root + "QuaterniusVillage" });
            Debug.Log("QPROBE FindAssets village=" + found.Length);
        }

        private static void Dump(Transform root)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                var renderers = child.GetComponents<Renderer>();
                if (renderers.Length == 0) continue;
                var renderer = renderers[0];
                string material = renderer.sharedMaterial != null ? renderer.sharedMaterial.name : "<null>";
                Debug.Log("QDUMP " + child.name + " active=" + child.gameObject.activeInHierarchy +
                          " bounds=" + renderer.bounds + " mat=" + material);
            }
        }

        private static void Shoot(Camera cam, RenderTexture rt, Vector3 position, Vector3 lookAt, string path)
        {
            cam.transform.position = position;
            cam.transform.LookAt(lookAt);
            cam.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var texture = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            RenderTexture.active = previous;
            Object.DestroyImmediate(texture);
            Debug.Log("QPREVIEW shot " + path);
        }
    }
}
