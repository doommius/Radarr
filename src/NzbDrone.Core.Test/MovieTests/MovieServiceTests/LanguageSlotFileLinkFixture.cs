using System.Collections.Generic;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.AutoTagging;
using NzbDrone.Core.Languages;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.MediaFiles.Events;
using NzbDrone.Core.Movies;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.MovieTests.MovieServiceTests
{
    [TestFixture]
    public class LanguageSlotFileLinkFixture : CoreTest<MovieService>
    {
        private Movie _movie;
        private Movie _storedMovie;
        private List<MovieFile> _files;

        [SetUp]
        public void Setup()
        {
            _movie = new Movie
            {
                Id = 1,
                MovieMetadata = new MovieMetadata { OriginalLanguage = Language.English },
                WantedLanguages = new List<Language> { Language.English, Language.Danish }
            };

            _storedMovie = _movie.ShallowClone();
            _files = new List<MovieFile>();

            Mocker.GetMock<IMovieRepository>()
                  .Setup(s => s.Get(1))
                  .Returns(() => _storedMovie);

            Mocker.GetMock<IMovieRepository>()
                  .Setup(s => s.GetMoviesByFileId(It.IsAny<int>()))
                  .Returns<int>(id => _storedMovie.MovieFileId == id ? new List<Movie> { _storedMovie } : new List<Movie>());

            Mocker.GetMock<IMovieRepository>()
                  .Setup(s => s.Update(It.IsAny<Movie>()))
                  .Returns<Movie>(m => m);

            Mocker.GetMock<IMediaFileRepository>()
                  .Setup(s => s.Find(It.IsAny<int>()))
                  .Returns<int>(id => _files.Find(f => f.Id == id));

            Mocker.GetMock<IMediaFileRepository>()
                  .Setup(s => s.GetFilesByMovie(1))
                  .Returns(() => _files);

            Mocker.GetMock<IAutoTaggingService>()
                  .Setup(s => s.GetTagChanges(It.IsAny<Movie>()))
                  .Returns(new AutoTaggingChanges());
        }

        private MovieFile GivenFile(int id)
        {
            var file = new MovieFile { Id = id, MovieId = 1, RelativePath = $"file{id}.mkv", Movie = _movie };
            _files.Add(file);

            return file;
        }

        [Test]
        public void should_keep_existing_primary_file_when_adding_another_language_file()
        {
            GivenFile(1);
            _storedMovie.MovieFileId = 1;

            Subject.Handle(new MovieFileAddedEvent(GivenFile(2)));

            Mocker.GetMock<IMovieRepository>().Verify(v => v.SetFields(It.IsAny<Movie>(), It.IsAny<System.Linq.Expressions.Expression<System.Func<Movie, object>>[]>()), Times.Never());
            Mocker.GetMock<IMovieRepository>().Verify(v => v.Update(It.IsAny<Movie>()), Times.Never());
            _storedMovie.MovieFileId.Should().Be(1);
        }

        [Test]
        public void should_set_primary_file_when_movie_has_no_file()
        {
            Subject.Handle(new MovieFileAddedEvent(GivenFile(2)));

            _storedMovie.MovieFileId.Should().Be(2);
            Mocker.GetMock<IMovieRepository>().Verify(v => v.SetFields(_storedMovie, It.IsAny<System.Linq.Expressions.Expression<System.Func<Movie, object>>[]>()), Times.Once());
        }

        [Test]
        public void should_replace_primary_file_when_it_no_longer_exists()
        {
            _storedMovie.MovieFileId = 5;

            Subject.Handle(new MovieFileAddedEvent(GivenFile(2)));

            _storedMovie.MovieFileId.Should().Be(2);
        }

        [Test]
        public void should_update_primary_file_for_single_language_movie()
        {
            _movie.WantedLanguages = new List<Language>();
            GivenFile(1);
            _movie.MovieFileId = 1;

            Subject.Handle(new MovieFileAddedEvent(GivenFile(2)));

            _movie.MovieFileId.Should().Be(2);
            Mocker.GetMock<IMovieRepository>().Verify(v => v.Update(_movie), Times.Once());
        }

        [Test]
        public void should_promote_other_language_file_when_primary_file_is_deleted()
        {
            var primary = GivenFile(1);
            GivenFile(2);
            _storedMovie.MovieFileId = 1;

            _files.Remove(primary);
            Subject.Handle(new MovieFileDeletedEvent(primary, DeleteMediaFileReason.Manual));

            _storedMovie.MovieFileId.Should().Be(2);
            Mocker.GetMock<IMovieRepository>().Verify(v => v.Update(It.IsAny<Movie>()), Times.Never());
        }

        [Test]
        public void should_detach_movie_when_last_language_file_is_deleted()
        {
            var primary = GivenFile(1);
            _storedMovie.MovieFileId = 1;

            _files.Remove(primary);
            Subject.Handle(new MovieFileDeletedEvent(primary, DeleteMediaFileReason.Manual));

            _storedMovie.MovieFileId.Should().Be(0);
            Mocker.GetMock<IMovieRepository>().Verify(v => v.Update(_storedMovie), Times.Once());
        }

        [Test]
        public void should_not_promote_other_files_for_single_language_movie()
        {
            _storedMovie.WantedLanguages = new List<Language>();
            var primary = GivenFile(1);
            GivenFile(2);
            _storedMovie.MovieFileId = 1;

            _files.Remove(primary);
            Subject.Handle(new MovieFileDeletedEvent(primary, DeleteMediaFileReason.Manual));

            _storedMovie.MovieFileId.Should().Be(0);
        }
    }
}
