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
    }
}
