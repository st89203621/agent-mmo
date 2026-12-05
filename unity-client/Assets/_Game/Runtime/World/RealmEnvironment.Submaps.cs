using UnityEngine;

namespace Lunhui
{
    public sealed partial class RealmEnvironment
    {
        private void AddSubmapArt(Transform root, int realm, int submap)
        {
            if (realm == 2)
            {
                for (int i = 0; i < 10; i++)
                {
                    float z = 7 + i * 10;
                    ImportedProp(root, "tree_palmDetailedTall", new Vector3(i % 2 == 0 ? -18 : 19, .1f, z), 5.2f + i % 3 * .5f, i * 61);
                }
                ImportedProp(root, "canoe", new Vector3(23, .1f, submap == 1 ? 25 : 60), .72f, 24);
            }
            else if (realm == 5 && submap == 1)
            {
                for (int i = 0; i < 12; i++)
                    ImportedProp(root, "crops_bambooStageB", new Vector3(i % 2 == 0 ? -19 : 20, .1f, 6 + i * 10), 4.7f, i * 43);
            }
            else if (realm == 4 && submap == 1)
            {
                // 江上连环：渡舟泊在连环战船之间的江面上。
                ImportedProp(root, "canoe", new Vector3(25, .2f, 28), .8f, 18);
                ImportedProp(root, "canoe", new Vector3(-25.5f, .2f, 60), .8f, -24);
                ImportedProp(root, "canoe", new Vector3(24.5f, .2f, 92), .8f, 32);
            }
            // 天枢基地与赤壁城寨是硬朗的机甲/军寨风格，不铺花。
            if (realm != 2 && realm != 3 && realm != 4)
            {
                string[] flowers = { "flower_purpleA", "flower_yellowB", "flower_redC" };
                for (int i = 0; i < 15; i++)
                {
                    float side = i % 2 == 0 ? -1 : 1;
                    ImportedProp(root, flowers[i % flowers.Length], new Vector3(side * 17, .13f, 6 + i * 7), .65f, i * 73);
                }
            }
            if (realm == 6 && submap == 2)
            {
                for (int i = 0; i < 8; i++)
                    ImportedProp(root, i % 2 == 0 ? "lily_large" : "lily_small", new Vector3(-30 + i % 3 * 2, .19f, 34 + i / 3 * 3), .24f, i * 39);
            }
        }

        private void ImportedProp(Transform root, string asset, Vector3 position, float height, float yaw)
        {
            GameObject prefab = Resources.Load<GameObject>("Art/MapExpansion/KenneyNature/" + asset);
            if (prefab == null) return;
            Transform prop = Instantiate(prefab, root, false).transform;
            prop.name = "Nature " + asset;
            prop.localPosition = Vector3.zero;
            prop.localRotation = Quaternion.identity;
            prop.localScale = Vector3.one;
            Renderer[] renderers = prop.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) { Destroy(prop.gameObject); return; }
            foreach (Renderer renderer in renderers)
            {
                Material[] source = renderer.sharedMaterials;
                for (int i = 0; i < source.Length; i++) source[i] = NatureMaterial(source[i]);
                renderer.sharedMaterials = source;
            }
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
            float scale = height / Mathf.Max(bounds.size.y, .05f);
            prop.localScale = Vector3.one * scale;
            Vector3 origin = root.InverseTransformPoint(bounds.center);
            origin.y = root.InverseTransformPoint(new Vector3(bounds.center.x, bounds.min.y, bounds.center.z)).y;
            prop.localRotation = Quaternion.Euler(0, yaw, 0);
            prop.localPosition = position - prop.localRotation * origin * scale;
        }

        private Material NatureMaterial(Material source)
        {
            if (source == null) return materials["leaf"];
            string key = "imported-" + source.name;
            if (materials.TryGetValue(key, out Material existing)) return existing;
            Material material = new Material(source) { name = key, enableInstancing = true };
            string name = source.name.ToLowerInvariant();
            if (name.Contains("leafsgreen") || name == "grass") material.color = new Color(.3f, .49f, .24f);
            else if (name.Contains("woodbark")) material.color = new Color(.48f, .35f, .24f);
            else if (name.Contains("wood")) material.color = new Color(.63f, .46f, .3f);
            material.SetFloat("_Glossiness", .12f);
            owned.Add(material); materials.Add(key, material);
            return material;
        }

