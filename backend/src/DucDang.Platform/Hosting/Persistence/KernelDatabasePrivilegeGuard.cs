using DucDang.Platform.Primitives.Application.Configuration;
using DucDang.Platform.Hosting.Configuration;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace DucDang.Platform.Hosting.Persistence;

internal sealed record DatabaseRolePrivilegeSnapshot(
    bool IsSuperuser,
    bool CanBypassRls,
    bool HasCreateOnDatabaseOrPublic,
    IReadOnlyList<string> AccessibleSiblingSchemas,
    bool CanCreateRole = false,
    bool HasCreateOnOwnSchema = false);

/// <summary>
/// PostgreSQL runtime least-privilege verification guard (<see cref="IDatabasePrivilegeGuard"/>).
/// Blocks Staging/Production startup if the application database role is superuser, can bypass RLS,
/// holds <c>CREATE</c> on the database or <c>public</c>, or has privileges on sibling microservice schemas.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class KernelDatabasePrivilegeGuard : IDatabasePrivilegeGuard
{
    private readonly IHostEnvironment _environment;
    private readonly Func<string, string, CancellationToken, Task<DatabaseRolePrivilegeSnapshot>> _queryPrivileges;

    /// <summary>Kernel Database Privilege Guard.</summary>
    /// <param name="environment">environment.</param>
    public KernelDatabasePrivilegeGuard(IHostEnvironment environment)
        : this(environment, queryPrivileges: null)
    {
    }

    internal KernelDatabasePrivilegeGuard(
        IHostEnvironment environment,
        Func<string, string, CancellationToken, Task<DatabaseRolePrivilegeSnapshot>>? queryPrivileges)
    {
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
        _queryPrivileges = queryPrivileges ?? QueryPostgresPrivilegesAsync;
    }

    /// <inheritdoc />
    public async Task VerifyRuntimePrivilegesAsync(
        string connectionString,
        string expectedSchema,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedSchema);

        if (KernelSecretResolver.IsDevelopmentOrTest(_environment))
        {
            return;
        }

        var snapshot = await _queryPrivileges(connectionString, expectedSchema, ct).ConfigureAwait(false);
        var violations = new List<string>();

        if (snapshot.IsSuperuser)
        {
            violations.Add("role holds SUPERUSER (rolsuper)");
        }

        if (snapshot.CanBypassRls)
        {
            violations.Add("role holds BYPASSRLS (rolbypassrls)");
        }

        if (snapshot.CanCreateRole)
        {
            violations.Add("role holds CREATEROLE (rolcreaterole)");
        }

        if (snapshot.HasCreateOnDatabaseOrPublic)
        {
            violations.Add("role holds CREATE privilege on current database or schema 'public'");
        }

        if (snapshot.HasCreateOnOwnSchema)
        {
            violations.Add($"role holds CREATE privilege on own schema '{expectedSchema}'");
        }

        if (snapshot.AccessibleSiblingSchemas.Count > 0)
        {
            violations.Add(
                $"role holds privileges on sibling schemas outside '{expectedSchema}': {string.Join(", ", snapshot.AccessibleSiblingSchemas)}");
        }

        if (violations.Count > 0)
        {
            throw new InvalidOperationException(
                $"Runtime database role failed least-privilege isolation verification for schema '{expectedSchema}' in '{_environment.EnvironmentName}': {string.Join("; ", violations)}.");
        }
    }

    private static async Task<DatabaseRolePrivilegeSnapshot> QueryPostgresPrivilegesAsync(
        string connectionString,
        string expectedSchema,
        CancellationToken ct)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);

        bool isSuperuser = false;
        bool canBypassRls = false;
        bool hasCreate = false;
        bool canCreateRole = false;
        bool hasCreateOnOwnSchema = false;

        await using (var roleCmd = new NpgsqlCommand(
            """
            SELECT r.rolsuper,
                   r.rolbypassrls,
                   (has_database_privilege(current_user, current_database(), 'CREATE')
                    OR COALESCE(has_schema_privilege(current_user, 'public', 'CREATE'), false)),
                   r.rolcreaterole,
                   COALESCE(has_schema_privilege(current_user, @expectedSchema, 'CREATE'), false)
            FROM pg_roles r
            WHERE r.rolname = current_user;
            """,
            conn))
        {
            roleCmd.Parameters.AddWithValue("expectedSchema", expectedSchema);
            await using var reader = await roleCmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            if (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                isSuperuser = reader.GetBoolean(0);
                canBypassRls = reader.GetBoolean(1);
                hasCreate = reader.GetBoolean(2);
                canCreateRole = reader.GetBoolean(3);
                hasCreateOnOwnSchema = reader.GetBoolean(4);
            }
        }

        var siblings = new List<string>();
        await using (var schemaCmd = new NpgsqlCommand(
            """
            SELECT schema_name
            FROM information_schema.schemata
            WHERE schema_name NOT IN ('pg_catalog', 'information_schema', 'public')
              AND schema_name NOT LIKE 'pg_toast%'
              AND schema_name NOT LIKE 'pg_temp%'
              AND lower(schema_name) <> lower(@expectedSchema)
              AND (has_schema_privilege(current_user, schema_name, 'USAGE')
                   OR has_schema_privilege(current_user, schema_name, 'CREATE'));
            """,
            conn))
        {
            schemaCmd.Parameters.AddWithValue("expectedSchema", expectedSchema);
            await using var reader = await schemaCmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                siblings.Add(reader.GetString(0));
            }
        }

        return new DatabaseRolePrivilegeSnapshot(
            isSuperuser,
            canBypassRls,
            hasCreate,
            siblings,
            canCreateRole,
            hasCreateOnOwnSchema);
    }
}
