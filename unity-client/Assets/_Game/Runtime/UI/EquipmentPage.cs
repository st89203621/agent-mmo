using System.Collections.Generic;
using Lunhui.Rules;
using UnityEngine;
using UnityEngine.UI;

namespace Lunhui
{
    /// <summary>装备 · 行囊：四槽穿戴、强化、洗练、出售。数值全部来自 InventoryState 与 LootTable。</summary>
    public static class EquipmentPage
    {
        public const string PageKey = "equipment";
        private const int BagPerPage = 12;
        private const int BagColumns = 4;
        private const int MaxAffixLine = 3;
        private static readonly Color TextColor = UiKit.Ink;
        private static readonly Color CardInk = new Color32(255,249,236,248);
        private static readonly Color Rule = new Color32(176,138,90,180);

        /// <summary>选中装备在 Inventory 中的下标，-1 表示未选中。</summary>
        private static int selected = -1;
        private static int page;
        /// <summary>上一次穿戴/卸下造成的属性变化，渲染一次后清空。</summary>
        private static string pendingGain, pendingLoss;

        public static void Build(RectTransform root, PrototypeApp app)
        {
            var content = UiKit.Panel(root, "EquipmentContent", 0, 108, 1280, 516, Color.clear);
            GameplayConfig.EnsureLoaded();
            PrototypeState state = app.State;
            if (state == null) return;
            if (state.Inventory == null) state.Inventory = new List<EquipItem>();

            if (selected >= state.Inventory.Count || selected >= 0 && state.Inventory[selected] == null) selected = -1;
            if (selected < 0 && state.Inventory.Count > 0)
            {
                selected = 0;
                for (int i = 0; i < state.Inventory.Count; i++)
                    if (state.Inventory[i] != null && state.Inventory[i].Equipped) { selected = i; break; }
            }

            BuildHeader(content, app, state);
            BuildSlots(content, app, state);
            BuildTotals(content, state);
            BuildDetail(content, app, state);
            BuildBag(content, app, state);
        }

        private static void BuildHeader(RectTransform content, PrototypeApp app, PrototypeState state)
        {
            UiKit.Label(content, "装备 · 行囊", 48, 8, 380, 46, 32, TextColor);
            UiKit.Label(content, "银两 " + state.Coins.ToString("N0") + " · 矿石 " + state.Ore
                + " · 灵魄 " + state.Essence + " · 灵草 " + state.Herbs,
                540, 14, 420, 36, 20, UiKit.Gold, TextAnchor.MiddleRight);
            UiKit.Button(content, "OpenTalent", "天赋", 980, 10, 120, 44, () => app.ShowPage("talent"), true);
            UiKit.Button(content, "OpenShop", "市集", 1112, 10, 120, 44, () => app.ShowPage("shop"), true);
            UiKit.Panel(content, "HeadingRule", 48, 62, 1184, 1, UiKit.Muted);
        }

        private static void BuildSlots(RectTransform content, PrototypeApp app, PrototypeState state)
        {
            for (int slot = 0; slot < InventoryState.SlotCount; slot++)
            {
                int capturedSlot = slot;
                EquipItem item = InventoryState.Equipped(state, slot);
                int index = item == null ? -1 : state.Inventory.IndexOf(item);
                bool active = index >= 0 && index == selected;

                var card = UiKit.Button(content, "SlotCard" + slot, "", 48, 70 + slot * 78, 300, 72,
                    () => SelectSlot(app, state, capturedSlot), active);
                UiKit.Label(card.transform, InventoryState.SlotName(slot), 14, 6, 130, 26, 19, UiKit.Muted);
                UiKit.Label(card.transform, item == null ? "未装备" : InventoryState.Name(item), 14, 34, 200, 28, 22,
                    item == null ? UiKit.Muted : InventoryState.QualityColor(item.Quality));
                if (item == null) continue;
                UiKit.Label(card.transform, "强化 +" + item.Enhance, 214, 6, 72, 26, 19, UiKit.Gold, TextAnchor.MiddleRight);
                UiKit.Label(card.transform, "词条 " + AffixCount(item), 214, 34, 72, 26, 17, UiKit.Muted, TextAnchor.MiddleRight);
            }
        }

        private static void SelectSlot(PrototypeApp app, PrototypeState state, int slot)
        {
            EquipItem item = InventoryState.Equipped(state, slot);
            if (item == null) { app.Toast(InventoryState.SlotName(slot) + "尚未装备"); return; }
            selected = state.Inventory.IndexOf(item);
            app.ShowPage(PageKey);
        }

