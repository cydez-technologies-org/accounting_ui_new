using Microsoft.Data.SqlClient;

var connectionString = "Data Source=166.0.244.78,1433;Initial Catalog=billingDB;User ID=SA;Password=Cydez@123;Encrypt=True;Trust Server Certificate=True;";

using var conn = new SqlConnection(connectionString);
conn.Open();

Console.WriteLine("=== Dealers table columns ===");
using var cmd = new SqlCommand("SELECT COLUMN_NAME, DATA_TYPE, IS_NULLABLE FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Dealers' ORDER BY ORDINAL_POSITION", conn);
using var reader = cmd.ExecuteReader();
while (reader.Read())
{
    Console.WriteLine($"  {reader["COLUMN_NAME"]} ({reader["DATA_TYPE"]}, nullable={reader["IS_NULLABLE"]})");
}
reader.Close();

Console.WriteLine("\n=== EF Migrations applied ===");
using var cmd2 = new SqlCommand("SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId", conn);
using var reader2 = cmd2.ExecuteReader();
while (reader2.Read())
{
    Console.WriteLine($"  {reader2["MigrationId"]}");
}
