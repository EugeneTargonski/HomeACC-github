using HomeACC.DTOs;

namespace HomeACC.Services;

public interface IAIConsultantService
{
    Task<FinancialAdvice> GetFinancialAdviceAsync(
        DateTime startDate, 
        DateTime endDate, 
        int? accountId = null, 
        string? specificQuestion = null);

    IAsyncEnumerable<string> StreamChatResponseAsync(
        DateTime startDate,
        DateTime endDate,
        int? accountId,
        List<ChatMessageDto> conversationHistory,
        string userMessage);
}