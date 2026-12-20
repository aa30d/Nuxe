using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Media;
using Android.OS;
using Android.Provider;
using Android.Views;
using Android.Widget;
using Exception = System.Exception;
using OperationCanceledException = System.OperationCanceledException;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Nuxe;

// The [Activity] attribute generates the Java Callable Wrapper
// (Nuxe/MainActivity.class in classes.dex) and injects the manifest entry;
// a hand-written manifest <activity> alone does not produce the wrapper,
// so the system fails with ClassNotFoundException at launch.
[Activity(
    Name = "Nuxe.MainActivity",
    MainLauncher = true,
    Exported = true,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.ScreenLayout | ConfigChanges.KeyboardHidden | ConfigChanges.SmallestScreenSize | ConfigChanges.UiMode,
    WindowSoftInputMode = SoftInput.AdjustResize)]
public class MainActivity : Activity
{
    private const int ReqPickGameDir = 1;
    private const int ReqPickUnpackDir = 2;
    private const int ReqLegacyStorage = 3;

    private string resDir;
    private GameConfig[] gameConfigs;
    private AndroidSettings settings;

    private EditText editGameDir;
    private EditText editUnpackDir;
    private EditText editFilter;
    private Button btnBrowseGameDir;
    private Button btnBrowseUnpackDir;
    private Button btnUnpack;
    private Button btnRestore;
    private Button btnDecrypt;
    private Button btnAbort;
    private Button btnGrantStorage;
    private CheckBox checkUnpackDir;
    private CheckBox checkFilter;
    private CheckBox checkOverwrite;
    private Spinner spinnerGameType;
    private LinearLayout bannerStorage;
    private ProgressBar progressBar;
    private TextView textStatus;

    private Handler uiHandler;
    private ActionRunnable progressTick;
    private ToneGenerator toneGenerator;
    private OperationProgress pendingProgress;
    private bool operationRunning;
    private CancellationTokenSource operationCancellation;

    private GameConfig SelectedGame =>
        spinnerGameType.SelectedItemPosition > 0 ? gameConfigs[spinnerGameType.SelectedItemPosition - 1] : null;

    protected override void OnCreate(Bundle savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        SetContentView(Resource.Layout.activity_main);

        editGameDir = FindViewById<EditText>(Resource.Id.edit_game_dir);
        editUnpackDir = FindViewById<EditText>(Resource.Id.edit_unpack_dir);
        editFilter = FindViewById<EditText>(Resource.Id.edit_filter);
        btnBrowseGameDir = FindViewById<Button>(Resource.Id.btn_browse_game_dir);
        btnBrowseUnpackDir = FindViewById<Button>(Resource.Id.btn_browse_unpack_dir);
        btnUnpack = FindViewById<Button>(Resource.Id.btn_unpack);
        btnRestore = FindViewById<Button>(Resource.Id.btn_restore);
        btnDecrypt = FindViewById<Button>(Resource.Id.btn_decrypt);
        btnAbort = FindViewById<Button>(Resource.Id.btn_abort);
        btnGrantStorage = FindViewById<Button>(Resource.Id.btn_grant_storage);
        checkUnpackDir = FindViewById<CheckBox>(Resource.Id.check_unpack_dir);
        checkFilter = FindViewById<CheckBox>(Resource.Id.check_filter);
        checkOverwrite = FindViewById<CheckBox>(Resource.Id.check_overwrite);
        spinnerGameType = FindViewById<Spinner>(Resource.Id.spinner_game_type);
        bannerStorage = FindViewById<LinearLayout>(Resource.Id.banner_storage);
        progressBar = FindViewById<ProgressBar>(Resource.Id.progress);
        textStatus = FindViewById<TextView>(Resource.Id.text_status);

        uiHandler = new Handler(Looper.MainLooper);
        progressTick = new ActionRunnable(FlushProgress);
        try
        {
            toneGenerator = new ToneGenerator(Android.Media.Stream.System, 70);
        }
        catch
        {
            // Audio unavailable; beeps are optional
        }

        settings = new AndroidSettings(this);
        EnsureStorageAccess();

        try
        {
            resDir = ResInstaller.Install(this);
            gameConfigs = GameConfig.LoadGameConfigs(resDir);
        }
        catch (Exception ex)
        {
            ShowError(ex);
            Finish();
            return;
        }

        SetupGameTypeSpinner();
        RestoreSettings();
        WireEvents();
        UpdateOptionStates();

        textStatus.Text = $"Nuxe {GetVersionName()}".Trim();
    }

