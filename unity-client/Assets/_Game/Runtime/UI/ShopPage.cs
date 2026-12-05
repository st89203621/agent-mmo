using System.Collections.Generic;
using Lunhui.Rules;
using UnityEngine;
using UnityEngine.UI;

namespace Lunhui
{
    /// <summary>市集：卖出鲜鱼、灵草与闲置装备，买入矿石、灵魄、灵草，并以章节徽记兑换装备。</summary>
    public static class ShopPage
    {
        public const string PageKey = "shop";
        private const int EquipPerPage = 8;
        private static readonly string[] FishTierNames = { "寻常", "稀有", "珍稀" };
        private static readonly string[] BuyNames = { "矿石", "灵魄", "灵草" };
        private static readonly Color TextColor = UiKit.Ink;
        private static readonly Color CardInk = new Color32(255,249,236,248);
        private static readonly Color Rule = new Color32(176,138,90,180);

        private static int page;

        public static void Build(RectTransform root, PrototypeApp app)
        {
            var content = UiKit.Panel(root, "ShopContent", 0, 108, 1280, 516, Color.clear);
            if (app.OnlineMode)
            {
                BuildOnline(content, app);
                return;
            }

            GameplayConfig.EnsureLoaded();
            PrototypeState state = app.State;
            if (state == null) return;
            if (state.Inventory == null) state.Inventory = new List<EquipItem>();
            if (state.FishStockByRarity == null || state.FishStockByRarity.Length != 3) state.FishStockByRarity = new int[3];

            UiKit.Label(content, "市集 · 买卖", 48, 8, 380, 46, 32, TextColor);
            UiKit.Label(content, "银两 " + state.Coins.ToString("N0") + " · 矿石 " + state.Ore
                + " · 灵魄 " + state.Essence + " · 灵草 " + state.Herbs + " · 徽记 " + state.ChapterBadges,
                440, 14, 660, 36, 20, UiKit.Gold, TextAnchor.MiddleRight);
            UiKit.Button(content, "BackToEquipment", "返回行囊", 1112, 10, 120, 44, () => app.ShowPage("equipment"));
            UiKit.Panel(content, "HeadingRule", 48, 62, 1184, 1, UiKit.Muted);

            BuildSell(content, app, state);
            BuildBuy(content, app, state);
            BuildExchange(content, app, state);
        }

        private static void BuildOnline(RectTransform content, PrototypeApp app)
        {
            UiKit.Label(content, "联机市集由服务端结算，暂未开放", 48, 196, 1184, 60, 28, UiKit.Muted, TextAnchor.MiddleCenter);
            UiKit.Button(content, "BackToEquipment", "返回行囊", 540, 280, 200, 52, () => app.ShowPage("equipment"), true);
        }

