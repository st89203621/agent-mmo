using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Lunhui.Rules;

namespace Lunhui
{
    /// <summary>章节首通全屏金线卡：奖励逐条滑入，全部用 unscaled 时间，顿帧期间也照常播放。</summary>
    public sealed class ChapterClearBanner : MonoBehaviour
    {
        private const float RowDelay = .26f;
        private const float RowSlide = .24f;
        private const float Hold = 3.2f;
        private const float Fade = .35f;

        private static ChapterClearBanner active;

        private CanvasGroup group;
        private readonly List<Text> rows = new List<Text>();
        private readonly List<Vector2> rowTargets = new List<Vector2>();
        private float startedAt;
        private float total;

        public static void Show(RectTransform stage, int chapter, IReadOnlyList<string> rewards)
        {
            if (stage == null) return;
            if (active) Destroy(active.gameObject);
            var host = new GameObject("ChapterClearBanner", typeof(RectTransform));
            host.transform.SetParent(stage, false);
            var banner = host.AddComponent<ChapterClearBanner>();
            active = banner;
            banner.Build(chapter, rewards);
        }

        private void Build(int chapter, IReadOnlyList<string> rewards)
        {
            var rect = (RectTransform)transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            startedAt = Time.unscaledTime;

            UiKit.Panel(rect, "Veil", 0, 0, 1280, 720, new Color(0, 0, 0, .58f));
            var card = UiKit.Card(rect, "ClearCard", 290, 138, 700, 444, new Color32(255,247,230,252));
            UiKit.Panel(card.transform, "GoldRuleTop", 0, 0, 700, 3, UiKit.Gold);
            UiKit.Panel(card.transform, "GoldRuleBottom", 0, 441, 700, 3, UiKit.Gold);

            ChapterDef def = ChapterCatalog.Get(chapter);
            UiKit.Label(card.transform, "第 " + chapter + " 章 · 首通", 40, 26, 620, 56, 38, UiKit.Gold, TextAnchor.MiddleCenter);
            UiKit.Label(card.transform, def.name, 40, 84, 620, 36, 25, UiKit.Ink, TextAnchor.MiddleCenter);
            UiKit.Label(card.transform, def.story, 60, 122, 580, 32, 18, UiKit.Muted, TextAnchor.MiddleCenter);
            UiKit.Panel(card.transform, "RewardRule", 150, 162, 400, 1, new Color32(224,138,46,160));

            int count = rewards != null ? rewards.Count : 0;
            for (int i = 0; i < count; i++)
            {
                Text row = UiKit.Label(card.transform, rewards[i], 60, 178 + i * 42, 580, 36, 22,
                    i == 0 ? UiKit.Gold : UiKit.Jade, TextAnchor.MiddleCenter);
                Color color = row.color;
                color.a = 0f;
                row.color = color;
                rows.Add(row);
                rowTargets.Add(((RectTransform)row.transform).anchoredPosition);
            }
            total = Hold + count * RowDelay;
        }

        private void Update()
        {
            float elapsed = Time.unscaledTime - startedAt;
            group.alpha = elapsed < .18f ? elapsed / .18f : elapsed > total - Fade ? Mathf.Clamp01((total - elapsed) / Fade) : 1f;
            for (int i = 0; i < rows.Count; i++)
            {
                Text row = rows[i];
                if (row == null) continue;
                float progress = Mathf.Clamp01((elapsed - (.32f + i * RowDelay)) / RowSlide);
                Color color = row.color;
                color.a = progress;
                row.color = color;
                ((RectTransform)row.transform).anchoredPosition = rowTargets[i] + new Vector2(-72f * (1f - progress), 0f);
            }
            if (elapsed >= total) Destroy(gameObject);
        }

        private void OnDestroy() { if (active == this) active = null; }
    }
}
