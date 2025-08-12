using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OraclePackageMonitor.Models;
using OraclePackageMonitor.Services;
using System.Diagnostics;

namespace OraclePackageMonitor
{
    class Program
    {
        static async Task Main(string[] args)
        {
            var isService = args.Contains("--service");
            var isInstall = args.Contains("--install");
            var isUninstall = args.Contains("--uninstall");
            var isFullScan = args.Contains("--full-scan");

            if (isInstall)
            {
                InstallService();
                return;
            }

            if (isUninstall)
            {
                UninstallService();
                return;
            }

            var builder = Host.CreateDefaultBuilder(args)
                .ConfigureAppConfiguration((context, config) =>
                {
                    config.SetBasePath(Directory.GetCurrentDirectory());
                    config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
                    config.AddEnvironmentVariables();
                })
                .ConfigureServices((context, services) =>
                {
                    // Bind configuration to AppConfig
                    var appConfig = new AppConfig();
                    context.Configuration.Bind(appConfig);

                    // Validate configuration
                    if (string.IsNullOrEmpty(appConfig.ConnectionString))
                    {
                        throw new InvalidOperationException("ConnectionString is required in appsettings.json");
                    }

                    services.AddSingleton(appConfig);

                    services.AddSingleton<OraclePackageService>(provider =>
                    {
                        var config = provider.GetRequiredService<AppConfig>();
                        var logger = provider.GetRequiredService<ILogger<OraclePackageService>>();
                        return new OraclePackageService(config.ConnectionString, config, logger);
                    });

                    services.AddSingleton<DatabaseService>(provider =>
                    {
                        var config = provider.GetRequiredService<AppConfig>();
                        var logger = provider.GetRequiredService<ILogger<DatabaseService>>();
                        return new DatabaseService(config.DatabasePath, logger);
                    });

                    // Only add the hosted service if NOT doing a full scan
                    if (!isFullScan)
                    {
                        services.AddHostedService<PackageMonitorService>();
                    }
                })
                .ConfigureLogging((context, logging) =>
                {
                    logging.ClearProviders();
                    logging.AddConsole();

                    if (isService)
                    {
                        logging.AddEventLog(settings =>
                        {
                            settings.SourceName = "Oracle Package Monitor";
                        });
                    }
                });

            if (isService)
            {
                builder.UseWindowsService(options =>
                {
                    options.ServiceName = "Oracle Package Monitor";
                });
            }

            var host = builder.Build();

            if (isFullScan)
            {
                // Run a one-time full scan
                try
                {
                    Console.WriteLine("Starting full scan...");

                    var oracleService = host.Services.GetRequiredService<OraclePackageService>();
                    var databaseService = host.Services.GetRequiredService<DatabaseService>();
                    var logger = host.Services.GetRequiredService<ILogger<Program>>();

                    logger.LogInformation("Starting full scan...");

                    var packages = await oracleService.GetAllPackagesAsync();
                    var changes = databaseService.CompareAndUpdatePackages(packages);

                    var database = databaseService.GetDatabase();
                    database.LastFullScan = DateTime.Now;

                    await databaseService.SaveDatabaseAsync();

                    Console.WriteLine($"Full scan completed. Found {packages.Count} packages, {changes.Count} changes");

                    if (changes.Any())
                    {
                        Console.WriteLine("Changes detected:");
                        foreach (var change in changes)
                        {
                            Console.WriteLine($"  {change.ChangeType}: {change.Schema}.{change.PackageName} ({change.PackageType})");
                        }

                        // Also log to file if configured
                        var appConfig = host.Services.GetRequiredService<AppConfig>();
                        if (appConfig.LogChangesToFile)
                        {
                            await LogChangesToFileAsync(changes, appConfig.LogFilePath);
                        }
                    }
                    else
                    {
                        Console.WriteLine("No changes detected.");
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error during full scan: {ex.Message}");
                    Console.WriteLine($"Stack trace: {ex.StackTrace}");
                    Environment.Exit(1);
                }
                return;
            }

            if (!isService)
            {
                Console.WriteLine("Oracle Package Monitor");
                Console.WriteLine("Press Ctrl+C to exit...");

                var cts = new CancellationTokenSource();
                Console.CancelKeyPress += (sender, e) =>
                {
                    e.Cancel = true;
                    cts.Cancel();
                };

                try
                {
                    await host.RunAsync(cts.Token);
                }
                catch (OperationCanceledException)
                {
                    Console.WriteLine("Application stopped.");
                }
            }
            else
            {
                await host.RunAsync();
            }
        }

        private static async Task LogChangesToFileAsync(List<PackageChange> changes, string logFilePath)
        {
            try
            {
                var logEntries = changes.Select(c =>
                    $"{c.ChangeDate:yyyy-MM-dd HH:mm:ss} - {c.ChangeType}: {c.Schema}.{c.PackageName} ({c.PackageType})");

                await File.AppendAllLinesAsync(logFilePath, logEntries);
                Console.WriteLine($"Changes logged to: {logFilePath}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error writing changes to log file: {ex.Message}");
            }
        }

        private static void InstallService()
        {
            try
            {
                var exePath = Environment.ProcessPath ??
                    System.Reflection.Assembly.GetExecutingAssembly().Location.Replace(".dll", ".exe");

                var startInfo = new ProcessStartInfo
                {
                    FileName = "sc",
                    Arguments = $"create \"OraclePackageMonitor\" binPath= \"\\\"{exePath}\\\" --service\" start= auto DisplayName= \"Oracle Package Monitor\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

                using var process = Process.Start(startInfo);
                if (process != null)
                {
                    process.WaitForExit();
                    var output = process.StandardOutput.ReadToEnd();
                    var error = process.StandardError.ReadToEnd();

                    if (process.ExitCode == 0)
                    {
                        Console.WriteLine("Service installed successfully.");
                        Console.WriteLine("You can start it with: sc start OraclePackageMonitor");
                    }
                    else
                    {
                        Console.WriteLine($"Error installing service. Exit code: {process.ExitCode}");
                        if (!string.IsNullOrEmpty(error))
                            Console.WriteLine($"Error: {error}");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error installing service: {ex.Message}");
            }
        }

        private static void UninstallService()
        {
            try
            {
                // Stop the service first
                var stopInfo = new ProcessStartInfo
                {
                    FileName = "sc",
                    Arguments = "stop OraclePackageMonitor",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using (var stopProcess = Process.Start(stopInfo))
                {
                    stopProcess?.WaitForExit();
                }

                // Wait a moment for the service to stop
                Thread.Sleep(2000);

                // Delete the service
                var deleteInfo = new ProcessStartInfo
                {
                    FileName = "sc",
                    Arguments = "delete OraclePackageMonitor",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

                using var process = Process.Start(deleteInfo);
                if (process != null)
                {
                    process.WaitForExit();

                    if (process.ExitCode == 0)
                    {
                        Console.WriteLine("Service uninstalled successfully.");
                    }
                    else
                    {
                        var error = process.StandardError.ReadToEnd();
                        Console.WriteLine($"Error uninstalling service. Exit code: {process.ExitCode}");
                        if (!string.IsNullOrEmpty(error))
                            Console.WriteLine($"Error: {error}");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error uninstalling service: {ex.Message}");
            }
        }
    }
}
