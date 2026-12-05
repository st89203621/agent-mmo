using System.Collections.Generic;
using Lunhui.Rules;
using UnityEngine;

namespace Lunhui
{
    public sealed class RealmMapDefinition
    {
        public readonly int Realm;
        public readonly int Submap;
        public readonly string Id;
        public readonly string Name;
        public readonly string Landmark;
        public readonly string Journey;
        public readonly Color Accent;
        public readonly bool HasEnemies;
        public readonly string BossName;
        public readonly string[] MemoryNames;

        public RealmMapDefinition(int realm, int submap, string id, string name, string landmark, string journey,
            Color accent, bool hasEnemies, string bossName, string[] memoryNames)
        {
            Realm = realm; Submap = submap; Id = id; Name = name;
            Landmark = landmark; Journey = journey; Accent = accent;
            HasEnemies = hasEnemies; BossName = bossName; MemoryNames = memoryNames ?? new string[0];
        }
    }

    /// <summary>地图清单单一真源是 config/gameplay/maps.json（经 GameplayConfig 加载）。</summary>
    public static class RealmMapCatalog
    {
        public const int MaxSubmaps = 3;
        public static readonly int[] RomanticRealms = { 0, 1, 2, 5, 6 };

        private static RealmMapDefinition[] maps;
        private static string[] regionNames;
        private static RegionDef[] regions;

        public static RealmMapDefinition[] Maps { get { Ensure(); return maps; } }
        public static string[] RegionNames { get { Ensure(); return regionNames; } }

        public static RegionDef Region(int realm)
        {
            Ensure();
            return regions[Mathf.Clamp(realm, 0, regions.Length - 1)];
        }

        public static int Count(int realm)
        {
            Ensure();
            int count = 0;
            foreach (RealmMapDefinition map in maps) if (map.Realm == realm) count++;
            return Mathf.Max(1, count);
        }

        public static RealmMapDefinition Get(int realm, int submap = 0)
        {
            Ensure();
            realm = Mathf.Clamp(realm, 0, regionNames.Length - 1);
            submap = Mathf.Clamp(submap, 0, Count(realm) - 1);
            foreach (RealmMapDefinition map in maps) if (map.Realm == realm && map.Submap == submap) return map;
            return maps[0];
        }

        public static Vector3[] MainRoute(int realm, int submap)
            => realm == 3 || realm == 4 ? ConfigRoute(realm, submap) : LegacyRoute(realm, submap);

        private static void Ensure()
        {
            if (maps != null) return;
            GameplayConfig.EnsureLoaded();
            MapsConfig source = GameplayConfig.maps;
            regions = source.regions;
            regionNames = new string[regions.Length];
            for (int i = 0; i < regions.Length; i++) regionNames[i] = regions[i].name;

            var built = new List<RealmMapDefinition>(source.maps.Length);
            foreach (MapDef map in source.maps)
            {
                RegionDef region = regions[Mathf.Clamp(map.realm, 0, regions.Length - 1)];
                var accent = new Color((float)region.accentR, (float)region.accentG, (float)region.accentB);
                built.Add(new RealmMapDefinition(map.realm, map.submap, map.id, map.name, map.landmark, map.journey,
                    accent, map.hasEnemies != 0, map.bossName, map.memoryNames));
            }
            maps = built.ToArray();
        }

        /// <summary>新大区（天枢基地/赤壁城寨）按 maps.json 的点位生成路线，保证路径与敌人、回忆、宝箱对齐。</summary>
        private static Vector3[] ConfigRoute(int realm, int submap)
        {
            RegionDef region = Region(realm);
            float direction = submap == 1 ? 1 : -1;
            float reach = Mathf.Max(8f, region.width * .3f);
            var route = new List<Vector3> { new Vector3(0, 0, -16), new Vector3(0, 0, 0) };
            for (int i = 0; i < region.enemyPoints.Length; i++)
            {
                PointDef point = region.enemyPoints[i];
                route.Add(new Vector3(point.x, 0, point.z));
                if (i + 1 >= region.enemyPoints.Length) continue;
                float midZ = (point.z + region.enemyPoints[i + 1].z) * .5f;
                route.Add(new Vector3((i % 2 == 0 ? direction : -direction) * reach, 0, midZ));
            }
            route.Add(new Vector3(region.chestPoint.x, 0, region.chestPoint.z));
            route.Add(new Vector3(0, 0, region.maxZ - 3));
            return route.ToArray();
        }

        /// <summary>已上线大区沿用既有路线，避免改动已验收的画面。</summary>
        private static Vector3[] LegacyRoute(int realm, int submap)
        {
            float direction = submap == 1 ? 1 : -1;
            float reach = realm == 2 ? 9 : realm == 5 ? 14 : 12;
            return new[]
            {
                new Vector3(0, 0, -16), new Vector3(0, 0, 0), new Vector3(-3, 0, 22),
                new Vector3(direction * reach, 0, 31), new Vector3(4, 0, 38),
                new Vector3(-direction * reach, 0, 48), new Vector3(-4, 0, 57),
                new Vector3(direction * reach, 0, 65), new Vector3(4, 0, 74),
                new Vector3(-2, 0, 79), new Vector3(-direction * reach, 0, 87),
                new Vector3(0, 0, 96), new Vector3(0, 0, 112)
            };
        }
    }
}
