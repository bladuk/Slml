using Slml.Components;

namespace Slml.DisplayKit.Runtime.Models;

internal sealed class ToastModel(ToastNotification notification)
{
    public ToastNotification Notification { get; set; } = notification;

    public bool Visible { get; set; } = true;

    public string Alignment => Notification.Alignment;

    public string Justification => Notification.Justification;

    public string? Title => Notification.Title;

    public string Message => Notification.Message;

    public AlertTone Tone => Notification.Tone;
}