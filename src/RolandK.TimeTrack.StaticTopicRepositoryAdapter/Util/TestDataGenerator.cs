using RolandK.TimeTrack.Application.Models;

namespace RolandK.TimeTrack.StaticTopicRepositoryAdapter.Util;

static class TestDataGenerator
{
    public static IReadOnlyList<TimeTrackingTopic> CreateTestData()
    {
        var result = new List<TimeTrackingTopic>();

        var currentDate = DateOnly.FromDateTime(DateTime.UtcNow);
        
        result.Add(new TimeTrackingTopic("VisibleCategory-1", "1-ShouldBeVisible", endDate: currentDate));
        result.Add(new TimeTrackingTopic("VisibleCategory-1", "2-ShouldBeVisible", endDate: currentDate.AddDays(5)));
        result.Add(new TimeTrackingTopic("VisibleCategory-1", "3-ShouldBeVisible", endDate: currentDate.AddDays(5)));
        result.Add(new TimeTrackingTopic("VisibleCategory-1", "ShouldBeHidden-1", endDate: currentDate.AddDays(-5)));
        result.Add(new TimeTrackingTopic("VisibleCategory-1", "ShouldBeHidden-2", endDate: currentDate.AddDays(10)));
        result.Add(new TimeTrackingTopic("VisibleCategory-1", "4-ShouldBeVisible (With Budget)", true, new TimeTrackingBudget(30)));
            
        result.Add(new TimeTrackingTopic("VisibleCategory-2", "1-ShouldBeVisible", endDate: currentDate));
        result.Add(new TimeTrackingTopic("VisibleCategory-2", "2-ShouldBeVisible", endDate: currentDate.AddDays(5)));
        result.Add(new TimeTrackingTopic("VisibleCategory-2", "3-ShouldBeVisible", endDate: currentDate.AddDays(5)));
        result.Add(new TimeTrackingTopic("VisibleCategory-2", "ShouldBeHidden-1", endDate: currentDate.AddDays(-5)));
        result.Add(new TimeTrackingTopic("VisibleCategory-2", "ShouldBeHidden-2", endDate: currentDate.AddDays(10)));
        result.Add(new TimeTrackingTopic("VisibleCategory-2", "4-ShouldBeVisible (With Budget)", true, new TimeTrackingBudget(30)));
            
        result.Add(new TimeTrackingTopic("HiddenCategory-1", "ShouldBeHidden-1", endDate: currentDate.AddDays(-5)));
        result.Add(new TimeTrackingTopic("HiddenCategory-1", "ShouldBeHidden-2", endDate: currentDate.AddDays(10)));
        
        return result;
    }
}