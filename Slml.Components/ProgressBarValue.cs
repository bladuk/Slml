using System;
using System.Globalization;
using Slml.Core.Models;

namespace Slml.Components;

/// <summary>An immutable progress reading. Replace it on your viewmodel when the value changes.</summary>
public sealed class ProgressBarValue
{
    /// <summary>Creates progress on a finite increasing range. Only the fill and percentage are clamped.</summary>
    public ProgressBarValue(double value, double minimum = 0, double maximum = 100)
    {
        if (!IsFinite(value))
            throw new ArgumentOutOfRangeException(nameof(value), "The progress value must be finite.");
        if (!IsFinite(minimum))
            throw new ArgumentOutOfRangeException(nameof(minimum), "The minimum must be finite.");
        if (!IsFinite(maximum) || maximum <= minimum)
            throw new ArgumentOutOfRangeException(nameof(maximum), "The maximum must be finite and greater than the minimum.");

        Value = value;
        Minimum = minimum;
        Maximum = maximum;

        double fraction = 0;
        if (value >= maximum)
        {
            fraction = 1;
        }
        else if (value > minimum)
        {
            var span = maximum - minimum;
            // Halve before subtracting when the finite endpoints span more than double.MaxValue.
            fraction = double.IsInfinity(span)
                ? (value / 2 - minimum / 2) / (maximum / 2 - minimum / 2)
                : (value - minimum) / span;
        }

        var percentage = fraction * 100;
        var culture = CultureInfo.InvariantCulture;
        FillWidth = new SlmlStyle.Length((float)percentage, isPercent: true);
        PercentageText = percentage.ToString("0", culture) + "%";
        RangeText = string.Format(culture, "{0} ({1}–{2})", value, minimum, maximum);
    }

    public double Value { get; }
    public double Minimum { get; }
    public double Maximum { get; }
    public SlmlStyle.Length FillWidth { get; }
    public string PercentageText { get; }
    public string RangeText { get; }

    private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
}
