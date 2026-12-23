using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NLog.Extensions.Logging;
using NLog.Web;
using SImulator.Implementation;
using SImulator.Helpers;
using SImulator.ViewModel;
using SImulator.ViewModel.Core;
using SIStorage.Service.Client;
using SIStorageService.ViewModel;
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Utils;
using Settings = SImulator.ViewModel.Model.AppSettings;
using SImulator.ViewModel.Contracts;

namespace SImulator;

/// <summary>
/// Provides interaction logic for App.xaml.
/// </summary>
public partial class App : Application
{
    private IHost? _host;

#pragma warning disable IDE0052
    private readonly DesktopManager _manager = new();
#pragma warning restore IDE0052

    internal Settings Settings { get; } = SettingsHelper.LoadSettings();

    private async void Application_Startup(object sender, StartupEventArgs e)
    {
        _host = new HostBuilder()
#if DEBUG
            .UseEnvironment("Development")
#endif
            .ConfigureAppConfiguration((context, configurationBuilder) =>
            {
                var env = context.HostingEnvironment;

                configurationBuilder
                    .SetBasePath(context.HostingEnvironment.ContentRootPath)
                    .AddJsonFile("appsettings.json", optional: true)
                    .AddJsonFile($"appsettings.{env.EnvironmentName}.json", optional: true);
            })
            .ConfigureServices(ConfigureServices)
            .ConfigureLogging((hostingContext, logging) =>
            {
                NLog.LogManager.Configuration = new NLogLoggingConfiguration(hostingContext.Configuration.GetSection("NLog"));
            })
            .UseNLog()
            .Build();

        await _host.StartAsync();

        _manager.ServiceProvider = _host.Services;
    }

    private void ConfigureServices(HostBuilderContext ctx, IServiceCollection services)
    {
        var configuration = ctx.Configuration;

        services.AddSIStorageServiceClient(configuration);

        services.AddSingleton<StorageViewModel>();
        services.AddTransient<CommandWindow>();
        services.AddSingleton<IPlatformService>(_manager);
        services.AddSingleton(Settings);
        services.AddSingleton<MainViewModel>();
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        UI.Initialize();

        if (Settings.Language != null)
        {
            Thread.CurrentThread.CurrentUICulture = new System.Globalization.CultureInfo(Settings.Language);
        }
        else
        {
            var currentLanguage = Thread.CurrentThread.CurrentUICulture.Name;
            Settings.Language = currentLanguage == "ru-RU" ? currentLanguage : "en-US";
        }

        var main = _host!.Services.GetRequiredService<MainViewModel>();

        if (e.Args.Length > 0)
        {
            main.PackageSource = new FilePackageSource(e.Args[0]);
        }

        MainWindow = new CommandWindow { DataContext = main };
        MainWindow.Show();
    }

    private async void Application_Exit(object sender, ExitEventArgs e)
    {
        if (_host != null)
        {
            await _host.StopAsync();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SettingsHelper.SaveSettings(Settings); 
        base.OnExit(e);
    }

    internal static Version ProductVersion => typeof(MainViewModel).Assembly.GetName().Version ?? new Version();

    private void Application_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;

        var msg = e.Exception.ToString();

        if (msg.Contains("WmClose")) // Normal closing, it's ok
        {
            return;
        }

        if (e.Exception is OutOfMemoryException)
        {
            MessageBox.Show(
                SImulator.Properties.Resources.OutOfMemoryError,
                MainViewModel.ProductName,
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        else if (e.Exception is IOException ioException && IsDiskFullError(ioException))
        {
            MessageBox.Show(
                SImulator.Properties.Resources.DiskFullError,
                MainViewModel.ProductName,
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        else if (e.Exception is NotImplementedException && e.Exception.Message.Contains("The Source property cannot be set to null"))
        {
            // https://github.com/MicrosoftEdge/WebView2Feedback/issues/1136
            e.Handled = true;
            return;
        }
        else if (e.Exception is System.Windows.Markup.XamlParseException
            || e.Exception is NotImplementedException
            || e.Exception is TypeInitializationException
            || e.Exception is COMException comException && (uint)comException.ErrorCode == 0x88980406
            || e.Exception.Message.Contains("UpdateTaskbarProgressState()"))
        {
            MessageBox.Show(
                string.Format(SImulator.Properties.Resources.RuntimeBrokenError, e.Exception),
                MainViewModel.ProductName,
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        else if (e.Exception is Win32Exception || e.Exception is COMException)
        {
            MessageBox.Show(
                e.Exception.Message,
                MainViewModel.ProductName,
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        else if (e.Exception is InvalidOperationException && e.Exception.Message.Contains("Cannot set Visibility to Visible"))
        {
            // Do nothing
        }
        else
        {
            MessageBox.Show(
                string.Format(SImulator.Properties.Resources.CommonAppError, e.Exception.Message),
                MainViewModel.ProductName,
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }

        Shutdown();
    }

    private static bool IsDiskFullError(Exception ex)
    {
        const int HR_ERROR_HANDLE_DISK_FULL = unchecked((int)0x80070027);
        const int HR_ERROR_DISK_FULL = unchecked((int)0x80070070);

        return ex.HResult == HR_ERROR_HANDLE_DISK_FULL
            || ex.HResult == HR_ERROR_DISK_FULL;
    }
}
