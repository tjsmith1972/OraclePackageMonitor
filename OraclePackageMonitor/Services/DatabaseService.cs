using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using OraclePackageMonitor.Models;
using System.Security.Cryptography;
using System.Text;

namespace OraclePackageMonitor.Services
{
    public class DatabaseService
    {
        private readonly string _databasePath;
        private readonly ILogger<DatabaseService> _logger;
        private PackageDatabase _database;
        private readonly object _lockObject = new object();

        public DatabaseService(string databasePath, ILogger<DatabaseService> logger)
        {
            _databasePath = databasePath;
            _logger = logger;
            _database = LoadDatabase();
        }

        public PackageDatabase GetDatabase()
        {
            lock (_lockObject)
            {
                return _database;
            }
        }

        public async Task SaveDatabaseAsync()
        {
            try
            {
                lock (_lockObject)
                {
                    _database.LastUpdated = DateTime.Now;
                }

                var json = JsonConvert.SerializeObject(_database, Formatting.Indented, new JsonSerializerSettings
                {
                    DateFormatHandling = DateFormatHandling.IsoDateFormat,
                    NullValueHandling = NullValueHandling.Ignore
                });

                await File.WriteAllTextAsync(_databasePath, json);
                _logger.LogDebug($"Database saved to {_databasePath}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error saving database to {_databasePath}");
                throw;
            }
        }

        public List<PackageChange> CompareAndUpdatePackages(List<PackageInfo> currentPackages)
        {
            var changes = new List<PackageChange>();
            var now = DateTime.Now;

            lock (_lockObject)
            {
                try
                {
                    // Create lookup dictionaries for efficient comparison
                    var existingPackages = _database.Packages.ToDictionary(p => p.UniqueKey, StringComparer.OrdinalIgnoreCase);
                    var currentPackagesDict = currentPackages.ToDictionary(p => p.UniqueKey, StringComparer.OrdinalIgnoreCase);

                    // Find new and modified packages
                    foreach (var currentPackage in currentPackages)
                    {
                        // Set monitoring timestamps
                        currentPackage.LastUpdated = now;

                        if (existingPackages.TryGetValue(currentPackage.UniqueKey, out var existingPackage))
                        {
                            // Package exists - check for modifications
                            currentPackage.FirstDetected = existingPackage.FirstDetected; // Preserve original detection time

                            if (HasPackageChanged(existingPackage, currentPackage))
                            {
                                var change = CreatePackageChange(existingPackage, currentPackage, PackageChangeType.Modified);
                                changes.Add(change);

                                _logger.LogInformation($"Package modified: {currentPackage.UniqueKey}");
                            }
                        }
                        else
                        {
                            // New package
                            currentPackage.FirstDetected = now;
                            var change = CreatePackageChange(null, currentPackage, PackageChangeType.Added);
                            changes.Add(change);

                            _logger.LogInformation($"New package detected: {currentPackage.UniqueKey}");
                        }
                    }

                    // Find deleted packages
                    foreach (var existingPackage in _database.Packages)
                    {
                        if (!currentPackagesDict.ContainsKey(existingPackage.UniqueKey))
                        {
                            var change = CreatePackageChange(existingPackage, null, PackageChangeType.Deleted);
                            changes.Add(change);

                            _logger.LogInformation($"Package deleted: {existingPackage.UniqueKey}");
                        }
                    }

                    // Update the database with current packages
                    _database.Packages = currentPackages;
                    _database.LastScan = now;
                    _database.TotalPackages = currentPackages.Count;

                    // Update statistics
                    UpdateDatabaseStatistics(changes);

                    _logger.LogInformation($"Package comparison completed. {changes.Count} changes detected.");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error comparing and updating packages");
                    throw;
                }
            }

            return changes;
        }

