using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Languages;
using NzbDrone.Core.LanguageSlots;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.Movies;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.LanguageSlotsTests
{
    [TestFixture]
    public class LanguageSlotStatusServiceFixture : CoreTest<LanguageSlotStatusService>
    {
        private List<Movie> _movies;
        private List<MovieFile> _files;

        [SetUp]
        public void Setup()
        {
            _movies = new List<Movie>();
            _files = new List<MovieFile>();

            Mocker.GetMock<IMovieRepository>()
                  .Setup(s => s.GetWithWantedLanguages())
                  .Returns(() => _movies.Where(m => m.WantedLanguages.Any()).ToList());

            Mocker.GetMock<IMediaFileRepository>()
                  .Setup(s => s.GetFilesByMovies(It.IsAny<IEnumerable<int>>()))
                  .Returns<IEnumerable<int>>(ids => _files.Where(f => ids.Contains(f.MovieId)).ToList());
        }

        private Movie GivenMovie(int id, params Language[] wanted)
        {
            var movie = new Movie
            {
                Id = id,
                QualityProfileId = 1,
                MovieMetadata = new MovieMetadata { OriginalLanguage = Language.English },
                WantedLanguages = wanted.ToList()
            };

            _movies.Add(movie);

            return movie;
        }

        private MovieFile GivenFile(Movie movie, int id, Quality quality, params Language[] languages)
        {
            var file = new MovieFile { Id = id, MovieId = movie.Id, Quality = new QualityModel(quality), Languages = languages.ToList() };

            _files.Add(file);

            if (movie.MovieFileId == 0)
            {
                movie.MovieFileId = id;
            }

            return file;
        }

        [Test]
        public void should_return_null_status_for_single_language_movie()
        {
            var movie = GivenMovie(1, Language.English);

            Subject.GetStatus(movie, new List<MovieFile>()).Should().BeNull();
        }

        [Test]
        public void should_return_filled_and_missing_languages()
        {
            var movie = GivenMovie(1, Language.English, Language.Danish, Language.German);
            GivenFile(movie, 1, Quality.Bluray1080p, Language.English, Language.Danish);

            var status = Subject.GetStatus(movie, _files);

            status.Filled.Should().Equal(Language.English, Language.Danish);
            status.Missing.Should().Equal(Language.German);
        }

        [Test]
        public void should_return_status_only_for_multi_language_movies()
        {
            var single = GivenMovie(1, Language.English);
            var multi = GivenMovie(2, Language.English, Language.Danish);
            GivenFile(single, 1, Quality.Bluray1080p, Language.English);
            GivenFile(multi, 2, Quality.Bluray1080p, Language.English);

            var status = Subject.GetStatus(_movies);

            status.Keys.Should().Equal(2);
            status[2].Missing.Should().Equal(Language.Danish);
        }

        [Test]
        public void should_return_movies_with_missing_slots()
        {
            var complete = GivenMovie(1, Language.English, Language.Danish);
            GivenFile(complete, 1, Quality.Bluray1080p, Language.English);
            GivenFile(complete, 2, Quality.Bluray1080p, Language.Danish);

            var missing = GivenMovie(2, Language.English, Language.Danish);
            GivenFile(missing, 3, Quality.Bluray1080p, Language.English);

            GivenMovie(3, Language.English, Language.Danish);

            Subject.GetMovieIdsWithMissingSlots().Should().Equal(2);
        }

        [Test]
        public void should_return_cutoff_unmet_when_a_slot_is_below_cutoff()
        {
            var movie = GivenMovie(1, Language.English, Language.Danish);
            GivenFile(movie, 1, Quality.Bluray1080p, Language.English);
            GivenFile(movie, 2, Quality.HDTV720p, Language.Danish);

            var result = Subject.GetCutoffUnmet(new List<QualitiesBelowCutoff> { new QualitiesBelowCutoff(1, new[] { Quality.HDTV720p.Id }) });

            result.MovieIds.Should().Equal(1);
            result.CutoffUnmetMovieIds.Should().Equal(1);
        }

        [Test]
        public void should_not_return_cutoff_unmet_when_a_better_file_fills_the_slot()
        {
            var movie = GivenMovie(1, Language.English, Language.Danish);
            GivenFile(movie, 1, Quality.Bluray1080p, Language.English, Language.Danish);
            GivenFile(movie, 2, Quality.HDTV720p, Language.Danish);

            var result = Subject.GetCutoffUnmet(new List<QualitiesBelowCutoff> { new QualitiesBelowCutoff(1, new[] { Quality.HDTV720p.Id }) });

            result.MovieIds.Should().Equal(1);
            result.CutoffUnmetMovieIds.Should().BeEmpty();
        }
    }
}
