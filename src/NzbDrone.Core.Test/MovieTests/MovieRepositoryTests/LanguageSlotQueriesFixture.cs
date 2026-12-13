using System.Collections.Generic;
using System.Linq;
using FizzWare.NBuilder;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.CustomFormats;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Languages;
using NzbDrone.Core.LanguageSlots;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.Movies;
using NzbDrone.Core.Profiles.Qualities;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.CustomFormats;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.MovieTests.MovieRepositoryTests
{
    [TestFixture]
    public class LanguageSlotQueriesFixture : DbTest<MovieRepository, Movie>
    {
        private QualityProfile _profile;
        private Movie _single;
        private Movie _multi;
        private MovieFile _multiPrimary;
        private MovieFile _multiAdditional;
        private int _tmdbId;

        [SetUp]
        public void Setup()
        {
            var profileRepository = Mocker.Resolve<QualityProfileRepository>();
            Mocker.SetConstant<IQualityProfileRepository>(profileRepository);

            Mocker.GetMock<ICustomFormatService>()
                  .Setup(x => x.All())
                  .Returns(new List<CustomFormat>());

            _profile = profileRepository.Insert(new QualityProfile
            {
                Items = Qualities.QualityFixture.GetDefaultQualities(),
                FormatItems = CustomFormatsTestHelpers.GetDefaultFormatItems(),
                Cutoff = Quality.Bluray1080p.Id,
                Name = "TestProfile"
            });

            _single = GivenMovie(new List<Language>());
            _multi = GivenMovie(new List<Language> { Language.English, Language.Danish });

            var singleFile = GivenFile(_single, Quality.Bluray1080p);
            _multiPrimary = GivenFile(_multi, Quality.HDTV720p);
            _multiAdditional = GivenFile(_multi, Quality.Bluray1080p);

            _single.MovieFileId = singleFile.Id;
            _multi.MovieFileId = _multiPrimary.Id;
            Subject.UpdateMany(new List<Movie> { _single, _multi });
        }

        private Movie GivenMovie(List<Language> wantedLanguages)
        {
            var metadata = Builder<MovieMetadata>.CreateNew()
                                                 .With(m => m.Year = 2020)
                                                 .With(m => m.TmdbId = ++_tmdbId)
                                                 .BuildNew();
            Db.Insert(metadata);

            var movie = Builder<Movie>.CreateNew()
                                      .With(m => m.MovieMetadataId = metadata.Id)
                                      .With(m => m.QualityProfileId = _profile.Id)
                                      .With(m => m.MovieFileId = 0)
                                      .With(m => m.WantedLanguages = wantedLanguages)
                                      .BuildNew();

            return Subject.Insert(movie);
        }

        private MovieFile GivenFile(Movie movie, Quality quality)
        {
            var file = Builder<MovieFile>.CreateNew()
                                         .With(f => f.MovieId = movie.Id)
                                         .With(f => f.Quality = new QualityModel(quality))
                                         .With(f => f.Languages = new List<Language> { Language.English })
                                         .BuildNew();

            return Db.Insert(file);
        }

        private PagingSpec<Movie> Paging()
        {
            return new PagingSpec<Movie> { Page = 1, PageSize = 10, SortKey = "Id", SortDirection = SortDirection.Ascending };
        }

        [Test]
        public void should_load_primary_file_for_movie_with_several_files()
        {
            Subject.Get(_multi.Id).MovieFile.Id.Should().Be(_multiPrimary.Id);
            Subject.All().Single(m => m.Id == _multi.Id).MovieFile.Id.Should().Be(_multiPrimary.Id);
        }

        [Test]
        public void should_store_and_load_wanted_languages()
        {
            Subject.Get(_multi.Id).WantedLanguages.Should().Equal(Language.English, Language.Danish);
            Subject.Get(_single.Id).WantedLanguages.Should().BeEmpty();
        }

        [Test]
        public void should_return_movies_with_wanted_languages()
        {
            Subject.GetWithWantedLanguages().Select(m => m.Id).Should().Equal(_multi.Id);
        }

        [Test]
        public void should_include_movies_with_missing_language_slots_in_missing()
        {
            Subject.MoviesWithoutFiles(Paging()).Records.Should().BeEmpty();
            Subject.MoviesWithoutFiles(Paging(), new List<int> { _multi.Id }).Records.Select(m => m.Id).Should().Equal(_multi.Id);
        }

        [Test]
        public void should_check_cutoff_per_language_slot_for_multi_language_movies()
        {
            var belowCutoff = new List<QualitiesBelowCutoff> { new QualitiesBelowCutoff(_profile.Id, new[] { Quality.HDTV720p.Id }) };

            // Primary file is below cutoff, but per language slot it is not
            Subject.MoviesWhereCutoffUnmet(Paging(), belowCutoff).Records.Select(m => m.Id).Should().Equal(_multi.Id);
            Subject.MoviesWhereCutoffUnmet(Paging(), belowCutoff, new LanguageSlotCutoff { MovieIds = new List<int> { _multi.Id } }).Records.Should().BeEmpty();

            Subject.MoviesWhereCutoffUnmet(Paging(), belowCutoff, new LanguageSlotCutoff { MovieIds = new List<int> { _multi.Id }, CutoffUnmetMovieIds = new List<int> { _multi.Id } })
                   .Records.Select(m => m.Id).Should().Equal(_multi.Id);
        }
    }
}
