using System.Data;
using Microsoft.Data.SqlClient;

namespace FinSight.Data.Internal;

/// <summary>
/// Small helpers for the ADO.NET + stored procedure + ExecuteReaderAsync style used across the data layer.
/// </summary>
internal static class SqlExtensions
{
    public static SqlCommand StoredProc(this SqlConnection connection, string procName)
    {
        var cmd = connection.CreateCommand();
        cmd.CommandType = CommandType.StoredProcedure;
        cmd.CommandText = procName;
        return cmd;
    }

    public static SqlCommand AddParam(this SqlCommand cmd, string name, object? value)
    {
        cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return cmd;
    }

    public static string GetStringOrEmpty(this SqlDataReader reader, string column)
    {
        var i = reader.GetOrdinal(column);
        return reader.IsDBNull(i) ? string.Empty : reader.GetString(i);
    }

    public static string? GetNullableString(this SqlDataReader reader, string column)
    {
        var i = reader.GetOrdinal(column);
        return reader.IsDBNull(i) ? null : reader.GetString(i);
    }

    public static int GetInt(this SqlDataReader reader, string column) =>
        reader.GetInt32(reader.GetOrdinal(column));

    public static int? GetNullableInt(this SqlDataReader reader, string column)
    {
        var i = reader.GetOrdinal(column);
        return reader.IsDBNull(i) ? null : reader.GetInt32(i);
    }

    public static long GetLong(this SqlDataReader reader, string column) =>
        reader.GetInt64(reader.GetOrdinal(column));

    public static bool GetBool(this SqlDataReader reader, string column) =>
        reader.GetBoolean(reader.GetOrdinal(column));

    public static byte GetByteValue(this SqlDataReader reader, string column) =>
        reader.GetByte(reader.GetOrdinal(column));

    public static byte? GetNullableByte(this SqlDataReader reader, string column)
    {
        var i = reader.GetOrdinal(column);
        return reader.IsDBNull(i) ? null : reader.GetByte(i);
    }

    public static bool HasColumn(this SqlDataReader reader, string column)
    {
        for (var i = 0; i < reader.FieldCount; i++)
        {
            if (string.Equals(reader.GetName(i), column, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static byte[] GetBytes(this SqlDataReader reader, string column) =>
        (byte[])reader[reader.GetOrdinal(column)];

    public static Guid? GetNullableGuid(this SqlDataReader reader, string column)
    {
        var i = reader.GetOrdinal(column);
        return reader.IsDBNull(i) ? null : reader.GetGuid(i);
    }

    public static DateTime GetDateTime(this SqlDataReader reader, string column) =>
        reader.GetDateTime(reader.GetOrdinal(column));

    public static decimal GetDecimal(this SqlDataReader reader, string column) =>
        reader.GetDecimal(reader.GetOrdinal(column));

    public static decimal? GetNullableDecimal(this SqlDataReader reader, string column)
    {
        var i = reader.GetOrdinal(column);
        return reader.IsDBNull(i) ? null : reader.GetDecimal(i);
    }

    public static DateTime? GetNullableDateTime(this SqlDataReader reader, string column)
    {
        var i = reader.GetOrdinal(column);
        return reader.IsDBNull(i) ? null : reader.GetDateTime(i);
    }
}
