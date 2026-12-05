using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Lunhui.Prototype
{
    /// <summary>
    /// Turns the hand-authored guofeng fairy model into the runtime prefab used by
    /// the "古风仙子" style: Humanoid import + the shared character animation
    /// controller, framed like the generated heroes (2.5 m tall, feet on the ground).
    /// </summary>
    public static class GuofengModelSetup
    {
        private const string SourceFbx = "Assets/_Game/Art/GuofengSources/guofeng_model.fbx";
        private const string SourceObj = "Assets/_Game/Art/GuofengSources/guofeng_model.obj";
        private const string SourceTexPath = "Assets/_Game/Art/GuofengSources/guofeng_tex.png";
        private const string RigPath = "Assets/_Game/Art/CharacterSources/Models/Female_Ranger.fbx";
        private const string Controller = "Assets/_Game/Art/CharacterGenerated/Character.controller";
        private const string ResourcesFolder = "Assets/_Game/Resources/Art/GuofengModel";
        private const string PrefabPath = ResourcesFolder + "/guofeng_model.prefab";
        private const string GeneratedFolder = "Assets/_Game/Art/GuofengGenerated";

        [MenuItem("Lunhui/Configure Guofeng Model")]
        public static void Configure()
        {
            ConfigureModel();
            // 批处理里 Configure 自己不会结束进程，串接下一步（如后视渲染）会一直等。
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static void ConfigureModel()
        {
            if (File.Exists(SourceObj))
            {
                BuildSkinnedPrefab();
                ValidatePrefab();
                return;
            }
            Debug.LogWarning("未找到古风模型（guofeng_model.fbx 或 guofeng_model.obj），" +
                "改用项目自带女性角色美术构建古风仙子预制体（人形骨骼 + 全套动画）。" +
                "\n若日后提供模型，放到 " + Path.GetDirectoryName(SourceFbx) + " 后重新执行本菜单即可替换。");
            CharacterArtSetup.BuildGuofengPrefab();
            ValidatePrefab();
        }

        private static void BuildSkinnedPrefab()
        {
            var objImporter = (ModelImporter)AssetImporter.GetAtPath(SourceObj);
            if (objImporter == null)
            {
                Debug.LogError("Unity 尚未导入 OBJ。先点击编辑器窗口让文件完成导入，再执行本菜单。");
                return;
            }
            objImporter.animationType = ModelImporterAnimationType.None;
            objImporter.importNormals = ModelImporterNormals.Calculate;
            objImporter.importTangents = ModelImporterTangents.None;
            objImporter.isReadable = true;
            objImporter.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            objImporter.SaveAndReimport();

            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Controller);
            if (controller == null)
            {
                Debug.LogError("角色动画控制器缺失: " + Controller + "\n先执行 Lunhui/Build Character Art 再重试。");
                return;
            }
            var objAsset = AssetDatabase.LoadAssetAtPath<GameObject>(SourceObj);
            var rigAsset = AssetDatabase.LoadAssetAtPath<GameObject>(RigPath);
            if (objAsset == null || rigAsset == null)
            {
                Debug.LogError("OBJ 或骨骼源加载失败: " + SourceObj + " / " + RigPath);
                return;
            }

            var rig = UnityEngine.Object.Instantiate(rigAsset);
            rig.name = "guofeng_model";
            var objInstance = UnityEngine.Object.Instantiate(objAsset);
            try
            {
                rig.transform.position = Vector3.zero;
                var animator = rig.GetComponent<Animator>();
                if (animator == null || animator.avatar == null || !animator.avatar.isValid)
                {
                    Debug.LogError("骨骼源没有有效人形 Avatar: " + RigPath);
                    return;
                }
                var sourceSkin = rig.GetComponentInChildren<SkinnedMeshRenderer>();
                if (sourceSkin == null || sourceSkin.bones == null || sourceSkin.bones.Length == 0)
                {
                    Debug.LogError("骨骼源没有蒙皮骨骼: " + RigPath);
                    return;
                }
                var bones = sourceSkin.bones;

                // OBJ 对齐到骨骼源：等高、脚对齐、水平居中。
                var rigBounds = new Bounds();
                bool firstB = true;
                foreach (var renderer in rig.GetComponentsInChildren<Renderer>())
                {
                    if (firstB) { rigBounds = renderer.bounds; firstB = false; }
                    else rigBounds.Encapsulate(renderer.bounds);
                }
                var objFilter = objInstance.GetComponentInChildren<MeshFilter>();
                var objRenderer = objFilter != null ? objFilter.GetComponent<MeshRenderer>() : null;
                if (objFilter == null || objFilter.sharedMesh == null || objRenderer == null)
                {
                    Debug.LogError("OBJ 缺少网格或渲染器: " + SourceObj);
                    return;
                }
                var objMesh = objFilter.sharedMesh;
                var objMaterial = objRenderer.sharedMaterial;
                var objBounds = objMesh.bounds;
                float alignScale = rigBounds.size.y / Mathf.Max(.1f, objBounds.size.y);
                // Meshy 导出的模型脸朝 -Z；旋转 180° 对齐人形骨架朝向（脸朝 +Z）。
                var faceRot = Quaternion.Euler(0, 180, 0);
                objInstance.transform.rotation = faceRot;
                Vector3 rotatedCenter = faceRot * objBounds.center;
                objInstance.transform.localScale = Vector3.one * alignScale;
                objInstance.transform.position = new Vector3(
                    rigBounds.center.x - rotatedCenter.x * alignScale,
                    rigBounds.min.y - objBounds.min.y * alignScale,
                    rigBounds.center.z - rotatedCenter.z * alignScale);

                var sourceVerts = objMesh.vertices;
                var worldVerts = new Vector3[sourceVerts.Length];
                var objMatrix = objInstance.transform.localToWorldMatrix;
                for (int i = 0; i < sourceVerts.Length; i++) worldVerts[i] = objMatrix.MultiplyPoint3x4(sourceVerts[i]);

                // 合并所有子网格三角形，供邻接平滑与蒙皮网格共用。
                var triangles = new List<int>(objMesh.triangles);
                for (int sub = 1; sub < objMesh.subMeshCount; sub++) triangles.AddRange(objMesh.GetTriangles(sub));

                // 每顶点取最近 4 根骨骼段，按距离平方反比加权。
                const int MaxInfluences = 4;
                var weights = new BoneWeight[worldVerts.Length];
                var best = new (int bone, float distSq)[MaxInfluences];
                for (int i = 0; i < worldVerts.Length; i++)
                {
                    Vector3 p = worldVerts[i];
                    for (int k = 0; k < MaxInfluences; k++) best[k] = (-1, float.MaxValue);
                    for (int b = 0; b < bones.Length; b++)
                    {
                        float d = DistSqToSegment(p, bones[b].position, SegmentEnd(bones[b]));
                        int k = MaxInfluences - 1;
                        if (d >= best[k].distSq) continue;
                        while (k > 0 && d < best[k - 1].distSq) { best[k] = best[k - 1]; k--; }
                        best[k] = (b, d);
                    }
                    float sum = 0;
                    for (int k = 0; k < MaxInfluences; k++)
                        if (best[k].bone >= 0) sum += 1f / (best[k].distSq + 1e-4f);
                    var bw = new BoneWeight { boneIndex0 = best[0].bone, weight0 = 1f };
                    if (best[1].bone >= 0)
                    {
                        bw.weight0 = (1f / (best[0].distSq + 1e-4f)) / sum;
                        bw.boneIndex1 = best[1].bone;
                        bw.weight1 = (1f / (best[1].distSq + 1e-4f)) / sum;
                        if (best[2].bone >= 0)
                        {
                            bw.boneIndex2 = best[2].bone;
                            bw.weight2 = (1f / (best[2].distSq + 1e-4f)) / sum;
                            if (best[3].bone >= 0)
                            {
                                bw.boneIndex3 = best[3].bone;
                                bw.weight3 = (1f / (best[3].distSq + 1e-4f)) / sum;
                            }
                        }
                    }
                    weights[i] = bw;
                }

                // 裙摆/飘带等布料顶点统一改绑髋部：只有紧贴腿骨表面的腿部皮肤保留腿骨权重，
                // 其余下半身布料跟随髋部，避免待机/行走时左右腿骨把裙摆面板拉开。
                int hipIndex = -1, spineIndex = -1;
                var legBones = new HashSet<int>();      // 大腿/小腿：远端布料渐进改绑髋部
                var footBones = new HashSet<int>();     // 脚/鞋：始终跟随脚骨
                var armBones = new HashSet<int>();      // 前臂/手：披帛/广袖阻尼区
                var armAll = new HashSet<int>();        // 整条手臂链：权重剥离用
                for (int b = 0; b < bones.Length; b++)
                {
                    string boneName = bones[b].name.ToLowerInvariant();
                    if (hipIndex < 0 && (boneName.Contains("hip") || boneName.Contains("pelvis"))) hipIndex = b;
                    if (spineIndex < 0 && boneName.Contains("spine_03")) spineIndex = b;
                    if (boneName.Contains("thigh") || boneName.Contains("shin") || boneName.Contains("leg"))
                        legBones.Add(b);
                    if (boneName.Contains("foot") || boneName.Contains("toe") || boneName.Contains("ball"))
                        footBones.Add(b);
                    if (boneName.Contains("forearm") || boneName.Contains("lowerarm") || boneName.Contains("hand"))
                        armBones.Add(b);
                    if (boneName.Contains("upperarm") || boneName.Contains("lowerarm") || boneName.Contains("forearm")
                        || boneName.Contains("hand") || boneName.Contains("shoulder") || boneName.Contains("clavicle"))
                        armAll.Add(b);
                }
                if (spineIndex < 0)
                    for (int b = 0; b < bones.Length; b++)
                        if (bones[b].name.ToLowerInvariant().Contains("spine")) spineIndex = b;

                var isCloth = new bool[worldVerts.Length];
                float hipsY = hipIndex >= 0 ? bones[hipIndex].position.y : 0f;
                float kneeY = hipsY * 0.52f;
                float ankleY = rigBounds.min.y + 0.14f;
                for (int b = 0; b < bones.Length; b++)
                {
                    string bn = bones[b].name.ToLowerInvariant();
                    if (bn.Contains("shin") || bn.Contains("calf") || bn.Contains("lowerleg"))
                        kneeY = Mathf.Max(kneeY, bones[b].position.y);
                    if (footBones.Contains(b))
                        ankleY = Mathf.Max(ankleY, bones[b].position.y);
                }
                if (hipIndex >= 0)
                {
                    // 裙装罩体统一锁定：从脚底到胸线(spine_03)之间的一切顶点——裙摆、内衬、裙下的身体
                    // 皮肤、垂到裙上的长发、披帛尾摆——全部跟随骨盆，使整套服装作为刚体运动，彻底消
                    // 除动画时各层以不同骨骼运动互相穿透造成的"背面/手臂裂纹"。
                    // 仅保留两类自然蒙皮：①开衩区贴近腿骨/脚骨的可见腿部皮肤与鞋；②胸线以上露出
                    // 的锁骨、肩、手臂、颈、头与垂发。
                    float dressTopY = spineIndex >= 0 ? bones[spineIndex].position.y : hipsY + .43f;
                    float shoulderTopY = dressTopY + .16f; // 颈线：肩胸锁胸骨区上界
                    const float ArmTailKeep = .10f; // 披帛贴手臂距离内跟随手臂
                    // 白纱颜色校验（贴图采样），用于把肩头远处白纱也锁胸骨而皮肤保持手臂权重
                    System.Drawing.Bitmap lockTex = null;
                    try { lockTex = new System.Drawing.Bitmap(System.IO.Path.GetFullPath(SourceTexPath)); }
                    catch (System.Exception e) { Debug.LogWarning("GUOFENG_LOCKTEX load: " + e.Message); }
                    var lockUvs = objMesh.uv;
                    System.Func<int, bool> WhiteGauze = vi =>
                    {
                        if (lockTex == null || lockUvs == null || lockUvs.Length != worldVerts.Length) return false;
                        Vector2 uvc = lockUvs[vi];
                        int px = Mathf.Clamp((int)(uvc.x * lockTex.Width), 0, lockTex.Width - 1);
                        int py = Mathf.Clamp((int)((1f - uvc.y) * lockTex.Height), 0, lockTex.Height - 1);
                        var col = lockTex.GetPixel(px, py);
                        float rr = col.R / 255f, gg = col.G / 255f, bb = col.B / 255f;
                        float lum = .299f * rr + .587f * gg + .114f * bb;
                        float mx = Mathf.Max(rr, Mathf.Max(gg, bb));
                        float mn = Mathf.Min(rr, Mathf.Min(gg, bb));
                        float sat = mx > 1e-4f ? (mx - mn) / mx : 0f;
                        return lum > .55f && sat < .16f;
                    };
                    // 裙面是青绿（绿通道明显高于红），腿皮肤是暖色（红高于绿），两者用贴图区分。
                    System.Func<int, bool> SkirtTone = vi =>
                    {
                        if (lockTex == null || lockUvs == null || lockUvs.Length != worldVerts.Length) return false;
                        Vector2 uvc = lockUvs[vi];
                        int px = Mathf.Clamp((int)(uvc.x * lockTex.Width), 0, lockTex.Width - 1);
                        int py = Mathf.Clamp((int)((1f - uvc.y) * lockTex.Height), 0, lockTex.Height - 1);
                        var col = lockTex.GetPixel(px, py);
                        return col.G / 255f > col.R / 255f * 1.03f;
                    };
                    for (int i = 0; i < worldVerts.Length; i++)
                    {
                        var p = worldVerts[i];
                        bool lower = p.y <= hipsY + .05f;
                        bool cape = !lower && armBones.Contains(weights[i].boneIndex0);
                        isCloth[i] = lower || cape;
                        if (lower || p.y < dressTopY)
                        {
                            float minLegD = float.MaxValue, minFootD = float.MaxValue;
                            foreach (int b in legBones)
                            {
                                float d = DistSqToSegment(p, bones[b].position, SegmentEnd(bones[b]));
                                if (d < minLegD) minLegD = d;
                            }
                            foreach (int b in footBones)
                            {
                                float d = DistSqToSegment(p, bones[b].position, SegmentEnd(bones[b]));
                                if (d < minFootD) minFootD = d;
                            }
                            // 腿皮肤/袜/鞋跟随腿骨与脚骨；裙面与白纱即使离腿近也锁骨盆——
                            // 自动蒙皮按最近骨给裙面分了腿权重，行走时被腿拉扯撕出裂缝/白片外翻。
                            // 距离阈值必须大于大腿半径（7-10cm），否则腿部皮肤会被误判成裙布锁到
                            // 骨盆，腿骨一动腿就被拉成畸形柱子；改用贴图颜色区分腿与裙。
                            // 鞋在脚踝以下，贴图是白/银，豁免白纱判据。
                            bool footZone = footBones.Contains(weights[i].boneIndex0)
                                && p.y < ankleY + .12f && minFootD < .09f * .09f;
                            bool legSkin = legBones.Contains(weights[i].boneIndex0)
                                && !WhiteGauze(i) && !SkirtTone(i) && minLegD < .14f * .14f;
                            bool limbKeep = footZone || legSkin;
                            if (!limbKeep)
                            {
                                // 裙摆跟随腿骨的比例分两层：贴近腿骨的裙布（内衬/开衩处）几乎
                                // 完全跟随，否则迈步的膝盖与小腿会直接从裙摆里穿出去；远离腿的
                                // 外层纱只跟一小部分，左右腿反向摆动时才不会把整片裙摆撕开。
                                // 单一比例做不到两全：0.45 时腿穿出裙摆背面，0.8 时裙摆被撕成碎片。
                                float rampT = Mathf.InverseLerp(hipsY + .05f, .06f, p.y);
                                float heightW = Mathf.SmoothStep(0f, .25f, rampT);
                                float nearLeg = 1f - Mathf.SmoothStep(.08f, .30f, Mathf.Sqrt(minLegD));
                                float wLeg = Mathf.Lerp(heightW, .9f * Mathf.SmoothStep(0f, .35f, rampT), nearLeg);
                                if (wLeg > .01f)
                                {
                                    int bestL = -1, bestR = -1;
                                    float bestLD = float.MaxValue, bestRD = float.MaxValue;
                                    float hipX = bones[hipIndex].position.x;
                                    foreach (int b in legBones)
                                    {
                                        float d = DistSqToSegment(p, bones[b].position, SegmentEnd(bones[b]));
                                        if (bones[b].position.x < hipX) { if (d < bestLD) { bestLD = d; bestL = b; } }
                                        else { if (d < bestRD) { bestRD = d; bestR = b; } }
                                    }
                                    float leftF = Mathf.Clamp01(.5f - (p.x - hipX) / .16f);
                                    var nw3 = new BoneWeight { boneIndex0 = hipIndex, weight0 = 1f - wLeg };
                                    if (bestL >= 0 && leftF > .001f) { nw3.boneIndex1 = bestL; nw3.weight1 = wLeg * leftF; }
                                    if (bestR >= 0 && leftF < .999f) { nw3.boneIndex2 = bestR; nw3.weight2 = wLeg * (1f - leftF); }
                                    weights[i] = nw3;
                                }
                                else
                                    weights[i] = new BoneWeight { boneIndex0 = hipIndex, weight0 = 1f };
                            }
                            else isCloth[i] = false; // 腿皮肤/袜/鞋不参与布料聚类平均，防权重回渗
                        }
                        else if (cape)
                        {
                            // 披帛：贴着前臂/手的飘带与手臂皮肤同骨骼运动，避免手臂摆动时穿透丝带；
                            // 远离手臂的尾摆仍锁骨盆，防止被手臂甩动拉成条状。
                            int db = weights[i].boneIndex0;
                            float dArm = DistSqToSegment(p, bones[db].position, SegmentEnd(bones[db]));
                            if (dArm > ArmTailKeep * ArmTailKeep)
                                weights[i] = new BoneWeight { boneIndex0 = hipIndex, weight0 = 1f };
                        }
                        // 肩胸过渡区（胸线~颈线、靠近躯干轴）：浮点反距离权重会把白纱/胸衣
                        // 顶点分给手臂骨，idle/行走手臂摆动时相邻顶点错位，撕出锯齿状裂缝
                        // （绑定姿态渲染完全干净、动画即裂）。此区顶点统一锁胸骨。
                        else if (spineIndex >= 0 && p.y < shoulderTopY)
                        {
                            float ddx = p.x - bones[hipIndex].position.x;
                            float ddz = p.z - bones[hipIndex].position.z;
                            float d2 = ddx * ddx + ddz * ddz;
                            if (d2 < .30f * .30f || (d2 < .38f * .38f && WhiteGauze(i)))
                            {
                                weights[i] = new BoneWeight { boneIndex0 = spineIndex, weight0 = 1f };
                                isCloth[i] = true;
                            }
                        }
                    }
                    if (lockTex != null) lockTex.Dispose();

                    // 胸线附近及以上：离臂骨较远的顶点剥离手臂骨权重（发丝/纱衣/披帛
                    // 若含臂权重，idle 手臂微动就会撕出锯齿缝；臂上皮肤距臂近，不受影响）。
                    float armStripY = hipsY + .57f;
                    if (spineIndex >= 0)
                    {
                        for (int i = 0; i < worldVerts.Length; i++)
                        {
                            var p = worldVerts[i];
                            if (p.y < armStripY) continue;
                            var bw2 = weights[i];
                            int bi0 = bw2.boneIndex0, bi1 = bw2.boneIndex1, bi2 = bw2.boneIndex2, bi3 = bw2.boneIndex3;
                            float w0 = bw2.weight0, w1 = bw2.weight1, w2w = bw2.weight2, w3 = bw2.weight3;
                            bool hasArm = (w0 > 0 && armAll.Contains(bi0)) || (w1 > 0 && armAll.Contains(bi1))
                                || (w2w > 0 && armAll.Contains(bi2)) || (w3 > 0 && armAll.Contains(bi3));
                            if (!hasArm) continue;
                            float dArm = float.MaxValue;
                            foreach (int b in armAll)
                            {
                                float d = DistSqToSegment(p, bones[b].position, SegmentEnd(bones[b]));
                                if (d < dArm) dArm = d;
                            }
                            if (dArm < .12f * .12f) continue; // 手臂皮肤：保留原权重
                            // 剥离臂权重并重归一化到剩余骨骼；若剩余为空则锁胸骨
                            if (w0 > 0 && armAll.Contains(bi0)) w0 = 0;
                            if (w1 > 0 && armAll.Contains(bi1)) w1 = 0;
                            if (w2w > 0 && armAll.Contains(bi2)) w2w = 0;
                            if (w3 > 0 && armAll.Contains(bi3)) w3 = 0;
                            float keep = w0 + w1 + w2w + w3;
                            if (keep < .02f)
                                weights[i] = new BoneWeight { boneIndex0 = spineIndex, weight0 = 1f };
                            else
                            {
                                float inv = 1f / keep;
                                weights[i] = new BoneWeight
                                {
                                    boneIndex0 = bi0, weight0 = w0 * inv,
                                    boneIndex1 = bi1, weight1 = w1 * inv,
                                    boneIndex2 = bi2, weight2 = w2w * inv,
                                    boneIndex3 = bi3, weight3 = w3 * inv
                                };
                            }
                        }
                    }
                }

                // 空间权重锁定：0.035m 内的内外层薄纱与内衬共享平均权重，消除层间撕裂与劈叉感。
                {
                    const float ClusterCell = .035f;
                    var clusters = new Dictionary<Vector3Int, List<int>>();
                    for (int i = 0; i < worldVerts.Length; i++)
                    {
                        if (!isCloth[i]) continue;
                        var key = new Vector3Int(
                            Mathf.RoundToInt(worldVerts[i].x / ClusterCell),
                            Mathf.RoundToInt(worldVerts[i].y / ClusterCell),
                            Mathf.RoundToInt(worldVerts[i].z / ClusterCell));
                        if (!clusters.TryGetValue(key, out var list)) { list = new List<int>(4); clusters[key] = list; }
                        list.Add(i);
                    }
                    foreach (var pair in clusters)
                    {
                        var list = pair.Value;
                        if (list.Count < 2) continue;
                        var acc = new Dictionary<int, float>();
                        foreach (int vi in list) AccumulateBones(acc, weights[vi], 1f);
                        var average = TopBones(acc);
                        foreach (int vi in list) weights[vi] = average;
                    }
                }

                // 邻接平滑：消除单顶点权重尖峰，防止蒙皮破碎。
                var adjacency = new List<int>[worldVerts.Length];
                for (int i = 0; i < adjacency.Length; i++) adjacency[i] = new List<int>(8);
                for (int t = 0; t + 2 < triangles.Count; t += 3)
                {
                    int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                    if (a >= worldVerts.Length || b >= worldVerts.Length || c >= worldVerts.Length) continue;
                    AddAdjacent(adjacency[a], b); AddAdjacent(adjacency[a], c);
                    AddAdjacent(adjacency[b], a); AddAdjacent(adjacency[b], c);
                    AddAdjacent(adjacency[c], a); AddAdjacent(adjacency[c], b);
                }
                // 布料区域加重平滑（9 轮），肢体/头/脚保持 2 轮防止关节权重糊化。
                for (int iter = 0; iter < 9; iter++)
                {
                    var smoothed = new BoneWeight[worldVerts.Length];
                    for (int i = 0; i < worldVerts.Length; i++)
                    {
                        if (!isCloth[i] && iter >= 2) { smoothed[i] = weights[i]; continue; }
                        var acc = new Dictionary<int, float>();
                        AccumulateBones(acc, weights[i], 1f);
                        foreach (int n in adjacency[i]) AccumulateBones(acc, weights[n], .5f);
                        smoothed[i] = TopBones(acc);
                    }
                    weights = smoothed;
                }

                // Preserve the OBJ UVs because they match guofeng_tex.png. Spatial projection
                // maps unrelated UV islands to the same texture bands and corrupts the outfit.
                var sourceUvs = objMesh.uv;
                if (sourceUvs == null || sourceUvs.Length != worldVerts.Length)
                {
                    Debug.LogError("Guofeng OBJ UV count does not match vertex count: " + SourceObj);
                    return;
                }
                // 跳过 WeldMesh：焊接会合并 32 个顶点并对并入槽位的法线取平均，
                // 平均后的法线突变在白色纱衣上形成锯齿状亮纹（近景"裂纹"）。
                // 原始 OBJ 顶点/法线一一对应，直接使用即与裸渲染一致。
                var weldedVerts = worldVerts;
                var weldedTris = triangles;
                var weldedWeights = weights;
                var weldedUvs = sourceUvs;
                var weldMap = new int[worldVerts.Length];
                for (int i = 0; i < weldMap.Length; i++) weldMap[i] = i;
                int baseVerts = weldedVerts.Length;
                var weldedIsCloth = new bool[baseVerts];
                for (int i = 0; i < weldMap.Length; i++)
                    if (isCloth[i] && weldMap[i] >= 0 && weldMap[i] < baseVerts) weldedIsCloth[weldMap[i]] = true;

                int trisBeforeCleanup = weldedTris.Count / 3;
                // 回源版：保留原始网格，不小面清理/不位移平滑（二者都会改变 Meshy 原始形体）
                Debug.Log("GUOFENG_WELD verts=" + worldVerts.Length + "->" + baseVerts +
                    " tris=" + triangles.Count / 3 + "->" + trisBeforeCleanup + "->" + weldedTris.Count / 3);

                var skinned = new Mesh { name = "guofeng_skinned" };
                var rigMatrix = rig.transform.worldToLocalMatrix;
                var localVerts = new Vector3[weldedVerts.Length];
                for (int i = 0; i < weldedVerts.Length; i++) localVerts[i] = rigMatrix.MultiplyPoint3x4(weldedVerts[i]);
                skinned.vertices = localVerts;
                skinned.uv = weldedUvs;
                skinned.SetTriangles(weldedTris, 0);
                // 同一位置的重复顶点（UV 缝分裂）焊接蒙皮权重：源模型有 983 组
                // 分裂顶点权重不一致（胸区 349 组），待机姿态下缝两侧被不同骨骼
                // 拉动，微裂缝+法线分离在胸口形成 1-2px 白色锯齿亮线（"裂纹"）；
                // 绑定姿态无变形故编辑器静态渲染曾一直"干净"。
                WeldSplitVertexWeights(localVerts, weldedWeights);
                skinned.boneWeights = weldedWeights;
                skinned.bindposes = Array.ConvertAll(bones, b => b.worldToLocalMatrix * rig.transform.localToWorldMatrix);
                // 借用 OBJ 导入器算好的法线（绕序无关且实测与面法线一致率 0.998），
                // 按焊接映射对并入同一槽位的原始法线取平均，再变换到骨骼局部空间；对布料区额外做空间法线平滑。
                var normals = BorrowImporterNormals(objMesh.normals, weldMap, baseVerts, rigMatrix * objMatrix);
                // 肩胸区（非面部）法线邻域平滑：扫描模型该区法线断差大，俯视日光下
                // 呈锯齿状明暗线（近景"裂纹"）；面部(y>2.0)保持原始锐利法线。
                SmoothRegionNormals(normals, localVerts, rigBounds.min.y + 1.30f, rigBounds.min.y + 2.00f, 3);
                skinned.normals = normals;
                skinned.colors = BakeVertexColors(localVerts, normals, weldedTris, weldedIsCloth, bones, rig.transform);
                // 剔除胸口白色细条碎片（Meshy 源模型自带：胸骨正中一簇细长白条，
                // 手机近景渲染成 1-2px 白色锯齿线，即用户反馈的"裂纹"）。判定 =
                // 三角形全在胸骨盒内 且 三顶点贴图均纯白；对皮肤/纱衣无影响（非白即留）。
                try
                {
                    using (var texBmp = new System.Drawing.Bitmap(System.IO.Path.GetFullPath(SourceTexPath)))
                    {
                        int tw = texBmp.Width, th = texBmp.Height;
                        var texRect = new System.Drawing.Rectangle(0, 0, tw, th);
                        var texData = texBmp.LockBits(texRect, System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                        int tStride = texData.Stride;
                        var tBuf = new byte[Math.Abs(tStride) * th];
                        System.Runtime.InteropServices.Marshal.Copy(texData.Scan0, tBuf, 0, tBuf.Length);
                        texBmp.UnlockBits(texData);
                        Func<int, bool> whiteUv = vi =>
                        {
                            float u = weldedUvs[vi].x, v = weldedUvs[vi].y;
                            if (u < 0f || u > 1f || v < 0f || v > 1f) return false;
                            int px2 = Math.Min(tw - 1, Math.Max(0, (int)(u * tw)));
                            int py2 = Math.Min(th - 1, Math.Max(0, (int)((1f - v) * th)));
                            int o2 = py2 * tStride + px2 * 4;
                            return Math.Min(tBuf[o2], Math.Min(tBuf[o2 + 1], tBuf[o2 + 2])) >= 200;
                        };
                        Func<int, bool> inStripBox = vi =>
                        {
                            var p = localVerts[vi];
                            return p.y > 1.22f && p.y < 1.50f && Mathf.Abs(p.x) < 0.07f && p.z > 0.145f;
                        };
                        int removed = 0;
                        var kept = new List<int>(weldedTris.Count);
                        for (int t2 = 0; t2 + 2 < weldedTris.Count; t2 += 3)
                        {
                            int i0 = weldedTris[t2], i1 = weldedTris[t2 + 1], i2 = weldedTris[t2 + 2];
                            if (inStripBox(i0) && inStripBox(i1) && inStripBox(i2) &&
                                whiteUv(i0) && whiteUv(i1) && whiteUv(i2)) { removed++; continue; }
                            kept.Add(i0); kept.Add(i1); kept.Add(i2);
                        }
                        if (removed > 0) weldedTris = kept;
                        Debug.Log("GUOFENG_STRIPCUT removed=" + removed + " trisLeft=" + (weldedTris.Count / 3));
                    }
                }
                catch (Exception e) { Debug.LogError("GUOFENG_STRIPCUT failed: " + e.Message); }
                // 回源版：双面渲染下保持原始绕序，不做翻转。
                for (int t = 0; t + 2 < weldedTris.Count; t += 3)
                {
                    int ia = weldedTris[t], ib = weldedTris[t + 1], ic = weldedTris[t + 2];
                    Vector3 fn = Vector3.Cross(localVerts[ib] - localVerts[ia], localVerts[ic] - localVerts[ia]);
                    Vector3 vn = normals[ia] + normals[ib] + normals[ic];
                    if (Vector3.Dot(fn, vn) < 0f)
                    {
                        weldedTris[t + 1] = ic;
                        weldedTris[t + 2] = ib;
                    }
                }
                skinned.SetTriangles(weldedTris, 0);
                skinned.RecalculateBounds();

                if (!Directory.Exists(GeneratedFolder + "/Meshes")) Directory.CreateDirectory(GeneratedFolder + "/Meshes");
                if (!Directory.Exists(ResourcesFolder)) Directory.CreateDirectory(ResourcesFolder);
                AssetDatabase.Refresh();

                // 隐藏骨骼源自带身体，换成蒙皮后的仙子网格。
                foreach (var renderer in rig.GetComponentsInChildren<Renderer>())
                    UnityEngine.Object.DestroyImmediate(renderer);
                var smr = rig.AddComponent<SkinnedMeshRenderer>();
                smr.sharedMesh = PersistMesh(skinned, "guofeng_skinned");
                // 打包会重写蒙皮网格并破坏 UV 角点映射（真机贴图错乱），另存一份原始
                // 网格数据供运行时重建，绕过打包期网格处理。
                ExportMeshData(smr.sharedMesh);
                smr.bones = bones;
                smr.rootBone = bones.Length > 0 ? bones[0] : null;
                smr.sharedMaterial = GetSkinMaterial(objMaterial);
                smr.updateWhenOffscreen = true;
                smr.quality = SkinQuality.Bone4;


                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                var bounds = smr.bounds;
                float frame = 2.5f / Mathf.Max(.1f, bounds.size.y);
                rig.transform.localScale = Vector3.one * frame;
                rig.transform.localPosition = new Vector3(0, -bounds.min.y * frame, 0);

                PrefabUtility.SaveAsPrefabAsset(rig, PrefabPath);
                Debug.Log("GUOFENG_SKIN ready: vertices=" + worldVerts.Length + " bones=" + bones.Length +
                    " height=" + bounds.size.y + " -> " + PrefabPath);

                string textureCopy = ResourcesFolder + "/guofeng_tex.png";
                if (!File.Exists(textureCopy)) AssetDatabase.CopyAsset(SourceTexPath, textureCopy);
                else if (File.GetLastWriteTimeUtc(SourceTexPath) > File.GetLastWriteTimeUtc(textureCopy))
                {
                    File.Copy(SourceTexPath, textureCopy, true);
                    AssetDatabase.ImportAsset(textureCopy, ImportAssetOptions.ForceUpdate);
                }
                DilateTextureEdges(textureCopy, 48);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(objInstance);
                UnityEngine.Object.DestroyImmediate(rig);
            }
        }

        private static void WeldMesh(Vector3[] verts, List<int> tris, BoneWeight[] weights, Vector2[] uvs,
            out Vector3[] outVerts, out List<int> outTris, out BoneWeight[] outWeights, out Vector2[] outUvs, out int[] outMap)
        {
            const float InvCell = 334f; // 3mm 焊接网格（收紧防跨块误合并）
            const float InvUv = 2048f; // UV 按 1 texel 量化：极小容差，杜绝跨 UV 岛误合并
            // 以 (位置, UV) 双键焊接：闭合减面裂缝（两侧位置与 UV 一致），
            // 同时保留 UV 接缝（同位置不同 UV 的顶点不合并，避免贴图被撕碎）。
            var slotOf = new Dictionary<(Vector3Int, Vector2Int), int>();
            var map = new int[verts.Length];
            var newVerts = new List<Vector3>(verts.Length);
            var newUvs = new List<Vector2>(verts.Length);
            var accWeights = new List<Dictionary<int, float>>(verts.Length);
            for (int i = 0; i < verts.Length; i++)
            {
                var posKey = new Vector3Int(
                    Mathf.RoundToInt(verts[i].x * InvCell),
                    Mathf.RoundToInt(verts[i].y * InvCell),
                    Mathf.RoundToInt(verts[i].z * InvCell));
                Vector2 uv = uvs != null && i < uvs.Length ? uvs[i] : Vector2.zero;
                var uvKey = new Vector2Int(Mathf.RoundToInt(uv.x * InvUv), Mathf.RoundToInt(uv.y * InvUv));
                var key = (posKey, uvKey);
                if (!slotOf.TryGetValue(key, out int slot))
                {
                    slot = newVerts.Count;
                    slotOf[key] = slot;
                    newVerts.Add(verts[i]);
                    newUvs.Add(uv);
                    accWeights.Add(new Dictionary<int, float>());
                }
                map[i] = slot;
                AccumulateBones(accWeights[slot], weights[i], 1f);
            }

            var newTris = new List<int>(tris.Count);
            for (int t = 0; t + 2 < tris.Count; t += 3)
            {
                int a = map[tris[t]], b = map[tris[t + 1]], c = map[tris[t + 2]];
                if (a == b || b == c || a == c) continue;
                newTris.Add(a); newTris.Add(b); newTris.Add(c);
            }
            var newWeights = new BoneWeight[newVerts.Count];
            for (int s = 0; s < newVerts.Count; s++) newWeights[s] = TopBones(accWeights[s]);
            outVerts = newVerts.ToArray();
            outTris = newTris;
            outWeights = newWeights;
            outUvs = newUvs.ToArray();
            outMap = map;
        }

        // Reuse imported normals and average them for vertices merged during welding.
        private static Vector3[] BorrowImporterNormals(Vector3[] impNormals, int[] rawToSlot, int slotCount, Matrix4x4 toRigLocal)
        {
            var acc = new Vector3[slotCount];
            var counts = new int[slotCount];
            if (impNormals != null)
            {
                for (int i = 0; i < rawToSlot.Length; i++)
                {
                    int slot = rawToSlot[i];
                    if (slot < 0 || slot >= slotCount) continue;
                    if (i >= impNormals.Length) break;
                    acc[slot] += impNormals[i];
                    counts[slot]++;
                }
            }
            var normals = new Vector3[slotCount];
            for (int s = 0; s < slotCount; s++)
            {
                if (counts[s] > 0)
                {
                    var n = toRigLocal.MultiplyVector(acc[s] / counts[s]);
                    normals[s] = n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.up;
                }
                else normals[s] = Vector3.up;
            }
            return normals;
        }

        private static float DistSqToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return (p - (a + ab * t)).sqrMagnitude;
        }

        private static Vector3 SegmentEnd(Transform bone)
        {
            return bone.childCount > 0 ? bone.GetChild(0).position : bone.position + bone.TransformDirection(Vector3.up) * .08f;
        }

private static BoneWeight BlendToBone(BoneWeight w, int bone, float t)
        {
            var acc = new Dictionary<int, float>();
            AccumulateBones(acc, w, 1f - t);
            acc.TryGetValue(bone, out float cur);
            acc[bone] = cur + t;
            return TopBones(acc);
        }

private static int[] BuildSpatialGroups(Vector3[] verts, out int groupCount)
        {
            const float InvCell = 200f;
            var map = new Dictionary<Vector3Int, int>(verts.Length);
            var posId = new int[verts.Length];
            groupCount = 0;
            for (int i = 0; i < verts.Length; i++)
            {
                var key = new Vector3Int(
                    Mathf.RoundToInt(verts[i].x * InvCell),
                    Mathf.RoundToInt(verts[i].y * InvCell),
                    Mathf.RoundToInt(verts[i].z * InvCell));
                if (!map.TryGetValue(key, out int g))
                {
                    g = groupCount++;
                    map[key] = g;
                }
                posId[i] = g;
            }
            return posId;
        }

private static int FindRoot(int[] parent, int x)
        {
            while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; }
            return x;
        }

private static Color[] BakeVertexColors(Vector3[] localVerts, Vector3[] localNormals, List<int> tris, bool[] isCloth, Transform[] bones, Transform rig)
        {
            Transform headBone = null, hipBone = null;
            for (int b = 0; b < bones.Length; b++)
            {
                string n = bones[b].name.ToLowerInvariant();
                if (headBone == null && n == "head") headBone = bones[b];
                if (hipBone == null && (n.Contains("hip") || n.Contains("pelvis"))) hipBone = bones[b];
            }
            Vector3 headPos = headBone != null ? rig.InverseTransformPoint(headBone.position) : Vector3.zero;
            Vector3 hipPos = hipBone != null ? rig.InverseTransformPoint(hipBone.position) : new Vector3(0f, 1f, 0f);
            float hipsY = hipPos.y;
            float minY = float.MaxValue;
            for (int i = 0; i < localVerts.Length; i++) if (localVerts[i].y < minY) minY = localVerts[i].y;

            var posId = BuildSpatialGroups(localVerts, out int groupCount);
            var edgeCount = new Dictionary<long, int>(tris.Count);
            var neighbors = new List<int>[groupCount];
            for (int g = 0; g < groupCount; g++) neighbors[g] = new List<int>(6);
            for (int t = 0; t + 2 < tris.Count; t += 3)
            {
                int ga = posId[tris[t]], gb = posId[tris[t + 1]], gc = posId[tris[t + 2]];
                if (ga == gb || gb == gc || ga == gc) continue;
                AddAdjacent(neighbors[ga], gb); AddAdjacent(neighbors[ga], gc);
                AddAdjacent(neighbors[gb], ga); AddAdjacent(neighbors[gb], gc);
                AddAdjacent(neighbors[gc], ga); AddAdjacent(neighbors[gc], gb);
                long e0 = EdgeKey(ga, gb), e1 = EdgeKey(gb, gc), e2 = EdgeKey(gc, ga);
                edgeCount.TryGetValue(e0, out int c0); edgeCount[e0] = c0 + 1;
                edgeCount.TryGetValue(e1, out int c1); edgeCount[e1] = c1 + 1;
                edgeCount.TryGetValue(e2, out int c2); edgeCount[e2] = c2 + 1;
            }
            var edgeRing = new float[groupCount];
            foreach (var pair in edgeCount)
            {
                if (pair.Value == 1)
                {
                    edgeRing[(int)(pair.Key >> 32)] = 1f;
                    edgeRing[(int)(pair.Key & 0xffffffff)] = 1f;
                }
            }
            for (int g = 0; g < groupCount; g++)
            {
                if (edgeRing[g] >= 1f) continue;
                foreach (int nb in neighbors[g])
                {
                    if (edgeRing[nb] >= 1f) { edgeRing[g] = 0.55f; break; }
                }
            }

            var colors = new Color[localVerts.Length];
            for (int i = 0; i < localVerts.Length; i++)
            {
                var v = localVerts[i];
                var n = i < localNormals.Length ? localNormals[i] : Vector3.up;
                float face = headBone != null && v.y > headPos.y - .12f
                    ? Mathf.Clamp01((.16f - Vector3.Distance(v, headPos)) / .06f) : 0f;
                float wind = Mathf.Clamp01((hipsY + .05f - v.y) / 1.1f);
                float ao = .62f + .38f * Mathf.Clamp01(.5f + .5f * n.y);
                // A=裙区布料掩码：shader 据此对裙面贴图做 mip 模糊采样，压掉高频噪点/碎纱细纹。
                // （原 A=羽化仅配合已关闭的 _GauzeFade，改作掩码不影响现有效果）
                float clothMask = Mathf.Clamp01((hipsY + .12f - v.y) / .10f) * (1f - face);
                colors[i] = new Color(face, 0f, ao, clothMask); // G=0：回源版关闭风动位移
            }
            return colors;
        }

        private static void AddAdjacent(List<int> list, int vertex)
        {
            if (!list.Contains(vertex)) list.Add(vertex);
        }

        private static void AccumulateBones(Dictionary<int, float> acc, BoneWeight w, float multiplier)
        {
            AddBone(acc, w.boneIndex0, w.weight0 * multiplier);
            AddBone(acc, w.boneIndex1, w.weight1 * multiplier);
            AddBone(acc, w.boneIndex2, w.weight2 * multiplier);
            AddBone(acc, w.boneIndex3, w.weight3 * multiplier);
        }

        private static void AddBone(Dictionary<int, float> acc, int bone, float weight)
        {
            if (bone < 0 || weight <= 1e-6f) return;
            acc.TryGetValue(bone, out float existing);
            acc[bone] = existing + weight;
        }

        private static BoneWeight TopBones(Dictionary<int, float> acc)
        {
            int b0 = -1, b1 = -1, b2 = -1, b3 = -1;
            float w0 = 0, w1 = 0, w2 = 0, w3 = 0;
            foreach (var pair in acc)
            {
                if (pair.Value > w0) { b3 = b2; w3 = w2; b2 = b1; w2 = w1; b1 = b0; w1 = w0; b0 = pair.Key; w0 = pair.Value; }
                else if (pair.Value > w1) { b3 = b2; w3 = w2; b2 = b1; w2 = w1; b1 = pair.Key; w1 = pair.Value; }
                else if (pair.Value > w2) { b3 = b2; w3 = w2; b2 = pair.Key; w2 = pair.Value; }
                else if (pair.Value > w3) { b3 = pair.Key; w3 = pair.Value; }
            }
            float sum = w0 + w1 + w2 + w3;
            if (sum <= 0) return new BoneWeight { boneIndex0 = 0, weight0 = 1f };
            var result = new BoneWeight { boneIndex0 = b0, weight0 = w0 / sum };
            if (b1 >= 0) { result.boneIndex1 = b1; result.weight1 = w1 / sum; }
            if (b2 >= 0) { result.boneIndex2 = b2; result.weight2 = w2 / sum; }
            if (b3 >= 0) { result.boneIndex3 = b3; result.weight3 = w3 / sum; }
            return result;
        }

        private static Material GetSkinMaterial(Material objMaterial)
        {
            var dsShader = Shader.Find("Lunhui/GuofengDoubleSided");
            if (dsShader == null)
            {
                Debug.LogWarning("双面着色器缺失，使用 OBJ 自带材质（可能出现黑面）。");
                return objMaterial;
            }
            string matPath = GeneratedFolder + "/Materials/guofeng_skin.mat";
            var skinMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (skinMat == null)
            {
                skinMat = new Material(dsShader) { name = "guofeng_skin" };
                if (!Directory.Exists(GeneratedFolder + "/Materials")) Directory.CreateDirectory(GeneratedFolder + "/Materials");
                AssetDatabase.CreateAsset(skinMat, matPath);
            }
            else skinMat.shader = dsShader;
            // 薄纱层是单层面片：Cull Back 会剔掉背面形成成片漏缝，透过缝隙看到暗色内层 =
            // 真机"黑色裂纹网"。改为双面渲染（Cull Off）从根上消除；穿插/权重均不变。
            skinMat.SetFloat("_CullMode", 0f);
            skinMat.SetFloat("_DebugMode", 4f);
            EditorUtility.SetDirty(skinMat);
            // 优先用重展 UV 配套的贴图（Repeat 环绕），否则退回 OBJ 自带贴图。
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(SourceTexPath);
            if (tex == null)
            {
                tex = objMaterial != null ? objMaterial.mainTexture as Texture2D : null;
                if (tex == null)
                {
                    string texPath = FindTexture();
                    if (texPath != null) tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                }
            }
            if (tex != null) skinMat.mainTexture = tex;
            return skinMat;
        }

        private static void UnionGroups(int[] parent, int a, int b)
        {
            int ra = FindRoot(parent, a), rb = FindRoot(parent, b);
            if (ra != rb) parent[rb] = ra;
        }

        private static long EdgeKey(int a, int b)
        {
            int lo = a < b ? a : b, hi = a < b ? b : a;
            return ((long)lo << 32) | (uint)hi;
        }

        // 按空间连通性移除下半身孤立小碎片（< minTris 面），避免薄纱悬空碎渣；保护头部发饰与五官。
        private static List<int> RemoveSmallFragments(Vector3[] verts, List<int> tris, float maxFragmentY, int minTris)
        {
            var posId = BuildSpatialGroups(verts, out int groupCount);
            var parent = new int[groupCount];
            for (int g = 0; g < groupCount; g++) parent[g] = g;
            for (int t = 0; t + 2 < tris.Count; t += 3)
            {
                int ga = posId[tris[t]], gb = posId[tris[t + 1]], gc = posId[tris[t + 2]];
                UnionGroups(parent, ga, gb);
                UnionGroups(parent, gb, gc);
            }
            var triCount = new int[groupCount];
            var compMaxY = new float[groupCount];
            for (int g = 0; g < groupCount; g++) compMaxY[g] = float.MinValue;
            for (int t = 0; t + 2 < tris.Count; t += 3)
            {
                int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                int root = FindRoot(parent, posId[a]);
                triCount[root]++;
                float y = Mathf.Max(verts[a].y, Mathf.Max(verts[b].y, verts[c].y));
                if (y > compMaxY[root]) compMaxY[root] = y;
            }
            var kept = new List<int>(tris.Count);
            for (int t = 0; t + 2 < tris.Count; t += 3)
            {
                int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                int root = FindRoot(parent, posId[a]);
                if (triCount[root] < minTris && compMaxY[root] <= maxFragmentY) continue;
                kept.Add(a); kept.Add(b); kept.Add(c);
            }
            return kept;
        }

        // 布料区空间 Laplacian 平滑：按空间位置组同步位移，消除薄纱褶皱棱角且不撕裂 UV 接缝。
        // 贴图 UV 岛间深色填充扩张：把岛边缘颜色 BFS 扩散进深色背景（≤maxRadius 像素），
        // 消除 bilinear/mip 采样在岛边界混入的深色细线（真机近景"裂纹"）。
        private static void DilateTextureEdges(string path, int maxRadius)
        {
            var bmp = new System.Drawing.Bitmap(System.IO.Path.GetFullPath(path));
            int W = bmp.Width, H = bmp.Height;
            var rect = new System.Drawing.Rectangle(0, 0, W, H);
            var data = bmp.LockBits(rect, System.Drawing.Imaging.ImageLockMode.ReadWrite, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            int stride = data.Stride;
            var buf = new byte[Math.Abs(stride) * H];
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0, buf, 0, buf.Length);
            var isDark = new bool[W * H];
            int darkCount = 0;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * stride + x * 4;
                    if (buf[i] < 10 && buf[i + 1] < 10 && buf[i + 2] < 10) { isDark[y * W + x] = true; darkCount++; }
                }
            Debug.Log("GUOFENG_TEXDILATE dark%=" + (100f * darkCount / (W * H)).ToString("F2"));
            if (darkCount > 0)
            {
                var dist = new int[W * H];
                var filled = new bool[W * H];
                var q = new System.Collections.Generic.Queue<(int x, int y)>();
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        int idx = y * W + x;
                        if (!isDark[idx]) continue;
                        bool edge = false;
                        for (int dy = -1; dy <= 1 && !edge; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int nx = x + dx, ny = y + dy;
                                if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                                if (!isDark[ny * W + nx]) { edge = true; break; }
                            }
                        if (edge) { q.Enqueue((x, y)); dist[idx] = 0; filled[idx] = true; }
                    }
                while (q.Count > 0)
                {
                    var (x, y) = q.Dequeue();
                    int idx = y * W + x;
                    if (isDark[idx])
                    {
                        int sr = 0, sg = 0, sb = 0, n = 0;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int nx = x + dx, ny = y + dy;
                                if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                                int nidx = ny * W + nx;
                                if (isDark[nidx] && !filled[nidx]) continue;
                                int i2 = ny * stride + nx * 4;
                                sr += buf[i2 + 2]; sg += buf[i2 + 1]; sb += buf[i2]; n++;
                            }
                        if (n > 0)
                        {
                            int i = y * stride + x * 4;
                            buf[i] = (byte)(sb / n); buf[i + 1] = (byte)(sg / n); buf[i + 2] = (byte)(sr / n);
                        }
                    }
                    if (dist[idx] >= maxRadius) continue;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                            int nidx = ny * W + nx;
                            if (isDark[nidx] && !filled[nidx] && dist[nidx] == 0)
                            {
                                dist[nidx] = dist[idx] + 1;
                                filled[nidx] = true;
                                q.Enqueue((nx, ny));
                            }
                        }
                }
            }
            System.Runtime.InteropServices.Marshal.Copy(buf, 0, data.Scan0, buf.Length);
            bmp.UnlockBits(data);
            string tmp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "guofeng_tex_dilated.png");
            bmp.Save(tmp, System.Drawing.Imaging.ImageFormat.Png);
            bmp.Dispose();
            System.IO.File.Copy(tmp, System.IO.Path.GetFullPath(path), true);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        // 皮肤色区域的轻量去噪（3 轮 3x3 均值，仅皮肤像素参与平均）：
        // 贴图皮肤上的极细高对比笔触在移动端近景成"裂纹"细线，轻模糊可抹平而不伤设计。
        private static void WeldSplitVertexWeights(Vector3[] verts, BoneWeight[] weights)
        {
            const float q = 10000f;
            var groups = new Dictionary<(int, int, int), List<int>>();
            for (int i = 0; i < verts.Length; i++)
            {
                var key = (Mathf.RoundToInt(verts[i].x * q), Mathf.RoundToInt(verts[i].y * q), Mathf.RoundToInt(verts[i].z * q));
                if (!groups.TryGetValue(key, out var list)) { list = new List<int>(2); groups[key] = list; }
                list.Add(i);
            }
            int weldedGroups = 0;
            foreach (var kv in groups)
            {
                var idx = kv.Value;
                if (idx.Count < 2) continue;
                var acc = new Dictionary<int, float>();
                foreach (int i in idx)
                {
                    var w = weights[i];
                    if (w.weight0 > 1e-4f) acc[w.boneIndex0] = (acc.TryGetValue(w.boneIndex0, out var p0) ? p0 : 0f) + w.weight0;
                    if (w.weight1 > 1e-4f) acc[w.boneIndex1] = (acc.TryGetValue(w.boneIndex1, out var p1) ? p1 : 0f) + w.weight1;
                    if (w.weight2 > 1e-4f) acc[w.boneIndex2] = (acc.TryGetValue(w.boneIndex2, out var p2) ? p2 : 0f) + w.weight2;
                    if (w.weight3 > 1e-4f) acc[w.boneIndex3] = (acc.TryGetValue(w.boneIndex3, out var p3) ? p3 : 0f) + w.weight3;
                }
                var top = new List<KeyValuePair<int, float>>(acc);
                top.Sort((a2, b2) => b2.Value.CompareTo(a2.Value));
                float sum = 0f;
                for (int t = 0; t < top.Count && t < 4; t++) sum += top[t].Value;
                if (sum < 1e-5f) continue;
                var nw = new BoneWeight();
                if (top.Count > 0) { nw.boneIndex0 = top[0].Key; nw.weight0 = top[0].Value / sum; }
                if (top.Count > 1) { nw.boneIndex1 = top[1].Key; nw.weight1 = top[1].Value / sum; }
                if (top.Count > 2) { nw.boneIndex2 = top[2].Key; nw.weight2 = top[2].Value / sum; }
                if (top.Count > 3) { nw.boneIndex3 = top[3].Key; nw.weight3 = top[3].Value / sum; }
                foreach (int i in idx) weights[i] = nw;
                weldedGroups++;
            }
            Debug.Log("GUOFENG_WEIGHTWELD groups=" + weldedGroups + " uniquePos=" + groups.Count);
        }

        // 高度区间内顶点的法线邻域平均（1cm 空间格、27 邻域、多轮迭代），区域外不动。
        private static void SmoothRegionNormals(Vector3[] normals, Vector3[] verts, float yMin, float yMax, int iterations)
        {
            const float cell = .01f;
            var grid = new Dictionary<Vector3Int, List<int>>();
            var inRegion = new List<int>();
            for (int i = 0; i < verts.Length; i++)
            {
                float y = verts[i].y;
                if (y < yMin || y > yMax) continue;
                var key = new Vector3Int(
                    Mathf.RoundToInt(verts[i].x / cell),
                    Mathf.RoundToInt(verts[i].y / cell),
                    Mathf.RoundToInt(verts[i].z / cell));
                if (!grid.TryGetValue(key, out var list)) { list = new List<int>(4); grid[key] = list; }
                list.Add(i);
                inRegion.Add(i);
            }
            if (inRegion.Count == 0) return;
            var snapped = new Vector3[normals.Length];
            for (int iter = 0; iter < iterations; iter++)
            {
                Array.Copy(normals, snapped, normals.Length);
                foreach (int i in inRegion)
                {
                    var key = new Vector3Int(
                        Mathf.RoundToInt(verts[i].x / cell),
                        Mathf.RoundToInt(verts[i].y / cell),
                        Mathf.RoundToInt(verts[i].z / cell));
                    Vector3 sum = Vector3.zero; int n = 0;
                    for (int dx = -1; dx <= 1; dx++)
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dz = -1; dz <= 1; dz++)
                            {
                                if (!grid.TryGetValue(new Vector3Int(key.x + dx, key.y + dy, key.z + dz), out var list)) continue;
                                foreach (int j in list) { sum += snapped[j]; n++; }
                            }
                    if (n > 0)
                    {
                        Vector3 avg = sum / n;
                        if (avg.sqrMagnitude > 1e-8f) normals[i] = avg.normalized;
                    }
                }
            }
        }

        private static void ExportMeshData(Mesh mesh)
        {
            string dataPath = ResourcesFolder + "/guofeng_mesh.bytes";
            if (!Directory.Exists(ResourcesFolder)) Directory.CreateDirectory(ResourcesFolder);
            var verts = mesh.vertices;
            var normals = mesh.normals;
            var uvs = mesh.uv;
            var colors = mesh.colors;
            var weights = mesh.boneWeights;
            var bindposes = mesh.bindposes;
            var tris = mesh.triangles;
            using (var stream = File.Create(dataPath))
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(new[] { 'G', 'F', 'M', '1' });
                writer.Write(verts.Length);
                writer.Write(bindposes.Length);
                writer.Write(tris.Length);
                foreach (var t in tris) writer.Write(t);
                foreach (var v in verts) { writer.Write(v.x); writer.Write(v.y); writer.Write(v.z); }
                foreach (var n in normals) { writer.Write(n.x); writer.Write(n.y); writer.Write(n.z); }
                foreach (var uv in uvs) { writer.Write(uv.x); writer.Write(uv.y); }
                for (int i = 0; i < verts.Length; i++)
                {
                    Color c = i < colors.Length ? colors[i] : Color.black;
                    writer.Write(c.r); writer.Write(c.g); writer.Write(c.b); writer.Write(c.a);
                }
                foreach (var bw in weights)
                {
                    writer.Write(bw.boneIndex0); writer.Write(bw.boneIndex1);
                    writer.Write(bw.boneIndex2); writer.Write(bw.boneIndex3);
                    writer.Write(bw.weight0); writer.Write(bw.weight1);
                    writer.Write(bw.weight2); writer.Write(bw.weight3);
                }
                foreach (var m in bindposes)
                    for (int i = 0; i < 16; i++) writer.Write(m[i]);
            }
            AssetDatabase.ImportAsset(dataPath);
            Debug.Log("GUOFENG_MESH exported: verts=" + verts.Length + " tris=" + (tris.Length / 3) + " -> " + dataPath);
        }

        private static Mesh PersistMesh(Mesh mesh, string key)
        {
            string path = GeneratedFolder + "/Meshes/" + key + ".asset";
            // CopySerialized 无法扩容网格顶点缓冲（3456→7695 静默失败，资产保持旧网格）；
            // 一律删旧建新。prefab 在同流程稍后保存，引用新 GUID 安全。
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            AssetDatabase.SaveAssets();
            return mesh;
        }

        [MenuItem("Lunhui/Verify Guofeng Model")]
        public static void VerifyRuntime()
        {
            var prefab = Resources.Load<GameObject>("Art/GuofengModel/guofeng_model");
            if (prefab == null)
            {
                Debug.LogError("VERIFY_GUOFENG failed: Resources 加载不到 Art/GuofengModel/guofeng_model。");
                return;
            }
            var host = new GameObject("GuofengVerify");
            var model = UnityEngine.Object.Instantiate(prefab, host.transform);
            var animator = model.GetComponentInChildren<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isValid || animator.runtimeAnimatorController == null)
            {
                Debug.LogError("VERIFY_GUOFENG failed: Animator/Avatar/Controller 不完整。");
                UnityEngine.Object.DestroyImmediate(host);
                return;
            }
            animator.Rebind();
            animator.Update(0);
            animator.SetFloat("MoveSpeed", 1f);
            animator.Update(.5f);
            bool locomotion = animator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion");
            var foot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            Quaternion before = foot.localRotation;
            animator.Update(.18f);
            bool footAnimates = Quaternion.Angle(before, foot.localRotation) > .2f;
            animator.CrossFadeInFixedTime("Attack", .05f, 0, 0);
            animator.Update(.3f);
            bool attack = animator.GetCurrentAnimatorStateInfo(0).IsName("Attack");
            Debug.Log("VERIFY_GUOFENG: locomotion=" + locomotion + " footAnim=" + footAnimates + " attack=" + attack +
                (locomotion && footAnimates && attack ? " — 古风仙子动画验证通过" : " — 验证失败"));
            UnityEngine.Object.DestroyImmediate(host);
        }

        private static void ValidatePrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                Debug.LogError("古风预制体生成失败: " + PrefabPath);
                return;
            }
            var animator = prefab.GetComponentInChildren<Animator>(true);
            bool avatarOk = animator != null && animator.avatar != null && animator.avatar.isValid;
            bool controllerOk = animator != null && animator.runtimeAnimatorController != null;
            Debug.Log("GUOFENG_ART validation: prefab=" + (prefab != null) + " animator=" + (animator != null) +
                " avatar=" + avatarOk + " controller=" + controllerOk +
                (avatarOk && controllerOk ? " — 古风仙子动画链路就绪" : " — 校验失败，请检查上方日志。"));
        }

        private static string FindTexture()
        {
            foreach (string extension in new[] { ".png", ".jpg", ".jpeg" })
            {
                string path = "Assets/_Game/Art/GuofengSources/guofeng_tex" + extension;
                if (File.Exists(path)) return path;
            }
            return null;
        }
    }
}
