using System;

namespace PlayerReady.GorillaLobby.Core
{
    /// <summary>
    /// Debounce for FileSystemWatcher bursts (SPEC §3.3). Watcher threads call
    /// Poke; the Unity main thread polls TryConsume each frame, which fires once
    /// after a full quiet period with no further pokes. This keeps the watcher
    /// callback trivial and all real work on the main thread.
    /// </summary>
    public sealed class ChangeDebouncer
    {
        private readonly object _lock = new object();
        private readonly TimeSpan _quietPeriod;
        private DateTime _lastPokeUtc;
        private bool _dirty;

        public ChangeDebouncer(TimeSpan quietPeriod)
        {
            _quietPeriod = quietPeriod;
        }

        public void Poke(DateTime nowUtc)
        {
            lock (_lock)
            {
                _dirty = true;
                _lastPokeUtc = nowUtc;
            }
        }

        public bool TryConsume(DateTime nowUtc)
        {
            lock (_lock)
            {
                if (!_dirty || nowUtc - _lastPokeUtc < _quietPeriod)
                {
                    return false;
                }

                _dirty = false;
                return true;
            }
        }
    }
}
