using System.Collections.Generic;
using Lunhui.Protocol;
using Lunhui.Rules;
using UnityEngine;
using UnityEngine.UI;

namespace Lunhui
{
    /// <summary>天赋 · 参悟：三职业各三个天赋，每阶数值来自 talent.json。离线读本地存档，联机读服务端权威状态。</summary>
    public static class TalentPage
    {
        public const string PageKey = "talent";
        private static readonly Color TextColor = UiKit.Ink;
        private static readonly Color CardInk = new Color32(255,249,236,248);
        private static readonly string[] Stats =
        {
            "attackPercent", "defensePercent", "critChance", "skillMultiplier", "ultimateMultiplier", "guardReduction", "cooldownReduction"
        };

        private sealed class View
        {
            public int Career, Total, Used, Remaining, Essence, ResetCost;
            public readonly Dictionary<string, int> Ranks = new Dictionary<string, int>();
            public readonly Dictionary<string, double> Bonuses = new Dictionary<string, double>();
            public int RankOf(string talentId) => Ranks.TryGetValue(talentId, out int rank) ? rank : 0;
            public double Bonus(string stat) => Bonuses.TryGetValue(stat, out double value) ? value : 0;
        }

        public static void Build(RectTransform root, PrototypeApp app)
        {
            var content = UiKit.Panel(root, "TalentContent", 0, 108, 1280, 516, Color.clear);
            GameplayConfig.EnsureLoaded();
            if (app.OnlineMode)
            {
                NativeTalentState online = app.Native != null ? app.Native.Talent : null;
                if (online == null)
                {
                    UiKit.Label(content, "天赋数据同步中", 48, 196, 1184, 60, 30, UiKit.Muted, TextAnchor.MiddleCenter);
                    app.RefreshTalent();
                    return;
                }
                Render(content, app, FromOnline(online));
                return;
            }
            if (app.State == null) return;
            Render(content, app, FromOffline(app.State));
        }

        private static View FromOffline(PrototypeState state)
        {
            var view = new View
            {
                Career = state.Career,
                Total = TalentState.Total(state),
                Used = TalentState.Used(state),
                Remaining = TalentState.Remaining(state),
                Essence = state.Essence,
                ResetCost = GameplayConfig.level.talentResetEssenceCost
            };
            foreach (TalentDef talent in TalentState.Talents(state.Career)) view.Ranks[talent.id] = TalentState.RankOf(state, talent.id);
            foreach (string stat in Stats) view.Bonuses[stat] = TalentState.Bonus(state, stat);
            return view;
        }

        private static View FromOnline(NativeTalentState state)
        {
            var view = new View
            {
                Career = state.Career,
                Total = state.PointsTotal,
                Used = state.PointsUsed,
                Remaining = state.PointsRemaining,
                Essence = state.Essence,
                ResetCost = state.ResetEssenceCost
            };
            foreach (NativeTalentRank rank in state.Ranks) view.Ranks[rank.TalentId] = rank.Rank;
            view.Bonuses["attackPercent"] = state.AttackPercent;
            view.Bonuses["defensePercent"] = state.DefensePercent;
            view.Bonuses["critChance"] = state.CritBonus;
            view.Bonuses["skillMultiplier"] = state.SkillBonus;
            view.Bonuses["ultimateMultiplier"] = state.UltimateBonus;
            view.Bonuses["guardReduction"] = state.GuardReduction;
            view.Bonuses["cooldownReduction"] = state.CooldownReduction;
            return view;
        }

        private static void Render(RectTransform content, PrototypeApp app, View view)
        {
            TalentDef[] talents = TalentState.Talents(view.Career);
            CareerDef career = GameplayConfig.talent.careers[Mathf.Clamp(view.Career, 0, GameplayConfig.talent.careers.Length - 1)];

            UiKit.Label(content, "天赋 · " + career.name, 48, 8, 380, 46, 32, TextColor);
            UiKit.Label(content, "天赋点 已用 " + view.Used + " / 总计 " + view.Total + "  ·  可用 " + view.Remaining
                + "  ·  灵魄 " + view.Essence, 540, 14, 560, 36, 20, UiKit.Gold, TextAnchor.MiddleRight);
            UiKit.Button(content, "BackToEquipment", "返回行囊", 1112, 10, 120, 44, () => app.ShowPage("equipment"), true);
            UiKit.Panel(content, "HeadingRule", 48, 62, 1184, 1, UiKit.Muted);

            for (int i = 0; i < talents.Length; i++) BuildTalent(content, app, view, talents[i], i);
            BuildSummary(content, app, view);
        }

