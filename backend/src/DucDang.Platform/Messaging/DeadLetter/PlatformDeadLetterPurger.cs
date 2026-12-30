using System.Text;
using Npgsql;

namespace DucDang.Platform.Messaging.DeadLetter;

/// <summary>
/// Encoding-safe PostgreSQL <c>wolverine_dead_letters</c> purger preventing PostgreSQL <c>22021</c> errors on
/// arbitrary binary poison bytes while matching mixed-case identifiers (e.g. Firebase UIDs and GUIDs) case-insensitively.
/// </summary>
/// <remarks>
/// Replaces unsafe <c>convert_from(body, 'UTF8')</c> with <c>position(lower(@token) in lower(encode(body, 'escape'))) &gt; 0</c>
/// (Constitution VI.6, FR-059-13).
/// </remarks>
public static class PlatformDeadLetterPurger
{
    /// <summary>Builds the parameterized encoding-safe DELETE SQL statement for <paramref name="schemaName"/>.</summary>
    /// <param name="schemaName">Isolated service PostgreSQL schema name.</param>
    /// <returns>Parameterized SQL command text.</returns>
    public static string BuildDeleteSql(string schemaName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(schemaName);
        if (!schemaName.All(c => char.IsAsciiLetterOrDigit(c) || c == '_'))
        {
            throw new ArgumentException($"Invalid SQL schema identifier '{schemaName}'.", nameof(schemaName));
        }

        return $"""
            DELETE FROM {schemaName}.wolverine_dead_letters
            WHERE body IS NOT NULL
              AND position(lower(@token) in lower(encode(body, 'escape'))) > 0;
            """;
    }

    /// <summary>Deletes all dead-letter rows containing any identifier token safely across binary or UTF-8 payloads.</summary>
    /// <param name="connectionString">Database connection string.</param>
    /// <param name="schemaName">Isolated PostgreSQL schema name.</param>
    /// <param name="tokens">Identifier tokens (user GUIDs, mixed-case Firebase UIDs) to erase.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Total deleted dead-letter rows.</returns>
    public static async Task<int> PurgeTokensAsync(
        string connectionString,
        string schemaName,
        IReadOnlyCollection<string> tokens,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentNullException.ThrowIfNull(tokens);
        var sql = BuildDeleteSql(schemaName);

        var deleted = 0;
        try
        {
            await using var conn = new NpgsqlConnection(connectionString);
            await conn.OpenAsync(ct).ConfigureAwait(false);
            foreach (var token in tokens)
            {
                if (string.IsNullOrWhiteSpace(token))
                {
                    continue;
                }

                await using var cmd = conn.CreateCommand();
                cmd.CommandText = sql;
                cmd.Parameters.AddWithValue("token", token.Trim());
                deleted += await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }
        }
        catch (PostgresException pg) when (pg.SqlState == PostgresErrorCodes.UndefinedTable)
        {
            return 0;
        }

        return deleted;
    }

    /// <summary>In-memory equivalent of PostgreSQL <c>lower(encode(body, 'escape'))</c> matching for deterministic unit testing.</summary>
    /// <param name="rawBytes">Raw payload bytes (may include invalid UTF-8 sequences such as <c>0xFF 0xFE</c>).</param>
    /// <param name="token">Identifier token to match case-insensitively.</param>
    /// <returns><see langword="true"/> when the escaped lowercase text contains <paramref name="token"/>.</returns>
    public static bool MatchesBinaryEscapeToken(ReadOnlySpan<byte> rawBytes, string token)
    {
        if (rawBytes.IsEmpty || string.IsNullOrEmpty(token))
        {
            return false;
        }

        var sb = new StringBuilder(rawBytes.Length);
        foreach (var b in rawBytes)
        {
            if (b is >= 32 and <= 126 && b != '\\')
            {
                sb.Append((char)b);
            }
            else if (b == '\\')
            {
                sb.Append(@"\\");
            }
            else
            {
                sb.Append('\\');
                sb.Append(Convert.ToString(b, 8).PadLeft(3, '0'));
            }
        }

        return sb.ToString().Contains(token, StringComparison.OrdinalIgnoreCase);
    }
}
