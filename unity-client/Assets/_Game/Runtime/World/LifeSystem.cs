using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Lunhui.Protocol;
using Lunhui.Rules;
using UnityEngine;

namespace Lunhui
{
    public sealed class LifeSystem : MonoBehaviour
    {
        public sealed class FishDef
        {
            public string Name;
            public int Rarity;
        }

        public sealed class Recipe
        {
            public string Id;
            public string Name;
            public string Desc;
            public int FishCost;
            public int HerbCost;
            public int BuffType;
            public float BuffSeconds;
        }

        public sealed class Achievement
        {
            public string Id;
            public string Name;
            public string Desc;
            public int RewardCoins;
        }

        public static LifeSystem Instance { get; private set; }
        public event Action Changed;
        /// <summary>只在库存/成就等数据真正变化时触发，页面据此重建；料理倒计时与钓鱼阶段不触发。</summary>
        public event Action DataChanged;
        public event Action FishingStarted;
        public event Action CookingRequested;

        // 鱼群、食谱与成就都来自 config/gameplay/life.json；静态初始化阶段 Unity 禁止 Resources.Load，所以一律首次访问时再构建。
        private static FishDef[][] shoals;
        private static Recipe[] recipes;
        private static Achievement[] achievements;

        private static void BuildTables()
        {
            GameplayConfig.EnsureLoaded();
            LifeConfig life = GameplayConfig.life;
            int realmCount = RealmMapCatalog.RegionNames.Length;
            shoals = new FishDef[realmCount][];
            for (int realm = 0; realm < realmCount; realm++)
            {
                var fish = new List<FishDef>();
                foreach (Lunhui.Rules.FishDef def in life.fish)
                    if (def.realm == realm) fish.Add(new FishDef { Name = def.name, Rarity = def.rarity });
                shoals[realm] = fish.ToArray();
            }
            recipes = new Recipe[life.recipes.Length];
            for (int i = 0; i < recipes.Length; i++)
            {
                RecipeDef def = life.recipes[i];
                recipes[i] = new Recipe
                {
                    Id = def.id, Name = def.name, Desc = def.desc,
                    FishCost = def.fishCost, HerbCost = def.herbCost,
                    BuffType = def.buffType, BuffSeconds = (float)def.buffSeconds
                };
            }
            achievements = new Achievement[life.achievements.Length];
            for (int i = 0; i < achievements.Length; i++)
            {
                AchievementDef def = life.achievements[i];
                achievements[i] = new Achievement { Id = def.id, Name = def.name, Desc = def.desc, RewardCoins = def.rewardCoins };
            }
        }

        public static Recipe[] Recipes { get { if (recipes == null) BuildTables(); return recipes; } }
        public static Achievement[] Achievements { get { if (achievements == null) BuildTables(); return achievements; } }
        private static FishDef[][] Shoals { get { if (shoals == null) BuildTables(); return shoals; } }

        public static FishDef[] FishFor(int realm) => realm >= 0 && realm < Shoals.Length ? Shoals[realm] : Array.Empty<FishDef>();

        private static FishDef FishAt(int realm, int rarity)
        {
            foreach (FishDef fish in FishFor(realm)) if (fish.Rarity == rarity) return fish;
            return null;
        }

        private const float Ground = .16f;
        private const float HerbSide = 9f;
        private static readonly Vector3 stove = new Vector3(2.4f, Ground, 3.4f);
        private static readonly NativeLifeState EmptyLife = new NativeLifeState();
        private readonly Vector3[] docks = new Vector3[2];
        private readonly GameObject[] plants = new GameObject[3];
        private readonly float[] herbRespawnAt = new float[3];
        private PrototypeWorld world;
        private AdventureCombat combat;
        private PrototypeState state;
        private Action save;
        private Action<string> notify;
        private GameObject props;
        private Material stone, iron, ember, timber, stem, leaf;
        private int realm = -1, submap = -1, dockCount;
        private bool bossCompleted;
        private float pollRemaining, phaseRemaining;
        private int onlineBuffType;
        private float onlineBuffRemaining;

