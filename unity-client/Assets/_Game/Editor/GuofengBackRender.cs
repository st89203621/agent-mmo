using System.IO;
using UnityEditor;
using UnityEngine;

namespace Lunhui.Prototype
{
    public static class GuofengBackRender
    {
        [MenuItem("Lunhui/Back Render Guofeng")]
        public static void Run()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Resources/Art/GuofengModel/guofeng_model.prefab");
            if (prefab == null) { Debug.LogError("BRENDER prefab null"); EditorApplication.Exit(1); return; }
            string outDir = "C:/Users/Administrator/AppData/Local/Temp/guofeng_backrender";
            Directory.CreateDirectory(outDir);

            var go = Object.Instantiate(prefab);
            go.transform.position = Vector3.zero;
            // 真机进待机动画姿态后头发/骨骼会移动；编辑器若停在绑定姿态，
            // 细发丝可能不在胸前，导致"编辑器干净、真机有裂纹"的假象。
            var poseAnim = go.GetComponentInChildren<Animator>();
            if (poseAnim != null)
            {
                poseAnim.Rebind();
                poseAnim.Update(0f);
                poseAnim.Update(0.5f);
            }

            var camGo = new GameObject("DiagCam");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 34f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 100f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.36f, 0.55f, 0.72f);
            camGo.transform.position = new Vector3(0.15f, 1.75f, 3.6f);
            camGo.transform.LookAt(new Vector3(0.1f, 1.30f, 0f));

            var lightGo = new GameObject("DiagLight");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            light.color = new Color(1f, 0.97f, 0.9f);
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(38f, 150f, 0f);

            var rt = new RenderTexture(1152, 900, 24, RenderTextureFormat.ARGB32);
            rt.Create();
            cam.targetTexture = rt;

