using System.Net;
using Polly;
using Polly.Bulkhead;
using Polly.CircuitBreaker;
using Polly.Extensions.Http;
using Polly.Timeout;
using Project.Domain.Services;

namespace Project.Infrastructure.Resilience;

/// <summary>
/// Rules for calling the eSIM provider. There is one instance for the whole application:
/// the circuit breaker and the bulkhead count calls, so all calls have to go through the same ones.
/// </summary>
public class ProviderPolicies
{
    private readonly IAsyncPolicy<HttpResponseMessage> _reads;
    private readonly IAsyncPolicy<HttpResponseMessage> _purchases;

    public ProviderPolicies(ILoggingService logger)
    {
        // The innermost policy, so it limits one attempt and not all of them together.
        var timeout = Policy.TimeoutAsync<HttpResponseMessage>(TimeSpan.FromSeconds(30));

        var retry = HttpPolicyExtensions
            .HandleTransientHttpError()
            .Or<TimeoutRejectedException>()
            .WaitAndRetryAsync(retryCount: 3, RetryDelay);

        // Outside the retry, so a call counts as failed only when its last attempt fails.
        var circuitBreaker = HttpPolicyExtensions
            .HandleTransientHttpError()
            .Or<TimeoutRejectedException>()
            .AdvancedCircuitBreakerAsync(
                failureThreshold: 0.5,
                samplingDuration: TimeSpan.FromSeconds(30),
                minimumThroughput: 5,
                durationOfBreak: TimeSpan.FromSeconds(60),
                onBreak: (_, duration) => logger.Error("Provider circuit opened", new { duration.TotalSeconds }),
                onReset: () => logger.Info("Provider circuit closed"));

        var bulkhead = Policy.BulkheadAsync<HttpResponseMessage>(maxParallelization: 10, maxQueuingActions: 20);

        // The rest of the code sees a normal 503 and does not have to know about Polly.
        var fallback = Policy<HttpResponseMessage>
            .Handle<BulkheadRejectedException>()
            .Or<BrokenCircuitException>()
            .FallbackAsync(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));

        _reads = Policy.WrapAsync(fallback, bulkhead, circuitBreaker, retry, timeout);

        // Without the retry. A purchase that timed out may have succeeded, and a second one costs money again.
        _purchases = Policy.WrapAsync(fallback, bulkhead, circuitBreaker, timeout);
    }

    public IAsyncPolicy<HttpResponseMessage> For(HttpRequestMessage request)
    {
        return request.Method == HttpMethod.Get ? _reads : _purchases;
    }

    // About 2, 4 and 8 seconds. The random part keeps all failed calls from coming back at the same moment.
    private static TimeSpan RetryDelay(int attempt)
    {
        return TimeSpan.FromSeconds(Math.Pow(2, attempt)) + TimeSpan.FromMilliseconds(Random.Shared.Next(0, 1000));
    }
}
