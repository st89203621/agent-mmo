using System.Collections.Generic;
using Lunhui.Rules;
using UnityEngine;

namespace Lunhui
{
    public sealed partial class AdventureCombat
    {
        private enum WarlustMove { Original, Attack, Cleave, BreakArmy, Quake, Blades }

        private sealed class WarlustEnemyState
        {
            public Enemy Enemy;
            public bool Elite;
            public Transform Strip, Bolt;
            public Vector3 DashDirection, BoltDirection;
            public float ChargeUntil, DashRemaining, NextDash, BoltLife;
            public bool DashFrame;
        }

        private static readonly int[] waterKinds = { 2, 3, 0, 2, 4 };
        private static readonly int[] armyKinds = { 1, 4, 1, 2, 3 };
        private static readonly int[] otherKinds = { 0, 3, 2, 4, 1 };
        private readonly Dictionary<Enemy,int> warlustKinds = new Dictionary<Enemy,int>();
        private readonly Dictionary<Enemy,WarlustEnemyState> warlustStates = new Dictionary<Enemy,WarlustEnemyState>();
        private readonly List<WarlustEnemyState> warlustActors = new List<WarlustEnemyState>();
        private static Material warlustStripMaterial, warlustBoltMaterial;
        private static readonly Color warlustGold = new Color(1f,.82f,.45f);
        private const float DefaultPendingRadius = 4.8f;
        private float pendingRadius = DefaultPendingRadius, counterUntil;
        private Vector3 warlustAim;
        private WarlustMove warlustMove;
        private bool warlustCriticalText, pendingRandomCrit;

        public string WarlustHudName(int career,bool ultimate,string fallback)
        {
            if (online != null) return fallback;
            if (ultimate) return career == 0 ? "破军" : career == 1 ? "震岳" : "千刃";
            return career == 0 ? "裂空" : career == 1 ? "守势" : "影袭";
        }

        private int WarlustKind(Enemy enemy)
        {
            if (online != null) return 0;
            return warlustKinds.TryGetValue(enemy,out int kind) ? kind : 0;
        }

        private bool WarlustElite(Enemy enemy)
        {
            if (online != null) return false;
            return warlustStates.TryGetValue(enemy,out var actor) && actor.Elite;
        }

        private Transform WarlustPrimitive(Enemy enemy,bool strip)
        {
            if (online != null) return null;
            if (strip && !warlustStripMaterial)
                warlustStripMaterial = new Material(Shader.Find("Unlit/Color")) { color = new Color(.95f,.23f,.16f) };
            if (!strip && !warlustBoltMaterial)
                warlustBoltMaterial = new Material(Shader.Find("Unlit/Color")) { color = new Color(.7f,1f,1f) };
            var go = GameObject.CreatePrimitive(strip ? PrimitiveType.Cube : PrimitiveType.Sphere);
            go.name = strip ? "突进预警" : "灵弹";
            go.SetActive(false);
            var collider = go.GetComponent<Collider>();
            if (collider != null) { collider.enabled = false; Destroy(collider); }
            go.GetComponent<Renderer>().sharedMaterial = strip ? warlustStripMaterial : warlustBoltMaterial;
            var t = go.transform;
            t.SetParent(enemy.Root.parent,false);
            t.localScale = strip ? new Vector3(.5f,.02f,8f) : Vector3.one * .16f;
            return t;
        }

