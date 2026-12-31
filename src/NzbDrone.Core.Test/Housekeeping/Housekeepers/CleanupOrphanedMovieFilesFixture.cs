using System.Collections.Generic;
using System.Linq;
using FizzWare.NBuilder;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Housekeeping.Housekeepers;
using NzbDrone.Core.Languages;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.Movies;
using NzbDrone.Core.Profiles.Qualities;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.Housekeeping.Housekeepers
{
    [TestFixture]
    public class CleanupOrphanedMovieFilesFixture : DbTest<CleanupOrphanedMovieFiles, MovieFile>
    {
        [Test]
        public void should_delete_orphaned_episode_files()
        {
            var movieFile = Builder<MovieFile>.CreateNew()
                                                  .With(h => h.Quality = new QualityModel())
                                                  .With(h => h.Languages = new List<Language> { Language.English })
                                                  .BuildNew();

            Db.Insert(movieFile);
            Subject.Clean();
            AllStoredModels.Should().BeEmpty();
        }

        [Test]
        public void should_not_delete_unorphaned_movie_files()
        {
            var movieFiles = Builder<MovieFile>.CreateListOfSize(2)
                                                   .All()
                                                   .With(h => h.Quality = new QualityModel())
                                                   .With(h => h.Languages = new List<Language> { Language.English })
                                                   .BuildListOfNew();

            Db.InsertMany(movieFiles);

            var movie = Builder<Movie>.CreateNew()
                                          .With(e => e.MovieFileId = movieFiles.First().Id)
                                          .BuildNew();

            Db.Insert(movie);

            Subject.Clean();
            AllStoredModels.Should().HaveCount(1);
            Db.All<Movie>().Should().Contain(e => e.MovieFileId == AllStoredModels.First().Id);
        }

        private Movie GivenMovieWithFiles(List<Language> wantedLanguages, out List<MovieFile> movieFiles)
        {
            Mocker.SetConstant<IMovieRepository>(Mocker.Resolve<MovieRepository>());

            var profile = Builder<QualityProfile>.CreateNew()
                                                 .With(p => p.Items = Qualities.QualityFixture.GetDefaultQualities())
                                                 .BuildNew();
            Db.Insert(profile);

            var metadata = Builder<MovieMetadata>.CreateNew().BuildNew();
            Db.Insert(metadata);

            var movie = Builder<Movie>.CreateNew()
                                      .With(m => m.MovieMetadataId = metadata.Id)
                                      .With(m => m.QualityProfileId = profile.Id)
                                      .With(m => m.WantedLanguages = wantedLanguages)
                                      .BuildNew();
            Db.Insert(movie);

            movieFiles = Builder<MovieFile>.CreateListOfSize(2)
                                           .All()
                                           .With(h => h.MovieId = movie.Id)
                                           .With(h => h.Quality = new QualityModel())
                                           .With(h => h.Languages = new List<Language> { Language.English })
                                           .BuildListOfNew();

            Db.InsertMany(movieFiles);

            movie.MovieFileId = movieFiles.First().Id;
            Db.Update(movie);

            return movie;
        }

        [Test]
        public void should_keep_additional_language_files_of_movie_with_several_wanted_languages()
        {
            GivenMovieWithFiles(new List<Language> { Language.English, Language.Danish }, out var movieFiles);

            Subject.Clean();

            AllStoredModels.Should().HaveCount(2);
        }

        [Test]
        public void should_delete_files_not_linked_as_primary_file_of_single_language_movie()
        {
            GivenMovieWithFiles(new List<Language> { Language.English }, out var movieFiles);

            Subject.Clean();

            AllStoredModels.Should().HaveCount(1);
            AllStoredModels.Single().Id.Should().Be(movieFiles.First().Id);
        }

        [Test]
        public void should_delete_orphaned_files_of_other_movies_when_a_movie_has_several_wanted_languages()
        {
            GivenMovieWithFiles(new List<Language> { Language.English, Language.Danish }, out var movieFiles);

            var orphan = Builder<MovieFile>.CreateNew()
                                           .With(h => h.MovieId = 999)
                                           .With(h => h.Quality = new QualityModel())
                                           .With(h => h.Languages = new List<Language> { Language.English })
                                           .BuildNew();
            Db.Insert(orphan);

            Subject.Clean();

            AllStoredModels.Should().HaveCount(2);
            AllStoredModels.Should().NotContain(f => f.Id == orphan.Id);
        }
    }
}
