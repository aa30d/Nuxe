using Android.Content;
using Android.Provider;
using Uri = Android.Net.Uri;

namespace Nuxe;

/// <summary>
/// Resolves a Storage Access Framework tree/document Uri (e.g. from ACTION_OPEN_DOCUMENT_TREE)
/// to a raw filesystem path. Works for the standard external storage provider (primary volume
/// and SD cards); cloud providers are rejected.
/// </summary>
internal static class SafPathResolver
{
    public static string ToPath(Uri uri, ContentResolver contentResolver)
    {
        if (uri == null)
            throw new FriendlyException("No folder was selected.");

        // Best effort: keeps the picked folder valid across reboots
        try
        {
            contentResolver.TakePersistableUriPermission(uri, Android.Content.ActivityFlags.GrantReadUriPermission | Android.Content.ActivityFlags.GrantWriteUriPermission);
        }
        catch
        {
            // Not all providers support persistable permissions; irrelevant since we use raw paths
        }

        string documentId;
        try
        {
            documentId = DocumentsContract.GetTreeDocumentId(uri);
        }
        catch
        {
            try
            {
                documentId = DocumentsContract.GetDocumentId(uri);
            }
            catch
            {
                throw new FriendlyException($"Unsupported folder selection:\n\"{uri}\"\nPlease pick a folder on this device's storage.");
            }
        }

        if (documentId.StartsWith("raw:", StringComparison.Ordinal))
            return Path.GetFullPath(documentId[4..]);

        int separator = documentId.IndexOf(':');
        if (separator <= 0)
            throw new FriendlyException("Please select a folder on this device's storage, not a cloud provider.");

        string volume = documentId[..separator];
        string relativePath = documentId[(separator + 1)..].Trim('/');

        string baseDir;
        if (volume == "primary")
        {
#pragma warning disable CS0618 // ExternalStorageDirectory is deprecated but remains the correct primary volume path
            baseDir = Android.OS.Environment.ExternalStorageDirectory.AbsolutePath;
#pragma warning restore CS0618
        }
        else
        {
            baseDir = Path.Combine("/storage", volume);
        }

        string path = relativePath.Length == 0 ? baseDir : Path.Combine(baseDir, relativePath);
        return Path.GetFullPath(path);
    }
}
