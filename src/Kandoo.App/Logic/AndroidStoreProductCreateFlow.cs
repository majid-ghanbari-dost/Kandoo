namespace Kandoo.App;

/// <summary>
/// Testable Android create behavior around the Hub's duplicate-warning contract.
/// The original request remains intact unless the operator explicitly confirms
/// the candidate; a retryable failure carries the exact request to the outbox.
/// </summary>
internal static class AndroidStoreProductCreateFlow
{
    public static async Task<AndroidStoreProductCreateOutcome> SubmitAsync(
        ProductEditorCreateRequest request,
        Func<ProductEditorCreateRequest, Task<ProductEditorCreateResult>> submit,
        Func<ProductNearDuplicateException, Task<bool>> confirmNearDuplicate)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(submit);
        ArgumentNullException.ThrowIfNull(confirmNearDuplicate);

        try
        {
            var created = await submit(request);
            return new AndroidStoreProductCreateOutcome(created, DeclinedWarning: null);
        }
        catch (ProductNearDuplicateException warning)
        {
            if (!await confirmNearDuplicate(warning))
            {
                return new AndroidStoreProductCreateOutcome(Created: null, DeclinedWarning: warning);
            }

            var acknowledgedRequest = request with
            {
                AcknowledgedCandidateId = warning.CandidateProductId
            };
            try
            {
                var created = await submit(acknowledgedRequest);
                return new AndroidStoreProductCreateOutcome(created, DeclinedWarning: null);
            }
            catch (Exception exception) when (IsRetryableNetworkFailure(exception))
            {
                throw new AndroidStoreProductCreateRetryException(acknowledgedRequest, exception);
            }
        }
        catch (Exception exception) when (IsRetryableNetworkFailure(exception))
        {
            throw new AndroidStoreProductCreateRetryException(request, exception);
        }
    }

    private static bool IsRetryableNetworkFailure(Exception exception) =>
        exception is HttpRequestException or TaskCanceledException ||
        (exception is InvalidOperationException &&
         (exception.Message.Contains("HTTP 5", StringComparison.Ordinal) ||
          exception.Message.Contains("HTTP 408", StringComparison.Ordinal) ||
          exception.Message.Contains("HTTP 429", StringComparison.Ordinal)));
}

internal sealed record AndroidStoreProductCreateOutcome(
    ProductEditorCreateResult? Created,
    ProductNearDuplicateException? DeclinedWarning);

internal sealed class AndroidStoreProductCreateRetryException : Exception
{
    public AndroidStoreProductCreateRetryException(
        ProductEditorCreateRequest requestToQueue,
        Exception innerException)
        : base(innerException.Message, innerException)
    {
        RequestToQueue = requestToQueue;
    }

    public ProductEditorCreateRequest RequestToQueue { get; }
}
