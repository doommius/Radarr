using System;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Datastore.Migration;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.Datastore.Migration
{
    [TestFixture]
    public class add_movie_wanted_languagesFixture : MigrationTest<add_movie_wanted_languages>
    {
        [Test]
        public void should_add_empty_wanted_languages_to_existing_movies()
        {
            var db = WithMigrationTestDb(c =>
            {
                c.Insert.IntoTable("Movies").Row(new
                {
                    MovieMetadataId = 1,
                    Monitored = true,
                    MinimumAvailability = 3,
                    QualityProfileId = 1,
                    MovieFileId = 0,
                    Path = "/movies/Movie (2020)",
                    Added = DateTime.UtcNow,
                    Tags = "[]"
                });
            });

            var movies = db.Query("SELECT \"WantedLanguages\" FROM \"Movies\"");

            movies.Should().HaveCount(1);
            movies.First()["WantedLanguages"].Should().Be("[]");
        }

        [Test]
        public void should_add_wikidata_id_from_migration_244()
        {
            var db = WithMigrationTestDb();

            db.Invoking(d => d.Query("SELECT \"WikidataId\" FROM \"MovieMetadata\"")).Should().NotThrow();
        }

        [Test]
        public void should_repair_database_that_applied_wanted_languages_as_migration_244()
        {
            var db = WithMigrationTestDb(c =>
            {
                c.Delete.Column("WikidataId").FromTable("MovieMetadata");
                c.Alter.Table("Movies").AddColumn("WantedLanguages").AsString().WithDefaultValue("[]");

                c.Insert.IntoTable("Movies").Row(new
                {
                    MovieMetadataId = 1,
                    Monitored = true,
                    MinimumAvailability = 3,
                    QualityProfileId = 1,
                    MovieFileId = 0,
                    Path = "/movies/Movie (2020)",
                    Added = DateTime.UtcNow,
                    Tags = "[]",
                    WantedLanguages = "[1,2]"
                });
            });

            var movies = db.Query("SELECT \"WantedLanguages\" FROM \"Movies\"");

            db.Invoking(d => d.Query("SELECT \"WikidataId\" FROM \"MovieMetadata\"")).Should().NotThrow();
            movies.Should().HaveCount(1);
            movies.First()["WantedLanguages"].Should().Be("[1,2]");
        }
    }
}
