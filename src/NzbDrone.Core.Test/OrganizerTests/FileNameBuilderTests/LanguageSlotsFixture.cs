using System.Collections.Generic;
using System.Linq;
using FizzWare.NBuilder;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.CustomFormats;
using NzbDrone.Core.Languages;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.Movies;
using NzbDrone.Core.Organizer;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.OrganizerTests.FileNameBuilderTests
{
    [TestFixture]
    public class LanguageSlotsFixture : CoreTest<FileNameBuilder>
    {
        private Movie _movie;
        private MovieFile _movieFile;
        private NamingConfig _namingConfig;

        [SetUp]
        public void Setup()
        {
            _movie = Builder<Movie>
                    .CreateNew()
                    .With(s => s.Title = "Movie Title")
                    .With(s => s.Year = 2024)
                    .Build();

            _movie.MovieMetadata.Value.OriginalLanguage = Language.English;
            _movie.WantedLanguages = new List<Language> { Language.English, Language.Danish };

            _namingConfig = NamingConfig.Default;
            _namingConfig.RenameMovies = true;
            _namingConfig.StandardMovieFormat = "{Movie Title} ({Release Year}) {Quality Full}";

            Mocker.GetMock<INamingConfigService>()
                  .Setup(c => c.GetConfig()).Returns(_namingConfig);

            _movieFile = new MovieFile
            {
                Quality = new QualityModel(Quality.HDTV720p),
                ReleaseGroup = "GRP",
                Languages = new List<Language> { Language.Danish }
            };

            Mocker.GetMock<IQualityDefinitionService>()
                .Setup(v => v.Get(Moq.It.IsAny<Quality>()))
                .Returns<Quality>(v => Quality.DefaultQualityDefinitions.First(c => c.Quality == v));

            Mocker.GetMock<ICustomFormatService>()
                  .Setup(v => v.All())
                  .Returns(new List<CustomFormat>());
        }

        [Test]
        public void should_append_language_slots_for_multi_language_movie()
        {
            Subject.BuildFileName(_movie, _movieFile).Should().Be("Movie Title (2024) HDTV-720p [DA]");
        }

        [Test]
        public void should_append_all_filled_slots_for_multi_language_file()
        {
            _movieFile.Languages = new List<Language> { Language.English, Language.Danish };

            Subject.BuildFileName(_movie, _movieFile).Should().Be("Movie Title (2024) HDTV-720p [EN+DA]");
        }

        [Test]
        public void should_give_distinct_names_to_files_for_different_slots()
        {
            var danish = Subject.BuildFileName(_movie, _movieFile);

            _movieFile.Languages = new List<Language> { Language.English };
            var english = Subject.BuildFileName(_movie, _movieFile);

            danish.Should().NotBe(english);
        }

        [Test]
        public void should_use_language_slots_token_position_when_present()
        {
            _namingConfig.StandardMovieFormat = "{Movie Title} {Language Slots} ({Release Year}) {Quality Full}";

            Subject.BuildFileName(_movie, _movieFile).Should().Be("Movie Title [DA] (2024) HDTV-720p");
        }

        [Test]
        public void should_not_append_for_single_language_movie()
        {
            _movie.WantedLanguages = new List<Language> { Language.English };

            Subject.BuildFileName(_movie, _movieFile).Should().Be("Movie Title (2024) HDTV-720p");
        }

        [Test]
        public void should_render_empty_language_slots_token_for_single_language_movie()
        {
            _movie.WantedLanguages = new List<Language>();
            _namingConfig.StandardMovieFormat = "{Movie Title} {Language Slots} ({Release Year}) {Quality Full}";

            Subject.BuildFileName(_movie, _movieFile).Should().Be("Movie Title (2024) HDTV-720p");
        }

        [TestCase("{Movie Title} ({Release Year}) {Quality Full}-{Release Group}", "Movie Title (2024) HDTV-720p [DA]-GRP")]
        [TestCase("{Movie Title} ({Release Year}) {Quality Full}{-Release Group}", "Movie Title (2024) HDTV-720p [DA]-GRP")]
        [TestCase("{Movie Title} ({Release Year}) {Quality Full} {[Release Group]}", "Movie Title (2024) HDTV-720p [DA] [GRP]")]
        [TestCase("{Movie.Title}.{Release.Year}.{Quality.Full}-{Release Group}", "Movie.Title.2024.HDTV-720p [DA]-GRP")]
        public void should_put_language_slots_before_a_trailing_release_group(string format, string expected)
        {
            _namingConfig.StandardMovieFormat = format;

            Subject.BuildFileName(_movie, _movieFile).Should().Be(expected);
        }

        [TestCase("{Movie Title} ({Release Year}) {Quality Full}-{Release Group}")]
        [TestCase("{Movie Title} ({Release Year}) {Quality Full}{-Release Group}")]
        public void should_parse_release_group_not_language_slots_from_built_name(string format)
        {
            _namingConfig.StandardMovieFormat = format;

            var name = Subject.BuildFileName(_movie, _movieFile);

            NzbDrone.Core.Parser.ReleaseGroupParser.ParseReleaseGroup(name).Should().Be("GRP");
        }

        [Test]
        public void should_not_add_empty_language_slots_when_file_fills_no_slot()
        {
            _movieFile.Languages = new List<Language> { Language.German };
            _namingConfig.StandardMovieFormat = "{Movie Title} ({Release Year}) {Quality Full}{-Release Group}";

            Subject.BuildFileName(_movie, _movieFile).Should().Be("Movie Title (2024) HDTV-720p-GRP");
        }
    }
}