        private static void BuildTalent(RectTransform content, PrototypeApp app, View view, TalentDef talent, int index)
        {
            int rank = view.RankOf(talent.id);
            bool capped = rank >= talent.maxRank;
            var card = UiKit.Card(content, "TalentCard" + index, 48 + index * 400, 78, 380, 262, CardInk);
            UiKit.Label(card.transform, "第 " + talent.tier + " 层", 16, 10, 200, 26, 18, UiKit.Muted);
            UiKit.Label(card.transform, "阶 " + rank + " / " + talent.maxRank, 216, 10, 148, 26, 18,
                capped ? UiKit.Gold : UiKit.Jade, TextAnchor.MiddleRight);
            UiKit.Label(card.transform, talent.name, 16, 38, 348, 36, 26, UiKit.Gold);
            UiKit.Label(card.transform, talent.desc, 16, 76, 348, 52, 19, UiKit.Muted);
            UiKit.Bar(card.transform, "TalentRank" + index, 16, 134, 348, 6, talent.maxRank > 0 ? rank / (float)talent.maxRank : 0f, UiKit.Jade);

            string now = TalentState.BonusText(talent.stat, CombatMath.TalentValue(view.Career, talent.id, rank));
            UiKit.Label(card.transform, now.Length > 0 ? "现在  " + now : "现在  尚未参悟", 16, 148, 348, 24, 18,
                now.Length > 0 ? TextColor : UiKit.Muted);
            string next = capped ? "" : TalentState.BonusText(talent.stat, CombatMath.TalentValue(view.Career, talent.id, rank + 1));
            UiKit.Label(card.transform, capped ? "已至此天赋上限" : "下一阶  " + next, 16, 172, 348, 24, 18,
                capped ? UiKit.Muted : UiKit.Jade);

            Button learn = UiKit.Button(card.transform, "TalentLearn" + index, capped ? "已满级" : view.Remaining > 0 ? "参悟" : "天赋点不足",
                16, 204, 348, 46, () => Learn(app, talent.id), true);
            learn.interactable = !capped && view.Remaining > 0;
        }

        private static void BuildSummary(RectTransform content, PrototypeApp app, View view)
        {
            var card = UiKit.Card(content, "TalentSummary", 48, 356, 1184, 152, CardInk);
            UiKit.Label(card.transform, "当前加成", 20, 12, 260, 28, 21, UiKit.Gold);
            var lines = new List<string>();
            foreach (string stat in Stats)
            {
                string text = TalentState.BonusText(stat, view.Bonus(stat));
                if (text.Length > 0) lines.Add(text);
            }
            UiKit.Label(card.transform, lines.Count > 0 ? string.Join("  ·  ", lines.ToArray()) : "尚未投入天赋点，战斗数值保持职业基础值。",
                20, 44, 820, 30, 19, lines.Count > 0 ? TextColor : UiKit.Muted);

            UiKit.Label(card.transform, "天赋点来源：每 " + GameplayConfig.level.talentPointsEveryLevels + " 级 1 点 · 章节首通 "
                + GameplayConfig.level.talentPointsPerChapterClear + " 点 · 轮回 1 点 · 上限 " + GameplayConfig.level.talentMaxPoints + " 点",
                20, 78, 820, 26, 17, UiKit.Muted);
            UiKit.Label(card.transform, "重置会收回全部天赋点并扣 " + view.ResetCost + " 灵魄。", 20, 106, 820, 26, 17, UiKit.Muted);

            Button reset = UiKit.Button(card.transform, "TalentReset", "重置天赋", 880, 44, 268, 56,
                () => app.ShowDialog("重置天赋",
                    "收回全部 " + view.Used + " 点已投入的天赋点\n消耗 " + view.ResetCost + " 灵魄\n加点可以重新分配。",
                    () => Reset(app), "确认重置"), true);
            reset.interactable = view.Used > 0 && view.Essence >= view.ResetCost;
        }

        private static void Learn(PrototypeApp app, string talentId)
        {
            if (app.OnlineMode) { app.LearnTalentOnline(talentId); return; }
            if (!TalentState.Learn(app.State, talentId, out string message)) { app.Toast(message); return; }
            app.Save();
            app.ShowPage(PageKey);
            app.Toast(message);
        }

        private static void Reset(PrototypeApp app)
        {
            if (app.OnlineMode) { app.ResetTalentOnline(); return; }
            if (!TalentState.Reset(app.State, out string message)) { app.Toast(message); return; }
            app.Save();
            app.ShowPage(PageKey);
            app.Toast(message);
        }
    }
}
