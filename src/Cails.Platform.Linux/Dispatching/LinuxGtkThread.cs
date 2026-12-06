using System.Collections.Concurrent;

namespace Cails.Platform.Linux.Dispatching;

internal static class LinuxGtkThread
{
    private static readonly BlockingCollection<Action> Queue = [];
    private static readonly Thread Thread = StartThread();

    internal static void Enqueue(Action work)
    {
        _ = Thread;
        Queue.Add(work);
    }

    private static Thread StartThread()
    {
        var thread = new Thread(Pump)
        {
            Name = "Cails.Linux.GtkUiThread",
            IsBackground = true,
        };
        thread.Start();
        return thread;
    }

    private static void Pump()
    {
        foreach (var work in Queue.GetConsumingEnumerable())
        {
            work();
        }
    }
}
