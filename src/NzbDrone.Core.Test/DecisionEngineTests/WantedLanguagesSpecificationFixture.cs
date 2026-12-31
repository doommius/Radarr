using System.Collections.Generic;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.DecisionEngine;
using NzbDrone.Core.DecisionEngine.Specifications;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Movies;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.DecisionEngineTests
{
    [TestFixture]
    public class WantedLanguagesSpecificationFixture : CoreTest<WantedLanguagesSpecification>
    {
        private RemoteMovie GivenRelease(List<Language> wanted, params Language[] languages)
        {
            return new RemoteMovie
            {
                Movie = new Movie
                {
                    MovieMetadata = new MovieMetadata { OriginalLanguage = Language.English },
                    WantedLanguages = wanted
                },
                Languages = new List<Language>(languages),
                ParsedMovieInfo = new ParsedMovieInfo { Languages = new List<Language>(languages) }
            };
        }

        [Test]
        public void should_accept_any_language_without_wanted_languages()
        {
            Subject.IsSatisfiedBy(GivenRelease(new List<Language>(), Language.German), new ReleaseDecisionInformation(false, null)).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_accept_any_language_with_one_wanted_language()
        {
            Subject.IsSatisfiedBy(GivenRelease(new List<Language> { Language.English }, Language.German), new ReleaseDecisionInformation(false, null)).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_accept_release_in_one_of_the_wanted_languages()
        {
            Subject.IsSatisfiedBy(GivenRelease(new List<Language> { Language.English, Language.Danish }, Language.Danish), new ReleaseDecisionInformation(false, null)).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_accept_multi_language_release_with_a_wanted_language()
        {
            Subject.IsSatisfiedBy(GivenRelease(new List<Language> { Language.English, Language.Danish }, Language.German, Language.Danish), new ReleaseDecisionInformation(false, null)).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_reject_release_without_a_wanted_language()
        {
            var decision = Subject.IsSatisfiedBy(GivenRelease(new List<Language> { Language.English, Language.Danish }, Language.German), new ReleaseDecisionInformation(false, null));

            decision.Accepted.Should().BeFalse();
            decision.Reason.Should().Be(DownloadRejectionReason.WantedLanguageNotMatched);
        }

        [Test]
        public void should_accept_original_language_release_when_original_is_wanted()
        {
            Subject.IsSatisfiedBy(GivenRelease(new List<Language> { Language.Original, Language.Danish }, Language.English), new ReleaseDecisionInformation(false, null)).Accepted.Should().BeTrue();
        }
    }
}
