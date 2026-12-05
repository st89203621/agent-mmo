using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Lunhui.Rules;
using UnityEngine;
using UnityEngine.UI;

namespace Lunhui
{
    public static class TownQuestHooks
    {
        public static Action<string> OpenDialog;

        public static string ContextAction(Vector3 hero)
        {
            return TownLife.FindNearest(hero, out _, out var action) ? action : string.Empty;
        }

        public static bool TryInteract(Vector3 hero)
        {
            if (!TownLife.FindNearest(hero, out var displayName)) return false;
            OpenDialog?.Invoke(displayName);
            return true;
        }
    }

    public partial class PrototypeApp
    {
        private static readonly string[] DailyUnits = { "尾", "只", "株" };

        /// <summary>与服务端 NativeDailyService 一致：按 UTC 的 day-of-year 跨天重置。</summary>
        private static int TodayKey() => DateTime.UtcNow.DayOfYear;

        private sealed class DailyRow
        {
            public int Kind;
            public string Title;
            public string Desc;
            public int Target;
            public int Progress;
            public int RewardCoins;
            public int RewardEssence;
            public int RewardExp;
            public bool Accepted;
            public bool Claimed;
        }

        private static string TravelerLine(string npcName)
        {
            return npcName switch
            {
                "听雨" => "昨夜檐前听雨，今朝溪水涨了三分。",
                "归舟" => "渡头那叶小舟，还系在老柳树下。",
                "照雪" => "山阴尚有残雪，入夜也能照见归路。",
                "云岫" => "我来时云出远岫，一路随到城门。",
                "清越" => "隔溪谁家吹笛，一声惊起白鹭。",
                "逐风" => "趁东风未歇，还能再走一程山路。",
                _ => "行过几重山水，今日在此相逢。"
            };
        }

        private static DailyQuestTargetDef DailyQuest(int kind)
        {
            GameplayConfig.EnsureLoaded();
            foreach (DailyQuestTargetDef quest in GameplayConfig.level.dailyQuestTargets)
                if (quest.kind == kind) return quest;
            return null;
        }

        private bool DailyOnline => OnlineMode && Native != null;

        /// <summary>每日固定三条：鱼与草取当日增量，净化只计精英与首领、普通怪按 dailyKillCap 封顶。</summary>
        private int DailyProgress(int kind)
        {
            int target = LootTable.DailyQuestTarget(kind);
            if (target <= 0) return 0;
            int progress;
            if (kind == 0) progress = State.FishTotal - State.DailyBase[0];
            else if (kind == 2) progress = State.HerbTotal - State.DailyBase[2];
            else progress = GameplayConfig.level.dailyKillCap - CombatMath.DailyKillRemaining(State.DailyNormalKills) + State.DailyEliteKills;
            return Mathf.Clamp(progress, 0, target);
        }

        private bool DailyAcceptedToday => State.DailyAccepted && State.DailyDay == TodayKey();

        private List<DailyRow> DailyRows()
        {
            var rows = new List<DailyRow>();
            if (DailyOnline && Native.Daily != null)
            {
                foreach (var quest in Native.Daily.Quests)
                    rows.Add(new DailyRow
                    {
                        Kind = quest.Kind, Title = quest.Title, Desc = quest.Desc, Target = quest.Target, Progress = quest.Progress,
                        RewardCoins = quest.RewardCoins, RewardEssence = quest.RewardEssence, RewardExp = quest.RewardExp,
                        Accepted = quest.Accepted, Claimed = quest.Claimed
                    });
                return rows;
            }
            for (int kind = 0; kind < 3; kind++)
            {
                DailyQuestTargetDef quest = DailyQuest(kind);
                if (quest == null) continue;
                bool accepted = DailyAcceptedToday;
                rows.Add(new DailyRow
                {
                    Kind = kind, Title = quest.title, Desc = quest.desc, Target = quest.target,
                    Progress = accepted ? DailyProgress(kind) : 0,
                    RewardCoins = quest.rewardCoins, RewardEssence = quest.rewardEssence, RewardExp = quest.rewardExp,
                    Accepted = accepted, Claimed = accepted && (State.DailyClaimedMask & (1 << kind)) != 0
                });
            }
            return rows;
        }

        private void AcceptDaily()
        {
            if (DailyOnline || DailyAcceptedToday) return;
            State.DailyDay = TodayKey();
            State.DailyAccepted = true;
            State.DailyClaimedMask = 0;
            State.DailyNormalKills = 0;
            State.DailyEliteKills = 0;
            State.DailyBase[0] = State.FishTotal;
            State.DailyBase[2] = State.HerbTotal;
            Save();
        }

        private bool ClaimDaily(int kind)
        {
            if (DailyOnline || !DailyAcceptedToday || (State.DailyClaimedMask & (1 << kind)) != 0) return false;
            if (DailyProgress(kind) < LootTable.DailyQuestTarget(kind)) return false;

            State.DailyClaimedMask |= 1 << kind;
            State.Coins += LootTable.DailyQuestReward(kind, 0);
            State.Essence += LootTable.DailyQuestReward(kind, 1);
            Combat.AddExperience(LootTable.DailyQuestReward(kind, 2));
            Save();
            return true;
        }

        /// <summary>在线委托：接取与领取都由服务端结算，完成后原地重建对话框。</summary>
        private async void RunDailyOnline(Func<Task> operation, string npcName, string success)
        {
            var native = Native;
            if (native == null || !OnlineMode) return;
            try
            {
                await operation();
                if (Native != native || !OnlineMode) return;
                ApplyNativeGrowth();
                if (!string.IsNullOrEmpty(success)) Toast(success);
            }
            catch (Exception exception) { if (Native == native) Toast(exception.Message); }
            if (modal != null) BuildNpcDialog(npcName);
        }