            var smr = go.GetComponentInChildren<SkinnedMeshRenderer>();
            var originalMat = smr.sharedMaterial;
            try
            {
                // 背面
                camGo.transform.position = new Vector3(0.15f, 1.75f, 3.6f);
                camGo.transform.LookAt(new Vector3(0.1f, 1.30f, 0f));
                Shoot(cam, rt, outDir + "/r_back.png");
                // 正面
                camGo.transform.position = new Vector3(-0.15f, 1.75f, -3.6f);
                camGo.transform.LookAt(new Vector3(0.1f, 1.30f, 0f));
                Shoot(cam, rt, outDir + "/r_front.png");
                // 右前 3/4（开衩侧）
                camGo.transform.position = new Vector3(2.4f, 1.75f, -2.6f);
                camGo.transform.LookAt(new Vector3(0.1f, 1.10f, 0f));
                Shoot(cam, rt, outDir + "/r_slit34.png");
                // 背面近景（裙）
                camGo.transform.position = new Vector3(0.12f, 1.15f, 2.6f);
                camGo.transform.LookAt(new Vector3(0.1f, 0.95f, 0f));
                Shoot(cam, rt, outDir + "/r_backclose.png");
                // Standard 对照（背面）
                var std = Shader.Find("Standard");
                if (std != null)
                {
                    var m = new Material(std);
                    m.mainTexture = originalMat != null ? originalMat.mainTexture : null;
                    m.SetFloat("_Glossiness", 0.1f);
                    smr.sharedMaterial = m;
                    camGo.transform.position = new Vector3(0.15f, 1.75f, 3.6f);
                    camGo.transform.LookAt(new Vector3(0.1f, 1.30f, 0f));
                    Shoot(cam, rt, outDir + "/r_back_std.png");
                    smr.sharedMaterial = originalMat;
                }
                // 隐藏新裙对照：判定塔状物归属
                SkinnedMeshRenderer skirtSmr = null;
                foreach (var s in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (s.gameObject.name == "guofeng_skirt") { skirtSmr = s; break; }
                if (skirtSmr != null)
                {
                    skirtSmr.enabled = false;
                    camGo.transform.position = new Vector3(-0.15f, 1.75f, -3.6f);
                    camGo.transform.LookAt(new Vector3(0.1f, 1.30f, 0f));
                    Shoot(cam, rt, outDir + "/r_front_noskirt.png");
                    skirtSmr.enabled = true;
                    Debug.Log("BRENDER noskirt shot done");
                }
                // 正面肩胸近景（判定资产状态是否有锯齿裂纹）
                camGo.transform.position = new Vector3(-0.05f, 1.62f, -1.35f);
                camGo.transform.LookAt(new Vector3(0.05f, 1.48f, 0f));
                Shoot(cam, rt, outDir + "/r_front_closeup.png");
                // 容貌页同角度近景（脸高俯视胸口 0.85m），与真机裂纹视角对齐
                camGo.transform.position = new Vector3(0.2f, 1.95f, -0.75f);
                camGo.transform.LookAt(new Vector3(0.05f, 1.50f, 0f));
                Shoot(cam, rt, outDir + "/r_faceview_closeup.png");
                // 走路姿态下肢近景（世界内"走动时脚部细碎"复现）：MoveSpeed=1 推进
                // 三个步态相位，背面/侧面各抓一帧，量级与真机世界镜头接近。
                if (poseAnim != null)
                {
                    // 同机位 idle 对照（分离"静态几何特征"与"行走撕裂"）
                    poseAnim.SetFloat("MoveSpeed", 0f);
                    poseAnim.Update(0.10f);
                    camGo.transform.position = new Vector3(0.25f, 0.55f, 1.9f);
                    camGo.transform.LookAt(new Vector3(0f, 0.42f, 0f));
                    Shoot(cam, rt, outDir + "/r_idle_feet_back.png");
                    camGo.transform.position = new Vector3(-0.25f, 0.55f, -1.9f);
                    camGo.transform.LookAt(new Vector3(0f, 0.42f, 0f));
                    Shoot(cam, rt, outDir + "/r_idle_feet_front.png");
                    poseAnim.SetFloat("MoveSpeed", 1f);
                    poseAnim.Update(0.20f);
                    camGo.transform.position = new Vector3(0.25f, 0.55f, 1.9f);
                    camGo.transform.LookAt(new Vector3(0f, 0.42f, 0f));
                    Shoot(cam, rt, outDir + "/r_walk_feet_back1.png");
                    poseAnim.Update(0.18f);
                    Shoot(cam, rt, outDir + "/r_walk_feet_back2.png");
                    poseAnim.Update(0.18f);
                    Shoot(cam, rt, outDir + "/r_walk_feet_back3.png");
                    camGo.transform.position = new Vector3(2.0f, 0.55f, 0.3f);
                    camGo.transform.LookAt(new Vector3(0f, 0.42f, 0f));
                    Shoot(cam, rt, outDir + "/r_walk_feet_side.png");
                    camGo.transform.position = new Vector3(-0.25f, 0.55f, -1.9f);
                    camGo.transform.LookAt(new Vector3(0f, 0.42f, 0f));
                    Shoot(cam, rt, outDir + "/r_walk_feet_front.png");
                    poseAnim.SetFloat("MoveSpeed", 0f);
                    poseAnim.Update(0.10f);
                    camGo.transform.position = new Vector3(-0.25f, 0.55f, -1.9f);
                    camGo.transform.LookAt(new Vector3(0f, 0.42f, 0f));
                    Shoot(cam, rt, outDir + "/r_idle_feet_front2.png");
                    // 全步态相位扫描：找腿穿出裙面的相位（背视 8 帧 + 侧视 2 帧）
                    poseAnim.SetFloat("MoveSpeed", 1f);
                    camGo.transform.position = new Vector3(-0.45f, 0.60f, 1.85f);
                    camGo.transform.LookAt(new Vector3(0f, 0.40f, 0f));
                    for (int ph = 0; ph < 8; ph++)
                    {
                        poseAnim.Update(0.09f);
                        Shoot(cam, rt, outDir + "/r_phase_back_" + ph + ".png");
                    }
                    camGo.transform.position = new Vector3(1.9f, 0.60f, 0.25f);
                    camGo.transform.LookAt(new Vector3(0f, 0.40f, 0f));
                    poseAnim.Update(0.09f);
                    Shoot(cam, rt, outDir + "/r_phase_side_1.png");
                    poseAnim.Update(0.09f);
                    Shoot(cam, rt, outDir + "/r_phase_side_2.png");
                }
                Debug.Log("BRENDER done -> " + outDir);
            }
            finally
            {
                cam.targetTexture = null;
                rt.Release();
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(lightGo);
            }
            EditorApplication.Exit(0);
        }

        private static void Shoot(Camera cam, RenderTexture rt, string path)
        {
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            RenderTexture.active = prev;
            Object.DestroyImmediate(tex);
            Debug.Log("BRENDER shot " + path);
        }
    }
}
