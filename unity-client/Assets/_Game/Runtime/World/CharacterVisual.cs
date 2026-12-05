using System.IO;
using UnityEngine;

namespace Lunhui
{
    [DisallowMultipleComponent]
    public sealed class CharacterVisual : MonoBehaviour
    {
        private static readonly int MoveSpeed = Animator.StringToHash("MoveSpeed");
        private GameObject model;
        private Animator animator;
        private Transform head;
        private int career = -1;
        private bool isGuide;
        private bool useFemale;
        private CharacterAppearance appearance;
        public CharacterCustomizer Customizer {get;private set;}
        public void SetAppearance(CharacterAppearance value)
        {
            appearance=value;
            if(model&&!isGuide)
            {
                int wanted = value.ModelStyle == 1 ? 3 : career;
                if (wanted != career) { career = -1; SetCareer(wanted); return; }
                // 古风仙子使用模型自带的脸/发/贴图，不叠加捏脸系统的头发与配件。
                if (career == 3) return;
                if(!Customizer)Customizer=model.AddComponent<CharacterCustomizer>();Customizer.Apply(value);
            }
        }

        public bool HasModel => model != null;
        public Animator Animator => animator;
        /// <summary>World-space anchor used by the appearance editor camera.</summary>
        public Transform Head => head;
        public Vector3 PortraitFocus
        {
            get
            {
                if (head != null) return head.position + transform.up * 0.015f;
                return transform.position + transform.up * 1.95f;
            }
        }
        public Vector3 PortraitForward => transform.TransformDirection(Vector3.forward);
        public void SetFemale(bool female)
        {
            if (useFemale == female) return;
            useFemale = female;
            int previous = Mathf.Max(0, career); career = -1; SetCareer(previous);
        }

        public static CharacterVisual Create(Transform parent, bool guide = false)
        {
            var host = new GameObject(guide ? "Qinghua Character Art" : "Hero Character Art");
            host.transform.SetParent(parent, false);
            var visual = host.AddComponent<CharacterVisual>();
            visual.isGuide = guide;
            visual.SetCareer(0);
            return visual;
        }

