using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Runtime;

namespace MementoMoriRerollApk;

/// <summary>Foreground service: keeps the reroller running with the screen off. "Stop" kills the process.</summary>
[Register("io.github.melwyn7195.mementomorireroll.RerollService")]
public class RerollService : Service
{
    public const string Url = "http://127.0.0.1:5291";
    private const string Channel = "reroll";
    private const string ActionStop = "stop";
    private PowerManager.WakeLock? _wakeLock;
    public static Task? Server { get; private set; }

    public override IBinder? OnBind(Intent? intent) => null;

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        if (intent?.Action == ActionStop)
        {
            _wakeLock?.Release();
            StopForeground(StopForegroundFlags.Remove);
            StopSelf();
            Java.Lang.JavaSystem.Exit(0);
            return StartCommandResult.NotSticky;
        }

        var nm = (NotificationManager) GetSystemService(NotificationService)!;
        nm.CreateNotificationChannel(new NotificationChannel(Channel, "Reroll", NotificationImportance.Low));
        var open = PendingIntent.GetActivity(this, 0, new Intent(this, typeof(MainActivity)), PendingIntentFlags.Immutable);
        var stop = PendingIntent.GetService(this, 1, new Intent(this, typeof(RerollService)).SetAction(ActionStop), PendingIntentFlags.Immutable);
        var notification = new Notification.Builder(this, Channel)
            .SetContentTitle("MM Reroll is running")
            .SetContentText("Tap Stop to close the app completely.")
            .SetSmallIcon(Resource.Mipmap.appicon)
            .SetContentIntent(open)
            .SetOngoing(true)
            .AddAction(new Notification.Action.Builder(null, "Stop", stop).Build())
            .Build();
        if (OperatingSystem.IsAndroidVersionAtLeast(34)) StartForeground(1, notification, ForegroundService.TypeSpecialUse);
        else StartForeground(1, notification);

        if (_wakeLock == null)
        {
            var power = (PowerManager) GetSystemService(PowerService)!;
            _wakeLock = power.NewWakeLock(WakeLockFlags.Partial, "mmreroll:run");
            _wakeLock!.Acquire();
        }

        if (Server == null)
        {
            // Master data and reroll-hits.jsonl use paths relative to the current directory
            var dataDir = FilesDir!.AbsolutePath;
            Directory.SetCurrentDirectory(dataDir);
            System.Environment.SetEnvironmentVariable("ASPNETCORE_CONTENTROOT", dataDir);
            System.Environment.SetEnvironmentVariable("ASPNETCORE_APPLICATIONNAME", "MementoMori.Reroll");
            System.Environment.SetEnvironmentVariable("ASPNETCORE_URLS", Url);
            Server = Task.Run(() => MementoMori.Reroll.Program.Main(["--no-browser"]));
        }

        return StartCommandResult.Sticky;
    }
}