        private NativeGameClient Client => combat != null ? combat.LifeOnline : null;
        private bool Online => Client != null;
        private NativeLifeState OnlineState => Client != null && Client.Life != null ? Client.Life : EmptyLife;
        private bool Offline => world != null && combat != null && combat.LifeOffline && state != null;
        private bool Ready => world != null && combat != null && (Offline || Online);
        public int ActiveBuffType => Online ? (onlineBuffRemaining > 0f ? onlineBuffType : 0)
            : Offline && state.FoodBuffRemaining > 0f ? state.FoodBuff : 0;
        public float BuffRemainingSeconds => Online ? Mathf.Max(0f, onlineBuffRemaining) : Offline ? state.FoodBuffRemaining : 0f;
        public static float WorldSpeedMultiplier => Instance != null && Instance.ActiveBuffType == 2 ? 1.12f : 1f;
        public static bool AttackBuffActive => Instance != null && Instance.ActiveBuffType == 1;
        public static bool RegenBuffActive => Instance != null && Instance.ActiveBuffType == 3;
        public int FishingState { get; private set; }
        public string FishingHint { get; private set; } = "";
        public bool FishingActive => FishingState >= 1 && FishingState <= 4;

        public static void Attach(PrototypeWorld world, AdventureCombat combat, PrototypeState state, Action save, Action<string> notify)
        {
            if (world == null || combat == null) return;
            LifeSystem system = world.GetComponent<LifeSystem>();
            if (system == null) system = world.gameObject.AddComponent<LifeSystem>();
            if (Instance != null && Instance != system)
            {
                Instance.enabled = false;
                Instance.ClearMap();
                Destroy(Instance);
            }
            Instance = system;
            system.world = world;
            system.combat = combat;
            system.Rebind(state, save, notify);
        }

        public void Rebind(PrototypeState state, Action save, Action<string> notify)
        {
            ClearMap();
            this.state = state;
            this.save = save;
            this.notify = notify;
            if (state != null && state.FishSpecies == null) state.FishSpecies = new List<string>();
            FishingState = 0;
            FishingHint = "";
            phaseRemaining = 0f;
            bossCompleted = state != null && state.BossMask != 0;
            pollRemaining = .5f;
            SyncOnlineBuff();
            SyncMap();
            Changed?.Invoke();
        }

        /// <summary>在线重新拉取生活存档；页面打开时调用，保证显示的是服务端最新值。</summary>
        public void RefreshOnline()
        {
            var client = Client;
            if (client == null) return;
            RunOnline(async () => { await client.RefreshLife(); return client.Life; });
        }

        private void SyncOnlineBuff()
        {
            if (!Online) return;
            onlineBuffType = OnlineState.FoodBuff;
            onlineBuffRemaining = OnlineState.FoodBuffRemaining > 0 ? (float)OnlineState.FoodBuffRemaining : 0f;
        }

        private async void RunOnline(Func<Task<NativeLifeState>> call, Func<NativeLifeState, string> message = null)
        {
            var client = Client;
            if (client == null) return;
            try
            {
                var result = await call();
                if (Client != client) return;
                SyncOnlineBuff();
                string text = message != null ? message(result) : "";
                if (!string.IsNullOrEmpty(text)) notify?.Invoke(text);
            }
            catch (Exception exception) { if (Client == client) notify?.Invoke(exception.Message); }
            Changed?.Invoke();
            DataChanged?.Invoke();
        }

        public bool FishKnown(string name)
        {
            if (string.IsNullOrEmpty(name) || name[0] == '@') return false;
            return Online ? OnlineState.FishSpecies.Contains(name) : state != null && state.FishSpecies.Contains(name);
        }

