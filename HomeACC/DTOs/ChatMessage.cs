namespace HomeACC.DTOs;

public class ChatMessageDto
{
    public string Role { get; set; } = string.Empty; // "user" or "assistant"
    public string Content { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

public class ChatRequest
{
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public int? AccountId { get; set; }
    public List<ChatMessageDto> Messages { get; set; } = [];
    public string UserMessage { get; set; } = string.Empty;
}

public class ChatResponse
{
    public string Message { get; set; } = string.Empty;
    public bool IsError { get; set; }
}
