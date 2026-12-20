using System;
using System.Collections.Generic;

namespace Slml.DisplayKit.Runtime.Models;

internal sealed class ToastLane(SlmlView view, ToastModel model, int? connectionId, TimeSpan shownAt)
{
    private const int MaxPendingPerScope = 16;

    private readonly Queue<ToastNotification> _pending = new();
    private TimeSpan _shownAt = shownAt;

    public SlmlView View { get; } = view;

    public int? ConnectionId { get; } = connectionId;

    public void Enqueue(ToastNotification notification)
    {
        if (_pending.Count >= MaxPendingPerScope)
            throw new InvalidOperationException("This toast queue is full.");

        _pending.Enqueue(notification);
    }

    public bool Advance(TimeSpan now)
    {
        if (model.Visible)
        {
            if (now - _shownAt >= model.Notification.Duration)
            {
                model.Visible = false;
                View.Refresh();
            }

            return true;
        }

        if (View.Instance.HasCanvas)
            return true;

        if (_pending.Count == 0)
            return false;

        model.Notification = _pending.Dequeue();
        model.Visible = true;
        View.Refresh();
        _shownAt = now;

        return true;
    }
}