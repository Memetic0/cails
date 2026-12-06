using Cails.Core.Attributes;

namespace Cails.NativeLink.Smoke;

public enum SmokeStatus { Ready = 1, Done = 2 }

public sealed record SmokeItem(string Name, SmokeStatus Status);

public sealed record SmokePage<T>(IReadOnlyList<T> Items, int Total);

[CailsService]
public sealed class AotSmokeService
{
    private int _callCount;

    public SmokePage<SmokeItem> GetPage(string label = "aot", SmokeStatus status = SmokeStatus.Ready)
    {
        _callCount++;
        return new([new SmokeItem(label, status)], _callCount);
    }
}
