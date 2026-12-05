using System;
using System.Collections.Generic;
using Lunhui.Rules;
using UnityEngine;

namespace Lunhui
{
    [Serializable]
    public sealed class TalentRankEntry
    {
        public string Id;
        public int Rank;
    }

    /// <summary>天赋树：每职业三个天赋各三阶，点数来自等级、章节首通与轮回，数值走 Lunhui.Rules.CombatMath。</summary>
    public static class TalentState
    {
        public static int Total(PrototypeState state)
        {
            if (state == null) return 0;
            return CombatMath.TalentPointsTotal(state.Level, ChapterCatalog.ClearedCount(state.ChapterClearedMask), state.NgLevel);
        }

        public static int Used(PrototypeState state)
        {
            if (state == null || state.Talents == null) return 0;
            int used = 0;
            foreach (TalentRankEntry entry in state.Talents) if (entry != null) used += Mathf.Max(0, entry.Rank);
            return used;
        }

        public static int Remaining(PrototypeState state) => Mathf.Max(0, Total(state) - Used(state));

        public static int RankOf(PrototypeState state, string talentId)
        {
            if (state == null || state.Talents == null || string.IsNullOrEmpty(talentId)) return 0;
            foreach (TalentRankEntry entry in state.Talents)
                if (entry != null && entry.Id == talentId) return Mathf.Max(0, entry.Rank);
            return 0;
        }

        public static TalentDef[] Talents(int career)
        {
            GameplayConfig.EnsureLoaded();
            CareerDef[] careers = GameplayConfig.talent.careers;
            return careers[Mathf.Clamp(career, 0, careers.Length - 1)].talents;
        }

        public static TalentDef Find(int career, string talentId)
        {
            if (string.IsNullOrEmpty(talentId)) return null;
            foreach (TalentDef talent in Talents(career)) if (talent.id == talentId) return talent;
            return null;
        }

        public static bool Learn(PrototypeState state, string talentId, out string message)
        {
            message = "";
            if (state == null) { message = "尚未选择角色"; return false; }
            TalentDef talent = Find(state.Career, talentId);
            if (talent == null) { message = "当前职业没有这个天赋"; return false; }
            int rank = RankOf(state, talentId);
            if (rank >= talent.maxRank) { message = "「" + talent.name + "」已满级"; return false; }
            if (Remaining(state) <= 0) { message = "天赋点不足"; return false; }
            if (state.Talents == null) state.Talents = new List<TalentRankEntry>();
            TalentRankEntry entry = null;
            foreach (TalentRankEntry candidate in state.Talents) if (candidate != null && candidate.Id == talentId) entry = candidate;
            if (entry == null) { entry = new TalentRankEntry { Id = talentId }; state.Talents.Add(entry); }
            entry.Rank = rank + 1;
            message = "「" + talent.name + "」升至 " + entry.Rank + " 阶";
            return true;
        }

        public static bool Reset(PrototypeState state, out string message)
        {
            message = "";
            if (state == null) { message = "尚未选择角色"; return false; }
            if (Used(state) <= 0) { message = "尚未投入天赋点"; return false; }
            GameplayConfig.EnsureLoaded();
            int cost = GameplayConfig.level.talentResetEssenceCost;
            if (state.Essence < cost) { message = "灵魄不足，需要 " + cost; return false; }
            state.Essence -= cost;
            state.Talents = new List<TalentRankEntry>();
            message = "天赋已重置 · 灵魄 -" + cost;
            return true;
        }

        /// <summary>当前职业下某个属性由天赋带来的加成合计。</summary>
        public static double Bonus(PrototypeState state, string stat)
        {
            if (state == null || string.IsNullOrEmpty(stat)) return 0;
            double bonus = 0;
            foreach (TalentDef talent in Talents(state.Career))
                if (talent.stat == stat) bonus += CombatMath.TalentValue(state.Career, talent.id, RankOf(state, talent.id));
            return bonus;
        }

        public static double AttackPercent(PrototypeState state) => Bonus(state, "attackPercent");
        public static double DefensePercent(PrototypeState state) => Bonus(state, "defensePercent");
        public static double CritBonus(PrototypeState state) => Bonus(state, "critChance");
        public static double SkillBonus(PrototypeState state) => Bonus(state, "skillMultiplier");
        public static double UltimateBonus(PrototypeState state) => Bonus(state, "ultimateMultiplier");
        public static double GuardReduction(PrototypeState state) => Bonus(state, "guardReduction");
        public static double CooldownReduction(PrototypeState state) => Bonus(state, "cooldownReduction");

        public static string StatName(string stat)
        {
            switch (stat)
            {
                case "attackPercent": return "攻击";
                case "defensePercent": return "防御";
                case "critChance": return "会心";
                case "skillMultiplier": return "技能伤害";
                case "ultimateMultiplier": return "大招伤害";
                case "guardReduction": return "守势减伤";
                case "cooldownReduction": return "技能冷却";
                default: return stat;
            }
        }

        /// <summary>加成文案：正向百分比直接给出，冷却按缩短显示。</summary>
        public static string BonusText(string stat, double value)
        {
            int percent = Mathf.RoundToInt((float)(value * 100));
            if (percent == 0) return "";
            return stat == "cooldownReduction" ? StatName(stat) + " -" + percent + "%" : StatName(stat) + " +" + percent + "%";
        }

        public static void Sanitize(PrototypeState state)
        {
            if (state == null) return;
            GameplayConfig.EnsureLoaded();
            if (state.Talents == null) state.Talents = new List<TalentRankEntry>();
            for (int i = state.Talents.Count - 1; i >= 0; i--)
            {
                TalentRankEntry entry = state.Talents[i];
                TalentDef talent = entry == null ? null : FindAnyCareer(entry.Id);
                if (talent == null || entry.Id == null || state.Talents.FindIndex(other => other != null && other.Id == entry.Id) < i)
                { state.Talents.RemoveAt(i); continue; }
                entry.Rank = Mathf.Clamp(entry.Rank, 0, talent.maxRank);
                if (entry.Rank == 0) state.Talents.RemoveAt(i);
            }
            // 轮回会重置等级却保留天赋，投入超过当前点数时从最后一个天赋开始回收。
            int total = Total(state);
            for (int i = state.Talents.Count - 1; i >= 0 && Used(state) > total; i--)
            {
                TalentRankEntry entry = state.Talents[i];
                int excess = Used(state) - total;
                entry.Rank -= Mathf.Min(entry.Rank, excess);
                if (entry.Rank <= 0) state.Talents.RemoveAt(i);
            }
        }

        private static TalentDef FindAnyCareer(string talentId)
        {
            if (string.IsNullOrEmpty(talentId)) return null;
            GameplayConfig.EnsureLoaded();
            foreach (CareerDef career in GameplayConfig.talent.careers)
                foreach (TalentDef talent in career.talents) if (talent.id == talentId) return talent;
            return null;
        }
    }
}
