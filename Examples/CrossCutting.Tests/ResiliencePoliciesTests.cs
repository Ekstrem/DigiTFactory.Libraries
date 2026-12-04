using DigiTFactory.Libraries.CrossCutting.Resilience;
using Polly;
using Polly.CircuitBreaker;
using Polly.Timeout;
using Xunit;

namespace DigiTFactory.Libraries.CrossCutting.Tests;

public sealed class ResiliencePoliciesTests
{
    [Fact]
    public async Task RetryWithJitter_TransientFailuresThenSuccess_MakesExpectedAttempts()
    {
        var pipeline = new ResiliencePipelineBuilder<int>()
            .AddRetry(ResiliencePolicies.RetryWithJitter<int>(
                retryCount: 2,
                medianFirstRetryDelay: TimeSpan.Zero))
            .Build();
        var attempts = 0;

        var result = await pipeline.ExecuteAsync(_ =>
        {
            attempts++;
            if (attempts < 3)
            {
                throw new IOException("Transient dependency failure.");
            }

            return ValueTask.FromResult(42);
        });

        Assert.Equal(42, result);
        Assert.Equal(3, attempts);
    }

    [Fact]
    public async Task Timeout_OperationExceedsLimit_CancelsOperationAndThrows()
    {
        var pipeline = new ResiliencePipelineBuilder()
            .AddTimeout(ResiliencePolicies.Timeout(TimeSpan.FromMilliseconds(50)))
            .Build();
        var cancellationObserved = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        await Assert.ThrowsAsync<TimeoutRejectedException>(() => pipeline.ExecuteAsync(
            async cancellationToken =>
            {
                using var registration = cancellationToken.Register(
                    () => cancellationObserved.TrySetResult());
                await Task.Delay(-1, cancellationToken);
            }).AsTask());

        await cancellationObserved.Task.WaitAsync(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task CircuitBreaker_FailureThresholdReached_OpensAndRejectsNextCall()
    {
        var pipeline = new ResiliencePipelineBuilder<int>()
            .AddCircuitBreaker(ResiliencePolicies.CircuitBreaker<int>(
                failureRatio: 1.0,
                minimumThroughput: 2,
                samplingDuration: TimeSpan.FromSeconds(1),
                breakDuration: TimeSpan.FromMinutes(1)))
            .Build();
        var attempts = 0;

        ValueTask<int> Fail(CancellationToken cancellationToken)
        {
            attempts++;
            throw new InvalidOperationException("Dependency unavailable.");
        }

        for (var failure = 0; failure < 2; failure++)
        {
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => pipeline.ExecuteAsync(Fail).AsTask());
        }

        await Assert.ThrowsAsync<BrokenCircuitException>(() => pipeline.ExecuteAsync(_ =>
        {
            attempts++;
            return ValueTask.FromResult(1);
        }).AsTask());

        Assert.Equal(2, attempts);
    }
}
