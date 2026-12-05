using System;
using System.Collections.Generic;
using System.Reflection;
using Lunhui.Rules;
using UnityEngine;
using UnityEngine.UI;

namespace Lunhui.Prototype
{
    public static class InventoryInteractionChecks
    {
        public static List<string> Run(PrototypeApp app)
        {
            var checks = new List<string>();
            var rng = new System.Random(20261205);
            RunRuleChecks(checks, rng);
            RunEquipmentPageChecks(app, checks, rng);
            RunMarketChecks(app, checks, rng);
            return checks;
        }

        private static void RunRuleChecks(List<string> checks, System.Random rng)
        {
            var state = new PrototypeState { Version = 3, Level = 10, Career = 0, Coins = 100000, Ore = 500, Essence = 500, Herbs = 50 };
            state.Sanitize();

            EquipItem bossDrop = InventoryState.RollDrop("boss", 0, rng);
            Require(bossDrop != null, "A defeated guardian always drops equipment", checks);
            Require(bossDrop.Quality >= LootTable.DropQualityMin("boss") && bossDrop.Quality <= LootTable.DropQualityMax("boss"),
                "Guardian drop quality stays inside the loot table band", checks);
            int normalDrops = 0;
            for (int i = 0; i < 200; i++) if (InventoryState.RollDrop("normal", 0, rng) != null) normalDrops++;
            Require(normalDrops > 0 && normalDrops < 200, "Ordinary creatures drop equipment only sometimes", checks);
            Require(InventoryState.RollDrop("summon", 0, rng) == null, "Summoned minions never drop equipment", checks);

            state.Inventory.Clear();
            for (int i = 0; i < InventoryState.Capacity; i++) InventoryState.Add(state, InventoryState.Create(i % InventoryState.SlotCount, 1, rng));
            Require(!InventoryState.Add(state, InventoryState.Create(0, 1, rng)), "A full bag refuses extra equipment", checks);

            state.Inventory.Clear();
            EquipItem first = InventoryState.Create(0, 2, rng);
            EquipItem second = InventoryState.Create(0, 3, rng);
            InventoryState.Add(state, first);
            InventoryState.Add(state, second);
            InventoryState.Equip(state, 0);
            InventoryState.Equip(state, 1);
            Require(second.Equipped && !first.Equipped, "Equipping a second weapon swaps the first one out", checks);

            int coins = state.Coins, ore = state.Ore;
            Require(InventoryState.Enhance(state, 1, out _), "Enhancing spends the configured cost", checks);
            Require(state.Coins == coins - LootTable.EnhanceCoinCost(0) && state.Ore == ore - LootTable.EnhanceOreCost(0) && second.Enhance == 1,
                "Enhancement charges exactly the shared rule cost", checks);

            int essence = state.Essence, herbs = state.Herbs, affixes = second.Affixes.Count;
            Require(InventoryState.Reroll(state, 1, out _), "Rerolling affixes spends essence and herbs", checks);
            Require(state.Essence == essence - LootTable.RerollEssenceCost(affixes) && state.Herbs == herbs - GameplayConfig.equipment.rerollHerbCost,
                "Reroll charges the shared rule cost", checks);

            Require(!InventoryState.Sell(state, 1, out _), "Equipped equipment cannot be sold", checks);
            InventoryState.Unequip(state, 1);
            int before = state.Coins;
            Require(InventoryState.Sell(state, 1, out _), "Bag equipment sells for coins", checks);
            Require(state.Coins == before + LootTable.SellCoins(second.Quality), "Selling pays the shared rule price", checks);

            var baseline = new PrototypeState { Version = 3, Level = 10, Career = 0 };
            baseline.Sanitize();
            int baseAttack = AdventureCombat.BaseAttack(baseline);
            EquipItem weapon = InventoryState.Create(0, 5, rng);
            weapon.Enhance = 3;
            weapon.Equipped = true;
            baseline.Inventory.Add(weapon);
            Require(AdventureCombat.BaseAttack(baseline) > baseAttack, "Equipped gear raises the hero attack", checks);
            Require(CombatMath.MaxHealth(10, 0, LootTable.EquipStatValue(1, 1, 4, 0)) > CombatMath.MaxHealth(10, 0, 0),
                "Armor health feeds the shared max health rule", checks);

            var legacy = new PrototypeState { Version = 1, EquipmentQuality = 4, EnchantLevel = 2 };
            legacy.Sanitize();
            Require(legacy.Version == 3 && legacy.Inventory.Count == 1 && legacy.Inventory[0].Equipped && legacy.Inventory[0].Slot == 0
                && legacy.Inventory[0].Quality == 4 && legacy.Inventory[0].Enhance == 2,
                "A legacy save converts its old weapon into an equipped weapon", checks);
        }

