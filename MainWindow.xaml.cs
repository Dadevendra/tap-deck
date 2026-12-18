using Microsoft.Win32;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Button = System.Windows.Controls.Button;
using MessageBox = System.Windows.MessageBox;

namespace TapDeck;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer _clockTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _initializingSettings = true;
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppName = "TapDeck";

    public MainWindow()
    {
        InitializeComponent();
        _clockTimer.Tick += (_, _) => UpdateClock();
        _clockTimer.Start();
        UpdateClock();
        LoadSystemInfo();
        StartupCheck.IsChecked = IsStartupEnabled();
        _initializingSettings = false;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        var screens = Forms.Screen.AllScreens;
        var primary = Forms.Screen.PrimaryScreen;
        var target = screens.Where(s => primary is null || s.DeviceName != primary.DeviceName)
            .OrderBy(s => (long)s.Bounds.Width * s.Bounds.Height).FirstOrDefault() ?? primary;
        if (target is not null)
        {
            WindowState = WindowState.Normal;
            Left = target.Bounds.Left; Top = target.Bounds.Top;
            Width = target.Bounds.Width; Height = target.Bounds.Height;
        }
        WindowState = WindowState.Maximized;
    }

    private void UpdateClock()
    {
        var now = DateTime.Now;
        ClockText.Text = now.ToString("HH:mm");
        DateText.Text = now.ToString("ddd, d MMM", new System.Globalization.CultureInfo("it-IT"));
    }

    private void LoadSystemInfo()
    {
        var status = new MemoryStatus();
        if (GlobalMemoryStatusEx(status))
        {
            var used = 100 - status.MemoryLoad;
            MemoryValue.Text = $"{used}%"; MemoryBar.Value = used;
            MemoryDetail.Text = $"{status.TotalPhysical / 1073741824d:F1} GB totali · {status.AvailablePhysical / 1073741824d:F1} GB liberi";
        }
        CpuValue.Text = Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "CPU non disponibile";
        CpuDetail.Text = $"{Environment.ProcessorCount} processori logici";
        HostValue.Text = Environment.MachineName;
        OsDetail.Text = Environment.OSVersion.VersionString;
    }

    private void RefreshSystem_Click(object sender, RoutedEventArgs e) => LoadSystemInfo();

    private void Navigate_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.Tag is string page) ShowPage(page);
    }

    private void ShowPage(string page)
    {
        HomePage.Visibility = page == "Home" ? Visibility.Visible : Visibility.Collapsed;
        DeckPage.Visibility = page == "Deck" ? Visibility.Visible : Visibility.Collapsed;
        NetworkPage.Visibility = page == "Network" ? Visibility.Visible : Visibility.Collapsed;
        SettingsPage.Visibility = page == "Settings" ? Visibility.Visible : Visibility.Collapsed;
        (PageEyebrow.Text, PageTitle.Text) = page switch
        {
            "Deck" => ("CONTROLLO", "Stream Deck"),
            "Network" => ("DIAGNOSTICA", "Network"),
            "Settings" => ("PREFERENZE", "Impostazioni"),
            _ => ("PANORAMICA", "Buongiorno")
        };
    }

    private void Launch_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not string action) return;
        try
        {
            switch (action)
            {
                case "Calculator": Process.Start(new ProcessStartInfo("calc.exe") { UseShellExecute = true }); break;
                case "Notepad": Process.Start(new ProcessStartInfo("notepad.exe") { UseShellExecute = true }); break;
                case "Explorer": Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = true }); break;
                case "Browser": Process.Start(new ProcessStartInfo("https://www.google.com") { UseShellExecute = true }); break;
                case "Settings": Process.Start(new ProcessStartInfo("ms-settings:") { UseShellExecute = true }); break;
            }
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "TapDeck", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private async void NetworkTest_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not string action) return;
        var host = NetworkHost.Text.Trim();
        if (string.IsNullOrWhiteSpace(host) || host.Any(c => !(char.IsLetterOrDigit(c) || c is '.' or '-' or ':')))
        {
            NetworkOutput.Text = "Inserisci un hostname o indirizzo IP valido.";
            NetworkStatus.Text = "Input non valido"; return;
        }
        NetworkStatus.Text = "Esecuzione…"; NetworkOutput.Text = "Test in corso…";
        try
        {
            NetworkOutput.Text = action switch
            {
                "Ping" => await RunPing(host),
                "Dns" => await RunDns(host),
                "Trace" => await RunTrace(host),
                _ => "Test non riconosciuto."
            };
            NetworkStatus.Text = "Completato";
        }
        catch (Exception ex) { NetworkOutput.Text = ex.Message; NetworkStatus.Text = "Errore"; }
    }

    private static async Task<string> RunPing(string host)
    {
        using var ping = new Ping();
        var results = new List<string>();
        for (var i = 0; i < 4; i++)
        {
            try
            {
                var reply = await ping.SendPingAsync(host, 2500);
                results.Add(reply.Status == IPStatus.Success
                    ? $"Risposta da {reply.Address}: byte={reply.Buffer.Length} tempo={reply.RoundtripTime}ms TTL={reply.Options?.Ttl}"
                    : $"Richiesta non riuscita: {reply.Status}");
            }
            catch (Exception ex) { results.Add(ex.Message); }
        }
        return string.Join(Environment.NewLine, results);
    }

    private static async Task<string> RunDns(string host)
    {
        var addresses = await Dns.GetHostAddressesAsync(host);
        return addresses.Length == 0 ? "Nessun record trovato." : string.Join(Environment.NewLine, addresses.Select(a => a.ToString()));
    }

    private static async Task<string> RunTrace(string host)
    {
        var psi = new ProcessStartInfo("tracert.exe", $"-d -h 12 -w 700 {host}")
        { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        using var process = Process.Start(psi) ?? throw new InvalidOperationException("Impossibile avviare tracert.");
        var outputTask = process.StandardOutput.ReadToEndAsync();
        var errorTask = process.StandardError.ReadToEndAsync();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        try { await process.WaitForExitAsync(cts.Token); }
        catch (OperationCanceledException) { try { process.Kill(true); } catch { } return "Traceroute interrotto per timeout."; }
        var output = await outputTask; var error = await errorTask;
        return string.IsNullOrWhiteSpace(output) ? error : output;
    }

    private void Startup_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializingSettings || StartupCheck is null) return;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, true) ?? Registry.CurrentUser.CreateSubKey(RunKey);
            if (StartupCheck.IsChecked == true)
                key.SetValue(AppName, $"\\"{Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName}\\"");
            else key.DeleteValue(AppName, false);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Impossibile modificare l'avvio automatico: {ex.Message}", "TapDeck", MessageBoxButton.OK, MessageBoxImage.Warning);
            _initializingSettings = true; StartupCheck.IsChecked = IsStartupEnabled(); _initializingSettings = false;
        }
    }

    private static bool IsStartupEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, false);
        return key?.GetValue(AppName) is string;
    }

    [StructLayout(LayoutKind.Sequential)]
    private sealed class MemoryStatus
    {
        public uint Length = (uint)Marshal.SizeOf<MemoryStatus>();
        public uint MemoryLoad;
        public ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile, TotalVirtual, AvailableVirtual, AvailableExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx([In, Out] MemoryStatus buffer);
}
