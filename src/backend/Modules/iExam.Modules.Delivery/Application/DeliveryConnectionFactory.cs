using Microsoft.Data.SqlClient;

namespace iExam.Modules.Delivery.Application;

/// <summary>Creates raw SQL connections for the Dapper-based delivery hot path.</summary>
public sealed class DeliveryConnectionFactory(string connectionString)
{
    public SqlConnection Create() => new(connectionString);
}
