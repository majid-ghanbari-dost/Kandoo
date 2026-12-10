using Android.App;
using Android.Content;
using AndroidUri = Android.Net.Uri;
using Android.Provider;
using Microsoft.Maui.ApplicationModel;

namespace Kandoo.App;

/// <summary>Android ACTION_OPEN_DOCUMENT_TREE picker with a persisted read/write grant.</summary>
internal static class AndroidBackupFolderPicker
{
    private const int RequestCode = 0x4B31;
    private static TaskCompletionSource<AndroidUri?>? _pending;

    public static Task<AndroidUri?> PickAsync()
    {
        var activity = Platform.CurrentActivity
            ?? throw new InvalidOperationException("Android activity is not available.");
        var completion = new TaskCompletionSource<AndroidUri?>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (Interlocked.CompareExchange(ref _pending, completion, null) is not null)
            throw new InvalidOperationException("A folder selection is already in progress.");

        try
        {
            var intent = new Intent(Intent.ActionOpenDocumentTree);
            intent.AddFlags(
                ActivityFlags.GrantReadUriPermission |
                ActivityFlags.GrantWriteUriPermission |
                ActivityFlags.GrantPersistableUriPermission);
            activity.StartActivityForResult(intent, RequestCode);
            return completion.Task;
        }
        catch
        {
            Interlocked.CompareExchange(ref _pending, null, completion);
            throw;
        }
    }

    public static void HandleActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        if (requestCode != RequestCode)
            return;

        var completion = Interlocked.Exchange(ref _pending, null);
        if (completion is null)
            return;

        var uri = resultCode == Result.Ok ? data?.Data : null;
        if (uri is null)
        {
            completion.TrySetResult(null);
            return;
        }

        try
        {
            var activity = Platform.CurrentActivity
                ?? throw new InvalidOperationException("Android activity is not available to persist folder access.");
            var permissionFlags = (data?.Flags ?? ActivityFlags.None) &
                (ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission);
            if (permissionFlags == ActivityFlags.None)
                permissionFlags = ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission;

            var resolver = activity.ContentResolver
                ?? throw new InvalidOperationException("Android content resolver is not available.");
            resolver.TakePersistableUriPermission(uri, permissionFlags);
            completion.TrySetResult(uri);
        }
        catch (Exception exception)
        {
            completion.TrySetException(new InvalidOperationException(
                "The selected folder did not grant persistent access. Choose a folder from a provider that supports persistent access.",
                exception));
        }
    }

    public static bool TryParseTreeUri(string? value, out AndroidUri? uri)
    {
        uri = null;
        if (string.IsNullOrWhiteSpace(value))
            return false;
        try
        {
            var parsed = AndroidUri.Parse(value);
            if (parsed is null || !string.Equals(parsed.Scheme, "content", StringComparison.OrdinalIgnoreCase))
                return false;
            uri = parsed;
            return true;
        }
        catch (Exception exception) when (exception is ArgumentException or Java.Lang.IllegalArgumentException)
        {
            return false;
        }
    }

    public static string GetFriendlyDisplayPath(AndroidUri treeUri)
    {
        try
        {
            var documentId = DocumentsContract.GetTreeDocumentId(treeUri) ?? string.Empty;
            var separator = documentId.IndexOf(':');
            var relativePath = separator >= 0 ? documentId[(separator + 1)..] : documentId;
            relativePath = AndroidUri.Decode(relativePath) ?? relativePath;
            return string.IsNullOrWhiteSpace(relativePath)
                ? "پوشهٔ اصلی انتخاب‌شده"
                : relativePath.Replace("/", " › ", StringComparison.Ordinal);
        }
        catch (Java.Lang.IllegalArgumentException)
        {
            return "پوشهٔ انتخاب‌شده";
        }
    }
}
