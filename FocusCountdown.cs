namespace LuluPet;

internal enum FocusPhase { Idle, Running, Paused, Finished }

// Uses elapsed time, not wall time, so changing Windows' clock doesn't affect a session.
internal sealed class FocusCountdown
{
    private double deadline;
    private double frozen;
    public FocusPhase Phase { get; private set; }
    public string Label { get; private set; } = "";
    public bool Active => Phase is FocusPhase.Running or FocusPhase.Paused;

    public void Start(int minutes, string label, double now)
    {
        deadline = now + minutes * 60;
        frozen = 0;
        Label = label;
        Phase = FocusPhase.Running;
    }

    public void Stop()
    {
        Phase = FocusPhase.Idle;
        frozen = 0;
        Label = "";
    }

    public bool CompleteIfDue(double now)
    {
        if (Phase != FocusPhase.Running || now < deadline) return false;
        Phase = FocusPhase.Finished;
        return true;
    }

    public void TogglePause(double now)
    {
        if (Phase == FocusPhase.Running && now < deadline)
        {
            frozen = deadline - now;
            Phase = FocusPhase.Paused;
        }
        else if (Phase == FocusPhase.Paused)
        {
            deadline = now + frozen;
            Phase = FocusPhase.Running;
        }
    }

    public string Status(double now) => Phase switch
    {
        FocusPhase.Idle => "未开始",
        FocusPhase.Finished => Label + "结束",
        FocusPhase.Paused => $"{Label}已暂停 · {Format(frozen)}",
        _ => $"{Label} · {Format(deadline - now)}"
    };

    private static string Format(double seconds) =>
        TimeSpan.FromSeconds(Math.Ceiling(Math.Max(0, seconds))).ToString(@"mm\:ss");
}