        private static void BuildTotals(RectTransform content, PrototypeState state)
        {
            InventoryState.Totals(state, out int attack, out int health, out int defense,
                out double crit, out double loot, out _, out _);
            var card = UiKit.Card(content, "EquipmentTotals", 48, 386, 300, 164, CardInk);
            UiKit.Label(card.transform, "当前总览", 16, 8, 268, 26, 20, UiKit.Gold);
            UiKit.Label(card.transform, "攻击 " + attack + "  ·  生命 " + health, 16, 36, 268, 26, 19, TextColor);
            UiKit.Label(card.transform, "防御 " + defense + "  ·  会心 " + Percent(crit) + "%  ·  寻宝 " + Percent(loot) + "%",
                16, 62, 268, 26, 17, UiKit.Muted);
            UiKit.Label(card.transform, "行囊 " + InventoryState.BagCount(state) + " / " + InventoryState.Capacity,
                16, 92, 268, 26, 19, UiKit.Jade);
            if (!string.IsNullOrEmpty(pendingGain))
                UiKit.Label(card.transform, pendingGain, 16, 122, 268, 24, 18, UiKit.Jade);
            if (!string.IsNullOrEmpty(pendingLoss))
                UiKit.Label(card.transform, pendingLoss, 16, 144, 268, 24, 18, UiKit.Red);
            pendingGain = pendingLoss = null;
        }

        private static void BuildDetail(RectTransform content, PrototypeApp app, PrototypeState state)
        {
            UiKit.Panel(content, "DetailDivider", 360, 70, 1, 444, Rule);

            if (state.Inventory.Count == 0)
            {
                UiKit.Label(content, "行囊空空如也", 372, 132, 860, 46, 30, TextColor, TextAnchor.MiddleCenter);
                UiKit.Label(content, "击败山间敌人、开启宝箱或在市集兑换，都会带来新的装备。",
                    372, 182, 860, 32, 20, UiKit.Muted, TextAnchor.MiddleCenter);
                return;
            }

            EquipItem item = state.Inventory[selected];
            int index = selected;

            UiKit.Label(content, InventoryState.Name(item), 372, 68, 520, 40, 28, InventoryState.QualityColor(item.Quality));
            UiKit.Label(content, InventoryState.SlotName(item.Slot) + "  /  " + InventoryState.QualityName(item.Quality)
                + "  /  强化 +" + item.Enhance + "  /  " + (item.Equipped ? "已穿戴" : "未穿戴"),
                372, 110, 620, 26, 19, UiKit.Muted);
            UiKit.Label(content, "银两 " + state.Coins.ToString("N0"), 900, 70, 332, 34, 21, UiKit.Gold, TextAnchor.MiddleRight);

            UiKit.Label(content, "攻击 " + LootTable.EquipStatValue(item.Slot, 0, item.Quality, item.Enhance),
                372, 140, 150, 28, 21, UiKit.Jade);
            UiKit.Label(content, "生命 " + LootTable.EquipStatValue(item.Slot, 1, item.Quality, item.Enhance),
                522, 140, 150, 28, 21, UiKit.Jade);
            UiKit.Label(content, "防御 " + LootTable.EquipStatValue(item.Slot, 2, item.Quality, item.Enhance),
                672, 140, 150, 28, 21, UiKit.Jade);
            UiKit.Label(content, AffixLine(item), 372, 172, 860, 26, 19, AffixCount(item) > 0 ? TextColor : UiKit.Muted);

            bool capped = item.Enhance >= InventoryState.EnhanceMax;
            int coinCost = LootTable.EnhanceCoinCost(item.Enhance);
            int oreCost = LootTable.EnhanceOreCost(item.Enhance);
            Button enhance = UiKit.Button(content, "EnhanceItem", capped ? "已满级" : "强化", 372, 206, 200, 48,
                () => app.ShowDialog("强化装备",
                    "「" + InventoryState.Name(item) + "」强化 +" + item.Enhance + " 提升至 +" + (item.Enhance + 1)
                    + "\n消耗 " + coinCost.ToString("N0") + " 银两、" + oreCost + " 矿石\n基础攻击、生命与防御随之提升。",
                    () => Enhance(app, index), "确认强化"), true);
            enhance.interactable = !capped;
            UiKit.Label(content, capped ? "已达 +" + InventoryState.EnhanceMax
                : "银两 " + coinCost.ToString("N0") + " · 矿石 " + oreCost,
                372, 258, 200, 24, 17, UiKit.Muted, TextAnchor.MiddleCenter);

            int affixSlots = LootTable.AffixCount(item.Quality);
            int essenceCost = LootTable.RerollEssenceCost(AffixCount(item));
            int herbCost = GameplayConfig.equipment.rerollHerbCost;
            Button reroll = UiKit.Button(content, "RerollItem", affixSlots <= 0 ? "无词条" : "洗练", 584, 206, 200, 48,
                () => app.ShowDialog("洗练词条",
                    "重铸「" + InventoryState.Name(item) + "」的词条\n消耗 " + essenceCost + " 灵魄、" + herbCost + " 灵草\n词条数量不变，属性重新随机。",
                    () => Reroll(app, index), "确认洗练"), true);
            reroll.interactable = affixSlots > 0;
            UiKit.Label(content, affixSlots <= 0 ? "该品质没有词条" : "灵魄 " + essenceCost + " · 灵草 " + herbCost,
                584, 258, 200, 24, 17, UiKit.Muted, TextAnchor.MiddleCenter);

            Button wear = UiKit.Button(content, "WearItem", item.Equipped ? "卸下" : "穿戴", 796, 206, 200, 48,
                () => ToggleWear(app, index, item.Equipped), true);
            UiKit.Label(content, item.Equipped ? "放回行囊" : "同槽位自动替换", 796, 258, 200, 24, 17, UiKit.Muted, TextAnchor.MiddleCenter);

            Button sell = UiKit.Button(content, "SellItem", "出售", 1008, 206, 224, 48,
                () => app.ShowDialog("出售装备",
                    "卖出「" + InventoryState.Name(item) + "」\n获得 " + InventoryState.SellValue(item).ToString("N0") + " 银两\n卖出后无法找回。",
                    () => Sell(app, index), "确认出售"), true);
            sell.interactable = !item.Equipped;
            UiKit.Label(content, item.Equipped ? "先卸下再出售" : "银两 +" + InventoryState.SellValue(item).ToString("N0"),
                1008, 258, 224, 24, 17, UiKit.Muted, TextAnchor.MiddleCenter);
        }