    protected override void OnResume()
    {
        base.OnResume();
        UpdateStorageBanner();
    }

    protected override void OnPause()
    {
        SaveSettings();
        base.OnPause();
    }

    protected override void OnDestroy()
    {
        uiHandler.RemoveCallbacksAndMessages(null);
        toneGenerator?.Dispose();
        toneGenerator = null;
        base.OnDestroy();
    }

#pragma warning disable CS0672, CS0618 // OnBackPressed is deprecated but remains the simplest back-handling hook without AndroidX
    public override void OnBackPressed()
    {
        if (operationRunning)
        {
            Toast.MakeText(this, "Operation in progress; use Abort to cancel.", ToastLength.Short).Show();
            return;
        }
        base.OnBackPressed();
    }
#pragma warning restore CS0672, CS0618

    // ---------------------------------------------------------------- UI setup

    private void SetupGameTypeSpinner()
    {
        var names = new List<string> { GetString(Resource.String.auto_detect) };
        names.AddRange(gameConfigs.Select(config => config.Name));
        var adapter = new ArrayAdapter<string>(this, Android.Resource.Layout.SimpleSpinnerItem, names);
        adapter.SetDropDownViewResource(Android.Resource.Layout.SimpleSpinnerDropDownItem);
        spinnerGameType.Adapter = adapter;
    }

    private void RestoreSettings()
    {
        editGameDir.Text = settings.GameDir;
        editUnpackDir.Text = settings.UnpackDir;
        checkUnpackDir.Checked = settings.UseUnpackDir;
        editFilter.Text = settings.UnpackFilter;
        checkFilter.Checked = settings.UseUnpackFilter;
        checkOverwrite.Checked = settings.UnpackOverwrite;

        if (settings.ManualGame != null)
        {
            int index = Array.FindIndex(gameConfigs, config => config.BinderKeysName == settings.ManualGame);
            if (index >= 0)
                spinnerGameType.SetSelection(index + 1);
        }
    }

    private void SaveSettings()
    {
        if (settings == null || gameConfigs == null)
            return;
        settings.GameDir = editGameDir?.Text ?? "";
        settings.ManualGame = SelectedGame?.BinderKeysName;
        settings.UseUnpackDir = checkUnpackDir?.Checked ?? false;
        settings.UnpackDir = editUnpackDir?.Text ?? "";
        settings.UseUnpackFilter = checkFilter?.Checked ?? false;
        settings.UnpackFilter = editFilter?.Text ?? "";
        settings.UnpackOverwrite = checkOverwrite?.Checked ?? false;
        settings.Save();
    }

    private void WireEvents()
    {
        btnBrowseGameDir.Click += (sender, e) => BrowseFolder(ReqPickGameDir);
        btnBrowseUnpackDir.Click += (sender, e) => BrowseFolder(ReqPickUnpackDir);

        checkUnpackDir.CheckedChange += (sender, e) => UpdateOptionStates();
        checkFilter.CheckedChange += (sender, e) => UpdateOptionStates();

        btnGrantStorage.Click += (sender, e) => RequestStorageAccess();

        btnAbort.Click += (sender, e) =>
        {
            btnAbort.Enabled = false;
            operationCancellation?.Cancel();
        };

        btnUnpack.Click += async (sender, e) => await RunOperation("Unpacking", () =>
        {
            string gameDir = editGameDir.Text?.Trim();
            bool manual = SelectedGame != null;
            GameConfig gameConfig = SelectedGame ?? GameConfig.DetectGameConfig(gameConfigs, gameDir);
            string unpackDir = checkUnpackDir.Checked ? editUnpackDir.Text?.Trim() : null;
            string unpackFilter = checkFilter.Checked ? editFilter.Text : null;
            return new UnpackOperation(resDir, gameDir, gameConfig, unpackDir, unpackFilter, checkOverwrite.Checked, manual);
        });

        btnRestore.Click += async (sender, e) => await RunOperation("Restoration", () =>
        {
            string gameDir = editGameDir.Text?.Trim();
            GameConfig gameConfig = SelectedGame ?? GameConfig.DetectGameConfig(gameConfigs, gameDir);
            return new RestoreOperation(gameDir, gameConfig);
        });

        btnDecrypt.Click += async (sender, e) => await RunOperation("Decrypt", () =>
        {
            if (SelectedGame == null)
                throw new FriendlyException("Game type must be selected manually to decrypt headers.");
            return new DecryptOperation(resDir, editGameDir.Text?.Trim(), SelectedGame);
        });
    }

