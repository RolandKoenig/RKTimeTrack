using RolandK.TimeTrack.Application.Models;

namespace RolandK.TimeTrack.Application.UseCases;

using HandlerResult = TimeTrackingYearRange;

public class GetYearRange_UseCase(TimeProvider timeProvider)
{
    public HandlerResult GetYearRange()
    {
        var currentYear = timeProvider.GetUtcNow().Year;
        return new TimeTrackingYearRange(
            minYear: CommonConstants.MIN_YEAR,
            maxYear: currentYear + 1);
    }
}
