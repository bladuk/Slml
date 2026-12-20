using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Slml.Components;

namespace Slml.Examples.TestLab.Models;

internal sealed class PersonalHudModel : ObservableModel
{
    private readonly RowGroupModel _editableGroup = new("Editable rows",
        new DemoRow("Alpha", 10), new DemoRow("Filtered", 20, visible: false), new DemoRow("Bravo", 30));

    private ObservableCollection<DemoRow>? _previousRows;
    private bool _visible = true;
    private bool _showNotice;
    private bool _probeGetter;
    private bool _layoutVisible = true;
    private int _counter;
    private int _stage;
    private string? _note;
    private string? _width = "28%";
    private string _color = "#68D5FFFF";
    private object _probeNumber = 7;
    private ProgressBarValue _progress = new(35, 10, 110);
    private int _rowNumber;

    public PersonalHudModel()
    {
        Groups = new[]
        {
            _editableGroup,
            new RowGroupModel("Fixed rows", new DemoRow("Charlie", 40)),
        };
    }

    public IReadOnlyList<RowGroupModel> Groups { get; }
    public bool Visible { get => _visible; set => Set(ref _visible, value); }
    public bool ShowNotice { get => _showNotice; set => Set(ref _showNotice, value); }
    public bool ProbeGetter { get => _probeGetter; private set => Set(ref _probeGetter, value); }
    public int Stage { get => _stage; set => Set(ref _stage, value); }
    public int Counter => _counter;
    public double Score => _counter * 1.25;
    public string? Note => _note;
    public string? Width => _width;
    public string Color => _color;
    public string Layout => _layoutVisible ? "Flex" : "None";
    public object ProbeNumber { get => _probeNumber; private set => Set(ref _probeNumber, value); }
    public ProgressBarValue Progress { get => _progress; private set => Set(ref _progress, value); }
    public string ThrowingText => throw new InvalidOperationException("Intentional inactive-branch getter test.");

    public void Advance()
    {
        _counter++;
        _note = _note is null ? "present" : null;
        Notify(nameof(Counter));
        Notify(nameof(Score));
        Notify(nameof(Note));
    }

    public void ToggleLayout()
    {
        _layoutVisible = !_layoutVisible;
        Notify(nameof(Layout));
    }

    public void SetSwatch(string? width, string color)
    {
        _width = width;
        _color = color;
        Notify(nameof(Width));
        Notify(nameof(Color));
    }

    public void SetProgress(double value) => Progress = new ProgressBarValue(value, 10, 110);

    public void SetFault(bool getter, bool prop)
    {
        ProbeGetter = getter;
        ProbeNumber = prop ? "wrong type" : 7;
    }

    public string ChangeRows(string operation)
    {
        var rows = _editableGroup.Rows;
        switch (operation)
        {
            case "add" when rows.Count < 6:
                _rowNumber++;
                rows.Add(new DemoRow($"Added {_rowNumber}", 45));
                break;
            case "remove" when rows.Count > 0:
                rows.RemoveAt(rows.Count - 1);
                break;
            case "move" when rows.Count > 1:
                rows.Move(0, rows.Count - 1);
                break;
            case "replace" when rows.Count > 0:
                rows[0] = new DemoRow("Replacement", 80);
                break;
            case "edit" when rows.FirstOrDefault(row => row.Visible) is { } first:
                first.Name = first.Name.EndsWith("*", StringComparison.Ordinal)
                    ? first.Name.Substring(0, first.Name.Length - 1)
                    : first.Name + "*";
                break;
            case "clear":
                rows.Clear();
                break;
            case "swap":
                _previousRows = rows;
                _editableGroup.Rows = new ObservableCollection<DemoRow> { new("Fresh source", 50) };
                break;
            case "old" when _previousRows is { } oldRows:
                oldRows.Clear();
                oldRows.Add(new DemoRow("Old source must stay hidden", 90));
                return "Changed the detached collection.";
            default:
                throw new InvalidOperationException("List operation unavailable. Reopen for the initial rows or use list add.");
        }

        return $"Editable collection length is {_editableGroup.Rows.Count}, including filtered rows.";
    }
}
