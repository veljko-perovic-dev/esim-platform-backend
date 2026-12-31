# Provider resilience

All our eSIMs come from another company's API. Sometimes it's slow, sometimes it's down, and our app still has to work.

Every call goes through [five Polly policies](ProviderPolicies.cs):

- **Timeout:** one attempt gets 30 seconds
- **Retry:** three more attempts, with a longer pause each time
- **Circuit breaker:** if half of the calls fail, stop calling for a minute
- **Bulkhead:** 10 calls at once, so a slow provider can't take the whole app down
- **Fallback:** the user gets a clean 503

Only reads are retried. If buying an eSIM times out, the order may have gone through, and a retry would buy a second one.
