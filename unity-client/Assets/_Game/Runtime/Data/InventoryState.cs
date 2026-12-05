using System;
using System.Collections.Generic;
using Lunhui.Rules;
using UnityEngine;

namespace Lunhui
{
    [Serializable]
    public sealed class EquipItem
    {
        public int Slot;
        public int Quality = 1;
        public int Enhance;
        public bool Equipped;
        public List<string> Affixes = new List<string>();
    }

    /// <summary>背包与四槽装备。数值全部走 Lunhui.Rules.LootTable，与服务端掉落规则同源。</summary>
    public static class InventoryState
    {
        public const int SlotCount = 4;
        private static readonly System.Random Rng = new System.Random();

        public static int Capacity { get { GameplayConfig.EnsureLoaded(); return GameplayConfig.equipment.capacity; } }
        public static int EnhanceMax { get { GameplayConfig.EnsureLoaded(); return GameplayConfig.equipment.enhanceMaxLevel; } }

        public static EquipItem Equipped(PrototypeState state, int slot)
        {
            if (state == null || state.Inventory == null) return null;
            foreach (EquipItem item in state.Inventory) if (item.Equipped && item.Slot == slot) return item;
            return null;
        }

        public static int BagCount(PrototypeState state)
        {
            if (state == null || state.Inventory == null) return 0;
            int count = 0;
            foreach (EquipItem item in state.Inventory) if (!item.Equipped) count++;
            return count;
        }

        public static bool IsFull(PrototypeState state) => state != null && state.Inventory != null && state.Inventory.Count >= Capacity;

        public static bool Add(PrototypeState state, EquipItem item)
        {
            if (state == null || item == null) return false;
            if (state.Inventory == null) state.Inventory = new List<EquipItem>();
            if (state.Inventory.Count >= Capacity) return false;
            state.Inventory.Add(item);
            return true;
        }

        public static EquipItem Create(int slot, int quality, System.Random rng = null)
        {
            GameplayConfig.EnsureLoaded();
            rng = rng ?? Rng;
            var item = new EquipItem { Slot = Mathf.Clamp(slot, 0, SlotCount - 1), Quality = Mathf.Clamp(quality, 1, GameplayConfig.equipment.qualities.Length) };
            var pool = new List<AffixDef>(GameplayConfig.equipment.affixes);
            int count = LootTable.AffixCount(item.Quality);
            for (int i = 0; i < count && pool.Count > 0; i++)
            {
                int pick = rng.Next(pool.Count);
                item.Affixes.Add(pool[pick].id);
                pool.RemoveAt(pick);
            }
            return item;
        }

        /// <summary>按 loot.json 掷一次装备掉落；未命中返回 null。</summary>
        public static EquipItem RollDrop(string source, double lootBonus, System.Random rng = null)
        {
            rng = rng ?? Rng;
            if (!LootTable.DropsEquip(source, rng.NextDouble())) return null;
            int tier = LootTable.RollQualityTier(LootTable.DropQualityMin(source), LootTable.DropQualityMax(source), lootBonus, rng.NextDouble());
            return Create(rng.Next(SlotCount), tier, rng);
        }

        public static bool Equip(PrototypeState state, int index)
        {
            if (state == null || state.Inventory == null || index < 0 || index >= state.Inventory.Count) return false;
            EquipItem item = state.Inventory[index];
            if (item.Equipped) return true;
            foreach (EquipItem other in state.Inventory) if (other.Equipped && other.Slot == item.Slot) other.Equipped = false;
            item.Equipped = true;
            return true;
        }

        public static bool Unequip(PrototypeState state, int index)
        {
            if (state == null || state.Inventory == null || index < 0 || index >= state.Inventory.Count) return false;
            state.Inventory[index].Equipped = false;
            return true;
        }

        public static bool Enhance(PrototypeState state, int index, out string message)
        {
            message = "";
            if (state == null || state.Inventory == null || index < 0 || index >= state.Inventory.Count) { message = "请选择一件装备"; return false; }
            EquipItem item = state.Inventory[index];
            if (item.Enhance >= EnhanceMax) { message = "强化已达上限"; return false; }
            int coins = LootTable.EnhanceCoinCost(item.Enhance);
            int ore = LootTable.EnhanceOreCost(item.Enhance);
            if (state.Coins < coins) { message = "银两不足，需要 " + coins.ToString("N0"); return false; }
            if (state.Ore < ore) { message = "矿石不足，需要 " + ore; return false; }
            state.Coins -= coins;
            state.Ore -= ore;
            item.Enhance++;
            message = Name(item) + " 强化 +" + item.Enhance;
            return true;
        }

        public static bool Reroll(PrototypeState state, int index, out string message)
        {
            message = "";
            if (state == null || state.Inventory == null || index < 0 || index >= state.Inventory.Count) { message = "请选择一件装备"; return false; }
            EquipItem item = state.Inventory[index];
            int affixCount = LootTable.AffixCount(item.Quality);
            if (affixCount <= 0) { message = "该品质没有可洗练的词条"; return false; }
            int essence = LootTable.RerollEssenceCost(item.Affixes.Count);
            int herbs = GameplayConfig.equipment.rerollHerbCost;
            if (state.Essence < essence) { message = "灵魄不足，需要 " + essence; return false; }
            if (state.Herbs < herbs) { message = "灵草不足，需要 " + herbs; return false; }
            state.Essence -= essence;
            state.Herbs -= herbs;
            EquipItem rolled = Create(item.Slot, item.Quality);
            item.Affixes = rolled.Affixes;
            message = Name(item) + " 词条已重铸";
            return true;
        }