        public int FishStock => Online ? OnlineState.FishStock : state != null ? state.FishStock : 0;
        public int Herbs => Online ? OnlineState.Herbs : state != null ? state.Herbs : 0;

        public int DistinctFish
        {
            get
            {
                int count = 0;
                foreach (FishDef[] shoal in Shoals)
                    foreach (FishDef fish in shoal)
                        if (FishKnown(fish.Name)) count++;
                return count;
            }
        }

        /// <summary>成就判定只用累计量，与服务端 NativeLifeService 的同一套阈值保持一致。</summary>
        public bool Completed(int index)
        {
            if (Online)
            {
                var life = OnlineState;
                switch (index)
                {
                    case 0: return life.FishTotal >= 1;
                    case 1: return DistinctFish >= 3;
                    case 2: return life.FishTotal >= 10;
                    case 3: return life.HerbTotal >= 10;
                    case 4: return life.CookCount >= 3;
                    case 5: return OnlineBossDefeated;
                    default: return false;
                }
            }
            if (state == null) return false;
            switch (index)
            {
                case 0: return state.FishTotal >= 1;
                case 1: return DistinctFish >= 3;
                case 2: return state.FishTotal >= 10;
                case 3: return state.HerbTotal >= 10;
                case 4: return state.CookCount >= 3;
                case 5: return state.BossMask != 0;
                default: return false;
            }
        }

        private bool OnlineBossDefeated
        {
            get
            {
                var snapshot = Client?.Snapshot;
                return snapshot != null && (snapshot.BossMask != 0 || snapshot.SubmapBossDefeated);
            }
        }

        public bool Claimed(int index)
        {
            if (index < 0 || index >= Achievements.Length) return false;
            int mask = Online ? OnlineState.AchievementClaimed : state != null ? state.AchievementClaimed : 0;
            return (mask & (1 << index)) != 0;
        }

        public void Claim(int index)
        {
            if (index < 0 || index >= Achievements.Length || Claimed(index) || !Completed(index)) return;
            if (Online)
            {
                var client = Client;
                string name = Achievements[index].Name;
                RunOnline(() => client.ClaimLifeAchievement(index), result => result.Accepted ? "成就达成 · " + name : result.Message);
                return;
            }
            if (!Offline) return;
            state.AchievementClaimed |= 1 << index;
            string id = Achievements[index].Id;
            AddCoins(LootTable.AchievementReward(id, false));
            state.Essence += LootTable.AchievementReward(id, true);
            save?.Invoke();
            Changed?.Invoke();
            DataChanged?.Invoke();
        }

        private void AddCoins(int amount) => state.Coins = Mathf.Min(state.Coins, int.MaxValue - amount) + amount;

        public bool CanCook(Recipe recipe)
        {
            if (recipe == null || Array.IndexOf(Recipes, recipe) < 0) return false;
            if (Online) return OnlineState.FishStock >= recipe.FishCost && OnlineState.Herbs >= recipe.HerbCost;
            return Offline && state.FishStock >= recipe.FishCost && state.Herbs >= recipe.HerbCost;
        }

        public bool Cook(Recipe recipe)
        {
            if (!CanCook(recipe)) return false;
            if (Online)
            {
                var client = Client;
                RunOnline(() => client.CookRecipe(recipe.Id), result => result.Accepted ? recipe.Name + "已成" : result.Message);
                return true;
            }
            int cost = recipe.FishCost;
            for (int rarity = 0; rarity < 3 && cost > 0; rarity++)
            {
                int take = Mathf.Min(cost, state.FishStockByRarity[rarity]);
                state.FishStockByRarity[rarity] -= take;
                cost -= take;
            }
            state.FishStock = state.FishStockByRarity[0] + state.FishStockByRarity[1] + state.FishStockByRarity[2];
            state.Herbs -= recipe.HerbCost;
            state.CookCount = Mathf.Min(state.CookCount, int.MaxValue - 1) + 1;
            state.FoodBuff = recipe.BuffType;
            state.FoodBuffRemaining = recipe.BuffSeconds;
            bool firstMilestone = state.CookCount == 3 && Completed(4);
            save?.Invoke();
            notify?.Invoke(firstMilestone ? recipe.Name + "已成 · 烟火人间" : recipe.Name + "已成");
            Changed?.Invoke();
            DataChanged?.Invoke();
            return true;
        }