        private static void BuildBag(RectTransform content, PrototypeApp app, PrototypeState state)
        {
            var bag = new List<int>();
            for (int i = 0; i < state.Inventory.Count; i++)
                if (state.Inventory[i] != null && !state.Inventory[i].Equipped) bag.Add(i);

            int pageCount = Mathf.Max(1, Mathf.CeilToInt(bag.Count / (float)BagPerPage));
            page = Mathf.Clamp(page, 0, pageCount - 1);

            UiKit.Label(content, "行囊 · 未穿戴装备 " + bag.Count + " 件", 372, 288, 420, 22, 18, UiKit.Muted);
            if (bag.Count == 0)
            {
                UiKit.Label(content, "行囊里没有闲置装备", 372, 350, 860, 40, 22, UiKit.Muted, TextAnchor.MiddleCenter);
            }

            for (int i = 0; i < BagPerPage; i++)
            {
                int offset = page * BagPerPage + i;
                if (offset >= bag.Count) break;
                int index = bag[offset];
                EquipItem item = state.Inventory[index];
                int column = i % BagColumns;
                int row = i / BagColumns;

                var cell = UiKit.Button(content, "BagItem" + index, "", 372 + column * 216, 314 + row * 58, 208, 52,
                    () => { selected = index; app.ShowPage(PageKey); }, index == selected);
                UiKit.Label(cell.transform, InventoryState.Name(item), 10, 4, 188, 26, 19, InventoryState.QualityColor(item.Quality));
                UiKit.Label(cell.transform, item.Enhance > 0 ? "强化 +" + item.Enhance : "未强化", 10, 28, 96, 22, 16, UiKit.Muted);
                UiKit.Label(cell.transform, "词条 " + AffixCount(item), 108, 28, 90, 22, 16, UiKit.Muted, TextAnchor.MiddleRight);
            }

            Button previous = UiKit.Button(content, "BagPrev", "上一页", 372, 486, 120, 30,
                () => { page--; app.ShowPage(PageKey); });
            previous.interactable = page > 0;
            Button next = UiKit.Button(content, "BagNext", "下一页", 500, 486, 120, 30,
                () => { page++; app.ShowPage(PageKey); });
            next.interactable = page < pageCount - 1;
            UiKit.Label(content, (page + 1) + " / " + pageCount, 628, 486, 120, 30, 18, UiKit.Muted, TextAnchor.MiddleCenter);
        }

