using System;
using System.Data;
using FluentMigrator;
using NzbDrone.Core.Datastore.Migration.Framework;

namespace NzbDrone.Core.Datastore.Migration
{
    [Migration(246)]
    public class add_movie_wanted_languages : NzbDroneMigrationBase
    {
        protected override void MainDbUpgrade()
        {
            // Earlier builds of the language slots branch shipped this migration as 244 and later as
            // 245. Databases that ran one of them already have Movies.WantedLanguages, and upstream's
            // own 244 (MovieMetadata.WikidataId) or 245 (OidcLogouts) was skipped for them because
            // that version was already recorded.
            // Check at run time and add only what is missing.
            IfDatabase(ProcessorIdConstants.SQLite).Execute.WithConnection((conn, tran) => AddMissingSchema(conn, tran, false));
            IfDatabase(ProcessorIdConstants.PostgreSQL).Execute.WithConnection((conn, tran) => AddMissingSchema(conn, tran, true));
        }

        private static void AddMissingSchema(IDbConnection conn, IDbTransaction tran, bool postgres)
        {
            if (!ColumnExists(conn, tran, postgres, "MovieMetadata", "WikidataId"))
            {
                ExecuteSql(conn, tran, "ALTER TABLE \"MovieMetadata\" ADD COLUMN \"WikidataId\" TEXT");
            }

            if (!ColumnExists(conn, tran, postgres, "Movies", "WantedLanguages"))
            {
                ExecuteSql(conn, tran, "ALTER TABLE \"Movies\" ADD COLUMN \"WantedLanguages\" TEXT NOT NULL DEFAULT '[]'");
            }

            if (!TableExists(conn, tran, postgres, "OidcLogouts"))
            {
                ExecuteSql(conn, tran, postgres
                    ? "CREATE TABLE \"OidcLogouts\" (\"Id\" integer NOT NULL GENERATED ALWAYS AS IDENTITY, \"SessionId\" text, \"Subject\" text, \"Timestamp\" timestamptz NOT NULL, CONSTRAINT \"PK_OidcLogouts\" PRIMARY KEY (\"Id\"))"
                    : "CREATE TABLE \"OidcLogouts\" (\"Id\" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, \"SessionId\" TEXT, \"Subject\" TEXT, \"Timestamp\" DATETIME NOT NULL)");
            }
        }

        private static bool TableExists(IDbConnection conn, IDbTransaction tran, bool postgres, string table)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tran;
            cmd.CommandText = postgres
                ? $"SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = current_schema() AND table_name = '{table}'"
                : $"SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = '{table}'";

            return Convert.ToInt64(cmd.ExecuteScalar()) > 0;
        }

        private static bool ColumnExists(IDbConnection conn, IDbTransaction tran, bool postgres, string table, string column)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tran;
            cmd.CommandText = postgres
                ? $"SELECT COUNT(*) FROM information_schema.columns WHERE table_schema = current_schema() AND table_name = '{table}' AND column_name = '{column}'"
                : $"SELECT COUNT(*) FROM pragma_table_info('{table}') WHERE name = '{column}'";

            return Convert.ToInt64(cmd.ExecuteScalar()) > 0;
        }

        private static void ExecuteSql(IDbConnection conn, IDbTransaction tran, string sql)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tran;
            cmd.CommandText = sql;
            cmd.ExecuteNonQuery();
        }
    }
}
