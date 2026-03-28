namespace Soulpad.Models;

public record LockTimeoutOption(int Seconds, string Label)
{
    public override string ToString() => Label;
}
