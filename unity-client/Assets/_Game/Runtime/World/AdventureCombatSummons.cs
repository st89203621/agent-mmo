using System.Collections.Generic;
using UnityEngine;

namespace Lunhui
{
    public partial class AdventureCombat
    {
        private const int SummonerAliveLimit = 2;
        private const int SummonAliveLimit = 4;
        private const float SummonInterval = 8f;
        private static readonly Color summonPurple = new Color(.78f, .58f, .95f);
        private static readonly Color shieldBlue = new Color(.5f, .85f, 1f);
        private static readonly int summonColorId = Shader.PropertyToID("_Color");
        private static readonly int summonBaseColorId = Shader.PropertyToID("_BaseColor");

        private sealed class EnemyShield
        {
            public float Remaining;
            public float RegenAt;
            public GameObject Halo;
        }

        private readonly Dictionary<Enemy, EnemyShield> enemyShields = new Dictionary<Enemy, EnemyShield>();
        private readonly Dictionary<Enemy, float> summonTimers = new Dictionary<Enemy, float>();
        private readonly HashSet<Enemy> summonFlags = new HashSet<Enemy>();
        private readonly HashSet<Enemy> bossPhase = new HashSet<Enemy>();
        private MaterialPropertyBlock summonTintBlock;
        private Material shieldMaterial;
        private bool spawningSummon;

        internal void EnsureOfflineCombatAudio(Transform parent)
        {
            if (online != null) return;
            CombatAudio.Ensure(parent);
        }

        private bool WarlustIsSummon(Enemy enemy)
        {
            if (online != null) return false;
            return summonFlags.Contains(enemy);
        }

        private float WarlustBossWindupScale(Enemy enemy)
        {
            if (online != null) return 1f;
            return enemy.Boss && bossPhase.Contains(enemy) ? .85f : 1f;
        }

