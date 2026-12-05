using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Lunhui.Prototype
{
    /// <summary>
    /// 测量角色混合树各 clip 的脚步速度（m/s）：脚着地时相对根向后移动的速度就是
    /// 身体应当前进的速度。世界移动速度与它不一致就是滑步。
    /// 采样必须在 clip 所属的那个 FBX 实例上做：AnimationMode 按 clip 的绑定路径
    /// （Armature/...）写入，路径对不上就静默不动，测出来全是 0。
    /// </summary>
    public static class StrideProbe
    {
        private const string ControllerPath = "Assets/_Game/Art/CharacterGenerated/Character.controller";
        private const string RigPath = "Assets/_Game/Art/CharacterSources/Animations/UAL1_Standard.fbx";

        [MenuItem("Lunhui/Probe Stride")]
        public static void Run()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null) { Debug.LogError("STRIDE controller missing: " + ControllerPath); Finish(); return; }

            var clips = new List<AnimationClip>();
            foreach (var layer in controller.layers)
                foreach (var child in layer.stateMachine.states)
                    Collect(child.state, clips);

            var rig = AssetDatabase.LoadAssetAtPath<GameObject>(RigPath);
            if (rig == null) { Debug.LogError("STRIDE rig missing: " + RigPath); Finish(); return; }
            var instance = Object.Instantiate(rig);
            var animator = instance.GetComponentInChildren<Animator>();
            Transform root = animator != null ? animator.transform : instance.transform;
            Transform leftFoot = animator != null ? animator.GetBoneTransform(HumanBodyBones.LeftFoot) : null;
            Transform rightFoot = animator != null ? animator.GetBoneTransform(HumanBodyBones.RightFoot) : null;
            if (leftFoot == null || rightFoot == null) FindFeet(instance, ref leftFoot, ref rightFoot);
            if (leftFoot == null || rightFoot == null)
            {
                Debug.LogError("STRIDE no foot bones on " + RigPath);
                Object.DestroyImmediate(instance); Finish(); return;
            }
            Debug.Log("STRIDE rig root=" + root.name + " left=" + leftFoot.name + " right=" + rightFoot.name);

            AnimationMode.StartAnimationMode();
            foreach (var clip in clips)
            {
                if (clip == null || clip.length <= 0f) continue;
                const int frames = 160;
                var left = new Vector3[frames + 1];
                var right = new Vector3[frames + 1];
                for (int f = 0; f <= frames; f++)
                {
                    AnimationMode.SampleAnimationClip(instance, clip, clip.length * f / frames);
                    left[f] = leftFoot.position - root.position;
                    right[f] = rightFoot.position - root.position;
                }
                float dt = clip.length / frames;
                Debug.Log("STRIDE clip=" + clip.name + " length=" + clip.length.ToString("F3") +
                          " left=" + GroundSpeed(left, dt).ToString("F3") +
                          " right=" + GroundSpeed(right, dt).ToString("F3") +
                          " stride=" + (Stride(left) + Stride(right)).ToString("F3"));
            }
            AnimationMode.StopAnimationMode();
            Object.DestroyImmediate(instance);
            ProbeGuofeng(clips);
            Finish();
        }

        /// <summary>古风模型复用同一套 clip，但骨架与源 FBX 不是同一个 prefab：
        /// 采样若能驱动脚骨就直接量它的着地速度，量不到就只报髋高用于换算比例。</summary>
        private static void ProbeGuofeng(List<AnimationClip> clips)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Resources/Art/GuofengModel/guofeng_model.prefab");
            if (prefab == null) { Debug.Log("STRIDE guofeng prefab missing"); return; }
            var instance = Object.Instantiate(prefab);
            var animator = instance.GetComponentInChildren<Animator>();
            if (animator == null) { Debug.Log("STRIDE guofeng has no animator"); Object.DestroyImmediate(instance); return; }
            Transform root = animator.transform;
            Transform leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Debug.Log("STRIDE guofeng hipsY=" + (hips ? hips.position.y.ToString("F3") : "?") +
                      " footY=" + (leftFoot ? leftFoot.position.y.ToString("F3") : "?") +
                      " scale=" + root.lossyScale.ToString("F3"));
            if (leftFoot == null || rightFoot == null) { Object.DestroyImmediate(instance); return; }

            AnimationMode.StartAnimationMode();
            foreach (var clip in clips)
            {
                if (clip == null || clip.length <= 0f || !clip.name.Contains("Loop")) continue;
                const int frames = 160;
                var left = new Vector3[frames + 1];
                var right = new Vector3[frames + 1];
                for (int f = 0; f <= frames; f++)
                {
                    AnimationMode.SampleAnimationClip(instance, clip, clip.length * f / frames);
                    left[f] = leftFoot.position - root.position;
                    right[f] = rightFoot.position - root.position;
                }
                float dt = clip.length / frames;
                Debug.Log("STRIDE guofeng clip=" + clip.name + " left=" + GroundSpeed(left, dt).ToString("F3") +
                          " right=" + GroundSpeed(right, dt).ToString("F3") + " stride=" + (Stride(left) + Stride(right)).ToString("F3"));
                if (clip.name.Contains("Jog") || clip.name.Contains("Walk"))
                {
                    var trace = new System.Text.StringBuilder("STRIDE trace " + clip.name + " left(y,z):");
                    for (int f = 0; f <= frames; f += 8) trace.Append(" " + f + ":" + left[f].y.ToString("F2") + "/" + left[f].z.ToString("F2"));
                    Debug.Log(trace.ToString());
                }
            }
            AnimationMode.StopAnimationMode();
            Object.DestroyImmediate(instance);
        }

        private static void FindFeet(GameObject instance, ref Transform left, ref Transform right)
        {
            foreach (var bone in instance.GetComponentsInChildren<Transform>(true))
            {
                string name = bone.name.ToLowerInvariant();
                if (!name.Contains("foot")) continue;
                if (name.Contains("left") || name.EndsWith("_l") || name.StartsWith("l_")) left = bone;
                else if (name.Contains("right") || name.EndsWith("_r") || name.StartsWith("r_")) right = bone;
            }
        }

        // 着地段 = 脚处于整个周期低位的那一段；这段里脚相对根向后的速度就是身体应当
        // 前进的速度。摆动段脚也在动但方向相反且更快（走路时约 2 倍），所以必须先用
        // 高度筛掉摆动段，再取速度中位数；直接取极值点会被摆动段带偏。
        private static float GroundSpeed(Vector3[] samples, float dt)
        {
            float minY = float.MaxValue, maxY = float.MinValue;
            foreach (var sample in samples) { if (sample.y < minY) minY = sample.y; if (sample.y > maxY) maxY = sample.y; }
            float limit = (minY + maxY) * .5f;
            var speeds = new List<float>();
            for (int i = 0; i < samples.Length - 1; i++)
            {
                if (samples[i].y > limit || samples[i + 1].y > limit) continue;
                speeds.Add(Mathf.Abs(samples[i + 1].z - samples[i].z) / dt);
            }
            if (speeds.Count == 0) return 0f;
            speeds.Sort();
            return speeds[speeds.Count / 2];
        }

        private static float Stride(Vector3[] samples)
        {
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < samples.Length; i++)
            {
                float forward = samples[i].z;
                if (forward < min) min = forward;
                if (forward > max) max = forward;
            }
            return max - min;
        }

        private static void Collect(AnimatorState state, List<AnimationClip> clips)
        {
            if (state == null) return;
            if (state.motion is AnimationClip clip) { clips.Add(clip); return; }
            if (state.motion is BlendTree tree)
                foreach (var child in tree.children) if (child.motion is AnimationClip c) clips.Add(c);
        }

        private static void Finish()
        {
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
    }
}