        public List<PackageInfo> GetPackagesBySchema(string schema)
        {
            lock (_lockObject)
            {
                return _database.Packages
                    .Where(p => p.Schema.Equals(schema, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }
        }

        public List<PackageInfo> GetInvalidPackages()
        {
            lock (_lockObject)
            {
                return _database.Packages
                    .Where(p => p.IsInvalid)
                    .ToList();
            }
        }

        public List<PackageInfo> GetPackagesModifiedSince(DateTime since)
        {
            lock (_lockObject)
            {
                return _database.Packages
                    .Where(p => p.LastDdlTime > since)
                    .ToList();
            }
        }

        public List<PackageInfo> GetPackagesByStatus(string status)
        {
            lock (_lockObject)
            {
                return _database.Packages
                    .Where(p => p.Status.Equals(status, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }
        }

        public List<PackageInfo> SearchPackages(string searchTerm)
        {
            if (string.IsNullOrWhiteSpace(searchTerm))
                return new List<PackageInfo>();

            lock (_lockObject)
            {
                return _database.Packages
                    .Where(p =>
                        p.PackageName.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ||
                        p.Schema.Contains(searchTerm, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }
        }

        public PackageInfo? GetPackage(string schema, string packageName, string packageType)
        {
            var uniqueKey = $"{schema}.{packageName}.{packageType}";

            lock (_lockObject)
            {
                return _database.Packages
                    .FirstOrDefault(p => p.UniqueKey.Equals(uniqueKey, StringComparison.OrdinalIgnoreCase));
            }
        }

        public Dictionary<string, int> GetSchemaStatistics()
        {
            lock (_lockObject)
            {
                return _database.Packages
                    .GroupBy(p => p.Schema)
                    .ToDictionary(g => g.Key, g => g.Count());
            }
        }

        public Dictionary<string, int> GetStatusStatistics()
        {
            lock (_lockObject)
            {
                return _database.Packages
                    .GroupBy(p => p.Status)
                    .ToDictionary(g => g.Key, g => g.Count());
            }
        }

        public void AddOrUpdatePackage(PackageInfo package)
        {
            lock (_lockObject)
            {
                var existingIndex = _database.Packages.FindIndex(p =>
                    p.UniqueKey.Equals(package.UniqueKey, StringComparison.OrdinalIgnoreCase));

                if (existingIndex >= 0)
                {
                    // Preserve FirstDetected timestamp
                    package.FirstDetected = _database.Packages[existingIndex].FirstDetected;
                    package.LastUpdated = DateTime.Now;
                    _database.Packages[existingIndex] = package;
                }
                else
                {
                    package.FirstDetected = DateTime.Now;
                    package.LastUpdated = DateTime.Now;
                    _database.Packages.Add(package);
                }

                _database.TotalPackages = _database.Packages.Count;
                _database.LastUpdated = DateTime.Now;
            }
        }

        public bool RemovePackage(string schema, string packageName, string packageType)
        {
            var uniqueKey = $"{schema}.{packageName}.{packageType}";

            lock (_lockObject)
            {
                var removed = _database.Packages.RemoveAll(p =>
                    p.UniqueKey.Equals(uniqueKey, StringComparison.OrdinalIgnoreCase));

                if (removed > 0)
                {
                    _database.TotalPackages = _database.Packages.Count;
                    _database.LastUpdated = DateTime.Now;
                    return true;
                }
                return false;
            }
        }

        public void ClearDatabase()
        {
            lock (_lockObject)
            {
                _database.Packages.Clear();
                _database.TotalPackages = 0;
                _database.LastUpdated = DateTime.Now;
                _database.LastScan = DateTime.MinValue;
                _database.LastFullScan = DateTime.MinValue;
                _database.Statistics = new DatabaseStatistics();
            }
        }

        private PackageDatabase LoadDatabase()
        {
            try
            {
                if (File.Exists(_databasePath))
                {
                    var json = File.ReadAllText(_databasePath);
                    var database = JsonConvert.DeserializeObject<PackageDatabase>(json);

                    if (database != null)
                    {
                        // Ensure all packages have required fields
                        foreach (var package in database.Packages)
                        {
                            EnsurePackageIntegrity(package);
                        }

                        _logger.LogInformation($"Loaded database with {database.Packages.Count} packages from {_databasePath}");
                        return database;
                    }
                }

                _logger.LogInformation("Creating new database");
                return CreateNewDatabase();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error loading database from {_databasePath}, creating new database");
                return CreateNewDatabase();
            }
        }

        private PackageDatabase CreateNewDatabase()
        {
            return new PackageDatabase
            {
                Version = "1.0",
                Created = DateTime.Now,
                LastUpdated = DateTime.Now,
                LastScan = DateTime.MinValue,
                LastFullScan = DateTime.MinValue,
                TotalPackages = 0,
                Packages = new List<PackageInfo>(),
                Statistics = new DatabaseStatistics()
            };
        }

        private void EnsurePackageIntegrity(PackageInfo package)
        {
            // Ensure required fields have default values
            package.Tags ??= new List<string>();
            package.Metadata ??= new Dictionary<string, string>();

            if (package.FirstDetected == DateTime.MinValue)
                package.FirstDetected = DateTime.Now;

            if (package.LastUpdated == DateTime.MinValue)
                package.LastUpdated = DateTime.Now;

            // Generate content hash if missing
            if (string.IsNullOrEmpty(package.ContentHash))
            {
                package.ContentHash = GenerateContentHash(package);
            }
        }

        private bool HasPackageChanged(PackageInfo existing, PackageInfo current)
        {
            // Check primary change indicators
            if (existing.LastDdlTime != current.LastDdlTime)
                return true;

            if (!existing.Status.Equals(current.Status, StringComparison.OrdinalIgnoreCase))
                return true;

            // Check content hash if available
            var currentHash = GenerateContentHash(current);
            if (!string.IsNullOrEmpty(existing.ContentHash) &&
                !existing.ContentHash.Equals(currentHash, StringComparison.OrdinalIgnoreCase))
            {
                current.ContentHash = currentHash;
                return true;
            }

            // Check other significant fields
            if (existing.ObjectId != current.ObjectId ||
                existing.DataObjectId != current.DataObjectId ||
                existing.IsTemporary != current.IsTemporary ||
                existing.IsGenerated != current.IsGenerated ||
                existing.ErrorNumber != current.ErrorNumber)
            {
                current.ContentHash = currentHash;
                return true;
            }

            return false;
        }

        private string GenerateContentHash(PackageInfo package)
        {
            try
            {
                var content = $"{package.Schema}|{package.PackageName}|{package.PackageType}|" +
                             $"{package.LastDdlTime:O}|{package.Status}|{package.ObjectId}|" +
                             $"{package.DataObjectId}|{package.ErrorNumber}|{package.ErrorMessage}";

                using var sha256 = SHA256.Create();
                var hashBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(content));
                return Convert.ToBase64String(hashBytes)[..16]; // First 16 characters for brevity
            }
            catch
            {
                return Guid.NewGuid().ToString("N")[..16];
            }
        }

        private PackageChange CreatePackageChange(PackageInfo? oldPackage, PackageInfo? newPackage, PackageChangeType changeType)
        {
            var package = newPackage ?? oldPackage!;

            var change = new PackageChange
            {
                ChangeDate = DateTime.Now,
                ChangeType = changeType,
                Schema = package.Schema,
                PackageName = package.PackageName,
                PackageType = package.PackageType,
                OldStatus = oldPackage?.Status,
                NewStatus = newPackage?.Status,
                OldLastDdlTime = oldPackage?.LastDdlTime,
                NewLastDdlTime = newPackage?.LastDdlTime
            };

            // Add detailed change information
            if (changeType == PackageChangeType.Modified && oldPackage != null && newPackage != null)
            {
                var details = new List<string>();

                if (oldPackage.Status != newPackage.Status)
                    details.Add($"Status: {oldPackage.Status} → {newPackage.Status}");

                if (oldPackage.LastDdlTime != newPackage.LastDdlTime)
                    details.Add($"Last DDL: {oldPackage.LastDdlTime:yyyy-MM-dd HH:mm:ss} → {newPackage.LastDdlTime:yyyy-MM-dd HH:mm:ss}");

                if (oldPackage.ErrorNumber != newPackage.ErrorNumber)
                    details.Add($"Error Number: {oldPackage.ErrorNumber} → {newPackage.ErrorNumber}");

                if (oldPackage.SourceSize != newPackage.SourceSize)
                    details.Add($"Source Size: {oldPackage.SourceSize} → {newPackage.SourceSize}");

                change.ChangeDetails = string.Join("; ", details);
            }

            return change;
        }

        private void UpdateDatabaseStatistics(List<PackageChange> changes)
        {
            _database.Statistics.TotalScans++;
            _database.Statistics.LastScanChanges = changes.Count;
            _database.Statistics.TotalChangesDetected += changes.Count;

            foreach (var change in changes)
            {
                switch (change.ChangeType)
                {
                    case PackageChangeType.Added:
                        _database.Statistics.TotalPackagesAdded++;
                        break;
                    case PackageChangeType.Modified:
                        _database.Statistics.TotalPackagesModified++;
                        break;
                    case PackageChangeType.Deleted:
                        _database.Statistics.TotalPackagesDeleted++;
                        break;
                }
            }

            // Update schema statistics
            var schemaStats = GetSchemaStatistics();
            _database.Statistics.SchemaCount = schemaStats.Count;
            _database.Statistics.LargestSchema = schemaStats.OrderByDescending(kvp => kvp.Value).FirstOrDefault().Key ?? "";

            // Update status statistics
            var statusStats = GetStatusStatistics();
            _database.Statistics.ValidPackages = statusStats.GetValueOrDefault("VALID", 0);
            _database.Statistics.InvalidPackages = statusStats.GetValueOrDefault("INVALID", 0);
        }
    }
}
