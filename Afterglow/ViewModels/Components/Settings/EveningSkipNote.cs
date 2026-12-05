using System;
using System.Globalization;
using Afterglow.Core;
using Afterglow.Localization;

namespace Afterglow.ViewModels.Components.Settings;

// Says why the evening is left out today, while it's turned on: bedtime comes before the sunset
// transition has finished (e.g. a long transition, or an early bedtime near midsummer)
internal static class EveningSkipNote
{
    public static string Format(
        LocalizationManager localization,
        TimeOnly bedtime,
        CycleSchedule schedule
    ) =>
        string.Format(
            CultureInfo.CurrentCulture,
            localization.EveningSkippedText,
            bedtime.ToString("t", CultureInfo.CurrentCulture),
            schedule.SunsetEnd.ToString("t", CultureInfo.CurrentCulture)
        );
}
