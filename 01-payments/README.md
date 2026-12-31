# Payments

The payment comes from one company and the eSIM from another. Payment messages repeat, servers restart, and the provider sometimes doesn't answer. Whatever happens, one payment has to give one eSIM.

```mermaid
sequenceDiagram
    participant G as Gateway
    participant W as Webhook
    participant D as Database
    participant J as Job
    participant P as eSIM provider
    G->>W: payment changed
    W->>G: is it really paid?
    G-->>W: yes
    W->>D: save as Pending
    W-->>G: 200 OK
    J->>D: Pending to Processing
    J->>P: order the eSIM
    alt confirmed
        J->>D: Completed
    else refused or no answer
        J->>D: Failed, and an error in the log
    end
```

- **The webhook only saves the payment.** Ordering an eSIM can take a while, and the gateway won't wait. Hangfire does it in the background, and since its jobs are in PostgreSQL, a restart doesn't lose them.
- **The webhook is not trusted.** The address is public, so [we ask Mollie](MollieWebhookService.cs) if it was really paid.
- **The same message twice** is stopped by a [unique index](PaymentIdempotencyStore.cs). A check in the code is not enough when two of them arrive at the same moment.
- **Two gateways, one flow.** Each one is turned into [the same event](PaymentSucceededEvent.cs), so the [job](PaymentSucceededHandlerJob.cs) doesn't know where the money came from.

If the provider doesn't answer, we don't order again. The first order may have gone through, and I would rather have a payment that waits for a person than pay for two eSIMs.
