
using Microsoft.Data.SqlClient;

namespace FinalProjectFleetLink
{
    public class DbConnections
    {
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
    }
}
