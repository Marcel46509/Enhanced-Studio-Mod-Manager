using System;
using System.Runtime.Versioning;
using System.Windows;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace RobloxStudioModManager.WPF
{
    [SupportedOSPlatform("windows")]
    public partial class BootstrapperForm : Window
    {
        public StudioBootstrapper Bootstrapper { get; private set; }

        private ConcurrentQueue<string> logQueue = new();

        private readonly DispatcherTimer progressTimer = new() { Interval = TimeSpan.FromMilliseconds(100) };
        private readonly bool exitOnClose;

        private bool finished;

        public BootstrapperForm(StudioBootstrapper bootstrapper, bool exitWhenClosed = false)
        {
            InitializeComponent();

            Bootstrapper = bootstrapper;
            exitOnClose = exitWhenClosed;

            bootstrapper.EchoFeed += new MessageFeed(msg => logQueue.Enqueue(msg));
            bootstrapper.StatusFeed += new MessageFeed(status => Dispatcher.Invoke(() => statusLbl.Text = status));

            progressTimer.Tick += (_, _) => UpdateProgress();

            Show();
            Activate();
        }

        public async Task Bootstrap()
        {
            progressTimer.Start();
            try
            {
                await Bootstrapper.Bootstrap(Program.State.TargetVersion);
            }
            finally
            {
                finished = true;
                progressTimer.Stop();
                Close();
            }
        }

        private void UpdateProgress()
        {
            long progress;
            long maxProgress;

            BarStyle style;

            lock (Bootstrapper.ProgressLock)
            {
                progress = Interlocked.Read(ref Bootstrapper.Progress);
                maxProgress = Bootstrapper.MaxProgress;
                style = Bootstrapper.ProgressBarStyle;
            }

            if (!logQueue.IsEmpty)
            {
                string blob = string.Join("\n", logQueue) + '\n';
                var newQueue = new ConcurrentQueue<string>();

                Interlocked.Exchange(ref logQueue, newQueue);
                log.AppendText(blob);
                log.ScrollToEnd();
            }

            progressBar.IsIndeterminate = style == BarStyle.Marquee;
            progressBar.Value = maxProgress > 0
                ? Math.Clamp((double)progress / maxProgress * 1000, 0, 1000)
                : 0;
        }

        public static async Task BringUpToDate(string expectedVersion, string updateReason)
        {
            var versionData = Program.State.VersionData;
            string currentVersion = versionData.VersionGuid;

            if (currentVersion != expectedVersion)
            {
                var check = MessageBoxResult.Yes;

                if (!string.IsNullOrEmpty(currentVersion))
                {
                    check = MessageBox.Show
                    (
                        "Roblox Studio is out of date!\n"
                        + updateReason +
                        "\nWould you like to update now?",

                        "Out of date!",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Warning
                    );
                }

                if (check == MessageBoxResult.Yes)
                {
                    var bootstrapper = new StudioBootstrapper();

                    var installer = new BootstrapperForm(bootstrapper);
                    await installer.Bootstrap().ConfigureAwait(true);
                }
            }
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (!finished)
            {
                var result = MessageBox.Show(this,
                    "The installation has not finished yet!\nClosing this window will exit the mod manager.\nAre you sure you want to continue?",
                    "Warning", MessageBoxButton.YesNo, MessageBoxImage.Warning);

                if (result == MessageBoxResult.Yes)
                    Environment.Exit(0);

                e.Cancel = true;
            }
            base.OnClosing(e);
        }

        protected override void OnClosed(EventArgs e)
        {
            Program.SaveState();
            base.OnClosed(e);

            if (exitOnClose && !finished)
                Application.Current.Shutdown();
        }
    }
}
