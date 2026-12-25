using System;
using System.Data;
using FluentMigrator;
using NzbDrone.Core.Datastore.Migration.Framework;

namespace NzbDrone.Core.Datastore.Migration
{
    [Migration(245)]
    public class add_movie_wanted_languages : NzbDroneMigrationBase
    {
        protected override void MainDbUpgrade()
        {
            // Earlier builds of the language slots branch shipped this migration as 244. Databases
            // that ran it already have Movies.WantedLanguages, and upstream's own 244
            // (MovieMetadata.WikidataId) was skipped for them because 244 was already recorded.
            // Check at run time and add only the columns that are missing.
            IfDatabase(ProcessorIdConstants.SQLite).Execute.WithConnection((conn, tran) => AddMissingColumns(conn, tran, false));
            IfDatabase(ProcessorIdConstants.PostgreSQL).Execute.WithConnection((conn, tran) => AddMissingColumns(conn, tran, true));
        }

        private static void AddMissingColumns(IDbConnection conn, IDbTransaction tran, bool postgres)
        {
            if (!ColumnExists(conn, tran, postgres, "MovieMetadata", "WikidataId"))
            {
                ExecuteSql(conn, tran, "ALTER TABLE \"MovieMetadata\" ADD COLUMN \"WikidataId\" TEXT");
            }

            if (!ColumnExists(conn, tran, postgres, "Movies", "WantedLanguages"))
            {
                ExecuteSql(conn, tran, "ALTER TABLE \"Movies\" ADD COLUMN \"WantedLanguages\" TEXT NOT NULL DEFAULT '[]'");
            }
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
