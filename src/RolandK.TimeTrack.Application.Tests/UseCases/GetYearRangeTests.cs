using NSubstitute;
using RolandK.TimeTrack.Application.UseCases;

namespace RolandK.TimeTrack.Application.Tests.UseCases;

[Trait("Category", "NoDependencies")]
public class GetYearRangeTests
{
    [Theory]
    [InlineData(2024, 1, 1, 2025)]
    [InlineData(2024, 12, 31, 2025)]
    [InlineData(2026, 6, 15, 2027)]
    public void Range_is_from_min_year_to_one_year_after_current_year(int year, int month, int day, int expectedMaxYear)
    {
        // Arrange
        var timeProvider = Substitute.For<TimeProvider>();
        timeProvider.GetUtcNow().Returns(new DateTimeOffset(year, month, day, 12, 0, 0, TimeSpan.Zero));
        
        var sut = new GetYearRange_UseCase(timeProvider);

        // Act
        var result = sut.GetYearRange();

        // Assert
        Assert.Equal(CommonConstants.MIN_YEAR, result.MinYear);
        Assert.Equal(2022, result.MinYear);
        Assert.Equal(expectedMaxYear, result.MaxYear);
    }
}
