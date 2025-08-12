// Services/PackageMonitorService.cs
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OraclePackageMonitor.Models;

namespace OraclePackageMonitor.Services
{
    public class PackageMonitorService : BackgroundService
    {
        private readonly AppConfig _config;
        private readonly OraclePackageService _oracleService;
        private readonly DatabaseService _databaseService;
        private readonly ILogger<PackageMonitorService> _logger;

        public PackageMonitorService(
            AppConfig config,
            OraclePackageService oracleService,
            DatabaseService databaseService,
            ILogger<PackageMonitorService> logger)
        {
            _config = config;
            _oracleService = oracleService;
            _databaseService = databaseService;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Package Monitor Service started");

            // Perform initial scan if database is empty
            var database = _databaseService.GetDatabase();
            if (!database.Packages.Any())
            {
                _logger.LogInformation("Performing initial full scan...");
                await PerformFullScanAsync();
            }

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await PerformIncrementalScanAsync();
                    await Task.Delay(TimeSpan.FromMinutes(_config.ScanIntervalMinutes), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error during package monitoring cycle");
                    await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken); // Wait 5 minutes before retry
                }
            }

            _logger.LogInformation("Package Monitor Service stopped");
        }

        public async Task PerformFullScanAsync()
        {
            _logger.LogInformation("Starting full package scan...");

            try
            {
                var packages = await _oracleService.GetAllPackagesAsync();
                var changes = _databaseService.CompareAndUpdatePackages(packages);

                var database = _databaseService.GetDatabase();
                database.LastFullScan = DateTime.Now;

                await _databaseService.SaveDatabaseAsync();

                _logger.LogInformation("Full scan completed. Found {PackageCount} packages, {ChangeCount} changes",
                    packages.Count, changes.Count);

                if (changes.Any())
                {
                    await LogChangesToFileAsync(changes);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during full package scan");
                throw;
            }
        }

        public async Task PerformIncrementalScanAsync()
        {
            _logger.LogDebug("Starting incremental package scan...");

            try
            {
                var database = _databaseService.GetDatabase();
                var since = database.LastFullScan.AddMinutes(-5); // 5-minute overlap to be safe

                var modifiedPackages = await _oracleService.GetModifiedPackagesSinceAsync(since);

                if (modifiedPackages.Any())
                {
                    var changes = _databaseService.CompareAndUpdatePackages(modifiedPackages);
                    await _databaseService.SaveDatabaseAsync();

                    _logger.LogInformation("Incremental scan completed. Found {ModifiedCount} modified packages, {ChangeCount} changes",
                        modifiedPackages.Count, changes.Count);

                    if (changes.Any())
                    {
                        await LogChangesToFileAsync(changes);
                    }
                }
                else
                {
                    _logger.LogDebug("No modified packages found");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during incremental package scan");
                throw;
            }
        }

        private async Task LogChangesToFileAsync(List<PackageChange> changes)
        {
            if (!_config.LogChangesToFile) return;

            try
            {
                var logEntries = changes.Select(c =>
                    $"{c.ChangeDate:yyyy-MM-dd HH:mm:ss} - {c.ChangeType}: {c.Schema}.{c.PackageName} ({c.PackageType})");

                await File.AppendAllLinesAsync(_config.LogFilePath, logEntries);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error writing changes to log file");
            }
        }
    }
}
