namespace MotoSphere.App;

internal static class Program
{
    public const string SingleInstanceMutexName = @"Local\MotoSphere_SingleInstance_v1";
    public const string RestoreEventName = @"Local\MotoSphere_RestoreWindow_v1";

    [STAThread]
    private static void Main(string[] args)
    {
        bool ownsMutex = false;
        using var mutex = new Mutex(false, SingleInstanceMutexName);

        try
        {
            try
            {
                ownsMutex = mutex.WaitOne(0, false);
            }
            catch (AbandonedMutexException)
            {
                // Previous instance crashed or was force-terminated; safely recover ownership.
                ownsMutex = true;
            }

            if (!ownsMutex)
            {
                // Signal the already-running instance to restore, unminimize, and focus its window.
                if (TrySignalExistingInstance())
                {
                    return;
                }

                MessageBox.Show(
                    "MotoSphere is already running, but its window could not be restored automatically.\nPlease check the system tray (click '^' near the clock) or Task Manager.",
                    "MotoSphere",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
                return;
            }

            using var restoreEvent = new EventWaitHandle(false, EventResetMode.AutoReset, RestoreEventName);
            ApplicationConfiguration.Initialize();
            bool launchedFromStartup = args.Any(a => string.Equals(a, "--startup", StringComparison.OrdinalIgnoreCase));
            Application.Run(new MainForm(launchedFromStartup, restoreEvent));
        }
        finally
        {
            if (ownsMutex)
            {
                try
                {
                    mutex.ReleaseMutex();
                }
                catch (ApplicationException)
                {
                    // Mutex already released or thread-affinity mismatch during abrupt exit.
                }
            }
        }
    }

    private static bool TrySignalExistingInstance()
    {
        try
        {
            using var existingEvent = EventWaitHandle.OpenExisting(RestoreEventName);
            return existingEvent.Set();
        }
        catch (WaitHandleCannotBeOpenedException)
        {
            // Existing instance might still be finishing startup; wait briefly and retry once.
            try
            {
                Thread.Sleep(250);
                using var existingEvent = EventWaitHandle.OpenExisting(RestoreEventName);
                return existingEvent.Set();
            }
            catch
            {
                return false;
            }
        }
        catch
        {
            return false;
        }
    }
}