        private void WarlustOnSpawn(Enemy enemy,int index)
        {
            if (online != null) return;
            if (enemies.Count == 1) WarlustResetEncounter();
            if (enemy.Boss) return;
            int[] kinds = currentRealm == 2 || currentRealm == 5 ? waterKinds : currentRealm == 3 || currentRealm == 4 ? armyKinds : otherKinds;
            int kind = kinds[Mathf.Clamp(index,0,4)];
            var actor = new WarlustEnemyState { Enemy = enemy, Elite = index == 1 };
            warlustKinds[enemy] = kind;
            warlustStates[enemy] = actor;
            warlustActors.Add(actor);
            if (actor.Elite)
            {
                enemy.Maximum = Mathf.RoundToInt(enemy.Maximum * 1.8f);
                enemy.Health = enemy.Maximum;
                enemy.Name = "精锐 · " + enemy.Name;
                enemy.Root.localScale *= 1.15f;
            }
            if (actor.Elite || kind != 0)
            {
                Color color = actor.Elite ? warlustGold : kind == 1 ? new Color(.95f,.45f,.35f) : new Color(.45f,.85f,.9f);
                var block = new MaterialPropertyBlock();
                foreach (var renderer in enemy.Root.GetComponentsInChildren<Renderer>(true))
                {
                    renderer.GetPropertyBlock(block);
                    // 标记色与材质原色混合，保留模型自带的配色与贴图明暗。
                    Color baseColor = renderer.sharedMaterial != null ? renderer.sharedMaterial.color : Color.white;
                    block.SetColor("_Color", Color.Lerp(baseColor, color, .5f));
                    renderer.SetPropertyBlock(block);
                }
            }
            if (online == null && spawningSummon) warlustKinds[enemy] = kind = 0;
            if (kind == 1) actor.Strip = WarlustPrimitive(enemy,true);
            if (kind == 2) actor.Bolt = WarlustPrimitive(enemy,false);
        }

        private void WarlustResetEncounter()
        {
            if (online != null) return;
            SummonReset();
            foreach (var actor in warlustActors)
            {
                if (actor.Strip) Destroy(actor.Strip.gameObject);
                if (actor.Bolt) Destroy(actor.Bolt.gameObject);
            }
            warlustActors.Clear();
            warlustStates.Clear();
            warlustKinds.Clear();
            WarlustCancelPlayerMove();
        }

        private void WarlustCancelPlayerMove()
        {
            if (online != null) return;
            counterUntil = 0f;
            hitAt = 0f;
            pendingTarget = null;
            pendingArea = false;
            pendingRadius = DefaultPendingRadius;
            pendingRandomCrit = false;
            warlustMove = WarlustMove.Original;
        }

        private void WarlustTick(float dt)
        {
            if (online != null) return;
            SummonTick(dt);
            Vector3 hero = world.HeroGroundPosition;
            foreach (var actor in warlustActors)
            {
                actor.DashFrame = false;
                var enemy = actor.Enemy;
                if (!enemy.Root) continue;
                if (actor.BoltLife > 0f) WarlustFly(actor,dt,hero + Vector3.up);
                if (!enemy.Alive || IsDead)
                {
                    if (actor.Strip && actor.Strip.gameObject.activeSelf) actor.Strip.gameObject.SetActive(false);
                    actor.ChargeUntil = actor.DashRemaining = 0f;
                    continue;
                }
                Vector3 delta = hero - enemy.Root.position;
                delta.y = 0f;
                float distance = delta.magnitude;
                bool engaged = Vector3.Distance(enemy.Spawn,hero) < 22f;
                if (actor.Strip)
                {
                    WarlustDash(actor,dt,hero,delta,distance,engaged);
                    continue;
                }
                if (!actor.Bolt || !engaged || distance > 13f || clock < enemy.Recovery || actor.BoltLife > 0f) continue;
                Vector3 origin = enemy.Root.position + Vector3.up;
                actor.Bolt.position = origin;
                actor.BoltDirection = (hero + Vector3.up - origin).normalized;
                actor.BoltLife = 2.5f;
                actor.Bolt.gameObject.SetActive(true);
                enemy.Recovery = clock + 3.2f;
                enemy.Beast?.Command();
                enemy.Guardian?.PerformAction("attack");
            }
        }

