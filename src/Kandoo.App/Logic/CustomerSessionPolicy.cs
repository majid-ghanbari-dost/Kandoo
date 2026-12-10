namespace Kandoo.App;

/// <summary>
/// Single source of truth for the session-expiry decision (P-31 + the throttle
/// vectors' client obligations): ONLY 401 UNAUTHENTICATED / REVOKED clears the
/// remembered session and returns the customer to the login board. A 429
/// RATE_LIMITED is "ask again later" — the Bearer stays valid for the whole
/// session TTL and must never log the customer out. Used by the customer pages;
/// pinned by P34ThrottleVectorReplayTests.
/// </summary>
public static class CustomerSessionPolicy
{
    public static bool ShouldClearSession<T>(CustomerApiResult<T> result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.HttpStatus == 401
            || result.Status == CustomerApiStatus.Unauthenticated
            || result.Status == CustomerApiStatus.Revoked;
    }
}