        private enum Activity { None, Fish, Cook, Gather }

        private Activity FindAction(Vector3 hero, out int plant)
        {
            plant = -1;
            if (!Ready) return Activity.None;
            if (props == null || realm != world.RealmIndex || submap != combat.LifeSubmap) SyncMap();
            if (props == null) return Activity.None;
            for (int i = 0; i < dockCount; i++)
                if ((hero - docks[i]).sqrMagnitude <= 3.2f * 3.2f) return Activity.Fish;
            if ((hero - stove).sqrMagnitude <= 2.6f * 2.6f) return Activity.Cook;
            for (int i = 0; i < plants.Length; i++)
            {
                if (plants[i] == null || !plants[i].activeSelf || (hero - plants[i].transform.position).sqrMagnitude > 2.2f * 2.2f) continue;
                plant = i;
                return Activity.Gather;
            }
            return Activity.None;
        }

        public string ContextAction(Vector3 heroPosition)
        {
            switch (FindAction(heroPosition, out _))
            {
                case Activity.Fish: return "垂钓";
                case Activity.Cook: return "烹饪";
                case Activity.Gather: return "采集 · 灵草";
                default: return "";
            }
        }

        public bool TryInteract(Vector3 heroPosition)
        {
            switch (FindAction(heroPosition, out int plant))
            {
                case Activity.Fish:
                    StartCast();
                    return true;
                case Activity.Cook:
                    CookingRequested?.Invoke();
                    return true;
                case Activity.Gather:
                    plants[plant].SetActive(false);
                    herbRespawnAt[plant] = Time.time + (float)GameplayConfig.life.herbRespawnSeconds;
                    if (Online) { GatherOnline(); return true; }
                    if (!Offline) return true;
                    int gathered = 1 + (DayNightCycle.Instance != null && DayNightCycle.Instance.IsRaining ? GameplayConfig.life.rainHerbBonus : 0);
                    state.Herbs = Mathf.Min(state.Herbs, int.MaxValue - gathered) + gathered;
                    if (state.HerbTotal < int.MaxValue) state.HerbTotal += gathered;
                    AddCoins(10);
                    save?.Invoke();
                    notify?.Invoke("采得灵草 ×" + gathered + " · 银两 +10");
                    Changed?.Invoke();
                    DataChanged?.Invoke();
                    return true;
                default:
                    return false;
            }
        }

        public void BeginFishing()
        {
            if (Ready && FindAction(world.HeroGroundPosition, out _) == Activity.Fish) StartCast();
        }

        private void StartCast()
        {
            if (FishingActive) return;
            SetPhase(1, "一线入水，静候鱼来", UnityEngine.Random.Range(2.2f, 4.6f));
            FishingStarted?.Invoke();
        }

        private void SetPhase(int next, string hint, float seconds)
        {
            FishingState = next;
            FishingHint = hint;
            phaseRemaining = seconds;
            Changed?.Invoke();
        }

        public void CloseFishing()
        {
            if (FishingActive) SetPhase(0, "", 0f);
        }