        private static void BuildSell(RectTransform content, PrototypeApp app, PrototypeState state)
        {
            var card = UiKit.Card(content, "ShopSell", 48, 72, 470, 444, CardInk);
            UiKit.Label(card.transform, "卖出", 16, 8, 200, 26, 22, UiKit.Gold);

            int realm = app.World != null ? app.World.RealmIndex : 0;
            for (int rarity = 0; rarity < 3; rarity++)
            {
                int captured = rarity;
                int count = Mathf.Max(0, state.FishStockByRarity[rarity]);
                int price = LootTable.FishSellCoins(realm, rarity);
                float y = 38 + rarity * 32;
                UiKit.Label(card.transform, FishTierNames[rarity] + "鲜鱼 " + count + " 条 · 单价 " + price,
                    16, y, 290, 30, 18, count > 0 ? TextColor : UiKit.Muted);
                Button sellFish = UiKit.Button(card.transform, "SellFish" + rarity, "卖出全部", 318, y, 136, 30,
                    () => SellFish(app, captured), true);
                sellFish.interactable = count > 0 && price > 0;
            }

            int herbPrice = LootTable.HerbSellCoins();
            UiKit.Label(card.transform, "灵草 " + state.Herbs + " 株 · 单价 " + herbPrice,
                16, 134, 290, 30, 18, state.Herbs > 0 ? TextColor : UiKit.Muted);
            Button sellHerbs = UiKit.Button(card.transform, "SellHerbs", "卖出全部", 318, 134, 136, 30,
                () => SellHerbs(app), true);
            sellHerbs.interactable = state.Herbs > 0 && herbPrice > 0;

            UiKit.Panel(card.transform, "SellDivider", 16, 170, 438, 1, Rule);

            var bag = new List<int>();
            for (int i = 0; i < state.Inventory.Count; i++)
                if (state.Inventory[i] != null && !state.Inventory[i].Equipped) bag.Add(i);

            int pageCount = Mathf.Max(1, Mathf.CeilToInt(bag.Count / (float)EquipPerPage));
            page = Mathf.Clamp(page, 0, pageCount - 1);

            UiKit.Label(card.transform, "闲置装备 " + bag.Count + " 件 · 已穿戴的装备不可出售", 16, 174, 438, 22, 17, UiKit.Muted);
            if (bag.Count == 0)
                UiKit.Label(card.transform, "行囊里没有可卖出的装备", 16, 250, 438, 40, 19, UiKit.Muted, TextAnchor.MiddleCenter);

            for (int i = 0; i < EquipPerPage; i++)
            {
                int offset = page * EquipPerPage + i;
                if (offset >= bag.Count) break;
                int index = bag[offset];
                EquipItem item = state.Inventory[index];
                float y = 200 + i * 26;
                UiKit.Label(card.transform, InventoryState.Name(item), 16, y, 240, 24, 18, InventoryState.QualityColor(item.Quality));
                UiKit.Label(card.transform, "银两 " + InventoryState.SellValue(item), 256, y, 96, 24, 16, UiKit.Gold, TextAnchor.MiddleRight);
                UiKit.Button(card.transform, "SellEquip" + index, "卖出", 366, y, 88, 24,
                    () => SellEquip(app, index), true);
            }

            Button previous = UiKit.Button(card.transform, "ShopPrev", "上一页", 16, 410, 110, 28,
                () => { page--; app.ShowPage(PageKey); });
            previous.interactable = page > 0;
            Button next = UiKit.Button(card.transform, "ShopNext", "下一页", 222, 410, 110, 28,
                () => { page++; app.ShowPage(PageKey); });
            next.interactable = page < pageCount - 1;
            UiKit.Label(card.transform, (page + 1) + " / " + pageCount, 130, 410, 88, 28, 18, UiKit.Muted, TextAnchor.MiddleCenter);
        }

        private static void BuildBuy(RectTransform content, PrototypeApp app, PrototypeState state)
        {
            var card = UiKit.Card(content, "ShopBuy", 534, 72, 330, 444, CardInk);
            UiKit.Label(card.transform, "买入", 16, 8, 200, 26, 22, UiKit.Gold);

            for (int kind = 0; kind < 3; kind++)
            {
                int captured = kind;
                int cost = LootTable.ShopBuyCost(kind);
                int amount = LootTable.ShopBuyAmount(kind);
                float y = 44 + kind * 92;
                UiKit.Label(card.transform, BuyNames[kind] + " ×" + amount, 16, y, 180, 30, 22, TextColor);
                UiKit.Label(card.transform, "银两 " + cost.ToString("N0"), 16, y + 30, 180, 26, 18, UiKit.Gold);
                UiKit.Label(card.transform, "持有 " + Owned(state, kind), 16, y + 56, 180, 24, 17, UiKit.Muted);
                Button buy = UiKit.Button(card.transform, "Buy" + kind, "买入", 200, y + 18, 114, 48,
                    () => Buy(app, captured), true);
                buy.interactable = cost > 0 && amount > 0 && state.Coins >= cost;
            }

            UiKit.Panel(card.transform, "BuyDivider", 16, 322, 298, 1, Rule);
            UiKit.Label(card.transform, "银两不足时无法买入。\n矿石用于强化，灵魄与灵草用于洗练。",
                16, 334, 298, 80, 17, UiKit.Muted, TextAnchor.UpperLeft);
        }

