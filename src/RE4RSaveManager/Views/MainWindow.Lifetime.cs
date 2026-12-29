using System.ComponentModel;
using System.IO;

namespace RE4RSaveManager;

public partial class MainWindow
{
    bool stopped;
    internal Action? AfterExit
    {
        get; private set;
    }

    internal void RequestRestart(Action restart, Storage? next = null, bool openExisting = false)
    {
        RequireIdleCopy();
        SaveFiles.Closed();
        lib.Restores.RequireResolved();
        Commit();
        SaveBrowserSettings();
        Exception? failure = null;
        // Attach after the normal close handlers. A veto must leave both
        // capture and the active library untouched.
        void SwitchStorage(object? sender, CancelEventArgs args)
        {
            if (args.Cancel || next == null)
                return;
            try
            {
                StopCapture();
                SaveFiles.Closed();
                lib.Backups.SwitchStorage(next, openExisting);
            }
            catch (Exception error)
            {
                args.Cancel = true;
                failure = error;
                StartCapture();
            }
        }

        Closing += SwitchStorage;
        exiting = true;
        try
        {
            Close();
        }
        finally
        {
            Closing -= SwitchStorage;
            if (!stopped)
                exiting = false;
        }
        if (failure != null)
            throw new IOException(failure.Message, failure);
        if (stopped)
            AfterExit = restart;
    }

    void StopCapture()
    {
        var capture = monitor;
        monitor = null;
        capture?.Dispose();
    }

    // Closed covers tray exit and direct window use. The startup owner also
    // calls this on exceptional exit, when WPF may never raise Closed.
    internal void StopDesktop()
    {
        if (stopped)
            return;
        stopped = true;
        timer.Stop();
        try
        {
            shutdown.Cancel();
            shutdown.Dispose();
            DisposeTray();
        }
        finally
        {
            try
            {
                observer.Dispose();
            }
            finally
            {
                // Exceptional shutdown may bypass Closing. The worker never waits for WPF.
                try
                {
                    copy?.GetAwaiter().GetResult();
                }
                finally { StopCapture(); }
            }
        }
    }
}
