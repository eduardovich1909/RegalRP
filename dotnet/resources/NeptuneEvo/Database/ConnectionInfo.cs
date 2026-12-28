using LinqToDB.Configuration;
using System;

namespace NeptuneEvo.Database
{
    class ConnectionInfo: IConnectionStringSettings
    {
        public string ConnectionString { get; set; }
        public string Name { get; set; }
        public string ProviderName { get; set; }
        public bool IsGlobal => false;

        public ConnectionInfo(string connectionName, string host, string user, string password, string database)
        {
            this.Name = connectionName;
            this.ProviderName = "MySql.Data.MySqlClient";
            bool local = host == "127.0.0.1" || host == "localhost" || host == "::1";
            this.ConnectionString = new MySql.Data.MySqlClient.MySqlConnectionStringBuilder
            {
                Server = host, Database = database, UserID = user, Password = password,
                SslMode = local ? MySql.Data.MySqlClient.MySqlSslMode.None : MySql.Data.MySqlClient.MySqlSslMode.VerifyFull
            }.ConnectionString;
        }
    }
}