        private static void RunEquipmentPageChecks(PrototypeApp app, List<string> checks, System.Random rng)
        {
            PrototypeState state = app.State;
            state.Coins = 200000; state.Ore = 200; state.Essence = 200; state.Herbs = 40;
            state.Inventory.Clear();
            var worn = new EquipItem[InventoryState.SlotCount];
            for (int slot = 0; slot < InventoryState.SlotCount; slot++)
            {
                worn[slot] = InventoryState.Create(slot, 4, rng);
                worn[slot].Enhance = 3;
                worn[slot].Equipped = true;
                state.Inventory.Add(worn[slot]);
            }
            for (int i = 0; i < 13; i++) state.Inventory.Add(InventoryState.Create(i % InventoryState.SlotCount, 2, rng));

            ResetEquipmentPage();
            app.ShowPage("equipment");
            Find("OpenShop");

            EquipItem weapon = worn[0];
            int coins = state.Coins, ore = state.Ore;
            Click("EnhanceItem");
            Require(state.Coins == coins && state.Ore == ore && weapon.Enhance == 3, "Opening the enhance confirmation spends nothing", checks);
            Click("CancelDialog");
            Require(state.Coins == coins && state.Ore == ore && weapon.Enhance == 3, "Cancelling an enhance preserves resources", checks);
            Click("EnhanceItem");
            Click("ConfirmDialog");
            Require(weapon.Enhance == 4 && state.Coins == coins - LootTable.EnhanceCoinCost(3) && state.Ore == ore - LootTable.EnhanceOreCost(3),
                "A confirmed enhance deducts the shared rule cost", checks);

            int essence = state.Essence, herbs = state.Herbs, affixes = weapon.Affixes.Count;
            Click("RerollItem");
            Click("ConfirmDialog");
            Require(state.Essence == essence - LootTable.RerollEssenceCost(affixes) && state.Herbs == herbs - GameplayConfig.equipment.rerollHerbCost,
                "A confirmed reroll deducts essence and herbs", checks);

            Require(!Find("SellItem").interactable, "Equipped equipment cannot be sold from the detail panel", checks);
            Click("WearItem");
            Require(!weapon.Equipped, "The wear action takes the selected equipment off", checks);
            coins = state.Coins;
            Click("SellItem");
            Click("ConfirmDialog");
            Require(state.Coins == coins + LootTable.SellCoins(4) && !state.Inventory.Contains(weapon),
                "Selling from the detail panel pays the shared rule price", checks);

            Click("SlotCard2");
            Click("WearItem");
            Require(!worn[2].Equipped, "A slot card targets that slot's equipment", checks);

            Click("SlotCard1");
            EquipItem armor = worn[1];
            int enhanceBefore = armor.Enhance;
            state.Coins = 0;
            app.ShowPage("equipment");
            Click("EnhanceItem");
            Click("ConfirmDialog");
            Require(state.Coins == 0 && armor.Enhance == enhanceBefore && worn[2].Enhance == 3,
                "Insufficient currency cannot enhance or consume materials", checks);

            state.Coins = 200000;
            armor.Enhance = InventoryState.EnhanceMax;
            app.ShowPage("equipment");
            Require(!Find("EnhanceItem").interactable, "The enhance cap disables further enhancement", checks);

            Require(Find("BagNext").interactable, "A bag holding more than one page can page forward", checks);
            Click("BagNext");
            Require(Find("BagPrev").interactable, "Paging forward exposes the previous page", checks);
            Click("BagPrev");

            app.ShowPage("home");
        }

        private static void RunMarketChecks(PrototypeApp app, List<string> checks, System.Random rng)
        {
            PrototypeState state = app.State;
            state.Coins = 50000; state.Ore = 0; state.Essence = 0; state.Herbs = 4; state.ChapterBadges = 3;
            state.FishStockByRarity = new[] { 2, 3, 1 };
            state.Inventory.Clear();
            InventoryState.Add(state, InventoryState.Create(0, 3, rng));
            app.ShowPage("shop");

            int realm = app.World != null ? app.World.RealmIndex : 0;
            int coins = state.Coins;
            Click("Buy0");
            Require(state.Coins == coins - LootTable.ShopBuyCost(0) && state.Ore == LootTable.ShopBuyAmount(0),
                "The market sells ore for the shared rule price", checks);

            coins = state.Coins;
            Click("SellFish1");
            Require(state.FishStockByRarity[1] == 0 && state.Coins == coins + 3 * LootTable.FishSellCoins(realm, 1),
                "Selling a fish tier pays the realm price", checks);

            coins = state.Coins;
            Click("SellHerbs");
            Require(state.Herbs == 0 && state.Coins == coins + 4 * LootTable.HerbSellCoins(),
                "Selling herbs pays the shared rule price", checks);

            coins = state.Coins;
            Click("SellEquip0");
            Require(state.Inventory.Count == 0 && state.Coins == coins + LootTable.SellCoins(3),
                "The market buys idle equipment", checks);

            Click("ExchangeBadge");
            Require(state.ChapterBadges == 3 - LootTable.BadgeExchangeCost() && state.Inventory.Count == 1
                && state.Inventory[0].Quality == LootTable.BadgeExchangeQuality(),
                "Chapter badges exchange for equipment of the rule quality", checks);

            state.Coins = 0;
            app.ShowPage("shop");
            Require(!Find("Buy0").interactable && !Find("Buy1").interactable && !Find("Buy2").interactable,
                "An empty purse disables every purchase", checks);

            app.ShowPage("home");
        }

        private static void ResetEquipmentPage()
        {
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            typeof(EquipmentPage).GetField("selected", flags).SetValue(null, -1);
            typeof(EquipmentPage).GetField("page", flags).SetValue(null, 0);
        }

        private static Button Find(string name)
        {
            foreach (Button candidate in UnityEngine.Object.FindObjectsOfType<Button>())
                if (candidate.name == name) return candidate;
            throw new InvalidOperationException("Button missing: " + name);
        }

        private static void Click(string name)
        {
            Button button = Find(name);
            if (!button.interactable) throw new InvalidOperationException("Button disabled: " + name);
            button.onClick.Invoke();
            Canvas.ForceUpdateCanvases();
        }

        private static void Require(bool condition, string message, List<string> checks)
        {
            if (!condition) throw new InvalidOperationException("Inventory check failed: " + message);
            checks.Add(message);
        }
    }
}
