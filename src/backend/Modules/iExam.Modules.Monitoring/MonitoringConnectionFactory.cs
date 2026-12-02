using Microsoft.Data.SqlClient;

namespace iExam.Modules.Monitoring;

public sealed class MonitoringConnectionFactory(string connectionString)
{
    public SqlConnection Create() => new(connectionString);
}
