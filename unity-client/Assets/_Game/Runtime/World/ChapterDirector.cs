using System;
using Lunhui.Rules;
using UnityEngine;

namespace Lunhui
{
    /// <summary>章节进度源。离线实现读存档掩码，在线实现由服务端快照提供。</summary>
    public interface IChapterProgress
    {
        int Level { get; }
        int ClearedMask { get; }
        int NgLevel { get; }
        bool IsChestOpened(int realm, int submap);
        bool IsBossDefeated(int realm, int submap);
        int Kills(int realm, int submap);
        int Memories(int realm, int submap);
        bool TryMarkCleared(int chapter);
        bool TryBeginNewCycle();
    }

    public sealed class OfflineChapterProgress : IChapterProgress
    {
        private readonly PrototypeState state;

        public OfflineChapterProgress(PrototypeState state) { this.state = state; }

        public int Level { get { return state.Level; } }
        public int ClearedMask { get { return state.ChapterClearedMask; } }
        public int NgLevel { get { return state.NgLevel; } }

        public bool IsChestOpened(int realm, int submap)
        {
            return submap == 0
                ? (state.TreasureMask & (1 << Realm(realm))) != 0
                : (state.SubmapTreasureMask & (1 << Key(realm, submap))) != 0;
        }

        public bool IsBossDefeated(int realm, int submap)
        {
            return submap == 0
                ? (state.BossMask & (1 << Realm(realm))) != 0
                : (state.SubmapBossMask & (1 << Key(realm, submap))) != 0;
        }

        public int Kills(int realm, int submap)
        {
            if (submap == 0) return state.RealmKills != null && Realm(realm) < state.RealmKills.Length ? state.RealmKills[Realm(realm)] : 0;
            int key = Key(realm, submap);
            return state.SubmapKills != null && key < state.SubmapKills.Length ? state.SubmapKills[key] : 0;
        }

        public int Memories(int realm, int submap)
        {
            // submap 0 的回忆位在 MemoryMask 上按 realm*3 偏移，其余图按 key 存在 SubmapMemories。
            int mask = submap == 0 ? (state.MemoryMask >> (Realm(realm) * 3)) & 7 : SubmapMemoryMask(Key(realm, submap));
            int count = 0;
            for (int bit = 0; bit < 3; bit++) if ((mask & (1 << bit)) != 0) count++;
            return count;
        }

        public bool TryMarkCleared(int chapter)
        {
            if (chapter < 1 || chapter > ChapterCatalog.Count) return false;
            int bit = 1 << (chapter - 1);
            if ((state.ChapterClearedMask & bit) != 0) return false;
            state.ChapterClearedMask |= bit;
            return true;
        }

        public bool TryBeginNewCycle()
        {
            ResetForRebirth();
            return true;
        }

        public void ResetForRebirth() => state.ResetForRebirth();

        private int SubmapMemoryMask(int key) => state.SubmapMemories != null && key < state.SubmapMemories.Length ? state.SubmapMemories[key] & 7 : 0;

        private static int Realm(int realm) => Mathf.Clamp(realm, 0, 6);

        private static int Key(int realm, int submap) => Realm(realm) * 3 + Mathf.Clamp(submap, 0, RealmMapCatalog.MaxSubmaps - 1);
    }

    public enum ChapterState { Locked, Available, InProgress, BossDown, FirstClear, Cleared }

    public sealed class ChapterDirector
    {
        public event Action<int> ChapterCleared;

        private readonly IChapterProgress progress;

        public ChapterDirector(IChapterProgress progress)
        {
            this.progress = progress ?? throw new ArgumentNullException(nameof(progress));
        }

        public IChapterProgress Progress { get { return progress; } }
        public int ClearedCount { get { return ChapterCatalog.ClearedCount(progress.ClearedMask); } }
        public bool AllCleared { get { return ClearedCount >= ChapterCatalog.Count; } }
        public int NgLevel { get { return progress.NgLevel; } }

        public int CurrentChapter
        {
            get
            {
                for (int chapter = 1; chapter <= ChapterCatalog.Count; chapter++)
                    if (!IsCleared(chapter) && IsUnlocked(chapter)) return chapter;
                return 0;
            }
        }

        public ChapterState StateOf(int chapter)
        {
            if (!IsUnlocked(chapter)) return ChapterState.Locked;
            if (IsCleared(chapter)) return ChapterState.Cleared;
            if (IsChapterComplete(chapter)) return ChapterState.FirstClear;
            int realm = ChapterCatalog.RealmOfChapter(chapter);
            if (progress.IsBossDefeated(realm, ChapterCatalog.LastSubmap(chapter))) return ChapterState.BossDown;
            return HasProgress(chapter) ? ChapterState.InProgress : ChapterState.Available;
        }

        public bool IsRealmUnlocked(int realm) => IsUnlocked(ChapterCatalog.ChapterOfRealm(realm));

        public bool IsMapUnlocked(int realm, int submap)
        {
            if (!IsRealmUnlocked(realm)) return false;
            if (submap <= 0) return true;
            if (submap >= RealmMapCatalog.Count(realm)) return false;
            return progress.IsChestOpened(realm, submap - 1);
        }

        public bool IsChapterComplete(int chapter)
        {
            return progress.IsChestOpened(ChapterCatalog.RealmOfChapter(chapter), ChapterCatalog.LastSubmap(chapter));
        }

        public bool TryClaimFirstClear(int chapter)
        {
            if (chapter < 1 || chapter > ChapterCatalog.Count) return false;
            if (!IsChapterComplete(chapter)) return false;
            if (!progress.TryMarkCleared(chapter)) return false;
            ChapterCleared?.Invoke(chapter);
            return true;
        }

        public bool TryRebirth() => AllCleared && progress.TryBeginNewCycle();

        private bool IsUnlocked(int chapter) => CombatMath.ChapterUnlocked(chapter, progress.Level, ClearedCount);

        private bool IsCleared(int chapter)
        {
            return chapter >= 1 && chapter <= ChapterCatalog.Count && (progress.ClearedMask & (1 << (chapter - 1))) != 0;
        }

        private bool HasProgress(int chapter)
        {
            int realm = ChapterCatalog.RealmOfChapter(chapter);
            int count = RealmMapCatalog.Count(realm);
            for (int submap = 0; submap < count; submap++)
                if (progress.IsChestOpened(realm, submap) || progress.Kills(realm, submap) > 0 || progress.Memories(realm, submap) > 0)
                    return true;
            return false;
        }
    }
}
