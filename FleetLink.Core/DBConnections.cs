
using System.Reflection;
using System.Text.Json;
using FinalProjectFleetLink.Helpers;
using Microsoft.Data.SqlClient;

namespace FinalProjectFleetLink
{
    public class DbConnections
    {
        public const string CloudConnectionEnvVar = "FLEETLINK_CLOUD_CONNECTION";
        public const string DefaultUserSecretsId = "FleetLink-7D4F2E1A-8B3C-4E91-A2D5-9F4C6E1B8A03";
        private const int CloudConnectTimeoutSeconds = 5;

        public string ConnectionString { get; } =
            Environment.GetEnvironmentVariable("FLEETLINK_TEST_CONNECTION") is { Length: > 0 } testConnection
                ? testConnection
                : @"Data Source=(localdb)\MSSQLLocalDB;
                    Initial Catalog=FleetLinkDB;
                    Integrated Security=True;
                    Encrypt=True;
                    TrustServerCertificate=True;";

        public SqlConnection GetConnection()
        {
            return new SqlConnection(ConnectionString);
        }

        public string? TryGetCloudConnectionString()
        {
            var envRaw = Environment.GetEnvironmentVariable(CloudConnectionEnvVar);
            if (string.IsNullOrWhiteSpace(envRaw))
            {
                envRaw = Environment.GetEnvironmentVariable(CloudConnectionEnvVar, EnvironmentVariableTarget.User);
            }

            if (!string.IsNullOrWhiteSpace(envRaw))
            {
                return TryNormalizeCloudConnectionString(envRaw);
            }

            var secretRaw = TryReadCloudConnectionFromUserSecrets();
            return string.IsNullOrWhiteSpace(secretRaw)
                ? null
                : TryNormalizeCloudConnectionString(secretRaw);
        }

        private static string? TryNormalizeCloudConnectionString(string raw)
        {
            try
            {
                var builder = new SqlConnectionStringBuilder(raw.Trim());
                if (string.IsNullOrWhiteSpace(builder.DataSource) || string.IsNullOrWhiteSpace(builder.InitialCatalog))
                {
                    return null;
                }

                builder.ConnectTimeout = CloudConnectTimeoutSeconds;
                return builder.ConnectionString;
            }
            catch
            {
                return null;
            }
        }

        public string GetCloudConnectionString()
        {
            return TryGetCloudConnectionString()
                ?? throw new CloudConfigurationException(CloudFailureClassifier.MissingSettingMessage);
        }

        public SqlConnection GetCloudConnection()
        {
            return new SqlConnection(GetCloudConnectionString());
        }

        private static string? TryReadCloudConnectionFromUserSecrets()
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (string.IsNullOrWhiteSpace(appData))
            {
                return null;
            }

            foreach (var secretsId in GetCandidateUserSecretsIds())
            {
                var secretsPath = Path.Combine(appData, "Microsoft", "UserSecrets", secretsId, "secrets.json");
                if (!File.Exists(secretsPath))
                {
                    continue;
                }

                try
                {
                    using var stream = File.OpenRead(secretsPath);
                    using var doc = JsonDocument.Parse(stream);
                    var root = doc.RootElement;
                    if (root.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    if (TryGetJsonString(root, CloudConnectionEnvVar, out var value)
                        || TryGetJsonString(root, "ConnectionStrings:Cloud", out value)
                        || TryGetJsonString(root, "ConnectionStrings__Cloud", out value)
                        || TryGetJsonString(root, "CloudConnectionString", out value))
                    {
                        return value;
                    }

                    if (root.TryGetProperty("ConnectionStrings", out var csObj)
                        && csObj.ValueKind == JsonValueKind.Object
                        && TryGetJsonString(csObj, "Cloud", out value))
                    {
                        return value;
                    }
                }
                catch
                {
                    // Ignore malformed or unreadable user-secrets files and continue fallback search.
                }
            }

            return null;
        }

        private static IEnumerable<string> GetCandidateUserSecretsIds()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var asm in new[] { Assembly.GetEntryAssembly(), typeof(DbConnections).Assembly })
            {
                if (asm is null)
                {
                    continue;
                }

                foreach (var attr in asm.GetCustomAttributesData())
                {
                    if (!string.Equals(attr.AttributeType.Name, "UserSecretsIdAttribute", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (attr.ConstructorArguments.Count > 0
                        && attr.ConstructorArguments[0].Value is string id
                        && !string.IsNullOrWhiteSpace(id)
                        && seen.Add(id.Trim()))
                    {
                        yield return id.Trim();
                    }
                }
            }

            if (seen.Add(DefaultUserSecretsId))
            {
                yield return DefaultUserSecretsId;
            }
        }

        private static bool TryGetJsonString(JsonElement obj, string propertyName, out string? value)
        {
            if (obj.TryGetProperty(propertyName, out var prop) && prop.ValueKind == JsonValueKind.String)
            {
                var str = prop.GetString();
                if (!string.IsNullOrWhiteSpace(str))
                {
                    value = str;
                    return true;
                }
            }

            value = null;
            return false;
        }
    }
}
