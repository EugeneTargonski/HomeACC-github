using HomeACC.Services;

namespace HomeACC.Endpoints;

public static class ReportEndpoints
{
    public static void MapReportEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/reports")
            .WithTags("Reports")
            .RequireAuthorization();

        group.MapGet("/summary", async (IReportService service, DateTime? startDate, DateTime? endDate) =>
        {
            var summary = await service.GetFinancialSummaryAsync(startDate, endDate);
            return Results.Ok(summary);
        })
        .WithName("GetFinancialSummary")
        .Produces<FinancialSummary>(StatusCodes.Status200OK);

        group.MapGet("/trends", async (IReportService service, int months = 6) =>
        {
            var trends = await service.GetTrendsAsync(months);
            return Results.Ok(trends);
        })
        .WithName("GetTrends")
        .Produces<IEnumerable<MonthlyTrend>>(StatusCodes.Status200OK);
    }
}