        /// <summary>自动任务用：今日是否还有没接下的委托。</summary>
        public bool WantsDailyQuest()
        {
            if (DailyOnline) return Native.Daily != null && DailyRows().Exists(row => !row.Accepted);
            return !DailyAcceptedToday;
        }

        /// <summary>自动任务用：不弹对话框直接接下今日委托，接完由调用方继续规划路线。</summary>
        public async void AutoAcceptDaily()
        {
            if (DailyOnline)
            {
                var native = Native;
                if (native == null) return;
                try
                {
                    bool any = false;
                    foreach (DailyRow row in DailyRows())
                    {
                        if (row.Accepted) continue;
                        await native.AcceptDaily(row.Kind);
                        any = true;
                    }
                    if (Native != native || !OnlineMode) return;
                    ApplyNativeGrowth();
                    if (any) Toast("自动任务 · 已接下今日委托");
                }
                catch (Exception exception) { if (Native == native) Toast(exception.Message); }
                return;
            }
            if (DailyAcceptedToday) return;
            AcceptDaily();
            Toast("自动任务 · 已接下今日委托");
        }

        /// <summary>打开旅人对话框：在线先按缓存渲染，再向服务端要一次当日进度。</summary>
        private void OpenNpcDialog(string npcName)
        {
            BuildNpcDialog(npcName);
            if (!DailyOnline) return;
            var native = Native;
            RefreshDailyOnline(native, npcName);
        }

        private async void RefreshDailyOnline(NativeGameClient native, string npcName)
        {
            try { await native.RefreshDaily(); }
            catch (Exception exception) { if (Native == native) Toast(exception.Message); return; }
            if (Native == native && OnlineMode && modal != null) BuildNpcDialog(npcName);
        }

        private void BuildNpcDialog(string npcName)
        {
            CloseDialog();
            BlockLifePageInput();
            modal = UiKit.Card(stage, "NpcDialog", 260, 110, 760, 500, new Color32(255,247,230,255));
            modal.GetComponent<Graphic>().raycastTarget = true;

            var gold = new Color32(224,138,46,255);
            var ink = new Color32(58,46,38,255);
            var muted = new Color32(138,120,98,255);
            UiKit.Label(modal, "旅人 · " + npcName, 32, 18, 696, 42, 30, gold);
            UiKit.Label(modal, TravelerLine(npcName), 32, 70, 696, 32, 21, ink);
            UiKit.Label(modal, "今日风色正好，可愿助我一程？", 32, 104, 696, 32, 21, ink);
            UiKit.Card(modal, "Divider", 32, 151, 696, 2, new Color32(176,138,90,200));

            bool online = DailyOnline;
            List<DailyRow> rows = DailyRows();
            bool anyAccepted = rows.Exists(row => row.Accepted);
            UiKit.Label(modal, anyAccepted ? "今日委托" : "今日委托 · 接下后开始累计", 32, 160, 696, 34, 22, gold);
            for (int i = 0; i < rows.Count; i++)
            {
                DailyRow row = rows[i];
                float y = 200 + i * 84;
                UiKit.Label(modal, row.Title, 32, y, 300, 30, 22, gold);
                UiKit.Label(modal, $"{row.Desc} {row.Progress}/{row.Target} {DailyUnits[Mathf.Clamp(row.Kind, 0, DailyUnits.Length - 1)]}", 32, y + 32, 300, 28, 18, ink);
                UiKit.Label(modal, $"赏银 {row.RewardCoins} · 灵魄 {row.RewardEssence} · 经验 {row.RewardExp}",
                    340, y + 10, 250, 40, 17, muted, TextAnchor.MiddleLeft);
                string reward = $"委托完成 · 银两 +{row.RewardCoins} · 灵魄 +{row.RewardEssence} · 经验 +{row.RewardExp}";
                if (!row.Accepted)
                {
                    if (online)
                        UiKit.Button(modal, "AcceptDaily" + row.Kind, "接下", 600, y + 10, 128, 44,
                            () => RunDailyOnline(() => Native.AcceptDaily(row.Kind), npcName, "已接下 · " + row.Title), true);
                    else
                        UiKit.Label(modal, "未接取", 600, y + 10, 128, 44, 19, muted, TextAnchor.MiddleCenter);
                }
                else if (row.Claimed)
                    UiKit.Label(modal, "已领取", 600, y + 10, 128, 44, 19, muted, TextAnchor.MiddleCenter);
                else if (row.Progress >= row.Target)
                {
                    if (online)
                        UiKit.Button(modal, "ClaimDaily" + row.Kind, "领取", 600, y + 10, 128, 44,
                            () => RunDailyOnline(() => Native.ClaimDaily(row.Kind), npcName, reward), true);
                    else
                        UiKit.Button(modal, "ClaimDaily" + row.Kind, "领取", 600, y + 10, 128, 44, () =>
                        {
                            if (ClaimDaily(row.Kind)) Toast(reward);
                            BuildNpcDialog(npcName);
                        }, true);
                }
                else
                    UiKit.Label(modal, "进行中", 600, y + 10, 128, 44, 19, muted, TextAnchor.MiddleCenter);
            }

            if (!online && !anyAccepted)
                UiKit.Button(modal, "AcceptDaily", "接下全部委托", 32, 452, 240, 52, () =>
                {
                    AcceptDaily();
                    BuildNpcDialog(npcName);
                }, true);
            UiKit.Button(modal, "LeaveNpc", "离开", 568, 452, 160, 52, () => CloseDialog());
        }
    }
}