        private void BuildSubmap(Transform root, int realm, int submap)
        {
            int last = GateZ(realm);
            if (realm == 5) Ground(root, "lawn", 100, 158, 58);
            else if (realm == 3) Ground(root, "darkMetal", 76, 145, 56);
            else if (realm == 4) { Terrain(root, "earth", 447, 48, 76, 56); Ground(root, "earth", 88, 145, 56); }
            else ExtendedGround(root, realm == 2 ? 2 : 0);
            SubmapRoutes(root, realm, submap);
            if (realm < 2) GardenBridge(root, new Vector3(-2, 0, 79));
            switch (realm)
            {
                case 0: BlossomSubmap(root, submap); break;
                case 1: MapleSubmap(root, submap); break;
                case 2: CoastSubmap(root, submap); break;
                case 3: MechSubmap(root, submap); break;
                case 4: KingdomSubmap(root, submap); break;
                case 5: CloudSubmap(root, submap); break;
                case 6: CanalSubmap(root, submap); break;
            }
            Gate(root, new Vector3(0, 0, last), realm == 2 ? 9 : realm == 3 ? 12 : realm == 4 ? 14 : 11,
                realm == 1 ? "darkWood" : realm == 3 ? "metal" : "redWood", realm == 3 ? "darkMetal" : realm == 4 ? "roof" : "blueRoof");
            Lantern(root, new Vector3(-5, 0, 4));
            Lantern(root, new Vector3(5, 0, 4));
        }

        /// <summary>终点门楼位置：扩展大区取 maps.json 的 maxZ，短图沿用既有的 112。</summary>
        private static int GateZ(int realm)
        {
            try
            {
                Lunhui.Rules.GameplayConfig.EnsureLoaded();
                foreach (Lunhui.Rules.RegionDef region in Lunhui.Rules.GameplayConfig.maps.regions)
                    if (region.realm == realm) return region.extended != 0 ? region.maxZ : 112;
            }
            catch (System.Exception) { }
            return realm >= 3 && realm <= 5 ? 128 : 112;
        }

        private void SubmapRoutes(Transform root, int realm, int submap)
        {
            Vector3[] route = RealmMapCatalog.MainRoute(realm, submap);
            string material = realm == 3 ? "metal" : realm == 4 ? "stone" : "path";
            string mainName = realm == 3 ? "星轨回廊主航线" : realm == 4 ? "赤壁驿道" : "曲折花径";
            string branchName = realm == 3 ? "回廊支径" : realm == 4 ? "营寨支径" : "环游支径";
            string viewName = realm == 3 ? "观测支径" : realm == 4 ? "点将支径" : "观景支径";
            float width = realm == 3 ? 9.6f : realm == 4 ? 7.2f : 5.2f;
            for (int i = 0; i < route.Length - 1; i++)
            {
                Vector3 from = route[i], to = route[i + 1];
                if (realm < 2 && from.z < 80.6f && to.z > 77.4f) continue;
                RouteBand(root, mainName, new[] { from + Vector3.up * .13f, to + Vector3.up * .13f }, width, material);
            }
            int last = GateZ(realm);
            Vector3 tail = route[route.Length - 1];
            if (last > tail.z + .5f)
            {
                if (realm == 5) RouteBand(root, "登云长阶", new[] { new Vector3(0, .13f, tail.z), new Vector3(0, .13f, last) }, 6, "chalk");
                else RouteBand(root, mainName, new[] { new Vector3(0, .13f, tail.z), new Vector3(0, .13f, last) }, width, material);
            }
            float side = submap == 1 ? -1 : 1;
            if (realm == 3 || realm == 4)
            {
                // 新大区的支径起止点对齐 maps.json 的敌人点位，与主航线闭合成环。
                RouteBand(root, branchName, new[]
                {
                    new Vector3(-3, .135f, 20), new Vector3(side * 18, .135f, 26),
                    new Vector3(side * 20, .135f, 38), new Vector3(4, .135f, 44)
                }, 3.3f, material);
                RouteBand(root, viewName, new[]
                {
                    new Vector3(-4, .135f, 70), new Vector3(-side * 17, .135f, 82),
                    new Vector3(-side * 20, .135f, 92), new Vector3(4, .135f, 96)
                }, 3.1f, material);
                return;
            }
            RouteBand(root, branchName, new[]
            {
                new Vector3(-3, .135f, 22), new Vector3(side * 18, .135f, 27),
                new Vector3(side * 20, .135f, 41), new Vector3(-4, .135f, 57)
            }, 3.3f, material);
            RouteBand(root, viewName, new[]
            {
                new Vector3(4, .135f, 74), new Vector3(-side * 17, .135f, 84),
                new Vector3(-side * 20, .135f, 98), new Vector3(0, .135f, 104)
            }, 3.1f, material);
        }


