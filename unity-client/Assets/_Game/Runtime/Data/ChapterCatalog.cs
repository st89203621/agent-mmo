using System;
using Lunhui.Rules;

namespace Lunhui
{
    /// <summary>章节清单单一真源是 config/gameplay/chapter.json（经 GameplayConfig 加载）。</summary>
    public static class ChapterCatalog
    {
        private static ChapterDef[] sorted;
        private static ChapterDef[] source;

        public static ChapterDef[] Chapters
        {
            get
            {
                GameplayConfig.EnsureLoaded();
                ChapterDef[] config = GameplayConfig.chapter.chapters;
                if (sorted == null || !ReferenceEquals(source, config))
                {
                    source = config;
                    var copy = new ChapterDef[config.Length];
                    Array.Copy(config, copy, config.Length);
                    Array.Sort(copy, (left, right) => left.id.CompareTo(right.id));
                    sorted = copy;
                }
                return sorted;
            }
        }

        public static int Count { get { return Chapters.Length; } }

        public static ChapterDef Get(int chapter)
        {
            ChapterDef[] chapters = Chapters;
            int clamped = chapter < 1 ? 1 : (chapter > chapters.Length ? chapters.Length : chapter);
            return chapters[clamped - 1];
        }

        public static int ChapterOfRealm(int realm) => CombatMath.ChapterOfRealm(realm);

        public static int RealmOfChapter(int chapter) => Get(chapter).realm;

        public static int LastSubmap(int chapter) => RealmMapCatalog.Count(RealmOfChapter(chapter)) - 1;

        public static int ClearedCount(int clearedMask)
        {
            int count = 0;
            for (int bit = 0; bit < 32; bit++) if ((clearedMask & (1 << bit)) != 0) count++;
            return count;
        }

        public static double NgScale(int ngLevel)
        {
            GameplayConfig.EnsureLoaded();
            return Math.Pow(GameplayConfig.chapter.ngMultiplier, ngLevel < 0 ? 0 : ngLevel);
        }
    }
}
