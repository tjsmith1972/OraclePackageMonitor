using Microsoft.Extensions.Logging;
using Oracle.ManagedDataAccess.Client;
using OraclePackageMonitor.Models;
using System.Data;
using System.Text;

namespace OraclePackageMonitor.Services
{
    public class OraclePackageService
    {
        private readonly string _connectionString;
        private readonly AppConfig _config;
        private readonly ILogger<OraclePackageService> _logger;

        public OraclePackageService(string connectionString, AppConfig config, ILogger<OraclePackageService> logger)
        {
            _connectionString = connectionString;
            _config = config;
            _logger = logger;
        }

        public async Task<List<PackageInfo>> GetAllPackagesAsync()
        {
            var packages = new List<PackageInfo>();

            try
            {
                using var connection = new OracleConnection(_connectionString);
                await connection.OpenAsync();

                var query = BuildPackageQuery(false); // false = get all packages, not just modified

                using var command = new OracleCommand(query, connection);

                // Add parameters for schema filtering if needed
                AddSchemaParameters(command);

                using var reader = await command.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    packages.Add(new PackageInfo
                    {
                        Schema = reader.GetString("OWNER"),
                        PackageName = reader.GetString("OBJECT_NAME"),
                        PackageType = reader.GetString("OBJECT_TYPE"),
                        LastDdlTime = reader.GetDateTime("LAST_DDL_TIME"),
                        Status = reader.GetString("STATUS"),
                        Created = reader.GetDateTime("CREATED")
                    });
                }

                _logger.LogInformation($"Retrieved {packages.Count} packages from Oracle database");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving packages from Oracle database");
                throw;
            }

            return packages;
        }

        public async Task<List<PackageInfo>> GetModifiedPackagesSinceAsync(DateTime since)
        {
            var packages = new List<PackageInfo>();

            try
            {
                using var connection = new OracleConnection(_connectionString);
                await connection.OpenAsync();

                var query = BuildPackageQuery(true); // true = only modified packages

                using var command = new OracleCommand(query, connection);

                // Add the since parameter for modified packages
                command.Parameters.Add("since_date", OracleDbType.Date).Value = since;

                // Add parameters for schema filtering if needed
                AddSchemaParameters(command);

                using var reader = await command.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    packages.Add(new PackageInfo
                    {
                        Schema = reader.GetString("OWNER"),
                        PackageName = reader.GetString("OBJECT_NAME"),
                        PackageType = reader.GetString("OBJECT_TYPE"),
                        LastDdlTime = reader.GetDateTime("LAST_DDL_TIME"),
                        Status = reader.GetString("STATUS"),
                        Created = reader.GetDateTime("CREATED")
                    });
                }

                _logger.LogInformation($"Retrieved {packages.Count} modified packages since {since}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving modified packages from Oracle database");
                throw;
            }

            return packages;
        }

        private string BuildPackageQuery(bool onlyModified)
        {
            var query = new StringBuilder();

            query.AppendLine("SELECT OWNER, OBJECT_NAME, OBJECT_TYPE, LAST_DDL_TIME, STATUS, CREATED");
            query.AppendLine("FROM ALL_OBJECTS");
            query.AppendLine("WHERE OBJECT_TYPE IN ('PACKAGE', 'PACKAGE BODY')");

            // Add date filter for modified packages
            if (onlyModified)
            {
                query.AppendLine("AND LAST_DDL_TIME > :since_date");
            }

            // Add schema filtering
            if (_config.ExcludedSchemas?.Any() == true)
            {
                query.AppendLine($"AND OWNER NOT IN ({string.Join(",", _config.ExcludedSchemas.Select((_, i) => $":excluded_schema_{i}"))})");
            }

            if (_config.IncludedSchemas?.Any() == true)
            {
                query.AppendLine($"AND OWNER IN ({string.Join(",", _config.IncludedSchemas.Select((_, i) => $":included_schema_{i}"))})");
            }

            query.AppendLine("ORDER BY OWNER, OBJECT_NAME, OBJECT_TYPE");

            return query.ToString();
        }

        private void AddSchemaParameters(OracleCommand command)
        {
            // Add excluded schema parameters
            if (_config.ExcludedSchemas?.Any() == true)
            {
                for (int i = 0; i < _config.ExcludedSchemas.Count; i++)
                {
                    command.Parameters.Add($"excluded_schema_{i}", OracleDbType.Varchar2).Value = _config.ExcludedSchemas[i];
                }
            }

            // Add included schema parameters
            if (_config.IncludedSchemas?.Any() == true)
            {
                for (int i = 0; i < _config.IncludedSchemas.Count; i++)
                {
                    command.Parameters.Add($"included_schema_{i}", OracleDbType.Varchar2).Value = _config.IncludedSchemas[i];
                }
            }
        }

        public async Task<bool> TestConnectionAsync()
        {
            try
            {
                using var connection = new OracleConnection(_connectionString);
                await connection.OpenAsync();

                using var command = new OracleCommand("SELECT 1 FROM DUAL", connection);
                var result = await command.ExecuteScalarAsync();

                _logger.LogInformation("Database connection test successful");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Database connection test failed");
                return false;
            }
        }
    }
}
