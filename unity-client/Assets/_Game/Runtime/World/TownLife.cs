using UnityEngine;
using UnityEngine.UI;

namespace Lunhui
{
    /// <summary>
    /// Wandering travellers that make the home town feel inhabited: they stroll
    /// between plaza waypoints, wear floating name plates and murmur short lines
    /// of period dialogue above their heads.
    /// </summary>
    public sealed class TownLife : MonoBehaviour
    {
        private sealed class Wanderer
        {
            public Transform Root;
            public CharacterVisual Art;
            public Transform LabelRoot;
            public Text Bubble;
            public Vector3 Target;
            public float Speed;
            public float Wait;
            public float ChatterAt;
            public float BubbleUntil;
            public string[] Lines;
        }

        private static readonly string[] Names = { "听雨", "归舟", "照雪", "云岫", "清越", "逐风" };
        private static readonly string[][] Speech =
        {
            new[] { "今年的樱花开得真好。", "风里有海的气息。" },
            new[] { "听说晚照枫林落了雪。", "船到桥头自然直。" },
            new[] { "夜里能看见流萤。", "山高月小，水落石出。" },
            new[] { "你要去云海仙境吗？", "我在此地，等一个人。" },
            new[] { "剑穗该换新的了。", "江湖路远，珍重。" },
            new[] { "春花秋月，皆是好时光。", "别忘了尝一碗花溪的甜汤。" }
        };
        private static readonly Vector3[] Patrol =
        {
            new Vector3(-6f, .16f, -3.5f), new Vector3(6.2f, .16f, -3.2f),
            new Vector3(6.4f, .16f, 9.4f), new Vector3(-6.2f, .16f, 9.2f),
            new Vector3(0.6f, .16f, 3.8f), new Vector3(-3.6f, .16f, 12.2f)
        };

        private PrototypeWorld world;
        private Transform root;
        public static TownLife Instance { get; private set; }
        private Wanderer[] walkers;
        private readonly System.Collections.Generic.Dictionary<Transform, (string Name, string Action)> travelerNames =
            new System.Collections.Generic.Dictionary<Transform, (string Name, string Action)>();

        public static bool FindNearest(Vector3 hero, out string displayName)
        {
            return FindNearest(hero, out displayName, out _);
        }

        internal static bool FindNearest(Vector3 hero, out string displayName, out string action)
        {
            displayName = string.Empty;
            action = string.Empty;
            var town = Instance;
            if (town == null || !town.isActiveAndEnabled || town.walkers == null) return false;

            Transform nearest = null;
            float nearestSquared = 3.2f * 3.2f;
            foreach (var walker in town.walkers)
            {
                var root = walker?.Root;
                if (root == null || !root.gameObject.activeInHierarchy) continue;
                float squared = (root.position - hero).sqrMagnitude;
                if (squared > nearestSquared || (nearest != null && squared == nearestSquared)) continue;
                nearest = root;
                nearestSquared = squared;
            }
            if (nearest == null) return false;

            if (!town.travelerNames.TryGetValue(nearest, out var entry))
            {
                string name = nearest.name.Replace("旅人 · ", "");
                entry = (name, "交谈 · " + name);
                town.travelerNames.Add(nearest, entry);
            }
            displayName = entry.Name;
            action = entry.Action;
            return true;
        }

        /// <summary>自动任务用：返回最近的旅人（不限距离），旅人只在主城可见。</summary>
        internal static bool FindNearestWalker(Vector3 hero, out Transform root)
        {
            root = null;
            var town = Instance;
            if (town == null || !town.isActiveAndEnabled || town.walkers == null) return false;
            float best = float.MaxValue;
            foreach (var walker in town.walkers)
            {
                var candidate = walker?.Root;
                if (candidate == null || !candidate.gameObject.activeInHierarchy) continue;
                float squared = (candidate.position - hero).sqrMagnitude;
                if (squared >= best) continue;
                best = squared;
                root = candidate;
            }
            return root != null;
        }
        private Camera viewCamera;

        public static void Create(PrototypeWorld world)
        {
            if (world == null || world.GetComponentInChildren<TownLife>(true) != null) return;
            var holder = new GameObject("Town Wanderers");
            holder.transform.SetParent(world.transform, false);
            var life = holder.AddComponent<TownLife>();
            Instance = life;
            life.world = world;
            life.root = holder.transform;
            life.Build();
        }