        private void ApplySummonTint(Enemy enemy, Color color)
        {
            if (online != null) return;
            if (summonTintBlock == null) summonTintBlock = new MaterialPropertyBlock();
            var renderers = enemy.Root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i];
                if (enemy.Warning != null && renderer.transform.IsChildOf(enemy.Warning.gameObject.transform)) continue;
                renderer.GetPropertyBlock(summonTintBlock);
                // 标记色与材质原色混合：直接覆盖会让无贴图的模型整只变成一块纯色。
                Color baseColor = renderer.sharedMaterial != null ? renderer.sharedMaterial.color : Color.white;
                Color blended = Color.Lerp(baseColor, color, .55f);
                summonTintBlock.SetColor(summonColorId, blended);
                summonTintBlock.SetColor(summonBaseColorId, blended);
                renderer.SetPropertyBlock(summonTintBlock);
            }
        }

        private void CreateShieldHalo(Enemy enemy, EnemyShield shield)
        {
            if (online != null) return;
            if (shieldMaterial == null)
            {
                var shader = Shader.Find("Sprites/Default");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) shader = Shader.Find("Unlit/Color");
                if (shader == null) return;
                shieldMaterial = new Material(shader);
                if (shieldMaterial.HasProperty(summonColorId)) shieldMaterial.SetColor(summonColorId, shieldBlue);
                if (shieldMaterial.HasProperty(summonBaseColorId)) shieldMaterial.SetColor(summonBaseColorId, shieldBlue);
            }
            var halo = Ring(content,"护盾光环",0.95f,shieldMaterial).transform;
            halo.SetParent(enemy.Root, false);
            halo.localPosition = Vector3.up * .03f;
            shield.Halo = halo.gameObject;
        }

        private EnemyShield GetEnemyShield(Enemy enemy)
        {
            if (online != null) return null;
            if (enemyShields.TryGetValue(enemy, out var shield)) return shield;
            shield = new EnemyShield { Remaining = enemy.Maximum * .35f };
            enemyShields.Add(enemy, shield);
            ApplySummonTint(enemy, shieldBlue);
            CreateShieldHalo(enemy, shield);
            return shield;
        }

        private float WarlustAbsorbShield(Enemy enemy, float damage)
        {
            if (online != null) return damage;
            if (damage <= 0f || enemy.Boss || WarlustKind(enemy) != 4) return damage;
            var shield = GetEnemyShield(enemy);
            if (shield.Remaining <= 0f) return damage;
            float absorbed = Mathf.Min(damage, shield.Remaining);
            shield.Remaining -= absorbed;
            Vector3 point = enemy.Root.position + Vector3.up * 2f;
            Float(point, "护盾", shieldBlue);
            if (shield.Remaining <= 0f)
            {
                shield.RegenAt = clock + 10f;
                if (shield.Halo != null) shield.Halo.SetActive(false);
                CombatAudio.ShieldBreak();
                Float(point + Vector3.up * .35f, "破盾", shieldBlue);
            }
            return damage - absorbed;
        }

        private bool SpawnSummon(Vector3 near)
        {
            if (online != null) return false;
            float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 1.6f;
            int before = enemies.Count;
            spawningSummon = true;
            try
            {
                SpawnEnemy(world.ConstrainPosition(near + offset), false, 0);
            }
            finally
            {
                spawningSummon = false;
            }
            if (enemies.Count <= before) return false;
            var enemy = enemies[enemies.Count - 1];
            summonFlags.Add(enemy);
            warlustKinds[enemy] = 0;
            enemy.Root.name = "唤灵 · 小鬼";
            enemy.Maximum = 45 + state.Level * 3;
            enemy.Health = enemy.Maximum;
            enemy.Root.localScale *= .85f;
            ApplySummonTint(enemy, summonPurple);
            CombatAudio.Summon();
            Float(enemy.Root.position + Vector3.up * 1.7f, "唤灵", summonPurple);
            return true;
        }

        private void SummonTick(float dt)
        {
            if (online != null) return;
            int livingSummons = 0;
            for (int i = 0; i < enemies.Count; i++)
            {
                var enemy = enemies[i];
                if (enemy.Alive && summonFlags.Contains(enemy)) livingSummons++;
            }

            for (int i = 0; i < enemies.Count; i++)
            {
                var enemy = enemies[i];
                if (!enemy.Alive)
                {
                    if (enemyShields.TryGetValue(enemy, out var deadShield))
                    {
                        deadShield.Remaining = 0f;
                        deadShield.RegenAt = float.NegativeInfinity;
                        if (deadShield.Halo != null && deadShield.Halo.activeSelf) deadShield.Halo.SetActive(false);
                    }
                    if (summonTimers.ContainsKey(enemy)) summonTimers[enemy] = 0f;
                    continue;
                }
                if (enemy.Boss)
                {
                    if (enemy.Health < enemy.Maximum * .5f && bossPhase.Add(enemy))
                    {
                        notify("守护者狂怒 · 唤来小鬼！");
                        CombatAudio.Summon();
                        enemy.Recovery = Mathf.Max(enemy.Recovery, clock + 1.2f);
                        for (int n = 0; n < 2 && livingSummons < SummonAliveLimit; n++)
                        {
                            if (SpawnSummon(enemy.Root.position)) livingSummons++;
                        }
                    }
                    continue;
                }
                int kind = WarlustKind(enemy);
                if (kind == 4)
                {
                    var shield = GetEnemyShield(enemy);
                    if (shield.Remaining <= 0f && clock >= shield.RegenAt)
                    {
                        shield.Remaining = enemy.Maximum * .35f;
                        if (shield.Halo != null) shield.Halo.SetActive(true);
                    }
                }
                else if (kind == 3)
                {
                    if (!summonTimers.TryGetValue(enemy, out float elapsed)) ApplySummonTint(enemy, summonPurple);
                    elapsed = Mathf.Min(SummonInterval, elapsed + dt);
                    if (elapsed >= SummonInterval && livingSummons < SummonerAliveLimit && SpawnSummon(enemy.Root.position))
                    {
                        livingSummons++;
                        elapsed = 0f;
                    }
                    summonTimers[enemy] = elapsed;
                }
            }
        }

        private void SummonReset()
        {
            if (online != null) return;
            enemyShields.Clear();
            summonTimers.Clear();
            summonFlags.Clear();
            bossPhase.Clear();
            if (shieldMaterial != null) UnityEngine.Object.Destroy(shieldMaterial);
            shieldMaterial = null;
        }
    }
}
