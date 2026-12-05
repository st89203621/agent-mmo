using System;
using UnityEngine;
using UnityEngine.UI;

namespace Lunhui
{
    public sealed partial class PrototypeApp
    {
        private enum JournalTab { Fish, Recipes, Achievements }

        private static Color LifePanelInk
        {
            get
            {
                var color = UiKit.Paper;
                color.a = 1f;
                return color;
            }
        }

        private void BlockLifePageInput()
        {
            World.SetMove(Vector2.zero);
            World.SetInputBlocked(true);
            Combat.SetRunning(false);
        }

        private RectTransform CreateLifeMask(string name)
        {
            modal = UiKit.Panel(stage, name, 0, 0, 1280, 720, new Color(0f, 0f, 0f, 0.001f));
            modal.GetComponent<Image>().raycastTarget = true;
            return modal;
        }

        private Action lifeRebuild;

        /// <summary>生活页在打开时拉一次服务端存档；之后只在数据真正变化时重建，不随料理倒计时刷新。</summary>
        private void WatchLife(Action rebuild)
        {
            UnwatchLife();
            if (LifeSystem.Instance == null) return;
            lifeRebuild = rebuild;
            LifeSystem.Instance.DataChanged += lifeRebuild;
        }

        private void UnwatchLife()
        {
            if (lifeRebuild != null && LifeSystem.Instance != null) LifeSystem.Instance.DataChanged -= lifeRebuild;
            lifeRebuild = null;
        }

        private void OpenFishing()
        {
            var life = LifeSystem.Instance;
            if (life == null) return;
            life.RefreshOnline();

            BlockLifePageInput();
            var mask = CreateLifeMask("FishingMask");
            var panel = UiKit.Card(mask, "FishingPanel", 390, 462, 500, 196, LifePanelInk);
            UiKit.Label(panel, "垂钓", 40, 12, 420, 36, 24, UiKit.Ink);
            var hint = UiKit.Label(panel, life.FishingHint, 40, 54, 420, 40, 20, UiKit.Jade);
            var reel = UiKit.Button(panel, "Reel", "收杆", 40, 120, 200, 56, () =>
            {
                if (LifeSystem.Instance != null) LifeSystem.Instance.Reel();
            }, true);
            UiKit.Button(panel, "Leave", "离开", 260, 120, 200, 56, () =>
            {
                if (LifeSystem.Instance != null) LifeSystem.Instance.CloseFishing();
                CloseDialog();
            });

            var binder = mask.gameObject.AddComponent<FishingOverlayBinder>();
            binder.App = this;
            binder.Hint = hint;
            binder.ReelButton = reel;
        }

        private void OpenCooking()
        {
            LifeSystem.Instance?.RefreshOnline();
            BuildCooking();
        }

        private void BuildCooking()
        {
            CloseDialog();
            var life = LifeSystem.Instance;
            if (life == null) return;
            BlockLifePageInput();
            var mask = CreateLifeMask("CookingMask");
            var panel = UiKit.Card(mask, "CookingPanel", 240, 150, 800, 420, LifePanelInk);
            UiKit.Label(panel, "灶台 · 烟火", 32, 12, 736, 44, 28, UiKit.Ink);
            BuildLifeRecipeRows(panel, life, 32, 62, 736, BuildCooking);
            UiKit.Button(panel, "Leave", "离开", 300, 352, 200, 52, CloseDialog);
            WatchLife(BuildCooking);
        }

        private void BuildLifeRecipeRows(RectTransform parent, LifeSystem life, float x, float y, float width, Action refresh)
        {
            UiKit.Label(parent, $"鲜鱼 {life.FishStock} · 灵草 {life.Herbs}", x, y, width, 32, 20, UiKit.Jade);
            var recipes = LifeSystem.Recipes;
            for (int i = 0; i < recipes.Length; i++)
            {
                var recipe = recipes[i];
                float top = y + 40 + i * 80;
                float textWidth = width - 278;
                UiKit.Label(parent, recipe.Name, x, top, textWidth, 28, 22, UiKit.Ink);
                UiKit.Label(parent, recipe.Desc, x, top + 28, textWidth, 46, 17, UiKit.Muted, TextAnchor.UpperLeft);
                UiKit.Label(parent, $"（{recipe.FishCost}鱼·{recipe.HerbCost}草）", x + textWidth, top + 8, 152, 48, 18, UiKit.Gold, TextAnchor.MiddleCenter);
                var button = UiKit.Button(parent, "Cook" + i, "烹饪", x + width - 120, top + 8, 120, 48, () =>
                {
                    if (life.Cook(recipe))
                    {
                        Toast($"{recipe.Name}已成，且趁热享用。");
                        refresh();
                    }
                }, true);
                button.interactable = life.CanCook(recipe);
            }
        }

        public void OpenJournal()
        {
            LifeSystem.Instance?.RefreshOnline();
            BuildJournal(JournalTab.Fish);
        }