        private void Build()
        {
            walkers = new Wanderer[Names.Length];
            for (int i = 0; i < walkers.Length; i++)
            {
                var npc = new Wanderer();
                var host = new GameObject("旅人 · " + Names[i]).transform;
                host.SetParent(root, false);
                host.position = Patrol[(i + 2) % Patrol.Length];
                npc.Root = host;
                npc.Art = CharacterVisual.Create(host);
                npc.Art.SetFemale(i % 2 == 0);
                npc.Art.SetCareer(i % 3);
                npc.Speed = 1.05f + (i % 3) * .12f;
                npc.Target = Patrol[(i + 4) % Patrol.Length];
                npc.Lines = Speech[i % Speech.Length];
                npc.ChatterAt = Time.unscaledTime + 3f + i * 1.7f;
                BuildPlate(npc, Names[i]);
                walkers[i] = npc;
            }
        }

        private void BuildPlate(Wanderer npc, string displayName)
        {
            var canvasObject = new GameObject("旅人名牌", typeof(RectTransform), typeof(Canvas));
            canvasObject.transform.SetParent(npc.Root, false);
            canvasObject.transform.localPosition = Vector3.up * 2.55f;
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 30;
            var rect = canvasObject.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(260, 86);
            rect.localScale = Vector3.one * .008f;
            var label = UiKit.Label(rect, displayName + " · 旅人", 0, 0, 260, 34, 22, new Color(1f, .95f, .82f), TextAnchor.MiddleCenter);
            label.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, .8f);
            npc.Bubble = UiKit.Label(rect, "", 0, 34, 260, 50, 18, new Color(1f, 1f, 1f, 0f), TextAnchor.MiddleCenter);
            npc.Bubble.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, .75f);
            npc.Bubble.horizontalOverflow = HorizontalWrapMode.Wrap;
            npc.LabelRoot = canvasObject.transform;
        }

        private void Update()
        {
            bool visible = world != null && world.RealmIndex == 0;
            if (root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
            if (!visible || walkers == null) return;
            float dt = Mathf.Min(Time.deltaTime, .05f);
            float now = Time.unscaledTime;
            for (int i = 0; i < walkers.Length; i++)
            {
                var npc = walkers[i];
                if (npc.Root == null) continue;
                Vector3 toHero = world.HeroGroundPosition - npc.Root.position;
                toHero.y = 0f;
                if (toHero.sqrMagnitude < 6.76f) npc.Wait = Mathf.Max(npc.Wait, .25f);
                if (npc.Wait > 0f)
                {
                    npc.Wait -= dt;
                    npc.Art.Move(0f);
                }
                else
                {
                    Vector3 delta = npc.Target - npc.Root.position;
                    delta.y = 0f;
                    float distance = delta.magnitude;
                    if (distance < .3f)
                    {
                        npc.Target = Patrol[UnityEngine.Random.Range(0, Patrol.Length)];
                        npc.Wait = UnityEngine.Random.Range(.8f, 2.6f);
                        npc.Art.Move(0f);
                    }
                    else
                    {
                        npc.Root.position += delta / distance * (npc.Speed * dt);
                        npc.Root.rotation = Quaternion.Slerp(npc.Root.rotation, Quaternion.LookRotation(delta), 6f * dt);
                        npc.Art.Move(.45f);
                    }
                }
                if (now >= npc.ChatterAt)
                {
                    npc.ChatterAt = now + UnityEngine.Random.Range(7f, 13f);
                    npc.Bubble.text = npc.Lines[UnityEngine.Random.Range(0, npc.Lines.Length)];
                    npc.BubbleUntil = now + 2.2f;
                }
                Color bubble = npc.Bubble.color;
                bubble.a = npc.BubbleUntil > now ? Mathf.Clamp01((npc.BubbleUntil - now) / 1.1f) : 0f;
                npc.Bubble.color = bubble;
            }
        }

        private void LateUpdate()
        {
            if (walkers == null || !root.gameObject.activeSelf) return;
            if (viewCamera == null) viewCamera = world != null ? world.WorldCamera : null;
            if (viewCamera == null) return;
            Quaternion facing = viewCamera.transform.rotation;
            for (int i = 0; i < walkers.Length; i++)
            {
                var npc = walkers[i];
                if (npc.LabelRoot != null) npc.LabelRoot.rotation = facing;
            }
        }
    }
}