        public void Reel()
        {
            if (!FishingActive || world == null || combat == null) return;
            if (realm != world.RealmIndex || submap != combat.LifeSubmap) { SyncMap(); return; }
            if (FishingState == 1) { SetPhase(4, "收线太早，鱼儿还未上钩", 2.2f); return; }
            if (FishingState != 2) { CloseFishing(); return; }
            if (Online) { ReelOnline(); return; }
            if (!Offline) { CloseFishing(); return; }
            DayNightCycle cycle = DayNightCycle.Instance;
            int rarity = LootTable.RollFishRarity(cycle != null && cycle.IsRaining, UnityEngine.Random.value);
            FishDef fish = FishAt(realm, rarity);
            if (fish == null) { CloseFishing(); return; }
            if (state.FishStockByRarity == null || state.FishStockByRarity.Length != 3) state.FishStockByRarity = new int[3];
            state.FishStockByRarity[rarity] = Mathf.Min(99, state.FishStockByRarity[rarity] + 1);
            state.FishStock = state.FishStockByRarity[0] + state.FishStockByRarity[1] + state.FishStockByRarity[2];
            if (state.FishTotal < int.MaxValue) state.FishTotal++;
            if (!FishKnown(fish.Name)) state.FishSpecies.Add(fish.Name);
            string hint = "钓得" + fish.Name + " · 已收入鱼篓";
            SetPhase(3, hint, 2.2f);
            save?.Invoke();
            notify?.Invoke(hint);
            DataChanged?.Invoke();
        }

        private async void ReelOnline()
        {
            var client = Client;
            try
            {
                var result = await client.ReelFish(realm);
                if (Client != client) return;
                SyncOnlineBuff();
                if (!result.Accepted || string.IsNullOrEmpty(result.LastFishName))
                {
                    SetPhase(4, string.IsNullOrEmpty(result.Message) ? "水纹渐散，游鱼已去" : result.Message, 2.2f);
                    return;
                }
                string hint = "钓得" + result.LastFishName + " · 已收入鱼篓";
                SetPhase(3, hint, 2.2f);
                notify?.Invoke(hint);
                DataChanged?.Invoke();
            }
            catch (Exception exception)
            {
                if (Client == client) SetPhase(4, exception.Message, 2.2f);
            }
        }

        private async void GatherOnline()
        {
            var client = Client;
            int before = OnlineState.Herbs;
            try
            {
                var result = await client.GatherHerb(realm);
                if (Client != client) return;
                SyncOnlineBuff();
                notify?.Invoke(result.Accepted ? "采得灵草 ×" + Mathf.Max(1, result.Herbs - before) : result.Message);
            }
            catch (Exception exception) { if (Client == client) notify?.Invoke(exception.Message); }
            Changed?.Invoke();
            DataChanged?.Invoke();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            pollRemaining -= dt;
            if (pollRemaining <= 0f)
            {
                pollRemaining = .5f;
                SyncMap();
                if (Offline && bossCompleted != (state.BossMask != 0))
                {
                    bossCompleted = state.BossMask != 0;
                    Changed?.Invoke();
                }
                if (Ready)
                    for (int i = 0; i < plants.Length; i++)
                        if (plants[i] != null && !plants[i].activeSelf && herbRespawnAt[i] > 0f && Time.time >= herbRespawnAt[i])
                        { plants[i].SetActive(true); herbRespawnAt[i] = 0f; }
            }
            if (Online)
            {
                if (onlineBuffType != 0 && onlineBuffRemaining > 0f)
                {
                    onlineBuffRemaining = Mathf.Max(0f, onlineBuffRemaining - dt);
                    if (onlineBuffRemaining <= 0f)
                    {
                        onlineBuffType = 0;
                        notify?.Invoke("料理效果已消散");
                        Changed?.Invoke();
                    }
                }
                AdvanceFishing(dt);
                return;
            }
            if (!Offline) return;
            if (state.FoodBuff != 0)
            {
                int previous = Mathf.CeilToInt(state.FoodBuffRemaining);
                state.FoodBuffRemaining = Mathf.Max(0f, state.FoodBuffRemaining - dt);
                if (state.FoodBuffRemaining <= 0f)
                {
                    state.FoodBuff = 0;
                    save?.Invoke();
                    notify?.Invoke("料理效果已消散");
                    Changed?.Invoke();
                }
                else if (previous != Mathf.CeilToInt(state.FoodBuffRemaining)) Changed?.Invoke();
            }
            AdvanceFishing(dt);
        }

