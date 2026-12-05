using System;
using UnityEngine;

namespace Lunhui
{
    /// <summary>新手引导：步骤表驱动，条件满足即推进并提示，进度写在存档的 GuideStep 上。</summary>
    public static class GuideDirector
    {
        private static readonly (string Title, Func<PrototypeState, bool> Done)[] Steps =
        {
            ("为旅人取一个名字", state => !string.IsNullOrWhiteSpace(state.Nickname)),
            ("与情花交谈", state => state.IntroComplete),
            ("净化一只山灵", state => TotalKills(state) >= 1),
            ("开启旅途宝箱", state => state.TreasureMask != 0 || state.SubmapTreasureMask != 0),
            ("穿戴一件装备", state => HasEquipped(state)),
            ("点亮一个天赋", state => state.Talents != null && state.Talents.Count > 0)
        };

        public static int StepCount => Steps.Length;

        public static string CurrentTitle(PrototypeState state)
            => state == null || state.GuideStep < 0 || state.GuideStep >= Steps.Length ? "" : Steps[state.GuideStep].Title;

        /// <summary>推进到第一个未完成步骤；有推进时返回 true，调用方负责存档。</summary>
        public static bool Refresh(PrototypeState state, Action<string> notify)
        {
            if (state == null) return false;
            int step = Mathf.Clamp(state.GuideStep, 0, Steps.Length);
            while (step < Steps.Length && Steps[step].Done(state)) step++;
            if (step == state.GuideStep) return false;
            state.GuideStep = step;
            notify?.Invoke(step < Steps.Length ? "新的指引 · " + Steps[step].Title : "指引已全部完成 · 章节与委托在等你");
            return true;
        }

        private static int TotalKills(PrototypeState state)
        {
            int kills = 0;
            if (state.RealmKills != null) foreach (int count in state.RealmKills) kills += count;
            if (state.SubmapKills != null) foreach (int count in state.SubmapKills) kills += count;
            return kills;
        }

        private static bool HasEquipped(PrototypeState state)
        {
            if (state.Inventory == null) return false;
            foreach (EquipItem item in state.Inventory) if (item != null && item.Equipped) return true;
            return false;
        }
    }
}
