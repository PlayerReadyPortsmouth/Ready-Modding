using System;
using PlayerReady.GorillaLobby.Core;
using Xunit;

namespace GorillaLobby.Core.Tests
{
    public class ChangeDebouncerTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 6, 13, 12, 0, 0, DateTimeKind.Utc);
        private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(500);

        [Fact]
        public void TryConsume_WithoutPoke_DoesNotFire()
        {
            var debouncer = new ChangeDebouncer(Quiet);

            Assert.False(debouncer.TryConsume(T0));
        }

        [Fact]
        public void TryConsume_BeforeQuietPeriod_DoesNotFire()
        {
            var debouncer = new ChangeDebouncer(Quiet);
            debouncer.Poke(T0);

            Assert.False(debouncer.TryConsume(T0.AddMilliseconds(499)));
        }

        [Fact]
        public void TryConsume_AfterQuietPeriod_FiresOnce()
        {
            var debouncer = new ChangeDebouncer(Quiet);
            debouncer.Poke(T0);

            Assert.True(debouncer.TryConsume(T0.AddMilliseconds(500)));
            Assert.False(debouncer.TryConsume(T0.AddMilliseconds(600)));
        }

        [Fact]
        public void Poke_DuringQuietPeriod_ExtendsIt()
        {
            var debouncer = new ChangeDebouncer(Quiet);
            debouncer.Poke(T0);
            debouncer.Poke(T0.AddMilliseconds(400));

            Assert.False(debouncer.TryConsume(T0.AddMilliseconds(700)));
            Assert.True(debouncer.TryConsume(T0.AddMilliseconds(900)));
        }

        [Fact]
        public void Poke_AfterConsume_ArmsAgain()
        {
            var debouncer = new ChangeDebouncer(Quiet);
            debouncer.Poke(T0);
            Assert.True(debouncer.TryConsume(T0.AddSeconds(1)));

            debouncer.Poke(T0.AddSeconds(2));

            Assert.True(debouncer.TryConsume(T0.AddSeconds(3)));
        }
    }
}
