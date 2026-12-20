using System;
using System.ComponentModel;

namespace Slml.Tests;

internal sealed class TestModel : INotifyPropertyChanged
{
    private PropertyChangedEventHandler? _changed;

    public int Listeners { get; private set; }

    public bool Enabled { get; set; } = true;

    public bool Other { get; set; }

    public object? Number { get; set; } = 10;

    public string? Text { get; set; } = "hello";

    public string? Nickname => Text;

    public object? Players { get; set; }

    public object? Items { get; set; }

    public object? FontSize { get; set; } = 18;

    public TestModel? Child { get; set; }

    public DayOfWeek Day => DayOfWeek.Monday;

    public DayOfWeek SameDay => DayOfWeek.Monday;

    public ConsoleColor Color => ConsoleColor.Blue;

    public string Broken => throw new InvalidOperationException("broken getter");

    public bool ThrowCondition { get; set; }

    public bool Guard => ThrowCondition ? throw new InvalidOperationException("broken condition") : Enabled;

    public Action? OnRead { get; set; }

    public Action? OnAttach { get; set; }

    public int ReentrantReads { get; private set; }

    public bool Reentrant
    {
        get
        {
            ReentrantReads++;
            OnRead?.Invoke();
            return Enabled;
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged
    {
        add
        {
            OnAttach?.Invoke();
            _changed += value;
            Listeners++;
        }
        remove
        {
            _changed -= value;
            Listeners--;
        }
    }

    public void Notify(string? name) => _changed?.Invoke(this, new PropertyChangedEventArgs(name));
}