        private void WarlustFly(WarlustEnemyState actor,float dt,Vector3 aim)
        {
            if (online != null) return;
            Vector3 start = actor.Bolt.position;
            float step = Mathf.Min(dt,actor.BoltLife) * 11f;
            Vector3 end = start + actor.BoltDirection * step;
            Vector3 closest = start + actor.BoltDirection * Mathf.Clamp(Vector3.Dot(aim-start,actor.BoltDirection),0f,step);
            bool hit = !IsDead && (closest-aim).sqrMagnitude < .55f*.55f;
            Vector3 sample = hit ? closest : end;
            Vector3 ground = world.ConstrainPosition(new Vector3(sample.x,world.HeroGroundPosition.y,sample.z));
            float dx = ground.x-sample.x, dz = ground.z-sample.z;
            bool blocked = dx*dx + dz*dz > .0001f || sample.y <= ground.y;
            actor.Bolt.position = sample;
            actor.BoltLife -= dt;
            if (!blocked && hit) ReceiveEnemyDamage(WarlustKind(actor.Enemy),false,false);
            if (!blocked && !hit && actor.BoltLife > 0f) return;
            actor.BoltLife = 0f;
            actor.Bolt.gameObject.SetActive(false);
        }

        private void WarlustDash(WarlustEnemyState actor,float dt,Vector3 hero,Vector3 delta,float distance,bool engaged)
        {
            if (online != null) return;
            var enemy = actor.Enemy;
            if (actor.ChargeUntil > 0f)
            {
                actor.DashFrame = true;
                if (clock < actor.ChargeUntil) return;
                dt = Mathf.Clamp(clock - actor.ChargeUntil,0f,dt);
                actor.ChargeUntil = 0f;
                actor.Strip.gameObject.SetActive(false);
                actor.DashRemaining = .18f;
            }
            if (actor.DashRemaining > 0f)
            {
                actor.DashFrame = true;
                float step = Mathf.Min(dt,actor.DashRemaining);
                enemy.Root.position = world.ConstrainPosition(enemy.Root.position + actor.DashDirection * (7f/.18f*step));
                actor.DashRemaining -= step;
                if (actor.DashRemaining <= 0f)
                {
                    enemy.Recovery = Mathf.Max(enemy.Recovery,clock+1.9f);
                    if (Vector3.Distance(enemy.Root.position,hero) < 1.6f) ReceiveEnemyDamage(WarlustKind(enemy),false,false);
                }
                return;
            }
            if (!engaged || distance < 6f || distance > 13f || clock < actor.NextDash || clock < enemy.Recovery || enemy.Windup > 0f) return;
            actor.DashFrame = true;
            actor.NextDash = clock + 6f;
            actor.ChargeUntil = clock + .85f;
            actor.DashDirection = delta.normalized;
            actor.Strip.position = (enemy.Root.position + hero)*.5f + Vector3.up*.04f;
            actor.Strip.rotation = Quaternion.LookRotation(actor.DashDirection);
            enemy.Root.rotation = Quaternion.LookRotation(enemy.Guardian ? -actor.DashDirection : actor.DashDirection);
            actor.Strip.gameObject.SetActive(true);
            enemy.Beast?.Command();
            enemy.Guardian?.PerformAction("attack");
        }

        private Vector3 WarlustGoal(Enemy enemy,float distance,float leash,Vector3 heroPos,Vector3 defaultGoal)
        {
            if (online != null) return defaultGoal;
            if (warlustStates.TryGetValue(enemy,out var actor) && actor.DashFrame) return enemy.Root.position;
            if (!(WarlustKind(enemy) is 2 or 3) || leash >= 22f) return defaultGoal;
            if (distance > 13f) return heroPos;
            if (distance >= 6f) return enemy.Root.position;
            Vector3 away = enemy.Root.position - heroPos;
            away.y = 0f;
            if (away.sqrMagnitude < .0001f) away = -enemy.Root.forward;
            return enemy.Root.position + away.normalized * 8f;
        }

