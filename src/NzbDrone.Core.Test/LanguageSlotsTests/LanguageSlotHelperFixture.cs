using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Languages;
using NzbDrone.Core.LanguageSlots;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.MediaFiles.MediaInfo;
using NzbDrone.Core.Movies;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.LanguageSlotsTests
{
    [TestFixture]
    public class LanguageSlotHelperFixture : CoreTest
    {
        private Movie GivenMovie(params Language[] wanted)
        {
            return new Movie
            {
                Id = 1,
                MovieMetadata = new MovieMetadata { OriginalLanguage = Language.French },
                WantedLanguages = wanted.ToList()
            };
        }

        [Test]
        public void should_not_be_multi_language_without_wanted_languages()
        {
            GivenMovie().IsMultiLanguage().Should().BeFalse();
        }

        [Test]
        public void should_not_be_multi_language_with_one_wanted_language()
        {
            GivenMovie(Language.English).IsMultiLanguage().Should().BeFalse();
        }

        [Test]
        public void should_be_multi_language_with_two_wanted_languages()
        {
            GivenMovie(Language.English, Language.Danish).IsMultiLanguage().Should().BeTrue();
        }

        [Test]
        public void should_treat_null_wanted_languages_as_empty()
        {
            var movie = GivenMovie();
            movie.WantedLanguages = null;

            movie.IsMultiLanguage().Should().BeFalse();
            LanguageSlotHelper.GetWantedLanguages(movie).Should().BeEmpty();
        }

        [Test]
        public void should_resolve_original_language()
        {
            LanguageSlotHelper.GetWantedLanguages(GivenMovie(Language.Original, Language.Danish))
                              .Should().BeEquivalentTo(new[] { Language.French, Language.Danish });
        }

        [Test]
        public void should_not_count_original_twice_when_it_is_also_wanted()
        {
            GivenMovie(Language.Original, Language.French).IsMultiLanguage().Should().BeFalse();
        }

        [Test]
        public void should_ignore_unknown_and_any()
        {
            GivenMovie(Language.Unknown, Language.Any, Language.English).IsMultiLanguage().Should().BeFalse();
        }

        [Test]
        public void should_return_slots_in_wanted_order()
        {
            LanguageSlotHelper.GetSlots(GivenMovie(Language.English, Language.Danish), new List<Language> { Language.Danish, Language.English, Language.German })
                              .Should().Equal(Language.English, Language.Danish);
        }

        [Test]
        public void should_map_original_in_release_languages()
        {
            LanguageSlotHelper.GetSlots(GivenMovie(Language.French, Language.Danish), new List<Language> { Language.Original })
                              .Should().Equal(Language.French);
        }

        [Test]
        public void should_combine_file_and_media_info_languages()
        {
            var file = new MovieFile
            {
                Languages = new List<Language> { Language.English },
                MediaInfo = new MediaInfoModel
                {
                    AudioStreams = new List<MediaInfoAudioStreamModel>
                    {
                        new MediaInfoAudioStreamModel { Language = "dan" },
                        new MediaInfoAudioStreamModel { Language = "ger", Title = "Commentary" },
                        new MediaInfoAudioStreamModel { Language = null }
                    }
                }
            };

            LanguageSlotHelper.GetFileLanguages(file).Should().BeEquivalentTo(new[] { Language.English, Language.Danish });
        }

        [Test]
        public void should_check_coverage()
        {
            LanguageSlotHelper.CoversAll(new[] { Language.English, Language.Danish }, new[] { Language.Danish }).Should().BeTrue();
            LanguageSlotHelper.CoversAll(new[] { Language.Danish }, new[] { Language.English, Language.Danish }).Should().BeFalse();
        }

        [Test]
        public void should_build_slot_token()
        {
            LanguageSlotHelper.GetSlotToken(new[] { Language.English, Language.Danish }).Should().Be("[EN+DA]");
            LanguageSlotHelper.GetSlotToken(new List<Language>()).Should().BeEmpty();
        }

        [Test]
        public void should_return_additional_files()
        {
            var movie = GivenMovie(Language.English, Language.Danish);
            movie.MovieFileId = 1;

            var files = new List<MovieFile>
            {
                new MovieFile { Id = 1, MovieId = 1 },
                new MovieFile { Id = 2, MovieId = 1 },
                new MovieFile { Id = 3, MovieId = 2 }
            };

            LanguageSlotHelper.GetAdditionalFiles(movie, files).Select(f => f.Id).Should().Equal(2);
        }
    }
}
