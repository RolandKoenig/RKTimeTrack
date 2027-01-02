using System.Globalization;
using Light.GuardClauses;

namespace RolandK.TimeTrack.Application.Util;

public static class GermanCalendarWeekUtil
{
    public const int CALENDAR_WEEK_MIN = 1;
    public const int CALENDAR_WEEK_MAX = 53;
    
    /// <summary>
    /// Gets the date for monday for given year and week number in germany.
    /// </summary>
    /// <param name="year">The year.</param>
    /// <param name="weekNumber">Week number, from 1 to 53</param>
    public static DateOnly GetDateOfMonday(int year, int weekNumber)
    {
        weekNumber.MustBeGreaterThanOrEqualTo(CALENDAR_WEEK_MIN);
        weekNumber.MustBeLessThanOrEqualTo(CALENDAR_WEEK_MAX);
        
        var firstDayOfYearInFirstCalendarWeek = new DateOnly(year, 1, 1);
        while (GetCalendarWeek(firstDayOfYearInFirstCalendarWeek, out _) > 1)
        {
            firstDayOfYearInFirstCalendarWeek = firstDayOfYearInFirstCalendarWeek.AddDays(1);
        }

        var anyDayFromRequestedWeek = weekNumber == 1
            ? firstDayOfYearInFirstCalendarWeek
            : firstDayOfYearInFirstCalendarWeek.AddDays(7 * (weekNumber - 1));
        
        var dayOfWeekNumber = (int)anyDayFromRequestedWeek.DayOfWeek;
        var result = dayOfWeekNumber == 1
            ? anyDayFromRequestedWeek
            : anyDayFromRequestedWeek.AddDays(1 - dayOfWeekNumber);

        return result;
    }
 
    /// <summary>
    /// Gets the calendar week for the given date in germany (ISO 8601).
    /// </summary>
    /// <param name="date">The date to get the calendar week for.</param>
    /// <param name="calendarWeekYear">
    /// The year the calendar week belongs to. This can be the previous year for the first days of January
    /// and the next year for the last days of December.
    /// </param>
    public static int GetCalendarWeek(DateOnly date, out int calendarWeekYear)
    {
        calendarWeekYear = ISOWeek.GetYear(date);
        return ISOWeek.GetWeekOfYear(date);
    }
}