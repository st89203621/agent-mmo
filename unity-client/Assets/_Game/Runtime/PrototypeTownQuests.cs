using System;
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

    public partial class AdventureCombat
    {
        internal bool CanUseTownQuests => online == null;
    }

    public partial class PrototypeApp
    {
        private static readonly (string Name, int Target, string Unit)[] DailyQuests =
        {
            ("溪畔垂纶", 3, "尾"),
            ("扫清山灵", 4, "只"),
            ("山中采撷", 3, "株")
        };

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

        private int DailyTotal(int kind)
        {
            if (kind == 0) return State.FishTotal;
            if (kind == 2) return State.HerbTotal;

            long kills = 0;
            if (State.RealmKills != null)
            {
                foreach (int count in State.RealmKills) kills += count;
            }
            if (State.SubmapKills != null)
            {
                foreach (int count in State.SubmapKills) kills += count;
            }
            return (int)Math.Min(int.MaxValue, Math.Max(0L, kills));
        }

        private int DailyProgress()
        {
            return Mathf.Clamp(DailyTotal(State.DailyKind) - State.DailyBase, 0, State.DailyTarget);
        }

        private void AcceptDaily()
        {
            if (!Combat.CanUseTownQuests) return;
            int today = DateTime.UtcNow.DayOfYear;
            if (State.DailyDay == today) return;

            int kind = today % DailyQuests.Length;
            State.DailyDay = today;
            State.DailyKind = kind;
            State.DailyTarget = DailyQuests[kind].Target;
            State.DailyBase = DailyTotal(kind);
            State.DailyClaimed = false;
            Save();
        }

        private bool ClaimDaily()
        {
            if (!Combat.CanUseTownQuests || State.DailyDay != DateTime.UtcNow.DayOfYear || State.DailyClaimed)
                return false;
            if (State.DailyTarget <= 0 || DailyProgress() < State.DailyTarget) return false;

            State.DailyClaimed = true;
            State.Coins += 260;
            State.Essence += 3;
            Save();
            return true;
        }

        private void BuildNpcDialog(string npcName)
        {
            if (!Combat.CanUseTownQuests) return;
            CloseDialog();
            BlockLifePageInput();
            modal = UiKit.Card(stage, "NpcDialog", 330, 140, 620, 440, new Color32(16, 32, 40, 248));
            modal.GetComponent<Graphic>().raycastTarget = true;

            var gold = new Color32(242, 211, 152, 255);
            var ink = new Color32(234, 237, 226, 255);
            var muted = new Color32(174, 185, 183, 255);
            UiKit.Label(modal, "旅人 · " + npcName, 32, 18, 556, 42, 30, gold);
            UiKit.Label(modal, TravelerLine(npcName), 32, 70, 556, 32, 21, ink);
            UiKit.Label(modal, "今日风色正好，可愿助我一程？", 32, 104, 556, 32, 21, ink);
            UiKit.Card(modal, "Divider", 32, 151, 556, 2, new Color32(100, 117, 112, 255));

            int today = DateTime.UtcNow.DayOfYear;
            bool accepted = State.DailyDay == today;
            int kind = accepted ? State.DailyKind : today % DailyQuests.Length;
            var quest = DailyQuests[kind];
            int target = accepted ? State.DailyTarget : quest.Target;
            int progress = accepted ? DailyProgress() : 0;
            UiKit.Label(modal, "今日委托 · " + quest.Name, 32, 171, 556, 36, 25, gold);
            UiKit.Label(modal, $"目标 {target} {quest.Unit}　　进度 {progress}/{target} {quest.Unit}", 32, 217, 556, 32, 20, ink);

            if (!accepted)
            {
                UiKit.Button(modal, "接下委托", "接下委托", 32, 267, 184, 48, () =>
                {
                    if (today == DateTime.UtcNow.DayOfYear) AcceptDaily();
                    BuildNpcDialog(npcName);
                });
            }
            else if (State.DailyClaimed)
            {
                UiKit.Label(modal, "今日委托已完成，明日再来。", 32, 267, 556, 48, 20, muted);
            }
            else if (target > 0 && progress >= target)
            {
                UiKit.Button(modal, "领取赏银", "领取赏银", 32, 267, 184, 48, () =>
                {
                    if (ClaimDaily()) Toast("委托完成 · 银两 +260 · 灵魄 +3");
                    BuildNpcDialog(npcName);
                });
            }
            else
            {
                UiKit.Label(modal, "进行中", 32, 267, 556, 48, 20, muted);
            }

            UiKit.Button(modal, "离开", "离开", 434, 367, 154, 48, () => CloseDialog());
        }
    }
}
