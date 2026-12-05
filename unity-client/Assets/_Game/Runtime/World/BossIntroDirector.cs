using UnityEngine;
using UnityEngine.UI;

namespace Lunhui
{
    /// <summary>Boss 登场：镜头推近 + 夜色拉满 + 名牌卡与血条入场。零新增 shader，全部复用 ScreenFx 与 UiKit。</summary>
    public sealed class BossIntroDirector : MonoBehaviour
    {
        private const float Total = 2.6f;
        private const float BarWidth = 760f;

        private static BossIntroDirector active;

        private CanvasGroup group;
        private RectTransform healthFill;
        private float startedAt;
        private float ratio = 1f;

        public static void Play(RectTransform stage, string bossName, float healthRatio)
        {
            if (stage == null) return;
            if (active) Destroy(active.gameObject);
            var host = new GameObject("BossIntro", typeof(RectTransform));
            host.transform.SetParent(stage, false);
            var director = host.AddComponent<BossIntroDirector>();
            active = director;
            director.Build(bossName, healthRatio);
        }

        private void Build(string bossName, float healthRatio)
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
            ratio = Mathf.Clamp01(healthRatio);

            UiKit.Panel(rect, "Veil", 0, 0, 1280, 720, new Color(0, 0, 0, .34f));
            var band = UiKit.Card(rect, "BossBand", 180, 92, 920, 150, new Color32(255,244,222,244));
            UiKit.Panel(band.transform, "GoldRuleTop", 0, 0, 920, 3, UiKit.Gold);
            UiKit.Panel(band.transform, "GoldRuleBottom", 0, 147, 920, 3, UiKit.Gold);
            UiKit.Label(band.transform, "区域守护者", 40, 14, 840, 28, 20, UiKit.Gold, TextAnchor.MiddleCenter);
            UiKit.Label(band.transform, string.IsNullOrEmpty(bossName) ? "无名守护者" : bossName, 40, 42, 840, 50, 36, UiKit.Ink, TextAnchor.MiddleCenter);
            UiKit.Bar(band.transform, "BossIntroHealth", 80, 104, BarWidth, 14, 0f, UiKit.Red);
            healthFill = (RectTransform)band.Find("BossIntroHealth/Fill");
        }

        private void Update()
        {
            float elapsed = Time.unscaledTime - startedAt;
            group.alpha = elapsed < .2f ? elapsed / .2f : elapsed > Total - .4f ? Mathf.Clamp01((Total - elapsed) / .4f) : 1f;
            // 夜色在登场期间拉满，结束后交还给昼夜系统。
            ScreenFx.NightBoost = Mathf.Clamp01(1f - elapsed / Total);
            if (healthFill)
            {
                float fill = Mathf.Clamp01((elapsed - .35f) / .7f) * ratio;
                healthFill.sizeDelta = new Vector2(BarWidth * fill, 14f);
            }
            if (elapsed >= Total) Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (active == this) { active = null; ScreenFx.NightBoost = 0f; }
        }
    }
}
