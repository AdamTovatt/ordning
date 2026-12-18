# Rate Limiting

Rate limiting middleware configured per user to prevent abuse and ensure fair resource usage.

## Available Policies

- `RateLimitPolicies.Default`: 60 requests per minute per user
- `RateLimitPolicies.Strict`: 30 requests per minute per user
- `RateLimitPolicies.VeryStrict`: 10 requests per minute per user
- `RateLimitPolicies.Lenient`: 120 requests per minute per user
- `RateLimitPolicies.Photos`: 1000 requests per minute per client address, for serving item photos: a photo request carries no JWT, so no user is known to count it by. The endpoint that serves them is also marked `[SkipGlobalRateLimit]`, so a list full of thumbnails cannot use up the global limit every other request counts against

## Usage

Apply rate limiting to controllers or individual action methods using the `[EnableRateLimiting]` attribute:

```csharp
[EnableRateLimiting(RateLimitPolicies.Default)]
public class MyController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() { }

    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.Strict)] // Overrides controller policy
    public IActionResult Post() { }
}
```

## How It Works

- Rate limits are partitioned by user identity (authenticated users) or IP address (anonymous users), in `RateLimitCaller`
- Each user gets their own rate limit counter, for every policy and for the global limiter
- A policy's counter is one window across every endpoint that carries the policy, not one per endpoint: 30 requests to `Strict` endpoints a minute in all, whichever they are
- The limiter runs after authentication (`Hosting/WebHostSetup`), so a signed-in caller is known
- Behind the reverse proxies in `TRUSTED_PROXY_ADDRESSES`, the IP address is the client's own (`Hosting/TrustedProxies`)
- When a limit is exceeded, requests return HTTP 429 (Too Many Requests)
- A global limiter (100 requests/minute) applies as a fallback to all endpoints, except an endpoint marked `[SkipGlobalRateLimit]`, which only its own policy limits
