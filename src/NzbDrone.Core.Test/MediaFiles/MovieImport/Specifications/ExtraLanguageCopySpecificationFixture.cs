using System.Collections.Generic;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Languages;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.MediaFiles.MovieImport;
using NzbDrone.Core.MediaFiles.MovieImport.Specifications;
using NzbDrone.Core.Movies;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.MediaFiles.MovieImport.Specifications
{
    [TestFixture]
    public class ExtraLanguageCopySpecificationFixture : CoreTest<ExtraLanguageCopySpecification>
    {
        private Movie _movie;
        private LocalMovie _localMovie;

        [SetUp]
        public void Setup()
        {
            _movie = new Movie
            {
                Id = 1,
                Path = @"C:\Movies\Movie (2020)".AsOsAgnostic(),
                MovieMetadata = new MovieMetadata { OriginalLanguage = Language.English },
                MovieFileId = 1,
                MovieFile = new MovieFile { Id = 1, Quality = new QualityModel(Quality.Bluray1080p), Languages = new List<Language> { Language.English } }
            };

            _localMovie = new LocalMovie
            {
                Movie = _movie,
                ExistingFile = true,
                Path = @"C:\Movies\Movie (2020)\Movie (2020) Bluray-1080p [DA].mkv".AsOsAgnostic(),
                Languages = new List<Language> { Language.Danish },
                Quality = new QualityModel(Quality.Bluray1080p)
            };
        }

        [Test]
        public void should_reject_tagged_copy_missing_the_language_of_the_movie_file()
        {
            var decision = Subject.IsSatisfiedBy(_localMovie, null);

            decision.Accepted.Should().BeFalse();
            decision.Reason.Should().Be(ImportRejectionReason.ExtraLanguageCopy);
        }

        [Test]
        public void should_accept_new_downloads()
        {
            _localMovie.ExistingFile = false;

            Subject.IsSatisfiedBy(_localMovie, null).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_accept_when_movie_keeps_a_file_per_language()
        {
            _movie.WantedLanguages = new List<Language> { Language.English, Language.Danish };

            Subject.IsSatisfiedBy(_localMovie, null).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_accept_untagged_files()
        {
            _localMovie.Path = @"C:\Movies\Movie (2020)\Movie (2020) Bluray-1080p.mkv".AsOsAgnostic();

            Subject.IsSatisfiedBy(_localMovie, null).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_accept_when_movie_has_no_file()
        {
            _movie.MovieFileId = 0;
            _movie.MovieFile = null;

            Subject.IsSatisfiedBy(_localMovie, null).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_accept_tagged_copy_that_contains_the_language_of_the_movie_file()
        {
            _localMovie.Path = @"C:\Movies\Movie (2020)\Movie (2020) Bluray-1080p [EN+DA].mkv".AsOsAgnostic();
            _localMovie.Languages = new List<Language> { Language.English, Language.Danish };

            Subject.IsSatisfiedBy(_localMovie, null).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_accept_file_with_the_remaining_wanted_language()
        {
            _movie.WantedLanguages = new List<Language> { Language.Danish };
            _movie.MovieFile.Languages = new List<Language> { Language.English };

            Subject.IsSatisfiedBy(_localMovie, null).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_reject_copy_missing_the_remaining_wanted_language()
        {
            _movie.WantedLanguages = new List<Language> { Language.English };
            _movie.MovieFile.Languages = new List<Language> { Language.English, Language.Danish };

            Subject.IsSatisfiedBy(_localMovie, null).Accepted.Should().BeFalse();
        }

        [Test]
        public void should_accept_when_languages_are_unknown()
        {
            _localMovie.Languages = new List<Language> { Language.Unknown };

            Subject.IsSatisfiedBy(_localMovie, null).Accepted.Should().BeTrue();
        }
    }
}
