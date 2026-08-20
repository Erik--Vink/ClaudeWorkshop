using IceBreaker.Api.Llm;

namespace IceBreaker.Api.Tests;

public class LlmRetryTests
{
    [Fact]
    public async Task ExecuteAsync_SucceedsFirstTry_CallsOperationOnce()
    {
        var attempts = 0;

        var result = await LlmRetry.ExecuteAsync(_ =>
        {
            attempts++;
            return Task.FromResult("ok");
        }, maxAttempts: 3);

        Assert.Equal("ok", result);
        Assert.Equal(1, attempts);
    }

    [Fact]
    public async Task ExecuteAsync_FailsTwiceThenSucceeds_SucceedsWithinMaxAttempts()
    {
        var attempts = 0;

        var result = await LlmRetry.ExecuteAsync<string>(_ =>
        {
            attempts++;
            if (attempts < 3)
            {
                throw new InvalidOperationException("transient failure");
            }

            return Task.FromResult("ok");
        }, maxAttempts: 3);

        Assert.Equal("ok", result);
        Assert.Equal(3, attempts);
    }

    [Fact]
    public async Task ExecuteAsync_AlwaysFails_ThrowsAfterMaxAttempts()
    {
        var attempts = 0;

        await Assert.ThrowsAsync<InvalidOperationException>(() => LlmRetry.ExecuteAsync<string>(_ =>
        {
            attempts++;
            throw new InvalidOperationException("permanent failure");
        }, maxAttempts: 3));

        Assert.Equal(3, attempts);
    }
}
