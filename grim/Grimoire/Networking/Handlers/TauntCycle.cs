using Grimoire.Game;
using Grimoire.UI;
using System.Threading;
using System;
using System.Threading.Tasks;

public class TauntCycle : IDisposable
{
    private readonly object _lock = new object();
    private CancellationTokenSource _cts;
    private Task _runningTask;

    private static readonly object InstanceLock = new object();
    private static TauntCycle _instance;
    private bool _disposed;
    public static TauntCycle Instance
    {
        get { lock (InstanceLock) return _instance ?? (_instance = new TauntCycle()); }
    }

    private TauntCycle() { }

    public void StartTaunt(int cycle, string mon, int second, int count)
    {
        CancellationToken token;
        lock (_lock)
        {
            if (_disposed) return;
            if (_runningTask != null && !_runningTask.IsCompleted)
                return;

            if (_cts == null || _cts.IsCancellationRequested)
            {
                _cts?.Dispose();
                _cts = new CancellationTokenSource();
            }

            token = _cts.Token;
            _runningTask = Task.Run(() => Taunt(cycle, mon, second, count, token));
        }
    }

    public async Task Taunt(int cycle, string mon, int second, int count, CancellationToken token)
    {
        if (cycle <= 0)
            cycle = 1;
        if (count > cycle)
            count %= cycle;

        string prevTarget = "";
        LogForm.Instance.devDebug($"Executing tauntcycle with Cycle = {cycle}, Every {second}s, initial taunt at {second / cycle * count}s");
        try
        {
            while (!token.IsCancellationRequested && World.IsMonsterAvailable(mon))
            {
                LogForm.Instance.devDebug(count >= 1 ? $"Count = {count}" : "Forcing to taunt");
                if (count <= 0)
                {
                    prevTarget = Player.GetTargetName;
                    var engine = BotManager.ExistingInstance?.ActiveBotEngine;
                    if (engine != null)
                        engine.paused = true;
                    try
                    {
                        Player.AttackMonster(mon);
                        int wait = Player.SkillAvailable("5");
                        if (wait > 0)
                            await Task.Delay(wait, token).ConfigureAwait(false);
                        Player.ForceUseSkill("5");
                    }
                    finally
                    {
                        if (engine != null)
                            engine.paused = false;
                    }

                    if (!string.IsNullOrEmpty(prevTarget) && prevTarget != "null")
                        Player.AttackMonster(prevTarget.Replace("\"", ""));

                    count = cycle;
                }

                count--;
                await Task.Delay(Math.Max(100, (int)Math.Min(int.MaxValue, (long)second * 1000 / cycle)), token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) { }
        catch { }
    }

    public void Stop()
    {
        lock (_lock)
        {
            try
            {
                if (_cts != null && !_cts.IsCancellationRequested)
                    _cts.Cancel();
            }
            catch { }
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            Stop();
            var source = _cts;
            if (source != null)
                _ = (_runningTask ?? Task.CompletedTask).ContinueWith(t => source.Dispose(), TaskScheduler.Default);
            _cts = null;
            _runningTask = null;
        }
    }

    public static void Reset()
    {
        lock (InstanceLock)
        {
            _instance?.Dispose();
            _instance = null;
        }
    }
}
