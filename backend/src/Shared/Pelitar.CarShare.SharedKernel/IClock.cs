namespace Pelitar.CarShare.SharedKernel;

/// <summary>
/// Abstraction over the system clock so domain code and tests never call
/// <see cref="DateTimeOffset.UtcNow"/> directly.
/// </summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

public sealed class SystemClock : IClock
{
    public static readonly SystemClock Instance = new();
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
