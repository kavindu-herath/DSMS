using MySql.Data.MySqlClient;

namespace DSMS.Database
{
    public class DatabaseConnection
    {
        private readonly string connectionString =
            "Server=localhost;Port=3306;" +
            "Database=driving_school_db;" +
            "Uid=root;Pwd=root;";

        public MySqlConnection GetConnection()
        {
            return new MySqlConnection(connectionString);
        }
    }
}