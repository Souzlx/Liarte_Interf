using LIARTE.Desktop.Services;

namespace LIARTE.Desktop.Tests;

/// <summary>A procura por versões novas, com um relógio que só anda quando o teste manda.</summary>
public sealed class UpdateWatchTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Procura_ao_abrir_e_a_cada_duas_horas_ate_achar()
    {
        var time = new ManualClock();
        var updates = new CountedUpdates(readyAfter: 4);
        var ready = new UpdateWatch(updates, time).WaitAsync(Token);
        await updates.CheckedAsync(1);
        Assert.Equal(TimeSpan.FromHours(2), time.Period);

        for (var check = 2; check <= 4; check++)
        {
            Assert.False(ready.IsCompleted);
            Assert.Equal(check - 1, updates.Checks);
            time.Tick();
            await updates.CheckedAsync(check);
        }

        Assert.Equal("6.0.1", await ready.WaitAsync(TimeSpan.FromSeconds(10), Token));
        Assert.True(time.Stopped);
        Assert.Equal(4, updates.Checks);
    }

    [Fact]
    public async Task Fechar_a_janela_encerra_a_procura()
    {
        using var closing = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var time = new ManualClock();
        var updates = new CountedUpdates(readyAfter: int.MaxValue);
        var ready = new UpdateWatch(updates, time).WaitAsync(closing.Token);
        await updates.CheckedAsync(1);
        await closing.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ready.WaitAsync(TimeSpan.FromSeconds(10), Token));
        Assert.True(time.Stopped);
        Assert.Equal(1, updates.Checks);
    }

    private sealed class CountedUpdates(int readyAfter) : IAppUpdates
    {
        private readonly SemaphoreSlim _checked = new(0);
        private int _checks;

        public int Checks => Volatile.Read(ref _checks);
        public string? Ready => Checks >= readyAfter ? "6.0.1" : null;

        public Task CheckAsync(CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _checks);
            _checked.Release();
            return Task.CompletedTask;
        }

        public async Task CheckedAsync(int expected)
        {
            Assert.True(await _checked.WaitAsync(TimeSpan.FromSeconds(10), Token), $"verificação {expected}");
            Assert.Equal(expected, Checks);
        }

        public void ApplyAndRestart() => throw new NotSupportedException();
    }

    private sealed class ManualClock : TimeProvider
    {
        private ManualTimer? _timer;

        public TimeSpan Period => _timer!.Period;
        public bool Stopped => _timer!.Stopped;

        public void Tick() => _timer!.Tick();

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Assert.Equal(dueTime, period);
            return _timer = new ManualTimer(() => callback(state), period);
        }
    }

    private sealed class ManualTimer(Action tick, TimeSpan period) : ITimer
    {
        public TimeSpan Period => period;
        public bool Stopped { get; private set; }

        public void Tick() => tick();

        public bool Change(TimeSpan dueTime, TimeSpan period) => true;

        public void Dispose() => Stopped = true;

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
