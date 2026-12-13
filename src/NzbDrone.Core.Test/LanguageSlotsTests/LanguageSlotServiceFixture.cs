using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.CustomFormats;
using NzbDrone.Core.DecisionEngine;
using NzbDrone.Core.DecisionEngine.Specifications;
using NzbDrone.Core.Languages;
using NzbDrone.Core.LanguageSlots;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.MediaFiles.MediaInfo;
using NzbDrone.Core.Movies;
using NzbDrone.Core.Movies.Events;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Profiles.Qualities;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.CustomFormats;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.LanguageSlotsTests
{
    [TestFixture]
    public class LanguageSlotServiceFixture : CoreTest<LanguageSlotService>
    {
        private Movie _movie;
        private List<MovieFile> _files;

        [SetUp]
        public void Setup()
        {
            CustomFormatsTestHelpers.GivenCustomFormats();

            _movie = new Movie
            {
                Id = 1,
                Path = "/movies/Movie (2020)",
                MovieMetadata = new MovieMetadata { Title = "Movie", Year = 2020, OriginalLanguage = Language.English },
                WantedLanguages = new List<Language> { Language.English, Language.Danish },
                QualityProfile = new QualityProfile
                {
                    UpgradeAllowed = true,
                    Cutoff = Quality.Bluray1080p.Id,
                    Items = Qualities.QualityFixture.GetDefaultQualities(),
                    FormatItems = CustomFormatsTestHelpers.GetSampleFormatItems("None"),
                    MinFormatScore = 0,
                }
            };

            _files = new List<MovieFile>();

            Mocker.GetMock<IMediaFileService>()
                  .Setup(s => s.GetFilesByMovie(It.IsAny<int>()))
                  .Returns<int>(id => _files.Where(f => f.MovieId == id).ToList());

            Mocker.GetMock<IMovieService>()
                  .Setup(s => s.GetMovie(It.IsAny<int>()))
                  .Returns<int>(id => _movie.ShallowClone());

            Mocker.GetMock<ICustomFormatCalculationService>()
                  .Setup(s => s.ParseCustomFormat(It.IsAny<MovieFile>(), It.IsAny<Movie>()))
                  .Returns(new List<CustomFormat>());

            Mocker.GetMock<ICustomFormatCalculationService>()
                  .Setup(s => s.ParseCustomFormat(It.IsAny<MovieFile>()))
                  .Returns(new List<CustomFormat>());
        }

        private MovieFile GivenFile(int id, Quality quality, params Language[] languages)
        {
            var file = new MovieFile
            {
                Id = id,
                MovieId = _movie.Id,
                RelativePath = $"file{id}.mkv",
                Quality = new QualityModel(quality),
                Languages = languages.ToList(),
                DateAdded = DateTime.UtcNow.AddMinutes(id)
            };

            _files.Add(file);

            if (_movie.MovieFileId == 0)
            {
                _movie.MovieFileId = id;
                _movie.MovieFile = file;
            }

            return file;
        }

        private RemoteMovie GivenRelease(Quality quality, params Language[] languages)
        {
            return new RemoteMovie
            {
                Movie = _movie,
                Languages = languages.ToList(),
                ParsedMovieInfo = new ParsedMovieInfo { Quality = new QualityModel(quality), Languages = languages.ToList() },
                CustomFormats = new List<CustomFormat>(),
                Release = new ReleaseInfo { Title = "Movie.2020" }
            };
        }

        private LocalMovie GivenLocalMovie(Quality quality, params Language[] languages)
        {
            return new LocalMovie
            {
                Movie = _movie,
                Languages = languages.ToList(),
                Quality = new QualityModel(quality),
                CustomFormats = new List<CustomFormat>()
            };
        }

        [Test]
        public void should_not_change_movie_when_movie_has_a_single_wanted_language()
        {
            _movie.WantedLanguages = new List<Language> { Language.English };
            GivenFile(1, Quality.Bluray1080p, Language.English);

            var remoteMovie = GivenRelease(Quality.HDTV720p, Language.Danish);

            Subject.ApplySlotView(remoteMovie);

            remoteMovie.Movie.Should().BeSameAs(_movie);
        }

        [Test]
        public void should_treat_movie_as_missing_when_release_language_slot_has_no_file()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English);

            var remoteMovie = GivenRelease(Quality.HDTV720p, Language.Danish);

            Subject.ApplySlotView(remoteMovie);

            remoteMovie.Movie.MovieFileId.Should().Be(0);
            remoteMovie.Movie.MovieFile.Should().BeNull();
            remoteMovie.Movie.Id.Should().Be(_movie.Id);
        }

        [Test]
        public void should_not_modify_the_original_movie()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English);

            var remoteMovie = GivenRelease(Quality.HDTV720p, Language.Danish);

            Subject.ApplySlotView(remoteMovie);

            remoteMovie.Movie.Should().NotBeSameAs(_movie);
            _movie.MovieFileId.Should().Be(1);
        }

        [Test]
        public void should_compare_against_file_in_same_language_slot()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English);
            var danish = GivenFile(2, Quality.HDTV720p, Language.Danish);

            var remoteMovie = GivenRelease(Quality.HDTV1080p, Language.Danish);

            Subject.ApplySlotView(remoteMovie);

            remoteMovie.Movie.MovieFileId.Should().Be(danish.Id);
            remoteMovie.Movie.MovieFile.Should().BeSameAs(danish);
        }

        [Test]
        public void should_use_media_info_audio_languages_for_existing_file()
        {
            var multi = GivenFile(1, Quality.Bluray1080p, Language.English);
            multi.MediaInfo = new MediaInfoModel
            {
                AudioStreams = new List<MediaInfoAudioStreamModel>
                {
                    new MediaInfoAudioStreamModel { Language = "eng" },
                    new MediaInfoAudioStreamModel { Language = "dan" }
                }
            };

            var remoteMovie = GivenRelease(Quality.HDTV720p, Language.Danish);

            Subject.ApplySlotView(remoteMovie);

            remoteMovie.Movie.MovieFileId.Should().Be(multi.Id);
        }

        [Test]
        public void should_ignore_commentary_audio_streams()
        {
            var file = GivenFile(1, Quality.Bluray1080p, Language.English);
            file.MediaInfo = new MediaInfoModel
            {
                AudioStreams = new List<MediaInfoAudioStreamModel>
                {
                    new MediaInfoAudioStreamModel { Language = "eng" },
                    new MediaInfoAudioStreamModel { Language = "dan", Title = "Director's Commentary" }
                }
            };

            var remoteMovie = GivenRelease(Quality.HDTV720p, Language.Danish);

            Subject.ApplySlotView(remoteMovie);

            remoteMovie.Movie.MovieFileId.Should().Be(0);
        }

        [Test]
        public void should_compare_multi_language_release_against_weakest_slot()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English);
            var danish = GivenFile(2, Quality.HDTV720p, Language.Danish);

            var remoteMovie = GivenRelease(Quality.HDTV1080p, Language.English, Language.Danish);

            Subject.ApplySlotView(remoteMovie);

            remoteMovie.Movie.MovieFileId.Should().Be(danish.Id);
        }

        [Test]
        public void should_treat_multi_language_release_as_missing_if_any_slot_is_empty()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English);

            var remoteMovie = GivenRelease(Quality.HDTV720p, Language.English, Language.Danish);

            Subject.ApplySlotView(remoteMovie);

            remoteMovie.Movie.MovieFileId.Should().Be(0);
        }

        [Test]
        public void should_use_best_file_of_a_slot()
        {
            GivenFile(1, Quality.HDTV720p, Language.Danish);
            var best = GivenFile(2, Quality.Bluray1080p, Language.English, Language.Danish);

            var remoteMovie = GivenRelease(Quality.HDTV720p, Language.Danish);

            Subject.ApplySlotView(remoteMovie);

            remoteMovie.Movie.MovieFileId.Should().Be(best.Id);
        }

        [Test]
        public void should_map_original_language_in_wanted_languages()
        {
            _movie.MovieMetadata.Value.OriginalLanguage = Language.French;
            _movie.WantedLanguages = new List<Language> { Language.Original, Language.Danish };
            GivenFile(1, Quality.Bluray1080p, Language.Danish);

            var remoteMovie = GivenRelease(Quality.HDTV720p, Language.French);

            Subject.ApplySlotView(remoteMovie);

            remoteMovie.Movie.MovieFileId.Should().Be(0);
        }

        [Test]
        public void should_apply_slot_view_to_local_movie()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English);
            var danish = GivenFile(2, Quality.HDTV720p, Language.Danish);

            var localMovie = GivenLocalMovie(Quality.HDTV1080p, Language.Danish);

            Subject.ApplySlotView(localMovie);

            localMovie.Movie.MovieFileId.Should().Be(danish.Id);
            _movie.MovieFileId.Should().Be(1);
        }

        [Test]
        public void should_not_replace_file_for_other_language_slot()
        {
            GivenFile(1, Quality.HDTV720p, Language.English);

            Subject.GetFilesToReplace(GivenLocalMovie(Quality.Bluray1080p, Language.Danish)).Should().BeEmpty();
        }

        [Test]
        public void should_replace_worse_file_in_same_language_slot()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English);
            var danish = GivenFile(2, Quality.HDTV720p, Language.Danish);

            Subject.GetFilesToReplace(GivenLocalMovie(Quality.Bluray1080p, Language.Danish))
                   .Should().ContainSingle(f => f.Id == danish.Id);
        }

        [Test]
        public void should_not_replace_file_that_also_fills_another_slot()
        {
            GivenFile(1, Quality.HDTV720p, Language.English, Language.Danish);

            Subject.GetFilesToReplace(GivenLocalMovie(Quality.Bluray1080p, Language.Danish)).Should().BeEmpty();
        }

        [Test]
        public void should_not_replace_better_file_in_same_slot()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English, Language.Danish);

            Subject.GetFilesToReplace(GivenLocalMovie(Quality.HDTV720p, Language.English, Language.Danish)).Should().BeEmpty();
        }

        [Test]
        public void should_replace_all_single_language_files_with_better_multi_language_file()
        {
            GivenFile(1, Quality.HDTV720p, Language.English);
            GivenFile(2, Quality.HDTV720p, Language.Danish);

            Subject.GetFilesToReplace(GivenLocalMovie(Quality.Bluray1080p, Language.English, Language.Danish))
                   .Select(f => f.Id).Should().BeEquivalentTo(new[] { 1, 2 });
        }

        [Test]
        public void should_be_redundant_when_an_equal_multi_language_file_fills_the_slot()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English, Language.Danish);

            Subject.IsRedundant(GivenLocalMovie(Quality.Bluray1080p, Language.Danish)).Should().BeTrue();
        }

        [Test]
        public void should_not_be_redundant_when_it_replaces_an_equal_file_in_the_same_slot()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English);
            GivenFile(2, Quality.Bluray1080p, Language.Danish);

            Subject.IsRedundant(GivenLocalMovie(Quality.Bluray1080p, Language.Danish)).Should().BeFalse();
        }

        [Test]
        public void should_not_be_redundant_when_it_fills_an_empty_slot()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English);

            Subject.IsRedundant(GivenLocalMovie(Quality.HDTV720p, Language.Danish)).Should().BeFalse();
        }

        [Test]
        public void should_not_be_redundant_when_it_is_better_than_the_file_in_its_slot()
        {
            GivenFile(1, Quality.HDTV720p, Language.English, Language.Danish);

            Subject.IsRedundant(GivenLocalMovie(Quality.Bluray1080p, Language.Danish)).Should().BeFalse();
        }

        // Decision engine: the existing upgrade specification runs against the language slot view
        private DownloadSpecDecision EvaluateUpgradeDisk(RemoteMovie remoteMovie)
        {
            Mocker.GetMock<IConfigService>()
                  .SetupGet(s => s.DownloadPropersAndRepacks)
                  .Returns(ProperDownloadTypes.PreferAndUpgrade);

            Mocker.Resolve<UpgradableSpecification>();
            var spec = Mocker.Resolve<UpgradeDiskSpecification>();

            Subject.ApplySlotView(remoteMovie);

            return spec.IsSatisfiedBy(remoteMovie, new ReleaseDecisionInformation(false, null));
        }

        [Test]
        public void decision_should_accept_danish_release_when_only_english_file_at_cutoff_exists()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English);

            EvaluateUpgradeDisk(GivenRelease(Quality.HDTV720p, Language.Danish)).Accepted.Should().BeTrue();
        }

        [Test]
        public void decision_should_reject_english_release_when_english_file_at_cutoff_exists()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English);

            EvaluateUpgradeDisk(GivenRelease(Quality.HDTV720p, Language.English)).Accepted.Should().BeFalse();
        }

        [Test]
        public void decision_should_reject_danish_release_that_is_not_an_upgrade_for_danish_file()
        {
            GivenFile(1, Quality.HDTV720p, Language.English);
            GivenFile(2, Quality.HDTV1080p, Language.Danish);

            EvaluateUpgradeDisk(GivenRelease(Quality.HDTV720p, Language.Danish)).Accepted.Should().BeFalse();
        }

        [Test]
        public void decision_should_accept_danish_release_that_upgrades_danish_file()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English);
            GivenFile(2, Quality.SDTV, Language.Danish);

            EvaluateUpgradeDisk(GivenRelease(Quality.HDTV720p, Language.Danish)).Accepted.Should().BeTrue();
        }

        [Test]
        public void decision_should_reject_any_language_when_multi_language_file_meets_cutoff()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English, Language.Danish);

            EvaluateUpgradeDisk(GivenRelease(Quality.HDTV720p, Language.Danish)).Accepted.Should().BeFalse();
            EvaluateUpgradeDisk(GivenRelease(Quality.HDTV720p, Language.English)).Accepted.Should().BeFalse();
        }

        [Test]
        public void decision_single_language_movie_should_keep_comparing_against_primary_file()
        {
            _movie.WantedLanguages = new List<Language>();
            GivenFile(1, Quality.Bluray1080p, Language.English);

            EvaluateUpgradeDisk(GivenRelease(Quality.HDTV720p, Language.Danish)).Accepted.Should().BeFalse();
        }

        // Turning the feature off
        private Movie MovieWith(params Language[] wanted)
        {
            var movie = _movie.ShallowClone();
            movie.WantedLanguages = wanted.ToList();

            return movie;
        }

        [Test]
        public void should_unlink_additional_files_without_deleting_them_from_disk_when_feature_is_turned_off()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English);
            GivenFile(2, Quality.Bluray1080p, Language.Danish);

            var newMovie = MovieWith();
            _movie.WantedLanguages = newMovie.WantedLanguages;

            Subject.Handle(new MovieEditedEvent(newMovie, MovieWith(Language.English, Language.Danish)));

            Mocker.GetMock<IMediaFileService>()
                  .Verify(s => s.Delete(It.Is<MovieFile>(f => f.Id == 2), DeleteMediaFileReason.NoLinkedEpisodes), Times.Once());

            Mocker.GetMock<IMediaFileService>()
                  .Verify(s => s.Delete(It.Is<MovieFile>(f => f.Id == 1), It.IsAny<DeleteMediaFileReason>()), Times.Never());

            Mocker.GetMock<IMovieService>()
                  .Verify(s => s.SetFileId(It.IsAny<Movie>(), It.IsAny<int>()), Times.Never());
        }

        [Test]
        public void should_keep_files_when_movie_stays_multi_language()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English);
            GivenFile(2, Quality.Bluray1080p, Language.Danish);

            Subject.Handle(new MovieEditedEvent(MovieWith(Language.English, Language.Danish, Language.French), MovieWith(Language.English, Language.Danish)));

            Mocker.GetMock<IMediaFileService>()
                  .Verify(s => s.Delete(It.IsAny<MovieFile>(), It.IsAny<DeleteMediaFileReason>()), Times.Never());
        }

        [Test]
        public void should_do_nothing_when_movie_was_not_multi_language()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English);

            Subject.Handle(new MovieEditedEvent(MovieWith(Language.English), MovieWith()));

            Mocker.GetMock<IMediaFileService>()
                  .Verify(s => s.GetFilesByMovie(It.IsAny<int>()), Times.Never());
        }

        [Test]
        public void should_keep_file_with_remaining_language_when_primary_file_does_not_have_it()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English);
            GivenFile(2, Quality.HDTV720p, Language.Danish);

            _movie.WantedLanguages = new List<Language> { Language.Danish };

            Subject.Handle(new MovieEditedEvent(MovieWith(Language.Danish), MovieWith(Language.English, Language.Danish)));

            Mocker.GetMock<IMovieService>()
                  .Verify(s => s.SetFileId(It.IsAny<Movie>(), 2), Times.Once());

            Mocker.GetMock<IMediaFileService>()
                  .Verify(s => s.Delete(It.Is<MovieFile>(f => f.Id == 1), DeleteMediaFileReason.NoLinkedEpisodes), Times.Once());

            Mocker.GetMock<IMediaFileService>()
                  .Verify(s => s.Delete(It.Is<MovieFile>(f => f.Id == 2), It.IsAny<DeleteMediaFileReason>()), Times.Never());
        }

        [Test]
        public void should_keep_primary_file_when_it_has_the_remaining_language()
        {
            GivenFile(1, Quality.HDTV720p, Language.English, Language.Danish);
            GivenFile(2, Quality.Bluray1080p, Language.Danish);

            _movie.WantedLanguages = new List<Language> { Language.Danish };

            Subject.Handle(new MovieEditedEvent(MovieWith(Language.Danish), MovieWith(Language.English, Language.Danish)));

            Mocker.GetMock<IMovieService>()
                  .Verify(s => s.SetFileId(It.IsAny<Movie>(), It.IsAny<int>()), Times.Never());

            Mocker.GetMock<IMediaFileService>()
                  .Verify(s => s.Delete(It.Is<MovieFile>(f => f.Id == 2), DeleteMediaFileReason.NoLinkedEpisodes), Times.Once());
        }

        [Test]
        public void should_unlink_additional_files_after_bulk_edit_turned_feature_off()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English);
            GivenFile(2, Quality.Bluray1080p, Language.Danish);

            _movie.WantedLanguages = new List<Language>();

            Subject.Handle(new MoviesBulkEditedEvent(new List<Movie> { MovieWith() }));

            Mocker.GetMock<IMediaFileService>()
                  .Verify(s => s.Delete(It.Is<MovieFile>(f => f.Id == 2), DeleteMediaFileReason.NoLinkedEpisodes), Times.Once());
        }

        [Test]
        public void should_not_touch_files_after_bulk_edit_of_multi_language_movie()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English);
            GivenFile(2, Quality.Bluray1080p, Language.Danish);

            Subject.Handle(new MoviesBulkEditedEvent(new List<Movie> { MovieWith(Language.English, Language.Danish) }));

            Mocker.GetMock<IMediaFileService>()
                  .Verify(s => s.Delete(It.IsAny<MovieFile>(), It.IsAny<DeleteMediaFileReason>()), Times.Never());
        }
    }
}