        private void AdvanceFishing(float dt)
        {
            while (FishingActive && dt >= phaseRemaining)
            {
                dt -= phaseRemaining;
                if (FishingState == 1) SetPhase(2, "鱼漂一沉，快收竿", .9f);
                else if (FishingState == 2) SetPhase(4, "水纹渐散，游鱼已去", 2.2f);
                else CloseFishing();
            }
            if (FishingActive) phaseRemaining -= dt;
        }

        private void SyncMap()
        {
            if (!Ready)
            {
                if (props != null) ClearMap();
                CloseFishing();
                return;
            }
            int nextRealm = world.RealmIndex;
            int nextSubmap = combat.LifeSubmap;
            if (props != null && realm == nextRealm && submap == nextSubmap) return;
            ClearMap();
            CloseFishing();
            if (nextRealm < 0 || nextRealm >= Shoals.Length || nextSubmap < 0 || nextSubmap >= RealmMapCatalog.Count(nextRealm)) return;
            realm = nextRealm;
            submap = nextSubmap;
            EnsureMaterials();
            props = new GameObject("旅途生活");
            props.transform.SetParent(world.transform, true);
            BuildStove();
            dockCount = realm == 2 ? 2 : 1;
            if (realm == 2)
            {
                docks[0] = new Vector3(RealmEnvironment.Coastline(40f) + 1.6f, Ground, 40f);
                docks[1] = new Vector3(RealmEnvironment.Coastline(80f) + 1.6f, Ground, 80f);
            }
            else docks[0] = new Vector3(0f, Ground, 75.2f);
            for (int i = 0; i < dockCount; i++) BuildDock(docks[i]);
            Vector3[] route = RealmMapCatalog.MainRoute(realm, submap);
            PointDef[] enemyPoints = RealmMapCatalog.Region(realm).enemyPoints;
            for (int i = 0; i < plants.Length; i++)
                plants[i] = BuildHerb(HerbPosition(route, enemyPoints, i));
        }

        /// <summary>灵草长在路线上的敌人点位旁并侧向拉开 9 米；若仍落在别的敌人 9 米内就继续外推，两侧里取离所有敌人点位更远的一侧。</summary>
        private Vector3 HerbPosition(Vector3[] route, PointDef[] enemyPoints, int index)
        {
            int k = 2 + 2 * index;
            Vector3 tangent = route[k + 1] - route[k - 1];
            Vector3 side = new Vector3(tangent.z, 0f, -tangent.x).normalized;
            if (side.sqrMagnitude < .01f) side = Vector3.right;
            Vector3 best = route[k];
            float bestDistance = -1f;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                Vector3 candidate = route[k] + side * (attempt == 0 ? HerbSide : -HerbSide);
                for (int iteration = 0; iteration < 4; iteration++)
                {
                    PointDef nearest = null;
                    float nearestDistance = HerbSide;
                    foreach (PointDef point in enemyPoints)
                    {
                        float distance = Vector2.Distance(new Vector2(candidate.x, candidate.z), new Vector2(point.x, point.z));
                        if (distance < nearestDistance) { nearestDistance = distance; nearest = point; }
                    }
                    if (nearest == null) break;
                    Vector2 away = new Vector2(candidate.x - nearest.x, candidate.z - nearest.z);
                    away = away.sqrMagnitude < .0001f ? Vector2.right : away.normalized * (HerbSide - nearestDistance);
                    candidate.x += away.x; candidate.z += away.y;
                }
                candidate = world.ConstrainPosition(candidate);
                float clearance = float.MaxValue;
                foreach (PointDef point in enemyPoints)
                    clearance = Mathf.Min(clearance, Vector2.Distance(new Vector2(candidate.x, candidate.z), new Vector2(point.x, point.z)));
                if (clearance > bestDistance) { bestDistance = clearance; best = candidate; }
            }
            best.y = Ground;
            return best;
        }

