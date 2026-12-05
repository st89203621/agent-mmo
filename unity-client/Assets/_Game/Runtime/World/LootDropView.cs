using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lunhui
{
    /// <summary>离线掉落物：品质色光柱 + 地面光环 + 3 米磁吸拾取。材质只用 Unlit/Color，不新增 shader。</summary>
    public sealed class LootDropView : MonoBehaviour
    {
        private sealed class Drop
        {
            public Transform Root;
            public Material Material;
            public EquipItem Item;
            public Color Color;
            public float Age;
            public float Retry;
            public float Fly;
        }

        private const float MagnetRange = 3f;
        private const float CollectRange = .7f;
        private const float FlySeconds = .22f;
        private const float Lifetime = 120f;

        private readonly List<Drop> drops = new List<Drop>();
        private PrototypeWorld world;
        private Func<EquipItem, bool> collected;
        private CombatEffects effects;

        public int Count => drops.Count;

        public void Bind(PrototypeWorld owner, Func<EquipItem, bool> onCollect, CombatEffects combatEffects = null)
        {
            world = owner;
            collected = onCollect;
            effects = combatEffects;
        }

        public void Spawn(Vector3 position, EquipItem item)
        {
            if (item == null) return;
            Color color = InventoryState.QualityColor(item.Quality);
            var material = new Material(Shader.Find("Unlit/Color")) { name = "Loot " + item.Quality, color = color };
            var root = new GameObject("Loot " + InventoryState.Name(item)).transform;
            root.SetParent(transform, false);
            root.position = new Vector3(position.x, position.y + .35f, position.z);

            var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orb.transform.SetParent(root, false);
            orb.transform.localScale = Vector3.one * .32f;
            Destroy(orb.GetComponent<Collider>());
            orb.GetComponent<MeshRenderer>().sharedMaterial = material;

            // 品质越高光柱越高，远处也能一眼看出值不值得跑过去。
            float height = .9f + item.Quality * .28f;
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.transform.SetParent(root, false);
            beam.transform.localScale = new Vector3(.07f, height, .07f);
            beam.transform.localPosition = new Vector3(0, height + .1f, 0);
            Destroy(beam.GetComponent<Collider>());
            beam.GetComponent<MeshRenderer>().sharedMaterial = material;

            drops.Add(new Drop { Root = root, Material = material, Item = item, Color = color });
            effects?.Loot(new Vector3(position.x, .16f, position.z), color);
        }

        public void Clear()
        {
            for (int i = drops.Count - 1; i >= 0; i--) Remove(i);
        }

        private void Update()
        {
            if (world == null || drops.Count == 0) return;
            Vector3 hero = world.HeroGroundPosition + Vector3.up * .6f;
            for (int i = drops.Count - 1; i >= 0; i--)
            {
                Drop drop = drops[i];
                drop.Age += Time.deltaTime;
                if (drop.Fly > 0f)
                {
                    // 拾取飞入：吸到主角胸前再消失，避免"凭空不见"。
                    drop.Fly -= Time.deltaTime;
                    float t = 1f - Mathf.Clamp01(drop.Fly / FlySeconds);
                    drop.Root.position = Vector3.Lerp(drop.Root.position, hero + Vector3.up * .6f, t);
                    drop.Root.localScale = Vector3.one * Mathf.Lerp(1f, .25f, t);
                    if (drop.Fly <= 0f) Remove(i);
                    continue;
                }
                drop.Root.Rotate(Vector3.up, 90f * Time.deltaTime);
                if (drop.Retry > 0f) { drop.Retry -= Time.deltaTime; continue; }
                Vector3 position = drop.Root.position;
                float distance = Vector3.Distance(new Vector3(position.x, hero.y, position.z), hero);
                if (distance < MagnetRange)
                {
                    drop.Root.position = Vector3.MoveTowards(position, hero, Time.deltaTime * 9f);
                    if (Vector3.Distance(drop.Root.position, hero) < CollectRange)
                    {
                        if (collected == null || collected(drop.Item))
                        {
                            effects?.Loot(hero, drop.Color);
                            drop.Fly = FlySeconds;
                        }
                        else drop.Retry = 2.5f;
                    }
                    continue;
                }
                if (drop.Age > Lifetime) Remove(i);
            }
        }

        private void Remove(int index)
        {
            Drop drop = drops[index];
            drops.RemoveAt(index);
            if (drop.Root) Destroy(drop.Root.gameObject);
            if (drop.Material) Destroy(drop.Material);
        }

        private void OnDestroy() => Clear();
    }
}
