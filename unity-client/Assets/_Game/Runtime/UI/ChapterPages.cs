using Lunhui.Protocol;
using Lunhui.Rules;
using UnityEngine;
using UnityEngine.UI;

namespace Lunhui
{
    public static class ChapterPages
    {
        public const string PageKey = "chapters";
        private const int PerPage = 4;
        private static int page;

        public static void Build(RectTransform root, PrototypeApp app)
        {
            var content = UiKit.Panel(root, "ChapterContent", 0, 108, 1280, 516, Color.clear);
            if (app.OnlineMode)
            {
                NativeWorldSnapshot snapshot = app.Native != null ? app.Native.Snapshot : null;
                if (snapshot == null)
                {
                    UiKit.Label(content, "章节数据同步中", 48, 196, 1184, 60, 30, UiKit.Muted, TextAnchor.MiddleCenter);
                    return;
                }
                BuildOnline(content, app, snapshot);
                return;
            }
            ChapterDirector director = app.Chapters;
            if (director == null) return;

            int count = ChapterCatalog.Count;
            int pageCount = Mathf.Max(1, Mathf.CeilToInt(count / (float)PerPage));
            page = Mathf.Clamp(page, 0, pageCount - 1);

            UiKit.Label(content, "章节主线", 48, 12, 380, 48, 32, UiKit.Ink);
            string summary = "已通关 " + director.ClearedCount + " / " + count;
            if (director.NgLevel > 0) summary += " · 第 " + director.NgLevel + " 周目";
            UiKit.Label(content, summary, 760, 18, 472, 38, 22, UiKit.Gold, TextAnchor.MiddleRight);
            UiKit.Panel(content, "HeadingRule", 48, 72, 1184, 1, UiKit.Muted);

            for (int i = 0; i < PerPage; i++)
            {
                int chapter = page * PerPage + i + 1;
                if (chapter > count) break;
                BuildChapter(content, app, director, chapter, 82 + i * 100);
            }

            Button previous = UiKit.Button(content, "ChapterPrev", "上一页", 48, 478, 150, 34,
                () => { page--; app.ShowPage(PageKey); });
            previous.interactable = page > 0;
            Button next = UiKit.Button(content, "ChapterNext", "下一页", 208, 478, 150, 34,
                () => { page++; app.ShowPage(PageKey); });
            next.interactable = page < pageCount - 1;
            UiKit.Label(content, (page + 1) + " / " + pageCount, 368, 478, 120, 34, 20, UiKit.Muted, TextAnchor.MiddleCenter);

            if (director.AllCleared)
                UiKit.Button(content, "Rebirth", "轮回", 1034, 470, 198, 44, () => app.ShowDialog("轮回",
                    "七章已全部通关。\n轮回会重置等级与全部章节进度，\n银两、灵魄与图鉴保留。", app.Rebirth, "轮回"), true);
            else
                UiKit.Label(content, "七章全部通关后可轮回", 880, 478, 352, 34, 19, UiKit.Muted, TextAnchor.MiddleRight);
        }

        private static void BuildOnline(RectTransform content, PrototypeApp app, NativeWorldSnapshot snapshot)
        {
            int count = snapshot.Chapters.Count;
            int pageCount = Mathf.Max(1, Mathf.CeilToInt(count / (float)PerPage));
            page = Mathf.Clamp(page, 0, pageCount - 1);

            UiKit.Label(content, "章节主线", 48, 12, 380, 48, 32, UiKit.Ink);
            string summary = "已通关 " + ChapterCatalog.ClearedCount(snapshot.ChapterClearedMask) + " / " + count;
            if (snapshot.NgLevel > 0) summary += " · 第 " + snapshot.NgLevel + " 周目";
            UiKit.Label(content, summary, 760, 18, 472, 38, 22, UiKit.Gold, TextAnchor.MiddleRight);
            UiKit.Panel(content, "HeadingRule", 48, 72, 1184, 1, UiKit.Muted);

            for (int i = 0; i < PerPage; i++)
            {
                int index = page * PerPage + i;
                if (index >= count) break;
                BuildOnlineChapter(content, app, snapshot.Chapters[index], 82 + i * 100);
            }

            Button previous = UiKit.Button(content, "ChapterPrev", "上一页", 48, 478, 150, 34,
                () => { page--; app.ShowPage(PageKey); });
            previous.interactable = page > 0;
            Button next = UiKit.Button(content, "ChapterNext", "下一页", 208, 478, 150, 34,
                () => { page++; app.ShowPage(PageKey); });
            next.interactable = page < pageCount - 1;
            UiKit.Label(content, (page + 1) + " / " + pageCount, 368, 478, 120, 34, 20, UiKit.Muted, TextAnchor.MiddleCenter);
            UiKit.Button(content, "ChapterRefresh", "刷新", 500, 478, 150, 34, () => app.RefreshChapters());
            UiKit.Label(content, "联机轮回尚未开放", 880, 478, 352, 34, 19, UiKit.Muted, TextAnchor.MiddleRight);
        }

