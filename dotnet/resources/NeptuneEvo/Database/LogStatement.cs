using System;
using MySqlConnector;

namespace NeptuneEvo.Database
{
    public sealed class LogStatement
    {
        private readonly string sql;
        private readonly object[] values;
        public LogStatement(string staticSql, params object[] data)
        {
            sql = staticSql;
            values = (object[])data.Clone();
        }
        public MySqlCommand CreateCommand()
        {
            var command = new MySqlCommand(sql);
            for (int i = 0; i < values.Length; i++)
                command.Parameters.AddWithValue("@p" + i, values[i] ?? DBNull.Value);
            return command;
        }
        // Protect fixed-size log columns from untrusted client strings, including
        // Unicode surrogate pairs; values are still sent through DB parameters.
        public static string Text(string value, int max)
        {
            value = value ?? "";
            if (value.Length <= max) return value;
            int length = max;
            if (length > 0 && char.IsHighSurrogate(value[length - 1])) length--;
            return value.Substring(0, length);
        }
        public static LogStatement ClientError(DateTime time, string path, string callback, string message) =>
            new LogStatement("INSERT INTO `client_tc` (`time`,`path`,`callback`,`message`) VALUES (@p0,@p1,@p2,@p3)",
                time, Text(path,50), Text(callback,100), Text(message,1000));
    }
}
