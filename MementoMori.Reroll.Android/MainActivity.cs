using Android.Content;
using Android.Graphics;
using Android.Views;
using Android.Webkit;

namespace MementoMoriRerollApk;

/// <summary>A WebView over the local reroll page; the server runs in RerollService</summary>
[Activity(Label = "@string/app_name", MainLauncher = true, Theme = "@android:style/Theme.Material.NoActionBar", LaunchMode = Android.Content.PM.LaunchMode.SingleTask,
    ConfigurationChanges = Android.Content.PM.ConfigChanges.Orientation | Android.Content.PM.ConfigChanges.ScreenSize | Android.Content.PM.ConfigChanges.KeyboardHidden)]
public class MainActivity : Activity, View.IOnApplyWindowInsetsListener, IDownloadListener
{
    private WebView _web = null!;
    private FrameLayout _root = null!;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        if (OperatingSystem.IsAndroidVersionAtLeast(30)) Window!.SetDecorFitsSystemWindows(false);
        if (OperatingSystem.IsAndroidVersionAtLeast(33)) RequestPermissions([Android.Manifest.Permission.PostNotifications], 0);
        StartForegroundService(new Intent(this, typeof(RerollService)));

        _web = new WebView(this);
        _web.Settings.JavaScriptEnabled = true;
        _web.SetWebViewClient(new WebViewClient());
        _web.SetDownloadListener(this);
        _root = new FrameLayout(this);
        _root.SetBackgroundColor(Color.Rgb(15, 17, 23));
        _root.AddView(_web, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
        SetContentView(_root);
        _root.SetOnApplyWindowInsetsListener(this);
        _web.LoadData("<body style='font-family:sans-serif;padding:24px'>Starting...</body>", "text/html", "utf-8");

        _ = Task.Run(async () =>
        {
            using var http = new HttpClient {Timeout = TimeSpan.FromSeconds(5)};
            while (true)
            {
                if (RerollService.Server is {IsFaulted: true} s)
                {
                    RunOnUiThread(() => _web.LoadData($"<pre>{System.Net.WebUtility.HtmlEncode(s.Exception?.ToString())}</pre>", "text/html", "utf-8"));
                    return;
                }
                try { if ((await http.GetAsync(RerollService.Url)).IsSuccessStatusCode) break; } catch { }
                await Task.Delay(1000);
            }
            RunOnUiThread(() => _web.LoadUrl(RerollService.Url));
        });
    }

    /// <summary>"Export JSONL": WebView cannot download by itself, so open the share sheet instead</summary>
    public void OnDownloadStart(string? url, string? userAgent, string? contentDisposition, string? mimetype, long contentLength)
    {
        _ = Task.Run(async () =>
        {
            // The file survives app restarts; the in-memory list behind the URL does not
            var file = System.IO.Path.Combine(FilesDir!.AbsolutePath, "reroll-hits.jsonl");
            string text;
            if (File.Exists(file)) text = await File.ReadAllTextAsync(file);
            else
            {
                using var http = new HttpClient();
                text = await http.GetStringAsync(url);
            }

            RunOnUiThread(() =>
            {
                if (string.IsNullOrWhiteSpace(text))
                {
                    Toast.MakeText(this, "No accounts to export yet", ToastLength.Short)!.Show();
                    return;
                }
                var send = new Intent(Intent.ActionSend).SetType("text/plain")!.PutExtra(Intent.ExtraText, text);
                StartActivity(Intent.CreateChooser(send, "Export accounts"));
            });
        });
    }

    public WindowInsets OnApplyWindowInsets(View v, WindowInsets insets)
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            var i = insets.GetInsets(WindowInsets.Type.SystemBars() | WindowInsets.Type.DisplayCutout() | WindowInsets.Type.Ime());
            _root.SetPadding(i.Left, i.Top, i.Right, i.Bottom);
        }
        return insets;
    }

    public override void OnBackPressed() => MoveTaskToBack(true);
}