        private void BlossomSubmap(Transform root, int submap)
        {
            if (submap == 1)
            {
                for (int i = 0; i < 9; i++)
                {
                    float z = 9 + i * 11;
                    Tree(root, new Vector3(-26, .1f, z), 1.15f, true);
                    Tree(root, new Vector3(27, .1f, z + 4), 1.32f, true);
                    Lantern(root, new Vector3(i % 2 == 0 ? -14 : 14, .1f, z));
                    FlowerPatch(root, new Vector3(-19, .14f, z), 3.8f, 3100 + i, "flowers");
                }
                RestGarden(root, new Vector3(-24, 0, 39), true);
                RestGarden(root, new Vector3(24, 0, 98), true);
                Pond(root, new Vector3(24, 0, 24), 6.2f, "water");
                Pond(root, new Vector3(-24, 0, 96), 6.5f, "water");
                Gate(root, new Vector3(0, 0, 10), 11, "redWood", "blueRoof");
                Horizon(root, 3110, "moss", 15);
            }
            else
            {
                for (int i = 0; i < 15; i++)
                {
                    float z = -8 + i * 9;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Rock(root, new Vector3(side * (36 + i % 3 * 4), -2, z), new Vector3(6, 10 + i % 4 * 3, 6), 3300 + i * 3 + side, "moss");
                        Tree(root, new Vector3(side * (25 + i % 2 * 4), .1f, z + 2), 1.28f, true);
                    }
                }
                Waterfall(root, new Vector3(-26, 0, 57), 5, 18);
                Pond(root, new Vector3(-25, 0, 56), 5.8f, "water");
                RuinArch(root, new Vector3(22, 0, 90));
                RestGarden(root, new Vector3(24, 0, 30), false);
                MeadowEdges(root, 3390, "flowers");
                Horizon(root, 3310, "moss", 32);
            }
        }

        private void MapleSubmap(Transform root, int submap)
        {
            for (int i = 0; i < 22; i++)
            {
                float side = i % 2 == 0 ? -1 : 1;
                float z = -8 + i / 2 * 12;
                Tree(root, new Vector3(side * (25 + i % 3 * 3), .1f, z), 1.25f + i % 3 * .17f, false);
                FlowerPatch(root, new Vector3(side * 19, .13f, z + 3), 4, 3700 + i, "meadow");
            }
            if (submap == 1)
            {
                for (int i = 0; i < 11; i++)
                {
                    float side = i % 2 == 0 ? -1 : 1;
                    Rock(root, new Vector3(side * 35, -2, i * 12), new Vector3(8, 9 + i % 3 * 3, 8), 3500 + i, "stone");
                }
                RuinArch(root, new Vector3(0, 0, 8));
                RuinArch(root, new Vector3(20, 0, 55));
                RestGarden(root, new Vector3(-23, 0, 37), false);
                RestGarden(root, new Vector3(24, 0, 95), false);
                Horizon(root, 3550, "stone", 29);
            }
            else
            {
                Pond(root, new Vector3(41, 0, 65), 16, "water");
                Pond(root, new Vector3(-39, 0, 25), 13, "water");
                RestGarden(root, new Vector3(23, 0, 89), false);
                RestGarden(root, new Vector3(-24, 0, 34), true);
                CourtyardHouse(root, new Vector3(-25, 0, 108), 8, 7, "darkWood", "blueRoof");
                for (int i = 0; i < 14; i++)
                    Box(root, "湖边枫木栈道", new Vector3(25, .16f, 44 + i * .66f), new Vector3(5.2f, .12f, .59f), "wood");
                Horizon(root, 3810, "moss", 13);
            }
        }

        private void CoastSubmap(Transform root, int submap)
        {
            for (int i = 0; i < 11; i++)
            {
                float z = -5 + i * 11;
                Tree(root, new Vector3(-26 - i % 2 * 4, .1f, z), 1.06f, i % 3 != 0);
                FlowerPatch(root, new Vector3(-20, .13f, z), 3.5f, 4100 + i, "flowers");
                Rock(root, new Vector3(Coastline(z) + 1, -.25f, z + 2), new Vector3(1.7f, .8f, 2.1f), 4120 + i, "chalk");
            }
            if (submap == 1)
            {
                RestGarden(root, new Vector3(-23, 0, 29), true);
                RestGarden(root, new Vector3(20, 0, 98), true);
                Sail(root, new Vector3(18, 0, 11), 4.2f, 4.8f, "cream");
                Sail(root, new Vector3(-20, 0, 63), 4.2f, 4.8f, "tealCloth");
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = new Vector3(18 + Mathf.Sin(i * .75f) * 3, .2f, 20 + i * 10);
                    Cylinder(root, "白贝螺纹", p, .48f, .22f, .22f, "cream", 12);
                }
                Ship(root, new Vector3(73, -.5f, 63));
            }
            else
            {
                for (int i = 0; i < 8; i++)
                    Rock(root, new Vector3(31 + i % 2 * 7, -1.8f, 10 + i * 14), new Vector3(5, 6 + i % 3 * 2, 5), 4300 + i, "chalk");
                Lighthouse(root, new Vector3(21, 0, 90));
                Lighthouse(root, new Vector3(-26, 0, 28));
                CourtyardHouse(root, new Vector3(-24, 0, 98), 7.8f, 6, "wood", "blueRoof");
                Ship(root, new Vector3(63, -.5f, 111));
                for (int i = 0; i < 10; i++) Lantern(root, new Vector3(i % 2 == 0 ? 15 : -15, .1f, 10 + i * 10));
            }
        }

        private void CloudSubmap(Transform root, int submap)
        {
            if (submap == 1)
            {
                for (int i = 0; i < 28; i++)
                {
                    float side = i % 2 == 0 ? -1 : 1;
                    Bamboo(root, new Vector3(side * (24 + i % 3 * 5), .1f, -5 + i / 2 * 10), 4600 + i);
                }
                RestGarden(root, new Vector3(-25, 0, 34), true);
                RestGarden(root, new Vector3(25, 0, 91), true);
                Pond(root, new Vector3(-26, 0, 85), 6, "water");
                Waterfall(root, new Vector3(-37, 0, 86), 4.2f, 16);
            }
            else
            {
                Pond(root, new Vector3(31, 0, 33), 11, "water");
                Pond(root, new Vector3(-31, 0, 92), 11, "water");
                RestGarden(root, new Vector3(24, 0, 89), true);
                RestGarden(root, new Vector3(-25, 0, 33), true);
                for (int i = 0; i < 16; i++)
                {
                    float side = i % 2 == 0 ? -1 : 1;
                    float z = i / 2 * 17;
                    Tree(root, new Vector3(side * 35, .1f, z), 1.02f, true);
                    DragonColumn(root, new Vector3(side * 23, .1f, z + 6), (int)side);
                }
                Cylinder(root, "观星仪台", new Vector3(0, .12f, 118), 9.5f, 9.5f, .05f, "chalk", 48);
                Ring(root, new Vector3(0, .16f, 118), 8.7f, 9, "gold", 64);
            }
            Horizon(root, 4790 + submap, "stone", submap == 1 ? 28 : 37);
        }

        private void CanalSubmap(Transform root, int submap)
        {
            if (submap == 1)
            {
                for (int i = 0; i < 5; i++)
                {
                    float z = 12 + i * 24;
                    CourtyardHouse(root, new Vector3(-25, 0, z), 7.8f, 7, "darkWood", "blueRoof");
                    CourtyardHouse(root, new Vector3(26, 0, z + 10), 7.4f, 7, "redWood", "blueRoof");
                    Lantern(root, new Vector3(-15, .1f, z));
                    Lantern(root, new Vector3(16, .1f, z + 8));
                    Tree(root, new Vector3(i % 2 == 0 ? -27 : 28, .1f, z + 12), .95f, true);
                }
                Box(root, "西侧水巷", new Vector3(-36, -.02f, 59), new Vector3(6, .08f, 150), "water");
                Box(root, "东侧水巷", new Vector3(36, -.02f, 59), new Vector3(6, .08f, 150), "water");
                RestGarden(root, new Vector3(-19, 0, 39), true);
                MarketStall(root, new Vector3(20, 0, 58), "tealCloth");
            }
            else
            {
                Pond(root, new Vector3(-37, 0, 42), 14, "water");
                Pond(root, new Vector3(39, 0, 88), 16, "water");
                RestGarden(root, new Vector3(-23, 0, 35), true);
                RestGarden(root, new Vector3(24, 0, 98), false);
                for (int i = 0; i < 18; i++)
                {
                    float side = i % 2 == 0 ? -1 : 1;
                    float z = -5 + i / 2 * 15;
                    Tree(root, new Vector3(side * (26 + i % 3 * 3), .1f, z), 1.1f, i % 3 == 0);
                    FlowerPatch(root, new Vector3(side * 19, .13f, z + 5), 3.8f, 4900 + i, "flowers");
                }
                Gate(root, new Vector3(0, 0, 8), 10, "darkWood", "blueRoof");
            }
            MeadowEdges(root, 4990 + submap, "flowers");
            Horizon(root, 4980 + submap, "moss", 17);
        }

        private void MechSubmap(Transform root, int submap)
        {
            // 天枢基地子图沿用主图的机库语言：外甲板、导光带、终端与货箱。
            for (int side = -1; side <= 1; side += 2)
            {
                Box(root, "基地外甲板", new Vector3(side * 37.3f, 3.8f, 56), new Vector3(1.4f, 7.4f, 145), "darkMetal");
                Box(root, "基地导光带", new Vector3(side * 36.5f, 5.8f, 56), new Vector3(.12f, .16f, 139), "cyan");
                foreach (float z in new[] { 12f, 50f, 74f, 108f })
                {
                    Console(root, new Vector3(side * 24f, .1f, z), -side * 28);
                    Crate(root, new Vector3(side * 26.5f, .72f, z + 2.6f), 1.25f, "metal");
                    Block(new Vector3(side * 26.5f, 0, z + 2.6f), 1.4f, 1.4f);
                }
            }
            Vector3[] nodes = { new Vector3(-3, .1f, 20), new Vector3(4, .1f, 44), new Vector3(-4, .1f, 70), new Vector3(4, .1f, 96), new Vector3(0, .1f, 118) };
            if (submap == 1)
            {
                // 星轨回廊：成对立柱与横梁围出长廊，星轨观测台立于回廊西侧。
                for (int i = 0; i < 10; i++)
                {
                    float z = 6 + i * 12;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float x = side * 15.5f;
                        Cylinder(root, "回廊立柱基座", new Vector3(x, .4f, z), .95f, .8f, .8f, "darkMetal", 12);
                        Cylinder(root, "回廊立柱", new Vector3(x, 4.2f, z), .42f, .34f, 6.8f, "metal", 12);
                        Box(root, "立柱导光条", new Vector3(x - side * .43f, 4.2f, z), new Vector3(.06f, 5.2f, .18f), "cyan");
                        Block(new Vector3(x, 0, z), 1.9f, 1.9f);
                    }
                    Beam(root, "回廊横梁", new Vector3(-15.5f, 7.75f, z), new Vector3(15.5f, 7.75f, z), .16f, "metal", 6);
                    Box(root, "横梁导光条", new Vector3(0, 7.52f, z), new Vector3(26f, .06f, .14f), "cyan");
                }
                Observatory(root, new Vector3(-26, .1f, 62));
                foreach (Vector3 node in nodes)
                {
                    Ring(root, node + Vector3.up * .06f, 3.1f, 3.28f, "cyan", 40);
                    Ring(root, node + Vector3.up * .065f, 4.3f, 4.42f, "gold", 48);
                }
            }
            else
            {
                // 核心穹顶：横向肋拱撑起穹顶大厅，核心反应堆立于东侧，整备机甲守在西门。
                for (int i = 0; i < 8; i++)
                {
                    float z = 8 + i * 16;
                    Vector3 previous = new Vector3(-37f, .2f, z);
                    for (int segment = 1; segment <= 12; segment++)
                    {
                        float angle = segment / 12f * Mathf.PI;
                        Vector3 next = new Vector3(-Mathf.Cos(angle) * 37f, .2f + Mathf.Sin(angle) * 17f, z);
                        Beam(root, "穹顶肋拱", previous, next, .22f, "darkMetal", 6);
                        previous = next;
                    }
                    Box(root, "穹顶肋灯", new Vector3(0, 17.3f, z), new Vector3(.6f, .14f, .6f), "cyan");
                }
                Beam(root, "穹顶脊梁", new Vector3(0, 17.2f, 8), new Vector3(0, 17.2f, 120), .26f, "metal", 6);
                for (int side = -1; side <= 1; side += 2)
                {
                    Beam(root, "穹顶侧檩", new Vector3(side * 26.2f, 12.2f, 8), new Vector3(side * 26.2f, 12.2f, 120), .18f, "metal", 6);
                    Beam(root, "穹顶内檩", new Vector3(side * 18.5f, 14.9f, 8), new Vector3(side * 18.5f, 14.9f, 120), .16f, "metal", 6);
                }
                ReactorCore(root, new Vector3(26, .1f, 62));
                MechDock(root, new Vector3(-27, .1f, 30));
                Block(new Vector3(-27, 0, 30), 10.5f, 7.5f);
                foreach (Vector3 node in nodes)
                {
                    Ring(root, node + Vector3.up * .06f, 2.2f, 2.34f, "amber", 40);
                    Ring(root, node + Vector3.up * .065f, 3.6f, 3.72f, "cyan", 48);
                }
            }
        }

        private void KingdomSubmap(Transform root, int submap)
        {
            if (submap == 1)
            {
                // 江上连环：两岸江面泊着铁索相连的战船，跨江铁索横贯驿道。
                for (int side = -1; side <= 1; side += 2)
                {
                    Box(root, "赤壁江面", new Vector3(side * 33f, .12f, 56), new Vector3(22f, .1f, 150f), "water");
                    LowWall(root, new Vector3(side * 21.4f, 0, 56), 0, 140, "wood");
                    for (int i = 0; i < 4; i++)
                    {
                        float z = 12 + i * 32;
                        Ship(root, new Vector3(side * 33f, .1f, z));
                        Block(new Vector3(side * 33f, 0, z), 6f, 15f);
                        if (i == 3) continue;
                        Vector3 from = new Vector3(side * 33f, 2.4f, z + 6.6f);
                        Vector3 to = new Vector3(side * 33f, 2.4f, z + 25.4f);
                        for (int link = 0; link < 4; link++)
                        {
                            float u0 = link / 4f, u1 = (link + 1) / 4f;
                            Beam(root, "连环铁索", Vector3.Lerp(from, to, u0) + Vector3.down * Mathf.Sin(u0 * Mathf.PI) * .8f,
                                Vector3.Lerp(from, to, u1) + Vector3.down * Mathf.Sin(u1 * Mathf.PI) * .8f, .11f, "darkMetal", 6);
                        }
                    }
                    // 一整条江面与护栏合并登记，避免相邻障碍互相推挤。
                    Block(new Vector3(side * 33f, 0, 56), 24f, 150f);
                    foreach (float z in new[] { 6f, 52f, 64f, 112f })
                        Flag(root, new Vector3(side * 19.5f, .1f, z), 5.6f, z > 40 ? "redCloth" : "tealCloth");
                }
                for (int i = 0; i < 3; i++)
                {
                    float z = 28 + i * 32;
                    Vector3 from = new Vector3(-30.5f, 6.2f, z), to = new Vector3(30.5f, 6.2f, z);
                    for (int link = 0; link < 8; link++)
                    {
                        float u0 = link / 8f, u1 = (link + 1) / 8f;
                        Beam(root, "跨江铁索", Vector3.Lerp(from, to, u0) + Vector3.down * Mathf.Sin(u0 * Mathf.PI) * 1.1f,
                            Vector3.Lerp(from, to, u1) + Vector3.down * Mathf.Sin(u1 * Mathf.PI) * 1.1f, .12f, "darkMetal", 6);
                    }
                }
                Horizon(root, 431, "stone", 12);
            }
            else
            {
                // 祭风台：七星高台立于西侧，旌旗、营帐与望楼沿驿道排开。
                WindAltar(root, new Vector3(-29, 0, 62));
                for (int side = -1; side <= 1; side += 2)
                    for (int i = 0; i < 6; i++)
                        Flag(root, new Vector3(side * 22f, .1f, 8 + i * 21.6f), 6.2f, i % 2 == 0 ? "redCloth" : "tealCloth");
                Tent(root, new Vector3(27, .1f, 22), 6.3f, 7.2f);
                Tent(root, new Vector3(-27, .1f, 104), 6.3f, 7.2f);
                Block(new Vector3(27, 0, 22), 7.1f, 8f);
                Block(new Vector3(-27, 0, 104), 7.1f, 8f);
                Watchtower(root, new Vector3(31, 0, 40));
                Watchtower(root, new Vector3(-31, 0, 88));
                Block(new Vector3(31, 0, 40), 4.8f, 4.8f);
                Block(new Vector3(-31, 0, 88), 4.8f, 4.8f);
                WeaponRack(root, new Vector3(22.5f, .1f, 28));
                WeaponRack(root, new Vector3(-22.5f, .1f, 110));
                Block(new Vector3(22.5f, 0, 28), 3.4f, 1.2f);
                Block(new Vector3(-22.5f, 0, 110), 3.4f, 1.2f);
                Barrel(root, new Vector3(24.5f, .1f, 16), .9f);
                Barrel(root, new Vector3(-24.5f, .1f, 98), .9f);
                for (int i = 0; i < 5; i++) Lantern(root, new Vector3(i % 2 == 0 ? 14 : -14, .1f, 12 + i * 22));
                Horizon(root, 447, "stone", 14);
            }
        }

        private void Observatory(Transform root, Vector3 p)
        {
            Cylinder(root, "观测台基座", p + Vector3.up * .4f, 5.2f, 4.7f, .8f, "darkMetal", 24);
            Cylinder(root, "观测台平台", p + Vector3.up * 1.05f, 4.1f, 4.1f, .5f, "metal", 24);
            Ring(root, p + Vector3.up * 1.32f, 3.4f, 3.62f, "cyan", 40);
            Cylinder(root, "观测塔身", p + Vector3.up * 4.6f, .95f, .6f, 6.6f, "metal", 16);
            Cylinder(root, "观测仪座", p + Vector3.up * 8.2f, 1.25f, 1.05f, .7f, "darkMetal", 16);
            Cylinder(root, "观测穹顶", p + Vector3.up * 9.3f, 1.5f, .35f, 1.5f, "darkMetal", 16);
            Beam(root, "观测镜筒", p + Vector3.up * 8.7f, p + new Vector3(2.6f, 11.2f, -1.4f), .3f, "metal", 10);
            Beam(root, "观测镜镜片", p + new Vector3(2.6f, 11.2f, -1.4f), p + new Vector3(2.95f, 11.45f, -1.6f), .34f, "cyan", 10);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI / 2 + Mathf.PI / 4;
                Beam(root, "观测台斜撑", p + new Vector3(Mathf.Cos(a) * 3.6f, 1.3f, Mathf.Sin(a) * 3.6f),
                    p + new Vector3(Mathf.Cos(a) * .7f, 5.4f, Mathf.Sin(a) * .7f), .16f, "metal", 6);
            }
            OrbitRing(root, p + Vector3.up * 8.4f, 4.6f, Quaternion.Euler(24, 0, 0), "gold");
            OrbitRing(root, p + Vector3.up * 8.4f, 3.8f, Quaternion.Euler(58, 60, 0), "cyan");
            OrbitRing(root, p + Vector3.up * 8.4f, 5.4f, Quaternion.Euler(-32, 120, 0), "metal");
            Block(p, 10.4f, 10.4f);
        }

        /// <summary>倾斜的星轨环：用现有梁图元首尾相接，避免引入新的网格机制。</summary>
        private void OrbitRing(Transform root, Vector3 center, float radius, Quaternion rotation, string material)
        {
            const int segments = 28;
            Vector3 previous = center + rotation * new Vector3(radius, 0, 0);
            for (int i = 1; i <= segments; i++)
            {
                float angle = i / (float)segments * Mathf.PI * 2;
                Vector3 next = center + rotation * new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius);
                Beam(root, "星轨环", previous, next, .09f, material, 6);
                previous = next;
            }
        }

        private void ReactorCore(Transform root, Vector3 p)
        {
            Cylinder(root, "反应堆基座", p + Vector3.up * .35f, 6.2f, 5.8f, .7f, "darkMetal", 28);
            Cylinder(root, "反应堆平台", p + Vector3.up * .95f, 5.2f, 5.2f, .5f, "metal", 28);
            Ring(root, p + Vector3.up * 1.22f, 4.4f, 4.62f, "amber", 48);
            Cylinder(root, "反应堆堆芯", p + Vector3.up * 5.4f, 1.5f, 1.5f, 8.4f, "cyan", 20);
            Cylinder(root, "堆芯护罩", p + Vector3.up * 1.6f, 2.2f, 1.9f, .8f, "darkMetal", 20);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3;
                Vector3 foot = p + new Vector3(Mathf.Cos(a) * 3.3f, 1.2f, Mathf.Sin(a) * 3.3f);
                Beam(root, "反应堆约束柱", foot, foot + Vector3.up * 7.4f, .26f, "metal", 8);
                Beam(root, "冷却管路", foot + Vector3.up * .5f, p + new Vector3(Mathf.Cos(a) * 5f, .5f, Mathf.Sin(a) * 5f), .2f, "darkMetal", 8);
            }
            for (int i = 0; i < 3; i++)
                Ring(root, p + Vector3.up * (2.8f + i * 2.3f), 3.05f, 3.55f, i == 1 ? "amber" : "gold", 40);
            Cylinder(root, "反应堆顶盖", p + Vector3.up * 9.3f, 3.9f, 1.6f, 1.4f, "darkMetal", 24);
            Cylinder(root, "堆顶信标", p + Vector3.up * 10.6f, .5f, .5f, 1.2f, "cyan", 12);
            Block(p, 12.4f, 12.4f);
        }

        private void WindAltar(Transform root, Vector3 p)
        {
            Box(root, "祭风台基", p + Vector3.up * .35f, new Vector3(14f, .7f, 14f), "stone");
            Box(root, "祭风台中层", p + Vector3.up * 1.05f, new Vector3(10.4f, .7f, 10.4f), "chalk");
            Box(root, "祭风高台", p + Vector3.up * 1.75f, new Vector3(6.8f, .7f, 6.8f), "stone");
            Ring(root, p + Vector3.up * 2.12f, 2.5f, 2.72f, "gold", 40);
            for (int i = 0; i < 4; i++)
            {
                float height = .7f - i * .175f;
                Box(root, "祭风台石阶", new Vector3(p.x + 7.35f + i * .7f, height * .5f, p.z), new Vector3(.7f, height, 3.4f), "chalk");
            }
            Beam(root, "祭风旗杆", p + Vector3.up * 2.1f, p + Vector3.up * 13.4f, .17f, "darkWood");
            Cylinder(root, "祭风旗杆顶", p + Vector3.up * 13.75f, .3f, 0, .7f, "gold", 8);
            Sail(root, p + new Vector3(0, 3.3f, 0), 3.4f, 9.4f, "redCloth");
            for (int x = -1; x <= 1; x += 2) for (int z = -1; z <= 1; z += 2)
            {
                Vector3 foot = p + new Vector3(x * 5.9f, .7f, z * 5.9f);
                Cylinder(root, "祭风火盆", foot + Vector3.up * .45f, .55f, .4f, .9f, "darkMetal", 12);
                Cylinder(root, "祭风圣火", foot + Vector3.up * 1.2f, .34f, .08f, .6f, "amber", 10);
                Flag(root, p + new Vector3(x * 4.3f, 1.4f, z * 4.3f), 5.2f, x * z > 0 ? "redCloth" : "tealCloth");
            }
            for (int i = 0; i < 7; i++)
                Cylinder(root, "七星灯", p + new Vector3(-2.4f + i * .8f, 2.35f, 2.7f), .17f, .12f, .5f, "amber", 8);
            // 高台与东侧石阶合并成一个障碍，避免相邻矩形互相推挤。
            Block(new Vector3(p.x + 1.35f, 0, p.z), 17f, 14f);
        }

        private void Pond(Transform root, Vector3 p, float radius, string material)
        {
            Cylinder(root, "清浅湖岸", p + Vector3.up * .08f, radius + .65f, radius + .65f, .1f, "chalk", 64);
            Cylinder(root, "映景湖水", p + Vector3.up * .142f, radius, radius, .025f, material, 64);
            Ring(root, p + Vector3.up * .16f, radius - .13f, radius, "foam", 72);
            Block(p, radius * 1.42f, radius * 1.42f);
        }

        private void Lighthouse(Transform root, Vector3 p)
        {
            Cylinder(root, "星灯塔身", p + Vector3.up * 4.3f, 1.55f, 1.1f, 8.6f, "chalk", 16);
            Cylinder(root, "星灯观景台", p + Vector3.up * 8.4f, 2.1f, 2.1f, .22f, "stone", 16);
            Cylinder(root, "星灯光源", p + Vector3.up * 9.3f, .48f, .48f, 1.4f, "paper", 12);
            Roof(root, p + Vector3.up * 10.2f, 4.4f, 4.4f, 1.1f, "blueRoof");
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4;
                Vector3 offset = new Vector3(Mathf.Cos(a) * 1.5f, 8.4f, Mathf.Sin(a) * 1.5f);
                Beam(root, "灯塔窗棂", p + offset, p + offset + Vector3.up * 1.8f, .07f, "wood", 6);
            }
            Block(p, 3.4f, 3.4f);
        }

        private void Bamboo(Transform root, Vector3 p, int seed)
        {
            var random = new System.Random(seed);
            for (int stem = 0; stem < 4; stem++)
            {
                Vector3 origin = p + new Vector3((float)random.NextDouble() * 2 - 1, 0, (float)random.NextDouble() * 2 - 1);
                float height = 5.4f + (float)random.NextDouble() * 3;
                Cylinder(root, "青竹", origin + Vector3.up * height / 2, .11f, .065f, height, "leaf", 7);
                for (int segment = 1; segment < 7; segment++)
                {
                    float y = segment * height / 7;
                    Cylinder(root, "竹节", origin + Vector3.up * y, .13f, .13f, .065f, "leafLight", 7);
                    if (segment > 3) Fern(root, origin + Vector3.up * y, 1.4f);
                }
            }
            Block(p, 1.5f, 1.5f);
        }
    }
}