        private bool WarlustBlocksMelee(Enemy enemy,float distance)
        {
            if (online != null) return false;
            return (WarlustKind(enemy) is 2 or 3) || (warlustStates.TryGetValue(enemy,out var actor) && actor.DashFrame);
        }

        private bool WarlustPerfectDodge()
        {
            if (online != null) return false;
            if (!world.IsDodging || !(clock < invulnerableUntil - .30f)) return false;
            counterUntil = clock + 3f;
            Vector3 hero = world.HeroGroundPosition;
            notify("完美闪避 · 反击蓄势");
            if (online == null) CombatAudio.PerfectDodge();
            ScreenFx.SlowMo(.35f, .18f);
            ScreenFx.Shake(.05f, .18f);
            Float(world.HeroPosition,"完美闪避",new Color(.46f,.94f,.76f));
            effects.Skill(state.Career,"dodge",hero,hero);
            foreach (var enemy in enemies)
                if (enemy.Alive && (enemy.Root.position-hero).sqrMagnitude <= 64f)
                    enemy.Recovery = Mathf.Max(enemy.Recovery,clock+.8f);
            return true;
        }

        private float WarlustCounterMultiplier()
        {
            if (online != null) return 1f;
            return clock < counterUntil ? 1.6f : 1f;
        }

        private void WarlustConsumeCounter()
        {
            if (online != null) return;
            if (clock >= counterUntil) return;
            counterUntil = 0f;
            Float(world.HeroPosition,"反击 ×1.6",warlustGold);
        }

        /// <summary>技能与大招的伤害倍率：基础值来自 combat.json，天赋按阶追加。</summary>
        private double SkillScale(int career, string action)
            => CombatMath.SkillMultiplier(career, action, TalentState.SkillBonus(state), TalentState.UltimateBonus(state));

        private bool WarlustSkillAction(string action)
        {
            if (online != null) return false;            int career = state.Career;
            bool ultimate = action == "ultimate";
            if ((!ultimate && action != "skill") || (!ultimate && career == 1)) return false;
            if (hitAt > clock) return false;
            bool quake = ultimate && career == 1;
            Vector3 hero = world.HeroGroundPosition;
            AcquireTarget();
            if (!quake && Target == null) { notify("前方暂无敌人"); return false; }
            Enemy focus = Target == null ? null : target;
            Vector3 point = focus == null ? hero : focus.Root.position;
            if (!quake && Vector3.Distance(hero,point) > (ultimate && career == 0 ? 8f : 7f))
            { notify("靠近 " + focus.Name); return false; }
            if (focus != null) world.FacePoint(point);
            warlustAim = point - hero;
            warlustAim.y = 0f;
            if (warlustAim.sqrMagnitude < .0001f) warlustAim = focus == null ? Vector3.forward : -focus.Root.forward;
            warlustAim.Normalize();
            float power = BaseAttack(state);
            if (LifeSystem.AttackBuffActive) power *= 1.2f;
            if (career == 0) power *= 1.2f;
            cooldowns[action] = clock + (float)CombatMath.SkillCooldown(career, action, TalentState.CooldownReduction(state));
            effects.Skill(career,action,hero,point);
            if (online == null) CombatAudio.Cast();
            CastBanner?.Invoke(ultimate
                ? (career == 0 ? "破军" : career == 1 ? "震岳" : "千刃")
                : (career == 0 ? "裂空" : career == 1 ? "守势" : "影袭"));
            ScreenFx.Shake(.03f, .10f);
            ScreenFx.Punch(ultimate ? 7f : 3.5f, .24f);
            if (!ultimate && career == 2)
            {
                Vector3 forward = focus.Guardian ? -focus.Root.forward : focus.Root.forward;
                forward.y = 0f;
                world.Teleport(world.ConstrainPosition(point-forward.normalized*1.2f));
                world.FacePoint(point);
                world.PerformAction(action);
                invulnerableUntil = clock + .25f;
                float counter = 0f;
                WarlustStrike(focus, power * (float)SkillScale(career, "skill"), ref counter, false);
                return true;
            }
            world.PerformAction(action);
            warlustMove = !ultimate ? WarlustMove.Cleave : quake ? WarlustMove.Quake : career == 0 ? WarlustMove.BreakArmy : WarlustMove.Blades;
            pendingTarget = focus;
            pendingArea = true;
            pendingRadius = ultimate ? DefaultPendingRadius : 6.5f;
            pendingDamage = power * (float)SkillScale(career, action);
            hitAt = clock + .18f;
            if (quake) { shieldUntil = clock + 2f; notify("震岳 · 稳如泰山"); }
            return true;
        }

