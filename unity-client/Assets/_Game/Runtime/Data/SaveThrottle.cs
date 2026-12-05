using System;

namespace Lunhui
{
    /// <summary>存档节流：写入只置脏标记，每 5 秒或暂停/退出时才真正落盘。</summary>
    public sealed class SaveThrottle
    {
        private const float IntervalSeconds = 5f;
        private Action persist;
        private bool dirty;
        private float remaining = IntervalSeconds;

        public void Bind(Action persist)
        {
            this.persist = persist;
            dirty = false;
            remaining = IntervalSeconds;
        }

        public void MarkDirty() => dirty = true;

        public void Tick(float unscaledDeltaTime)
        {
            if (!dirty || persist == null) return;
            remaining -= unscaledDeltaTime;
            if (remaining <= 0f) Flush();
        }

        public void Flush()
        {
            if (!dirty || persist == null) return;
            dirty = false;
            remaining = IntervalSeconds;
            persist();
        }
    }
}