        private static void Enhance(PrototypeApp app, int index)
        {
            if (!InventoryState.Enhance(app.State, index, out string message)) { app.Toast(message); return; }
            app.Save();
            app.ShowPage(PageKey);
            app.Toast(message);
        }

        private static void Reroll(PrototypeApp app, int index)
        {
            if (!InventoryState.Reroll(app.State, index, out string message)) { app.Toast(message); return; }
            app.Save();
            app.ShowPage(PageKey);
            app.Toast(message);
        }

        private static void ToggleWear(PrototypeApp app, int index, bool equipped)
        {
            InventoryState.Totals(app.State, out int attackBefore, out int healthBefore, out int defenseBefore, out _, out _, out _, out _);
            bool ok = equipped ? InventoryState.Unequip(app.State, index) : InventoryState.Equip(app.State, index);
            if (!ok) { app.Toast("请选择一件装备"); return; }
            EquipItem item = app.State.Inventory[index];
            InventoryState.Totals(app.State, out int attackAfter, out int healthAfter, out int defenseAfter, out _, out _, out _, out _);
            int attackDelta = attackAfter - attackBefore;
            int healthDelta = healthAfter - healthBefore;
            int defenseDelta = defenseAfter - defenseBefore;
            pendingGain = GainLine(attackDelta, "攻击") + GainLine(healthDelta, "生命") + GainLine(defenseDelta, "防御");
            pendingLoss = LossLine(attackDelta, "攻击") + LossLine(healthDelta, "生命") + LossLine(defenseDelta, "防御");
            if (pendingGain.Length == 0) pendingGain = null;
            if (pendingLoss.Length == 0) pendingLoss = null;
            app.Save();
            app.ShowPage(PageKey);
            FlashSlot(item.Slot);
            app.FlashEquipmentAura();
            app.Toast(InventoryState.Name(item) + (equipped ? " 已卸下" : " 已穿戴"));
        }

        private static string GainLine(int delta, string label) => delta > 0 ? "  " + label + " +" + delta : "";
        private static string LossLine(int delta, string label) => delta < 0 ? "  " + label + " " + delta : "";

        /// <summary>槽位闪光：穿戴/卸下后对应槽位扫过一道金光。</summary>
        private static void FlashSlot(int slot)
        {
            foreach (Button button in UnityEngine.Object.FindObjectsOfType<Button>())
            {
                if (button.name != "SlotCard" + slot) continue;
                var rect = (RectTransform)button.transform;
                var overlay = UiKit.Panel(rect, "SlotFlash", 0, 0, rect.sizeDelta.x, rect.sizeDelta.y, new Color(1f, .86f, .5f, .62f));
                overlay.gameObject.AddComponent<SlotFlash>();
                break;
            }
        }

        private static void Sell(PrototypeApp app, int index)
        {
            if (!InventoryState.Sell(app.State, index, out string message)) { app.Toast(message); return; }
            selected = -1;
            app.Save();
            app.ShowPage(PageKey);
            app.Toast(message);
        }

        private static string AffixLine(EquipItem item)
        {
            int count = AffixCount(item);
            if (count == 0) return "尚无词条";
            var parts = new List<string>();
            for (int i = 0; i < count && i < MaxAffixLine; i++) parts.Add(InventoryState.AffixText(item.Affixes[i]));
            if (count > MaxAffixLine) parts.Add("等 " + count + " 条");
            return "词条  " + string.Join("  ·  ", parts.ToArray());
        }

        private static int AffixCount(EquipItem item) => item == null || item.Affixes == null ? 0 : item.Affixes.Count;

        private static int Percent(double value) => Mathf.RoundToInt((float)(value * 100));
    }

    /// <summary>槽位闪光：金色蒙版在 0.5 秒内淡出并自毁。</summary>
    public sealed class SlotFlash : MonoBehaviour
    {
        private Image overlay;
        private float startedAt;

        private void Start()
        {
            overlay = GetComponent<Image>();
            startedAt = Time.unscaledTime;
        }

        private void Update()
        {
            if (!overlay) { Destroy(gameObject); return; }
            float t = (Time.unscaledTime - startedAt) / .5f;
            if (t >= 1f) { Destroy(gameObject); return; }
            Color color = overlay.color;
            color.a = .62f * (1f - t);
            overlay.color = color;
        }
    }
}