        private void WarlustStrike(Enemy enemy,float damage,ref float counter,bool critical)
        {
            if (online != null) return;
            if (!enemy.Alive) return;
            if (counter == 0f)
            {
                counter = WarlustCounterMultiplier();
                if (counter > 1f) WarlustConsumeCounter();
            }
            warlustCriticalText = critical || pendingRandomCrit;
            try { Damage(enemy,damage*counter,false); }
            finally { warlustCriticalText = false; }
        }

        private void WarlustResolvePending()
        {
            if (online != null) return;
            var move = warlustMove;
            var focus = pendingTarget;
            float power = pendingDamage, radius = pendingRadius;
            bool area = pendingArea;
            hitAt = 0f;
            pendingTarget = null;
            pendingRandomCrit = false;
            warlustMove = WarlustMove.Original;
            pendingRadius = DefaultPendingRadius;
            Vector3 hero = world.HeroGroundPosition;
            float counter = move == WarlustMove.Original ? 1f : 0f;
            if (move == WarlustMove.Quake || move == WarlustMove.BreakArmy)
            {
                foreach (var enemy in enemies)
                {
                    if (!enemy.Alive) continue;
                    Vector3 delta = enemy.Root.position - hero;
                    delta.y = 0f;
                    if (delta.sqrMagnitude > 64f) continue;
                    if (move == WarlustMove.BreakArmy)
                    {
                        float along = Vector3.Dot(delta,warlustAim);
                        if (along < 0f || (delta-along*warlustAim).sqrMagnitude > along*along/16f) continue;
                    }
                    WarlustStrike(enemy,power,ref counter,false);
                    if (move == WarlustMove.BreakArmy && !enemy.Boss)
                        enemy.Root.position = world.ConstrainPosition(enemy.Root.position + warlustAim*.7f);
                }
                return;
            }
            if (focus == null || !focus.Root || !focus.Alive) return;
            Vector3 center = focus.Root.position;
            if (Vector3.Distance(hero,center) >= (area ? 8f : 4.1f)) return;
            if (move == WarlustMove.Blades)
            {
                WarlustStrike(focus,power,ref counter,true);
                foreach (var enemy in enemies)
                {
                    if (enemy == focus || !enemy.Alive) continue;
                    Vector3 delta = enemy.Root.position-center;
                    delta.y = 0f;
                    float along = Vector3.Dot(delta,warlustAim);
                    if (delta.sqrMagnitude <= 9f && along > 0f && along*along*2f >= delta.sqrMagnitude)
                        WarlustStrike(enemy,power/3f,ref counter,false);
                }
                return;
            }
            if (!area) { WarlustStrike(focus,power,ref counter,false); return; }
            foreach (var enemy in enemies)
                if (enemy.Alive && (enemy.Root.position-center).sqrMagnitude < radius*radius)
                    WarlustStrike(enemy,power,ref counter,false);
        }

        private void WarlustOnHit(Enemy enemy)
        {
            if (online != null) return;
            if (enemy.Boss) return;
            Vector3 away = enemy.Root.position-world.HeroGroundPosition;
            away.y = 0f;
            if (away.sqrMagnitude < .0001f) away = -enemy.Root.forward;
            enemy.Root.position = world.ConstrainPosition(enemy.Root.position + away.normalized*.15f);
        }
    }
}
