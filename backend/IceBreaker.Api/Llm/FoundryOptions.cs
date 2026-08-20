namespace IceBreaker.Api.Llm;

public class FoundryOptions
{
    public string ApiKey { get; set; } = "";
    public string BaseUrl { get; set; } = "";
    public string Model { get; set; } = "";
    public int MaxGenerationAttempts { get; set; } = 3;
}
