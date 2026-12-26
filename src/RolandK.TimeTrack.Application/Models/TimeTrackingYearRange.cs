namespace RolandK.TimeTrack.Application.Models;

/// <summary>
/// The range of years (inclusive) in which time tracking data can be viewed and edited.
/// </summary>
public class TimeTrackingYearRange(int minYear, int maxYear)
{
    public int MinYear { get; } = minYear;

    public int MaxYear { get; } = maxYear;
}
