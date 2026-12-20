using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;

namespace Slml.Tests;

internal sealed class TestCollection(params object?[] items) : ObservableCollection<object?>(items), IEnumerable
{
    public int Enumerations { get; private set; }

    public int Listeners { get; private set; }

    public bool ThrowOnEnumeration { get; set; }

    public Action? OnEnumerate { get; set; }

    public Action? OnAttach { get; set; }

    public override event NotifyCollectionChangedEventHandler? CollectionChanged
    {
        add
        {
            OnAttach?.Invoke();
            base.CollectionChanged += value;
            Listeners++;
        }
        remove
        {
            base.CollectionChanged -= value;
            Listeners--;
        }
    }

    public void NotifyReset() => OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));

    IEnumerator IEnumerable.GetEnumerator() => Enumerate().GetEnumerator();

    private IEnumerable<object?> Enumerate()
    {
        Enumerations++;
        OnEnumerate?.Invoke();
        foreach (var item in this)
            yield return item;

        if (ThrowOnEnumeration)
            throw new InvalidOperationException("broken collection");
    }
}
