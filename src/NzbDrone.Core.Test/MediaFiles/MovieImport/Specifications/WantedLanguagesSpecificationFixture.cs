using System.Collections.Generic;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Languages;
using NzbDrone.Core.MediaFiles.MediaInfo;
using NzbDrone.Core.MediaFiles.MovieImport;
using NzbDrone.Core.MediaFiles.MovieImport.Specifications;
using NzbDrone.Core.Movies;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.MediaFiles.MovieImport.Specifications
{
    [TestFixture]
    public class WantedLanguagesSpecificationFixture : CoreTest<WantedLanguagesSpecification>
    {
        private LocalMovie _localMovie;

        [SetUp]
        public void Setup()
        {
            _localMovie = new LocalMovie
            {
                Movie = new Movie
                {
                    MovieMetadata = new MovieMetadata { OriginalLanguage = Language.English },
                    WantedLanguages = new List<Language> { Language.English, Language.Danish }
                },
                Languages = new List<Language> { Language.German }
            };
        }

        [Test]
        public void should_reject_file_without_a_wanted_language()
        {
            var decision = Subject.IsSatisfiedBy(_localMovie, null);

            decision.Accepted.Should().BeFalse();
            decision.Reason.Should().Be(ImportRejectionReason.WantedLanguageNotMatched);
        }

        [Test]
        public void should_accept_file_with_a_wanted_language()
        {
            _localMovie.Languages = new List<Language> { Language.Danish };

            Subject.IsSatisfiedBy(_localMovie, null).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_accept_file_with_a_wanted_audio_language()
        {
            _localMovie.MediaInfo = new MediaInfoModel
            {
                AudioStreams = new List<MediaInfoAudioStreamModel> { new MediaInfoAudioStreamModel { Language = "dan" } }
            };

            Subject.IsSatisfiedBy(_localMovie, null).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_accept_any_language_for_single_language_movie()
        {
            _localMovie.Movie.WantedLanguages = new List<Language> { Language.English };

            Subject.IsSatisfiedBy(_localMovie, null).Accepted.Should().BeTrue();
        }
    }
}