        public static int SellValue(EquipItem item) => item == null ? 0 : LootTable.SellCoins(item.Quality);

        public static bool Sell(PrototypeState state, int index, out string message)
        {
            message = "";
            if (state == null || state.Inventory == null || index < 0 || index >= state.Inventory.Count) { message = "请选择一件装备"; return false; }
            EquipItem item = state.Inventory[index];
            if (item.Equipped) { message = "先卸下再出售"; return false; }
            int coins = SellValue(item);
            state.Inventory.RemoveAt(index);
            state.Coins += coins;
            message = "卖出 " + Name(item) + " · 银两 +" + coins.ToString("N0");
            return true;
        }

        public static void Totals(PrototypeState state, out int attack, out int health, out int defense,
            out double crit, out double loot, out double fish, out double herb)
        {
            attack = health = defense = 0; crit = loot = fish = herb = 0;
            if (state == null || state.Inventory == null) return;
            GameplayConfig.EnsureLoaded();
            foreach (EquipItem item in state.Inventory)
            {
                if (!item.Equipped) continue;
                attack += LootTable.EquipStatValue(item.Slot, 0, item.Quality, item.Enhance);
                health += LootTable.EquipStatValue(item.Slot, 1, item.Quality, item.Enhance);
                defense += LootTable.EquipStatValue(item.Slot, 2, item.Quality, item.Enhance);
                foreach (string id in item.Affixes)
                {
                    AffixDef affix = FindAffix(id);
                    if (affix == null) continue;
                    double value = LootTable.AffixValue(id);
                    switch (affix.stat)
                    {
                        case "attack": attack += Mathf.RoundToInt((float)value); break;
                        case "health": health += Mathf.RoundToInt((float)value); break;
                        case "defense": defense += Mathf.RoundToInt((float)value); break;
                        case "critChance": crit += value; break;
                        case "lootBonus": loot += value; break;
                        case "fishBonus": fish += value; break;
                        case "herbBonus": herb += value; break;
                    }
                }
            }
        }

        public static double LootBonus(PrototypeState state)
        {
            Totals(state, out _, out _, out _, out _, out double loot, out _, out _);
            return loot;
        }

        public static string SlotName(int slot)
        {
            GameplayConfig.EnsureLoaded();
            SlotDef[] slots = GameplayConfig.equipment.slots;
            return slots[Mathf.Clamp(slot, 0, slots.Length - 1)].name;
        }

        public static string QualityName(int tier)
        {
            GameplayConfig.EnsureLoaded();
            QualityDef[] qualities = GameplayConfig.equipment.qualities;
            return qualities[Mathf.Clamp(tier, 1, qualities.Length) - 1].name;
        }

        public static Color QualityColor(int tier)
        {
            GameplayConfig.EnsureLoaded();
            QualityDef quality = GameplayConfig.equipment.qualities[Mathf.Clamp(tier, 1, GameplayConfig.equipment.qualities.Length) - 1];
            return new Color((float)quality.colorR, (float)quality.colorG, (float)quality.colorB);
        }

        public static string Name(EquipItem item) => item == null ? "未装备" : SlotName(item.Slot) + " · " + QualityName(item.Quality);

        public static string AffixText(string id)
        {
            AffixDef affix = FindAffix(id);
            if (affix == null) return id;
            double value = LootTable.AffixValue(id);
            switch (affix.stat)
            {
                case "critChance":
                case "lootBonus":
                case "fishBonus":
                case "herbBonus":
                    return affix.name + " +" + Mathf.RoundToInt((float)(value * 100)) + "%";
                default:
                    return affix.name + " +" + Mathf.RoundToInt((float)value);
            }
        }

        public static void Sanitize(PrototypeState state)
        {
            if (state == null) return;
            GameplayConfig.EnsureLoaded();
            if (state.Inventory == null) state.Inventory = new List<EquipItem>();
            int capacity = Capacity;
            int maxQuality = GameplayConfig.equipment.qualities.Length;
            var used = new bool[SlotCount];
            for (int i = state.Inventory.Count - 1; i >= 0; i--)
            {
                EquipItem item = state.Inventory[i];
                if (item == null) { state.Inventory.RemoveAt(i); continue; }
                item.Slot = Mathf.Clamp(item.Slot, 0, SlotCount - 1);
                item.Quality = Mathf.Clamp(item.Quality, 1, maxQuality);
                item.Enhance = Mathf.Clamp(item.Enhance, 0, EnhanceMax);
                if (item.Affixes == null) item.Affixes = new List<string>();
                for (int a = item.Affixes.Count - 1; a >= 0; a--)
                    if (FindAffix(item.Affixes[a]) == null || item.Affixes.IndexOf(item.Affixes[a]) < a) item.Affixes.RemoveAt(a);
                if (item.Equipped)
                {
                    if (used[item.Slot]) item.Equipped = false;
                    else used[item.Slot] = true;
                }
            }
            while (state.Inventory.Count > capacity) state.Inventory.RemoveAt(state.Inventory.Count - 1);
        }

        private static AffixDef FindAffix(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            GameplayConfig.EnsureLoaded();
            foreach (AffixDef affix in GameplayConfig.equipment.affixes) if (affix.id == id) return affix;
            return null;
        }
    }
}
