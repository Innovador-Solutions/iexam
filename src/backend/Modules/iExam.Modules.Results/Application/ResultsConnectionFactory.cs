using Microsoft.Data.SqlClient;

namespace iExam.Modules.Results.Application;

public sealed class ResultsConnectionFactory(string connectionString)
{
    public SqlConnection Create() => new(connectionString);
}
