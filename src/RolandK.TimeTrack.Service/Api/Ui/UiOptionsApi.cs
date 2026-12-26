using Microsoft.AspNetCore.Mvc;
using RolandK.TimeTrack.Service.Options;

namespace RolandK.TimeTrack.Service.Api.Ui;

static class UiOptionsApi
{
    [ProducesResponseType(typeof(UiOptions), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    internal static IResult GetUiOptions(
        [FromServices] UiOptions options)
    {
        var projectCategory = options.TopicsPage.ProjectCategory;
        
        var result = new UiOptions()
        {
            TopicsPage = new UiTopicsPageOptions()
            {
                ProjectCategory = string.IsNullOrWhiteSpace(projectCategory) ? null : projectCategory
            }
        };
        
        return Results.Ok(result);
    }
}