    private void UpdateOptionStates()
    {
        bool editable = !operationRunning;
        editUnpackDir.Enabled = editable && checkUnpackDir.Checked;
        btnBrowseUnpackDir.Enabled = editable && checkUnpackDir.Checked;
        editFilter.Enabled = editable && checkFilter.Checked;
    }

    private void SetBusy(bool busy)
    {
        operationRunning = busy;

        editGameDir.Enabled = !busy;
        btnBrowseGameDir.Enabled = !busy;
        spinnerGameType.Enabled = !busy;
        checkUnpackDir.Enabled = !busy;
        checkFilter.Enabled = !busy;
        checkOverwrite.Enabled = !busy;
        btnUnpack.Enabled = !busy;
        btnRestore.Enabled = !busy;
        btnDecrypt.Enabled = !busy;
        btnGrantStorage.Enabled = !busy;
        btnAbort.Enabled = busy;
        UpdateOptionStates();

        if (busy)
        {
            pendingProgress = null;
            uiHandler.Post(progressTick);
        }
        else
        {
            uiHandler.RemoveCallbacks(progressTick);
            FlushProgress();
        }
    }

    // ---------------------------------------------------------------- Storage access

    private bool HasStorageAccess =>
        Build.VERSION.SdkInt >= BuildVersionCodes.R
            ? Android.OS.Environment.IsExternalStorageManager
            : CheckSelfPermission(Android.Manifest.Permission.WriteExternalStorage) == Permission.Granted;

    private void EnsureStorageAccess()
    {
        if (Build.VERSION.SdkInt < BuildVersionCodes.R && !HasStorageAccess)
            RequestPermissions(new[] { Android.Manifest.Permission.WriteExternalStorage }, ReqLegacyStorage);
    }

    private void RequestStorageAccess()
    {
        if (Build.VERSION.SdkInt >= BuildVersionCodes.R)
        {
            var uri = Android.Net.Uri.Parse($"package:{PackageName}");
            var intent = new Intent(Settings.ActionManageAppAllFilesAccessPermission, uri);
            StartActivity(intent);
        }
        else
        {
            RequestPermissions(new[] { Android.Manifest.Permission.WriteExternalStorage }, ReqLegacyStorage);
        }
    }