        private static Mesh BuildMeshFromData(byte[] data)
        {
            using (var stream = new MemoryStream(data))
            using (var reader = new BinaryReader(stream))
            {
                var magic = reader.ReadChars(4);
                if (magic.Length != 4 || magic[0] != 'G' || magic[3] != '1') return null;
                int vertCount = reader.ReadInt32();
                int boneCount = reader.ReadInt32();
                int indexCount = reader.ReadInt32();
                var tris = new int[indexCount];
                for (int i = 0; i < indexCount; i++) tris[i] = reader.ReadInt32();
                var verts = new Vector3[vertCount];
                for (int i = 0; i < vertCount; i++)
                    verts[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                var normals = new Vector3[vertCount];
                for (int i = 0; i < vertCount; i++)
                    normals[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                var uvs = new Vector2[vertCount];
                for (int i = 0; i < vertCount; i++)
                    uvs[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                var colors = new Color[vertCount];
                for (int i = 0; i < vertCount; i++)
                    colors[i] = new Color(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                var weights = new BoneWeight[vertCount];
                for (int i = 0; i < vertCount; i++)
                    weights[i] = new BoneWeight
                    {
                        boneIndex0 = reader.ReadInt32(), boneIndex1 = reader.ReadInt32(),
                        boneIndex2 = reader.ReadInt32(), boneIndex3 = reader.ReadInt32(),
                        weight0 = reader.ReadSingle(), weight1 = reader.ReadSingle(),
                        weight2 = reader.ReadSingle(), weight3 = reader.ReadSingle()
                    };
                var bindposes = new Matrix4x4[boneCount];
                for (int i = 0; i < boneCount; i++)
                {
                    var m = new Matrix4x4();
                    for (int k = 0; k < 16; k++) m[k] = reader.ReadSingle();
                    bindposes[i] = m;
                }
                var mesh = new Mesh { name = "guofeng_skinned_runtime" };
                mesh.vertices = verts;
                mesh.normals = normals;
                mesh.uv = uvs;
                mesh.colors = colors;
                mesh.boneWeights = weights;
                mesh.bindposes = bindposes;
                mesh.triangles = tris;
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        public void SetCareer(int index)
        {
            index = Mathf.Clamp(index, 0, 3);
            if (model != null && career == index) return;
            GameObject prefab;
            if (index == 3 && !isGuide)
            {
                prefab = Resources.Load<GameObject>("Art/GuofengModel/guofeng_model");
                if (prefab == null)
                {
                    Debug.LogWarning("Guofeng model prefab is missing");
                    return;
                }
            }
            else
            {
                string key = isGuide ? "Guide" : (useFemale ? "Female" : "Career") + index;
                prefab = Resources.Load<GameObject>("Art/Characters/Prefabs/" + key);
                if (prefab == null)
                {
                    Debug.LogWarning("Character art prefab is missing: " + key);
                    return;
                }
            }
            if (model != null)
            {
                model.SetActive(false);
                Destroy(model);
            }
            career = index;
            model = Instantiate(prefab, transform, false);
            guofengSmr = null;
            appliedSpeed = float.NaN;
            if (index == 3)
            {
                // The generated prefab is already framed (2.5 m tall, feet on the
                // ground, facing +Z for the portrait camera); this fallback only
                // normalizes a model dropped into Resources by hand.
                var renderers = model.GetComponentsInChildren<Renderer>(true);
                var bounds = new Bounds();
                bool first = true;
                foreach (var renderer in renderers)
                {
                    if (renderer is ParticleSystemRenderer) continue;
                    if (first) { bounds = renderer.bounds; first = false; }
                    else bounds.Encapsulate(renderer.bounds);
                }
                if (!first)
                {
                    float scale = Mathf.Abs(bounds.size.y - 2.5f) > .05f ? 2.5f / Mathf.Max(.1f, bounds.size.y) : 1f;
                    if (scale != 1f)
                        model.transform.localScale = Vector3.Scale(model.transform.localScale, new Vector3(scale, scale, scale));
                    model.transform.localPosition += new Vector3(0, -(bounds.min.y - model.transform.parent.position.y) * scale, 0);
                }
                // 贴图直接用导入资产：自带 mipmap+Trilinear+aniso（导入设置已配）。
                // 无 mip 的运行时纹理在近景缩小采样时欠采样走样，贴图皮肤区的
                // 极细笔触会干涉成锯齿亮线（真机近景"裂纹"）；编辑器因 mip 过滤而干净。
                // （运行时 Apply(true) 生成 mip 会 SIGSEGV，故不用 bytes 路径。）
                Texture2D tex = Resources.Load<Texture2D>("Art/GuofengModel/guofeng_tex");
                if (tex != null)
                    foreach (var renderer in renderers)
                        foreach (var material in renderer.materials)
                            if (material != null) material.mainTexture = tex;
                // 打包期网格处理会破坏 UV 角点映射：用 Configure 导出的原始网格数据重建。
                var meshData = Resources.Load<TextAsset>("Art/GuofengModel/guofeng_mesh");
                SkinnedMeshRenderer skinned = null;
                foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { skinned = r; break; }
                guofengSmr = skinned;
                if (meshData != null && skinned != null)
                {
                    var rebuilt = BuildMeshFromData(meshData.bytes);
                    if (rebuilt != null) skinned.sharedMesh = rebuilt;
                    // 单面薄纱（Cull Off）的 ShadowCaster 只按单面投射，自阴影在白色
                    // 衣料上出现锯齿状暗线（近景"裂纹"）。关闭自身阴影投射消除。
                    skinned.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                var rebindAnimator2 = model.GetComponentInChildren<Animator>();
                if (rebindAnimator2 != null) rebindAnimator2.Rebind();
            }
            head = null;
            foreach (var child in model.GetComponentsInChildren<Transform>(true))
                if (child.name == "Head") { head = child; break; }
            Customizer=null;
            if(appearance!=null)SetAppearance(appearance);
            animator = model.GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.speed = showcase ? .2f : 1f;
                animator.SetFloat(MoveSpeed, 0);
                if (index == 3)
                {
                    if (animator.runtimeAnimatorController == null)
                        Debug.LogWarning("Guofeng model has no animator controller; rebuild it with Lunhui/Configure Guofeng Model.");
                    if (animator.avatar == null || !animator.avatar.isValid)
                        Debug.LogWarning("Guofeng model avatar is missing or invalid; import the FBX with a Humanoid rig.");
                }
            }
            else if (index == 3)
                Debug.LogWarning("Guofeng model has no Animator. A static mesh cannot animate; rig the FBX as Humanoid and rebuild with Lunhui/Configure Guofeng Model.");
        }

        private static readonly int MoveSpeedProp = Shader.PropertyToID("_MoveSpeed");
        private static readonly int TrailDirProp = Shader.PropertyToID("_TrailDir");
        private const float GuofengMaxAnimMoveSpeed = 0.72f;
        // 动画自身的着地速度（模型缩放 1 时，由 StrideProbe 在 UAL1_Standard.fbx 上量得）：
        // 脚踩地时相对根向后移动的速度就是身体应当前进的速度，随模型缩放线性变化。
        private const float WalkGroundSpeed = .87f, JogGroundSpeed = 4.70f;
        private const float WalkThreshold = .35f, JogThreshold = 1f;
        private const float MinPace = .6f, MaxPace = 1.35f;
        private float pace = 1f;
        private float moveSpeed;
        private bool showcase;
        private MaterialPropertyBlock mpb;
        private SkinnedMeshRenderer guofengSmr;
        private float appliedSpeed = float.NaN;
        private Vector3 appliedForward;
        private bool appliedShowcase;
        // 身体材质 = prefab 自带 Lunhui/GuofengDoubleSided（Cull Off 双面）。
        // 不要换成 Standard：白纱是单层面片，CullBack 会剔背面漏出锯齿裂缝。

        public void SetShowcase(bool on)
        {
            showcase = on;
            ApplyPace();
        }

        /// <summary>播放速率只在走跑状态里跟着步幅走，攻击/翻滚保持原速。</summary>
        private void ApplyPace()
        {
            if (animator == null || stunUntil > 0f) return;
            bool locomotion = animator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion");
            animator.speed = showcase ? .2f : locomotion ? pace : 1f;
        }

        private void Update()
        {
            if (stunUntil > 0f && Time.unscaledTime >= stunUntil)
            {
                stunUntil = 0f;
                ApplyPace();
            }
            if (career == 3 && guofengSmr != null)
            {
                // 待机时速度与朝向都不变，逐帧 SetPropertyBlock 只是无谓的
                // 渲染器数据拷贝；仅在参数变化时上传。
                Vector3 forward = transform.forward;
                if (mpb == null || float.IsNaN(appliedSpeed) || showcase != appliedShowcase ||
                    Mathf.Abs(moveSpeed - appliedSpeed) > .0004f || (forward - appliedForward).sqrMagnitude > 1e-8f)
                {
                    if (mpb == null) mpb = new MaterialPropertyBlock();
                    mpb.SetFloat(MoveSpeedProp, showcase ? 0f : Mathf.Clamp01(moveSpeed));
                    mpb.SetVector(TrailDirProp, forward);
                    guofengSmr.SetPropertyBlock(mpb);
                    appliedSpeed = moveSpeed; appliedForward = forward; appliedShowcase = showcase;
                }
            }
            moveSpeed = Mathf.MoveTowards(moveSpeed, 0f, Time.deltaTime * 2.5f);
        }

        public void Move(float speed, float worldSpeed = 0f)
        {
            moveSpeed = speed;
            if (animator == null) return;
            if (worldSpeed > 0f)
            {
                // 按动画自身的着地速度选 clip 并调播放速率，脚踩地时不再打滑。
                // 混合树里走/跑两个 clip 周期不同，混着播腿会重影，所以只取其中一个。
                float scale = animator.transform.lossyScale.x;
                float walk = WalkGroundSpeed * scale, jog = JogGroundSpeed * scale;
                bool jogClip = worldSpeed >= (walk + jog) * .5f;
                pace = Mathf.Clamp(worldSpeed / (jogClip ? jog : walk), MinPace, MaxPace);
                animator.SetFloat(MoveSpeed, jogClip ? JogThreshold : WalkThreshold, .13f, Time.deltaTime);
            }
            else
            {
                pace = 1f;
                animator.SetFloat(MoveSpeed, Mathf.Clamp(speed, 0f, career == 3 ? GuofengMaxAnimMoveSpeed : 1f), .13f, Time.deltaTime);
            }
            ApplyPace();
        }

        public void PerformAction(string action)
        {
            if (animator == null || isGuide) return;
            string state = action == "dodge" || action == "dash" ? "Roll" :
                action == "skill" || action == "ultimate" ? "Skill" : "Attack";
            animator.CrossFadeInFixedTime(state, 0.08f, 0, 0);
        }

        private float stunUntil;

        /// <summary>受击硬直：动画短暂冻结，结束后回到当前应有的播放速度。</summary>
        public void HitStun(float seconds)
        {
            if (animator == null || seconds <= 0f) return;
            stunUntil = Time.unscaledTime + seconds;
            animator.speed = 0f;
        }
    }
}
