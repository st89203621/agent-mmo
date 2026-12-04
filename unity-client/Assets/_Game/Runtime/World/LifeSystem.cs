using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lunhui
{
    public sealed class LifeSystem : MonoBehaviour
    {
        public sealed class FishDef
        {
            public string Name;
            public int Rarity;
            public string RealmName;
        }

        public sealed class Recipe
        {
            public string Name;
            public string Desc;
            public int FishCost;
            public int HerbCost;
            public int BuffType;
            public string BuffText;
        }

        public sealed class Achievement
        {
            public string Name;
            public string Desc;
            public int RewardCoins;
        }

        public static LifeSystem Instance { get; private set; }
        public event Action Changed;
        public event Action FishingStarted;
        public event Action CookingRequested;

        public static readonly Recipe[] Recipes =
        {
            new Recipe { Name = "清露鱼汤", Desc = "晨露煨鲜，汤清味长。", FishCost = 2, HerbCost = 1, BuffType = 1, BuffText = "攻击 +20% · 五分钟" },
            new Recipe { Name = "百花糕", Desc = "揉草香入糕，踏花如飞。", FishCost = 0, HerbCost = 3, BuffType = 2, BuffText = "移速 +12% · 五分钟" },
            new Recipe { Name = "枫糖烤鱼", Desc = "枫糖薄裹，慢火炙香。", FishCost = 3, HerbCost = 1, BuffType = 3, BuffText = "每秒回复 1.5% 气血 · 五分钟" }
        };

        public static readonly Achievement[] Achievements =
        {
            new Achievement { Name = "初试钓竿", Desc = "钓得一尾游鱼。", RewardCoins = 100 },
            new Achievement { Name = "鱼谱初成", Desc = "鱼谱录入三种游鱼。", RewardCoins = 300 },
            new Achievement { Name = "百鱼之友", Desc = "累计钓得十尾游鱼。", RewardCoins = 500 },
            new Achievement { Name = "采药入山", Desc = "累计采得十株灵草。", RewardCoins = 300 },
            new Achievement { Name = "烟火人间", Desc = "亲手制成三份料理。", RewardCoins = 400 },
            new Achievement { Name = "守护之人", Desc = "击败一位大区守护者。", RewardCoins = 600 }
        };

        private static FishDef[] Shoal(int realm, string common, string uncommon, string rare)
        {
            string region = RealmMapCatalog.RegionNames[realm];
            return new[]
            {
                new FishDef { Name = common, Rarity = 0, RealmName = region },
                new FishDef { Name = uncommon, Rarity = 1, RealmName = region },
                new FishDef { Name = rare, Rarity = 2, RealmName = region }
            };
        }

        private static readonly FishDef[][] shoals =
        {
            Shoal(0, "樱川鲫", "花瓣鱼", "映月鲤"),
            Shoal(1, "竹涧鲦", "青篁鳜", "听雨银鳞"),
            Shoal(2, "沙汀鲻", "潮纹鲈", "沧海珠鲷"),
            Shoal(3, "枫溪鳊", "丹叶鲑", "流霞锦鲤"),
            Shoal(4, "寒潭鲫", "霜须鳕", "雪魄玉鳟"),
            Shoal(5, "烟泽鳅", "紫荇鲂", "浮梦金鳝"),
            Shoal(6, "石泉鲴", "星斑鳜", "云阙龙鲤")
        };

        public static FishDef[] FishFor(int realm) => realm >= 0 && realm < shoals.Length ? shoals[realm] : Array.Empty<FishDef>();

        private const string FishProgress = "@fish=";
        private const string HerbProgress = "@herb=";
        private const float Ground = .16f;
        private static readonly Vector3 stove = new Vector3(2.4f, Ground, 3.4f);
        private readonly Vector3[] docks = new Vector3[2];
        private readonly GameObject[] plants = new GameObject[3];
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

        private bool Offline => world != null && combat != null && combat.LifeOffline && state != null;
        public int ActiveBuffType => Offline && state.FoodBuffRemaining > 0f ? state.FoodBuff : 0;
        public float BuffRemainingSeconds => ActiveBuffType != 0 ? state.FoodBuffRemaining : 0f;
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
            SyncMap();
            Changed?.Invoke();
        }

        public bool FishKnown(string name) => state != null && !string.IsNullOrEmpty(name) && name[0] != '@' && state.FishSpecies.Contains(name);
        public int FishStock => state != null ? state.FishStock : 0;
        public int Herbs => state != null ? state.Herbs : 0;

        public int DistinctFish
        {
            get
            {
                if (state == null) return 0;
                int count = 0;
                foreach (FishDef[] shoal in shoals)
                    foreach (FishDef fish in shoal)
                        if (FishKnown(fish.Name)) count++;
                return count;
            }
        }

        // The two reserved list entries persist achievement progress independently of spendable stock.
        private int Progress(string prefix, int floor)
        {
            int count = Mathf.Clamp(floor, 0, 10);
            foreach (string entry in state.FishSpecies)
                if (entry != null && entry.StartsWith(prefix, StringComparison.Ordinal) && int.TryParse(entry.Substring(prefix.Length), out int value))
                    count = Mathf.Max(count, Mathf.Clamp(value, 0, 10));
            return count;
        }

        private void Advance(string prefix, int floor)
        {
            int value = Mathf.Min(10, Progress(prefix, floor) + 1);
            List<string> entries = state.FishSpecies;
            for (int i = entries.Count - 1; i >= 0; i--)
                if (entries[i] != null && entries[i].StartsWith(prefix, StringComparison.Ordinal)) entries.RemoveAt(i);
            entries.Add(prefix + value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        public bool Completed(int index)
        {
            if (state == null) return false;
            switch (index)
            {
                case 0: return DistinctFish > 0 || Progress(FishProgress, state.FishStock) >= 1;
                case 1: return DistinctFish >= 3;
                case 2: return Progress(FishProgress, state.FishStock) >= 10;
                case 3: return Progress(HerbProgress, state.Herbs) >= 10;
                case 4: return state.CookCount >= 3;
                case 5: return state.BossMask != 0;
                default: return false;
            }
        }

        public bool Claimed(int index) => state != null && index >= 0 && index < Achievements.Length && (state.AchievementClaimed & (1 << index)) != 0;

        public void Claim(int index)
        {
            if (!Offline || !Completed(index) || Claimed(index)) return;
            state.AchievementClaimed |= 1 << index;
            AddCoins(Achievements[index].RewardCoins);
            save?.Invoke();
            Changed?.Invoke();
        }

        private void AddCoins(int amount) => state.Coins = Mathf.Min(state.Coins, int.MaxValue - amount) + amount;

        public bool CanCook(Recipe recipe) => Offline && recipe != null && Array.IndexOf(Recipes, recipe) >= 0 && state.FishStock >= recipe.FishCost && state.Herbs >= recipe.HerbCost;

        public bool Cook(Recipe recipe)
        {
            if (!CanCook(recipe)) return false;
            state.FishStock -= recipe.FishCost;
            state.Herbs -= recipe.HerbCost;
            state.CookCount = Mathf.Min(state.CookCount, int.MaxValue - 1) + 1;
            state.FoodBuff = recipe.BuffType;
            state.FoodBuffRemaining = 300f;
            bool firstMilestone = state.CookCount == 3 && Completed(4);
            save?.Invoke();
            notify?.Invoke(firstMilestone ? recipe.Name + "已成 · 烟火人间" : recipe.Name + "已成");
            Changed?.Invoke();
            return true;
        }

        private enum Activity { None, Fish, Cook, Gather }

        private Activity FindAction(Vector3 hero, out int plant)
        {
            plant = -1;
            if (!Offline) return Activity.None;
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
                    Advance(HerbProgress, state.Herbs);
                    state.Herbs = Mathf.Min(state.Herbs, int.MaxValue - 1) + 1;
                    if (state.HerbTotal < int.MaxValue) state.HerbTotal++;
                    AddCoins(10);
                    save?.Invoke();
                    notify?.Invoke("采得灵草 · 银两 +10");
                    Changed?.Invoke();
                    return true;
                default:
                    return false;
            }
        }

        public void BeginFishing()
        {
            if (Offline && FindAction(world.HeroGroundPosition, out _) == Activity.Fish) StartCast();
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
            if (!Offline || !FishingActive) return;
            if (realm != world.RealmIndex || submap != combat.LifeSubmap) { SyncMap(); return; }
            if (FishingState == 1) { SetPhase(4, "收线太早，鱼儿还未上钩", 2.2f); return; }
            if (FishingState != 2) { CloseFishing(); return; }
            int draw = UnityEngine.Random.Range(0, 100);
            int rarity = draw < 65 ? 0 : draw < 93 ? 1 : 2;
            FishDef fish = shoals[realm][rarity];
            int coins = rarity == 0 ? 20 : rarity == 1 ? 60 : 150;
            Advance(FishProgress, state.FishStock);
            state.FishStock = Mathf.Min(99, state.FishStock + 1);
            if (state.FishTotal < int.MaxValue) state.FishTotal++;
            if (!FishKnown(fish.Name)) state.FishSpecies.Add(fish.Name);
            AddCoins(coins);
            string hint = "钓得" + fish.Name + " · 银两 +" + coins;
            SetPhase(3, hint, 2.2f);
            save?.Invoke();
            notify?.Invoke(hint);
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
            if (!Offline)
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
            if (nextRealm < 0 || nextRealm >= shoals.Length || nextSubmap < 0 || nextSubmap >= RealmMapCatalog.Count(nextRealm)) return;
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
            for (int i = 0; i < plants.Length; i++)
            {
                int k = 1 + 2 * i;
                Vector3 tangent = route[k + 1] - route[k - 1];
                Vector3 side = new Vector3(tangent.z, 0f, -tangent.x).normalized;
                if (side.sqrMagnitude < .01f) side = Vector3.right;
                Vector3 position = world.ConstrainPosition(route[k] + side * (i == 1 ? -4f : 4f));
                position.y = Ground;
                plants[i] = BuildHerb(position);
            }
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
            realm = submap = -1;
            dockCount = 0;
        }

        private static Material Tint(Shader shader, float r, float g, float b) => new Material(shader) { color = new Color(r, g, b) };

        private void EnsureMaterials()
        {
            if (stone != null) return;
            Shader shader = Shader.Find("Standard");
            stone = Tint(shader, .35f, .33f, .30f);
            iron = Tint(shader, .15f, .17f, .17f);
            ember = Tint(shader, .48f, .14f, .05f);
            ember.EnableKeyword("_EMISSION");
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
