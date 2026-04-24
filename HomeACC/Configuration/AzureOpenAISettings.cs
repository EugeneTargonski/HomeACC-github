namespace HomeACC.Configuration;

public class AzureOpenAISettings
{
    public string Endpoint { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public string DeploymentName { get; set; } = string.Empty; // Azure deployment name
    public string ModelVersion { get; set; } = "gpt-4o";
}