using HomeACC.DTOs;
using HomeACC.Services;
using Microsoft.AspNetCore.Mvc;

namespace HomeACC.Endpoints;

public static class ConsultantEndpoints
{
    public static void MapConsultantEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/consultant")
            .WithTags("AI Consultant")
            .RequireAuthorization();

        // GET: api/consultant/advice?startDate=2026-01-01&endDate=2026-01-31&accountId=1&question=...
        group.MapGet("/advice", async (
            [FromQuery] DateTime startDate,
            [FromQuery] DateTime endDate,
            [FromQuery] int? accountId,
            [FromQuery] string? question,
            IAIConsultantService consultantService) =>
        {
            var advice = await consultantService.GetFinancialAdviceAsync(
                startDate, 
                endDate, 
                accountId, 
                question);

            return Results.Ok(advice);
        })
        .WithName("GetFinancialAdvice")
        .WithSummary("Get AI-powered financial advice")
        .WithDescription("Analyzes transactions for a given period and provides personalized financial insights and recommendations.")
        .Produces<FinancialAdvice>(StatusCodes.Status200OK);

        // POST: api/consultant/chat (streaming)
        group.MapPost("/chat", async (
            [FromBody] ChatRequest request,
            IAIConsultantService consultantService,
            HttpContext httpContext) =>
        {
            httpContext.Response.Headers.Append("Content-Type", "text/event-stream");
            httpContext.Response.Headers.Append("Cache-Control", "no-cache");
            httpContext.Response.Headers.Append("Connection", "keep-alive");

            await foreach (var chunk in consultantService.StreamChatResponseAsync(
                request.StartDate,
                request.EndDate,
                request.AccountId,
                request.Messages,
                request.UserMessage))
            {
                // Escape newlines for SSE format
                var escapedChunk = chunk.Replace("\r\n", "\\n").Replace("\n", "\\n").Replace("\r", "\\n");
                await httpContext.Response.WriteAsync($"data: {escapedChunk}\n\n");
                await httpContext.Response.Body.FlushAsync();
            }

            await httpContext.Response.WriteAsync("data: [DONE]\n\n");
            await httpContext.Response.Body.FlushAsync();
        })
        .WithName("ChatWithConsultant")
        .WithSummary("Chat with AI financial consultant (streaming)")
        .WithDescription("Interactive chat that streams responses with financial context.");
    }
}