        private static void BuildOnlineChapter(RectTransform content, PrototypeApp app, NativeChapterNode node, float y)
        {
            ChapterState state = (ChapterState)node.State;
            int maps = RealmMapCatalog.Count(node.Realm);

            var card = UiKit.Card(content, "Chapter" + node.Id, 48, y, 1184, 92, new Color32(255,249,236,248));
            UiKit.Label(card.transform, node.Name, 20, 6, 430, 34, 25, UiKit.Ink);
            UiKit.Label(card.transform, node.Story, 20, 42, 470, 44, 18, UiKit.Muted);
            UiKit.Label(card.transform, StateLabel(state), 510, 8, 160, 30, 20, StateColor(state));
            UiKit.Label(card.transform, "准入 " + node.RequiredLevel + " 级", 510, 42, 160, 28, 18, UiKit.Muted);
            UiKit.Label(card.transform, "回忆 " + node.Memories + " / " + GameplayConfig.chapter.memoryPerChapter
                + " · 已开宝箱 " + node.Chests + " / " + maps, 680, 8, 310, 30, 19, UiKit.Ink);
            UiKit.Label(card.transform, "首通 银两 " + node.RewardCoins.ToString("N0")
                + " · 灵魄 " + node.RewardEssence
                + " · 经验 " + node.RewardExperience, 680, 42, 310, 28, 18, UiKit.Gold);

            Button action;
            if (state == ChapterState.FirstClear)
                action = UiKit.Button(card.transform, "ClaimChapter" + node.Id, "领取首通", 1010, 23, 154, 46,
                    () => app.ClaimChapterFirstClear(node.Id), true);
            else if (state == ChapterState.Cleared)
                action = UiKit.Button(card.transform, "ClaimedChapter" + node.Id, "已领取", 1010, 23, 154, 46, null);
            else if (state == ChapterState.Locked)
                action = UiKit.Button(card.transform, "LockedChapter" + node.Id, "需 " + node.RequiredLevel + " 级",
                    1010, 23, 154, 46, null);
            else
                action = UiKit.Button(card.transform, "PendingChapter" + node.Id,
                    state == ChapterState.BossDown ? "待开宝箱" : "尚未完成", 1010, 23, 154, 46, null);
            action.interactable = state == ChapterState.FirstClear;
        }

        private static void BuildChapter(RectTransform content, PrototypeApp app, ChapterDirector director, int chapter, float y)
        {
            ChapterDef def = ChapterCatalog.Get(chapter);
            ChapterState state = director.StateOf(chapter);
            int realm = def.realm;
            int maps = RealmMapCatalog.Count(realm);
            IChapterProgress progress = director.Progress;

            int memories = 0;
            int chests = 0;
            for (int submap = 0; submap < maps; submap++)
            {
                memories += progress.Memories(realm, submap);
                if (progress.IsChestOpened(realm, submap)) chests++;
            }

            var card = UiKit.Card(content, "Chapter" + chapter, 48, y, 1184, 92, new Color32(255,249,236,248));
            UiKit.Label(card.transform, def.name, 20, 6, 430, 34, 25, UiKit.Ink);
            UiKit.Label(card.transform, def.story, 20, 42, 470, 44, 18, UiKit.Muted);
            UiKit.Label(card.transform, StateLabel(state), 510, 8, 160, 30, 20, StateColor(state));
            UiKit.Label(card.transform, "准入 " + def.requiredLevel + " 级", 510, 42, 160, 28, 18, UiKit.Muted);
            UiKit.Label(card.transform, "回忆 " + memories + " / " + GameplayConfig.chapter.memoryPerChapter + " · 已开宝箱 " + chests + " / " + maps,
                680, 8, 310, 30, 19, UiKit.Ink);
            UiKit.Label(card.transform, "首通 银两 " + LootTable.ChapterFirstClear(chapter, 0).ToString("N0")
                + " · 灵魄 " + LootTable.ChapterFirstClear(chapter, 1)
                + " · 经验 " + LootTable.ChapterFirstClear(chapter, 2),
                680, 42, 310, 28, 18, UiKit.Gold);

            Button action;
            if (state == ChapterState.FirstClear)
                action = UiKit.Button(card.transform, "ClaimChapter" + chapter, "领取首通", 1010, 23, 154, 46,
                    () => app.ClaimChapterFirstClear(chapter), true);
            else if (state == ChapterState.Cleared)
                action = UiKit.Button(card.transform, "ClaimedChapter" + chapter, "已领取", 1010, 23, 154, 46, null);
            else if (state == ChapterState.Locked)
                action = UiKit.Button(card.transform, "LockedChapter" + chapter,
                    director.ClearedCount < chapter - 1 ? "需通关上一章" : "需 " + def.requiredLevel + " 级",
                    1010, 23, 154, 46, null);
            else
                action = UiKit.Button(card.transform, "PendingChapter" + chapter,
                    state == ChapterState.BossDown ? "待开宝箱" : "尚未完成", 1010, 23, 154, 46, null);
            action.interactable = state == ChapterState.FirstClear;
        }

        private static string StateLabel(ChapterState state)
        {
            switch (state)
            {
                case ChapterState.Locked: return "未解锁";
                case ChapterState.Available: return "可前往";
                case ChapterState.InProgress: return "进行中";
                case ChapterState.BossDown: return "首领已倒";
                case ChapterState.FirstClear: return "可领首通";
                default: return "已通关";
            }
        }

        private static Color StateColor(ChapterState state)
        {
            switch (state)
            {
                case ChapterState.Locked: return UiKit.Muted;
                case ChapterState.Available: return UiKit.Jade;
                case ChapterState.InProgress: return UiKit.Gold;
                case ChapterState.BossDown: return UiKit.Gold;
                case ChapterState.FirstClear: return UiKit.Jade;
                default: return UiKit.Ink;
            }
        }
    }
}
