namespace RadialConvert.Core;

public enum WheelState { Selecting, Converting, Done, Failed, Cancelled }

public sealed class WheelJob
{
    public WheelState State { get; private set; }
    public bool CloseOnOutside => State is WheelState.Selecting or WheelState.Done;
    public DateTimeOffset ConfirmUntil { get; private set; }

    public void Start()
    {
        if (State is not (WheelState.Selecting or WheelState.Failed)) throw new InvalidOperationException();
        ConfirmUntil = default;
        State = WheelState.Converting;
    }

    public bool RequestCancel(DateTimeOffset now)
    {
        if (State != WheelState.Converting) return false;
        if (now < ConfirmUntil) return true;
        ConfirmUntil = now.AddSeconds(3);
        return false;
    }

    public void Finish(WheelState result)
    {
        if (State != WheelState.Converting || result is WheelState.Selecting or WheelState.Converting)
            throw new InvalidOperationException();
        State = result;
    }
}
