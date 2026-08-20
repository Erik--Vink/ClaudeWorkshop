namespace IceBreaker.Api.Llm;

/// <summary>Shared retry helper for LLM calls (spec 002 NFR-001, reused by spec 005). No backoff — attempts are cheap/fast.</summary>
public static class LlmRetry
{
    public static async Task<T> ExecuteAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        int maxAttempts,
        CancellationToken cancellationToken = default)
    {
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                return await operation(cancellationToken);
            }
            catch when (attempt < maxAttempts)
            {
                // Swallow and retry until the last attempt, whose exception propagates naturally.
            }
        }

        throw new InvalidOperationException("Unreachable: the last attempt always returns or throws.");
    }
}