        private void ClearMap()
        {
            if (props != null)
            {
                props.SetActive(false);
                Destroy(props);
                props = null;
            }
            Array.Clear(plants, 0, plants.Length);
            Array.Clear(herbRespawnAt, 0, herbRespawnAt.Length);
            realm = submap = -1;
            dockCount = 0;
        }

        private static Material Tint(Shader shader, float r, float g, float b) => new Material(shader) { color = new Color(r, g, b) };

        private void EnsureMaterials()
        {
            if (stone != null) return;
            Shader shader = Shader.Find("Lunhui/Watercolor");
            if (shader == null) shader = Shader.Find("Standard");
            stone = Tint(shader, .35f, .33f, .30f);
            iron = Tint(shader, .15f, .17f, .17f);
            ember = Tint(shader, .48f, .14f, .05f);
            ember.SetColor("_EmissionColor", new Color(.42f, .09f, .012f));
            timber = Tint(shader, .40f, .26f, .14f);
            stem = Tint(shader, .21f, .39f, .16f);
            leaf = Tint(shader, .41f, .64f, .36f);
        }

        private Transform Group(string title, Vector3 position)
        {
            Transform group = new GameObject(title).transform;
            group.SetParent(props.transform, false);
            group.position = position;
            return group;
        }

        private static Transform Part(Transform parent, PrimitiveType shape, Material material, Vector3 offset, Vector3 scale)
        {
            GameObject part = GameObject.CreatePrimitive(shape);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = offset;
            part.transform.localScale = scale;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
            Collider collider = part.GetComponent<Collider>();
            if (collider != null) { collider.enabled = false; Destroy(collider); }
            return part.transform;
        }

        private void BuildStove()
        {
            Transform root = Group("石灶", stove);
            Part(root, PrimitiveType.Cube, stone, new Vector3(0f, .23f, 0f), new Vector3(1.05f, .46f, .83f));
            Part(root, PrimitiveType.Cube, ember, new Vector3(0f, .17f, -.42f), new Vector3(.48f, .10f, .036f));
            Part(root, PrimitiveType.Cylinder, iron, new Vector3(0f, .60f, 0f), new Vector3(.74f, .15f, .74f));
        }

        private void BuildDock(Vector3 position)
        {
            Transform root = Group("木钓台", position);
            if (realm == 2) root.localRotation = Quaternion.Euler(0f, 90f, 0f);
            for (int i = 0; i < 5; i++)
                Part(root, PrimitiveType.Cube, timber, new Vector3(0f, .12f, (i - 2) * .35f), new Vector3(1.55f, .13f, .32f));
            for (int i = 0; i < 4; i++)
                Part(root, PrimitiveType.Cylinder, timber, new Vector3((i % 2 == 0 ? -.66f : .66f), .04f, (i < 2 ? -.69f : .69f)), new Vector3(.13f, .25f, .13f));
        }

        private GameObject BuildHerb(Vector3 position)
        {
            Transform root = Group("灵草", position);
            Part(root, PrimitiveType.Cylinder, stem, new Vector3(0f, .29f, 0f), new Vector3(.055f, .29f, .055f));
            for (int i = 0; i < 5; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, 72f * i, 0f);
                Transform blade = Part(root, PrimitiveType.Sphere, leaf, turn * new Vector3(.16f, .31f + .035f * i, 0f), new Vector3(.16f, .47f, .075f));
                blade.localRotation = turn * Quaternion.Euler(0f, 0f, -49f);
            }
            return root.gameObject;
        }

        private void OnDestroy()
        {
            ClearMap();
            if (stone != null) Destroy(stone);
            if (iron != null) Destroy(iron);
            if (ember != null) Destroy(ember);
            if (timber != null) Destroy(timber);
            if (stem != null) Destroy(stem);
            if (leaf != null) Destroy(leaf);
            if (Instance == this) Instance = null;
        }
    }
}