        private static void BuildExchange(RectTransform content, PrototypeApp app, PrototypeState state)
        {
            int cost = LootTable.BadgeExchangeCost();
            int quality = LootTable.BadgeExchangeQuality();
            bool full = InventoryState.IsFull(state);

            var card = UiKit.Card(content, "ShopExchange", 880, 72, 352, 444, CardInk);
            UiKit.Label(card.transform, "徽记兑换", 16, 8, 240, 26, 22, UiKit.Gold);
            UiKit.Label(card.transform, "消耗 " + cost + " 枚章节徽记", 16, 44, 320, 30, 21, TextColor);
            UiKit.Label(card.transform, "换取一件" + InventoryState.QualityName(quality) + "装备", 16, 78, 320, 30, 21,
                InventoryState.QualityColor(quality));
            UiKit.Label(card.transform, "槽位与词条皆由天意", 16, 112, 320, 26, 18, UiKit.Muted);
            UiKit.Label(card.transform, "持有徽记 " + state.ChapterBadges, 16, 148, 320, 30, 21,
                state.ChapterBadges >= cost ? UiKit.Jade : UiKit.Muted);
            UiKit.Label(card.transform, "行囊 " + state.Inventory.Count + " / " + InventoryState.Capacity,
                16, 182, 320, 26, 18, full ? UiKit.Red : UiKit.Muted);

            Button exchange = UiKit.Button(card.transform, "ExchangeBadge",
                full ? "行囊已满" : state.ChapterBadges < cost ? "徽记不足" : "兑换", 16, 224, 320, 52,
                () => Exchange(app), true);
            exchange.interactable = !full && state.ChapterBadges >= cost;

            UiKit.Panel(card.transform, "ExchangeDivider", 16, 292, 320, 1, Rule);
            UiKit.Label(card.transform, "章节徽记来自章节首通。\n行囊已满时请先卖出闲置装备。",
                16, 304, 320, 80, 17, UiKit.Muted, TextAnchor.UpperLeft);
        }

        private static int Owned(PrototypeState state, int kind)
            => kind == 0 ? state.Ore : (kind == 1 ? state.Essence : state.Herbs);

        private static void SellFish(PrototypeApp app, int rarity)
        {
            PrototypeState state = app.State;
            int realm = app.World != null ? app.World.RealmIndex : 0;
            int count = Mathf.Max(0, state.FishStockByRarity[rarity]);
            int price = LootTable.FishSellCoins(realm, rarity);
            if (count <= 0) { app.Toast("没有可卖出的" + FishTierNames[rarity] + "鲜鱼"); return; }
            if (price <= 0) { app.Toast("此地无人收购" + FishTierNames[rarity] + "鲜鱼"); return; }
            state.FishStockByRarity[rarity] = 0;
            state.Coins += count * price;
            app.Save();
            app.ShowPage(PageKey);
            app.Toast("卖出 " + FishTierNames[rarity] + "鲜鱼 " + count + " 条 · 银两 +" + (count * price).ToString("N0"));
        }

        private static void SellHerbs(PrototypeApp app)
        {
            PrototypeState state = app.State;
            int count = Mathf.Max(0, state.Herbs);
            int price = LootTable.HerbSellCoins();
            if (count <= 0) { app.Toast("没有可卖出的灵草"); return; }
            if (price <= 0) { app.Toast("市集暂不收购灵草"); return; }
            state.Herbs = 0;
            state.Coins += count * price;
            app.Save();
            app.ShowPage(PageKey);
            app.Toast("卖出灵草 " + count + " 株 · 银两 +" + (count * price).ToString("N0"));
        }

        private static void SellEquip(PrototypeApp app, int index)
        {
            if (!InventoryState.Sell(app.State, index, out string message)) { app.Toast(message); return; }
            app.Save();
            app.ShowPage(PageKey);
            app.Toast(message);
        }

        private static void Buy(PrototypeApp app, int kind)
        {
            PrototypeState state = app.State;
            int cost = LootTable.ShopBuyCost(kind);
            int amount = LootTable.ShopBuyAmount(kind);
            if (amount <= 0) { app.Toast("市集暂无" + BuyNames[kind]); return; }
            if (state.Coins < cost) { app.Toast("银两不足，需要 " + cost.ToString("N0")); return; }
            state.Coins -= cost;
            if (kind == 0) state.Ore += amount;
            else if (kind == 1) state.Essence += amount;
            else state.Herbs += amount;
            app.Save();
            app.ShowPage(PageKey);
            app.Toast("买入 " + BuyNames[kind] + " ×" + amount + " · 银两 -" + cost.ToString("N0"));
        }

        private static void Exchange(PrototypeApp app)
        {
            PrototypeState state = app.State;
            int cost = LootTable.BadgeExchangeCost();
            int quality = LootTable.BadgeExchangeQuality();
            if (state.ChapterBadges < cost) { app.Toast("章节徽记不足，需要 " + cost + " 枚"); return; }
            if (InventoryState.IsFull(state)) { app.Toast("行囊已满，请先卖出闲置装备"); return; }
            EquipItem item = InventoryState.Create(UnityEngine.Random.Range(0, InventoryState.SlotCount), quality);
            if (!InventoryState.Add(state, item)) { app.Toast("行囊已满，请先卖出闲置装备"); return; }
            state.ChapterBadges -= cost;
            app.Save();
            app.ShowPage(PageKey);
            app.Toast("徽记兑换 · 获得 " + InventoryState.Name(item));
        }
    }
}