    private void UpdateStorageBanner()
    {
        if (bannerStorage == null)
            return;
        bannerStorage.Visibility = HasStorageAccess ? ViewStates.Gone : ViewStates.Visible;
    }

    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        if (requestCode == ReqLegacyStorage)
        {
            UpdateStorageBanner();
            textStatus.Text = HasStorageAccess ? "Storage access granted." : "Storage access denied; unpacking will not work.";
        }
    }

    // ---------------------------------------------------------------- Folder picking

    private void BrowseFolder(int requestCode)
    {
        var intent = new Intent(Intent.ActionOpenDocumentTree);
        intent.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission | ActivityFlags.GrantPersistableUriPermission);
        StartActivityForResult(intent, requestCode);
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        if (resultCode != Result.Ok || data?.Data == null)
            return;

        if (requestCode != ReqPickGameDir && requestCode != ReqPickUnpackDir)
            return;

        try
        {
            string path = SafPathResolver.ToPath(data.Data, ContentResolver);
            if (!Directory.Exists(path))
                throw new FriendlyException($"Folder not found or not accessible:\n\"{path}\"\nIf this is on shared storage, grant Nuxe \"All files access\" first.");

            if (requestCode == ReqPickGameDir)
            {
                editGameDir.Text = path;
                DetectGame(path);
            }
            else
            {
                editUnpackDir.Text = path;
            }
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void DetectGame(string gameDir)
    {
        if (spinnerGameType.SelectedItemPosition != 0)
            return;

        _ = Task.Run(() =>
        {
            try
            {
                GameConfig detected = GameConfig.DetectGameConfig(gameConfigs, gameDir);
                RunOnUiThread(() => textStatus.Text = $"Detected: {detected.Name}");
            }
            catch (Exception ex)
            {
                RunOnUiThread(() => textStatus.Text = ex.Message);
            }
        });
    }

    // ---------------------------------------------------------------- Operations

    private async Task RunOperation(string operationVerb, Func<Operation> createOperation)
    {
        using var ctSource = new CancellationTokenSource();
        operationCancellation = ctSource;
        SetBusy(true);
        try
        {
            var sw = new Stopwatch();
            sw.Start();

            await Task.Run(() => createOperation().Run(new UiProgress(this), ctSource.Token));

            sw.Stop();
            var elapsed = sw.Elapsed + TimeSpan.FromSeconds(1); // :3c
            Report(new(1, $"{operationVerb} completed in {elapsed:mm\\mss\\s}!"));
            Beep(Tone.PropAck);
        }
        catch (OperationCanceledException)
        {
            Report(new(0, $"{operationVerb} aborted."));
        }
        catch (Exception ex)
        {
            Report(new(0, $"{operationVerb} failed."));
            Beep(Tone.PropNack);
            ShowError(ex);
        }
        finally
        {
            operationCancellation = null;
            SetBusy(false);
        }
    }

    private void Report(OperationProgress progress)
    {
        pendingProgress = progress;
    }

    private void FlushProgress()
    {
        var progress = pendingProgress;
        if (progress != null)
        {
            progressBar.Progress = (int)(progress.Value * 100);
            textStatus.Text = progress.Message;
        }
        if (operationRunning)
            uiHandler.PostDelayed(progressTick, 33);
    }

    private void Beep(Tone tone)
    {
        try
        {
            toneGenerator?.StartTone(tone, 200);
        }
        catch
        {
            // Beeps are optional
        }
    }

    // ---------------------------------------------------------------- Errors & misc

    private void ShowError(Exception ex)
    {
        string message, details;
        if (ex is FriendlyException)
        {
            message = ex.Message;
            details = ex.InnerException?.ToString();
        }
        else
        {
            message = "An unexpected error occurred.";
            details = ex.ToString();
        }

        var builder = new AlertDialog.Builder(this);
        builder.SetTitle("Error");

        if (details == null)
        {
            builder.SetMessage(message);
        }
        else
        {
            const int maxDetailsLength = 6000;
            if (details.Length > maxDetailsLength)
                details = details[..(maxDetailsLength / 2)] + "\n…\n" + details[^(maxDetailsLength / 2)..];

            var text = new TextView(this) { Text = $"{message}\n\n{details}", TextSize = 12 };
            int padding = (int)(16 * Resources.DisplayMetrics.Density);
            text.SetPadding(padding, padding / 2, padding, padding / 2);
            var scroll = new ScrollView(this);
            scroll.AddView(text);
            builder.SetView(scroll);
        }

        builder.SetPositiveButton("OK", (s, a) => { });
        builder.Show();
    }

    private string GetVersionName()
    {
        try
        {
            return PackageManager.GetPackageInfo(PackageName, 0)?.VersionName ?? "";
        }
        catch
        {
            return "";
        }
    }

    // ---------------------------------------------------------------- Helper types

    private sealed class UiProgress(MainActivity activity) : IProgress<OperationProgress>
    {
        public void Report(OperationProgress value) => activity.RunOnUiThread(() => activity.Report(value));
    }

    private sealed class ActionRunnable(Action action) : Java.Lang.Object, Java.Lang.IRunnable
    {
        public void Run() => action();
    }
}
