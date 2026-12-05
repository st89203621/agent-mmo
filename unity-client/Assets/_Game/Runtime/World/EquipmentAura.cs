using System.Collections.Generic;
using UnityEngine;

namespace Lunhui
{
    /// <summary>
    /// 主角身上随装备品质变化的常驻光效：脚下品质光环 + 环绕光点；穿戴或更换时
    /// 播放一次品质色爆发。装备页的槽位闪光只在 UI 上，角色身上看不到穿戴结果。
    /// </summary>
    public sealed class EquipmentAura : MonoBehaviour
    {
        private const int Segments = 48;
        private const float RingRadius = .95f;
        private static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        private sealed class Ring
        {
            public Transform Root;
            public Material Material;
            public float Spin, BaseAlpha, WhiteMix;
        }

        private readonly List<Ring> rings = new List<Ring>();
        private ParticleSystem motes, burst;
        private Color color = Color.white;
        private float strength, flashAt = -10f, clock;

        public void SetLoadout(int quality, int enhance)
        {
            if (quality <= 0)
            {
                strength = 0f;
                foreach (var ring in rings) ring.Root.gameObject.SetActive(false);
                if (motes != null) motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                return;
            }
            color = InventoryState.QualityColor(quality);
            strength = Mathf.Clamp(.55f + .1f * quality + .03f * enhance, .55f, 1f);
            if (rings.Count == 0) Build();
            foreach (var ring in rings) ring.Root.gameObject.SetActive(true);
            var main = motes.main;
            main.startColor = color;
            motes.Play();
        }

        /// <summary>穿戴/更换瞬间：品质色星屑自下而上爆开，脚下光环瞬间放大。</summary>
        public void Flash(int quality)
        {
            if (quality <= 0) return;
            if (rings.Count == 0) Build();
            flashAt = clock;
            var main = burst.main;
            main.startColor = InventoryState.QualityColor(quality);
            burst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            burst.Play();
        }

        private void Build()
        {
            rings.Add(BuildRing("Equipment ring outer", RingRadius, .2f, 1f, 1f, 0f));
            rings.Add(BuildRing("Equipment ring core", RingRadius, .05f, 1f, 1f, .7f));
            rings.Add(BuildRing("Equipment ring inner", RingRadius * .56f, .11f, -1.7f, .7f, .15f));
            motes = BuildParticles("Equipment motes", false);
            burst = BuildParticles("Equipment flash", true);
        }

        private Ring BuildRing(string objectName, float radius, float width, float spin, float baseAlpha, float whiteMix)
        {
            var host = new GameObject(objectName);
            host.transform.SetParent(transform, false);
            host.transform.localPosition = new Vector3(0f, .08f, 0f);
            host.AddComponent<MeshFilter>().sharedMesh = BuildRingMesh(radius, width);
            var renderer = host.AddComponent<MeshRenderer>();
            // Sprites/Default 自带 Cull Off 与预乘 alpha，在奶油色亮地面上比加色混合看得清。
            var material = new Material(Shader.Find("Sprites/Default")) { name = objectName + " material" };
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return new Ring { Root = host.transform, Material = material, Spin = spin, BaseAlpha = baseAlpha, WhiteMix = whiteMix };
        }

        private static Mesh BuildRingMesh(float radius, float width)
        {
            var vertices = new Vector3[Segments * 3];
            var colors = new Color[Segments * 3];
            var triangles = new int[Segments * 12];
            for (int i = 0; i < Segments; i++)
            {
                float angle = i / (float)Segments * Mathf.PI * 2f;
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                vertices[i * 3] = direction * (radius - width);
                vertices[i * 3 + 1] = direction * radius;
                vertices[i * 3 + 2] = direction * (radius + width);
                colors[i * 3] = new Color(0f, 0f, 0f, 0f);
                colors[i * 3 + 1] = Color.white;
                colors[i * 3 + 2] = new Color(0f, 0f, 0f, 0f);
            }
            int index = 0;
            for (int i = 0; i < Segments; i++)
            {
                int current = i * 3, next = ((i + 1) % Segments) * 3;
                triangles[index++] = current; triangles[index++] = current + 1; triangles[index++] = next + 1;
                triangles[index++] = current; triangles[index++] = next + 1; triangles[index++] = next;
                triangles[index++] = current + 1; triangles[index++] = current + 2; triangles[index++] = next + 2;
                triangles[index++] = current + 1; triangles[index++] = next + 2; triangles[index++] = next + 1;
            }
            var mesh = new Mesh { name = "Equipment ring" };
            mesh.vertices = vertices;
            mesh.colors = colors;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private ParticleSystem BuildParticles(string objectName, bool burstMode)
        {
            var host = new GameObject(objectName);
            host.transform.SetParent(transform, false);
            var system = host.AddComponent<ParticleSystem>();
            var main = system.main;
            main.playOnAwake = false;
            main.loop = !burstMode;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startColor = color;
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Material("star_04");
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var shape = system.shape;
            var emission = system.emission;
            if (burstMode)
            {
                main.duration = .7f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(.35f, .8f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.2f);
                main.startSize = new ParticleSystem.MinMaxCurve(.12f, .28f);
                main.gravityModifier = -.25f;
                main.maxParticles = 80;
                emission.rateOverTime = 0;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0, 60) });
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 28f;
                shape.radius = .45f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
            }
            else
            {
                main.duration = 3f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(.1f, .4f);
                main.startSize = new ParticleSystem.MinMaxCurve(.12f, .24f);
                main.gravityModifier = -.35f;
                main.maxParticles = 40;
                emission.rateOverTime = 14f;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = .8f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
            }
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .25f), new GradientAlphaKey(0f, 1f) });
            var overLife = system.colorOverLifetime;
            overLife.enabled = true;
            overLife.color = gradient;
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return system;
        }

        private static Material Material(string texture)
        {
            if (materials.TryGetValue(texture, out var cached) && cached != null) return cached;
            cached = new Material(Shader.Find("Lunhui/ParticleGlow")) { name = "Aura " + texture };
            cached.mainTexture = Resources.Load<Texture2D>("Art/Vfx/" + texture);
            materials[texture] = cached;
            return cached;
        }

        private void Update()
        {
            if (rings.Count == 0) return;
            clock += Time.deltaTime;
            float pulse = .5f + .5f * Mathf.Sin(clock * 2.2f);
            float flash = Mathf.Clamp01(1f - (clock - flashAt) / .6f);
            float scale = 1f + flash * .8f;
            foreach (var ring in rings)
            {
                if (!ring.Root.gameObject.activeSelf) continue;
                ring.Root.localScale = new Vector3(scale, 1f, scale);
                ring.Root.localRotation = Quaternion.Euler(0f, clock * 60f * ring.Spin, 0f);
                float alpha = Mathf.Clamp01(ring.BaseAlpha * strength * (.8f + .2f * pulse + .5f * flash));
                Color tint = Color.Lerp(color, Color.white, ring.WhiteMix);
                ring.Material.color = new Color(tint.r, tint.g, tint.b, alpha);
            }
        }

        private void OnDestroy()
        {
            foreach (var ring in rings) if (ring.Material != null) Destroy(ring.Material);
        }
    }
}
