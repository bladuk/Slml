using System;
using Slml.Core.Models;

namespace Slml.DisplayKit.Rendering;

internal static class TransitionEasing
{
    public static double Evaluate(SlmlEasing easing, double progress)
    {
        if (progress <= 0)
            return 0;

        if (progress >= 1)
            return 1;

        if (easing == SlmlEasing.Linear)
            return progress;

        var (x1, y1, x2, y2) = easing switch
        {
            SlmlEasing.Ease => (0.25, 0.1, 0.25, 1.0),
            SlmlEasing.EaseIn => (0.42, 0.0, 1.0, 1.0),
            SlmlEasing.EaseOut => (0.0, 0.0, 0.58, 1.0),
            SlmlEasing.EaseInOut => (0.42, 0.0, 0.58, 1.0),
            _ => throw new ArgumentOutOfRangeException(nameof(easing)),
        };
        
        double lower = 0, upper = 1;

        for (var index = 0; index < 24; index++)
        {
            var midpoint = (lower + upper) / 2;

            if (Bezier(midpoint, x1, x2) < progress)
                lower = midpoint;
            else
                upper = midpoint;
        }

        return Bezier((lower + upper) / 2, y1, y2);
    }

    public static float Lerp(float start, float end, double progress) =>
        (float)(start + ((double)end - start) * progress);

    private static double Bezier(double t, double first, double second)
    {
        var remaining = 1 - t;
        return 3 * remaining * remaining * t * first + 3 * remaining * t * t * second + t * t * t;
    }
}