        private void BuildJournal(JournalTab tab)
        {
            CloseDialog();
            var life = LifeSystem.Instance;
            if (life == null) return;
            BlockLifePageInput();
            modal = UiKit.Panel(stage, "LifeJournal", 0, 0, 1280, 720, LifePanelInk);
            modal.GetComponent<Image>().raycastTarget = true;
            UiKit.Label(modal, "旅途手札", 64, 24, 680, 56, 36, UiKit.Ink);
            UiKit.IconButton(modal, "CloseJournal", "close", "关闭手札", 1160, 24, CloseDialog, UiKit.Ink, 56);
            AddJournalTab("FishTab", "鱼谱", 64, JournalTab.Fish, tab);
            AddJournalTab("RecipesTab", "食谱", 258, JournalTab.Recipes, tab);
            AddJournalTab("AchievementsTab", "成就", 452, JournalTab.Achievements, tab);

            switch (tab)
            {
                case JournalTab.Fish:
                    BuildJournalFish(life);
                    break;
                case JournalTab.Recipes:
                    BuildLifeRecipeRows(modal, life, 72, 174, 1136, () => BuildJournal(JournalTab.Recipes));
                    break;
                case JournalTab.Achievements:
                    BuildJournalAchievements(life);
                    break;
            }
            WatchLife(() => BuildJournal(tab));
        }

        private void AddJournalTab(string name, string title, float x, JournalTab target, JournalTab selected)
        {
            UiKit.Button(modal, name, title, x, 92, 180, 52, () => BuildJournal(target), target == selected);
        }

        private void BuildJournalFish(LifeSystem life)
        {
            UiKit.Label(modal, $"已录 {life.DistinctFish} / 21", 72, 164, 500, 40, 22, UiKit.Gold);
            for (int realmIndex = 0; realmIndex < 7; realmIndex++)
            {
                float y = 216 + realmIndex * 65;
                UiKit.Label(modal, RealmMapCatalog.RegionNames[realmIndex], 72, y, 220, 52, 23, UiKit.Ink);
                var fish = LifeSystem.FishFor(realmIndex);
                for (int column = 0; column < 3; column++)
                {
                    string caption = "？？？";
                    Color color = UiKit.Muted;
                    if (fish != null && column < fish.Length && life.FishKnown(fish[column].Name))
                    {
                        var entry = fish[column];
                        string quality = "凡品";
                        if (entry.Rarity == 1) { quality = "灵品"; color = UiKit.Jade; }
                        else if (entry.Rarity == 2) { quality = "珍品"; color = UiKit.Gold; }
                        caption = $"{entry.Name} · {quality}";
                    }
                    UiKit.Label(modal, caption, 300 + column * 304, y, 292, 52, 20, color);
                }
            }
        }

        private void BuildJournalAchievements(LifeSystem life)
        {
            var achievements = LifeSystem.Achievements;
            for (int i = 0; i < achievements.Length; i++)
            {
                int index = i;
                var achievement = achievements[index];
                float y = 170 + index * 84;
                UiKit.Label(modal, achievement.Name, 72, y, 260, 58, 22, UiKit.Ink);
                UiKit.Label(modal, achievement.Desc, 342, y, 474, 58, 18, UiKit.Muted);
                UiKit.Label(modal, $"赏银 {achievement.RewardCoins} 两", 826, y, 200, 58, 19, UiKit.Gold, TextAnchor.MiddleCenter);
                bool claimed = life.Claimed(index);
                if (!claimed && life.Completed(index))
                {
                    UiKit.Button(modal, "Claim" + index, "可领取", 1056, y + 4, 152, 50, () =>
                    {
                        life.Claim(index);
                        BuildJournal(JournalTab.Achievements);
                    }, true);
                }
                else
                {
                    UiKit.Label(modal, claimed ? "已领取" : "未达成", 1056, y + 4, 152, 50, 20, UiKit.Muted, TextAnchor.MiddleCenter);
                }
            }
        }

    }

    public sealed class FishingOverlayBinder : MonoBehaviour
    {
        public PrototypeApp App;
        public Text Hint;
        public Button ReelButton;

        private Text reelCaption;
        private float nextRead;
        private bool closing;

        private void Update()
        {
            if (closing || Time.unscaledTime < nextRead) return;
            nextRead = Time.unscaledTime + 0.1f;
            var life = LifeSystem.Instance;
            if (life == null || life.FishingState == 0)
            {
                closing = true;
                if (App) App.CloseDialog();
                return;
            }

            string hint = life.FishingHint;
            if (Hint.text != hint) Hint.text = hint;
            if (!reelCaption) reelCaption = ReelButton.GetComponentInChildren<Text>(true);
            string caption = life.FishingState == 3 || life.FishingState == 4 ? "收起" : "收杆";
            if (reelCaption && reelCaption.text != caption) reelCaption.text = caption;
        }
    }
}
