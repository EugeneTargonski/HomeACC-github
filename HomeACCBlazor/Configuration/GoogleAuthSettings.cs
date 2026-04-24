namespace HomeACCBlazor.Configuration;

public class GoogleAuthSettings
{
    public string ClientId { get; set; } = string.Empty;
    public string[] Scopes { get; set; } = ["openid", "profile", "email"];
}