using System.Collections.Generic;
using System.Linq;
using NLog;
using NzbDrone.Core.CustomFormats;
using NzbDrone.Core.Languages;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Movies;
using NzbDrone.Core.Movies.Events;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Profiles.Qualities;
using NzbDrone.Core.Qualities;

namespace NzbDrone.Core.LanguageSlots
{
    public interface ILanguageSlotService
    {
        List<MovieFile> GetMovieFiles(Movie movie);
        void ApplySlotView(RemoteMovie remoteMovie);
        void ApplySlotView(LocalMovie localMovie);
        List<MovieFile> GetFilesToReplace(LocalMovie localMovie);
        bool IsRedundant(LocalMovie localMovie);
    }

    public class LanguageSlotService : ILanguageSlotService, IHandle<MovieEditedEvent>, IHandle<MoviesBulkEditedEvent>
    {
        private readonly IMediaFileService _mediaFileService;
        private readonly IMovieService _movieService;
        private readonly ICustomFormatCalculationService _formatService;
        private readonly Logger _logger;

        public LanguageSlotService(IMediaFileService mediaFileService,
                                   IMovieService movieService,
                                   ICustomFormatCalculationService formatService,
                                   Logger logger)
        {
            _mediaFileService = mediaFileService;
            _movieService = movieService;
            _formatService = formatService;
            _logger = logger;
        }

        // All files (primary and additional) of a movie
        public List<MovieFile> GetMovieFiles(Movie movie)
        {
            var files = _mediaFileService.GetFilesByMovie(movie.Id);

            foreach (var file in files)
            {
                file.Movie ??= movie;
            }

            return files;
        }

        public void ApplySlotView(RemoteMovie remoteMovie)
        {
            var movie = remoteMovie.Movie;

            if (movie == null || !movie.IsMultiLanguage())
            {
                return;
            }

            var slots = LanguageSlotHelper.GetSlots(movie, remoteMovie.Languages);

            if (!slots.Any())
            {
                // Rejected by WantedLanguagesSpecification
                return;
            }

            remoteMovie.Movie = CreateSlotView(movie, slots);
        }

        public void ApplySlotView(LocalMovie localMovie)
        {
            var movie = localMovie.Movie;

            if (movie == null || !movie.IsMultiLanguage())
            {
                return;
            }

            var slots = LanguageSlotHelper.GetSlots(localMovie);

            if (!slots.Any())
            {
                return;
            }

            localMovie.Movie = CreateSlotView(movie, slots);
        }

        // Files the new file replaces: files whose language slots are all filled by the new file and that are not better.
        // A Danish file never replaces an English or an English + Danish file.
        public List<MovieFile> GetFilesToReplace(LocalMovie localMovie)
        {
            var movie = localMovie.Movie;
            var newSlots = LanguageSlotHelper.GetSlots(localMovie);
            var profile = movie.QualityProfile;
            var newFile = new MovieFile { Quality = localMovie.Quality };
            var newScore = localMovie.CustomFormatScore;

            var toReplace = new List<MovieFile>();

            foreach (var file in GetMovieFiles(movie))
            {
                var fileSlots = LanguageSlotHelper.GetSlots(movie, file);

                if (!LanguageSlotHelper.CoversAll(newSlots, fileSlots))
                {
                    _logger.Debug("Keeping {0}, it fills language slot(s) the new file does not: {1}", file, string.Join(", ", fileSlots.Except(newSlots)));
                    continue;
                }

                if (Compare(profile, newFile, newScore, file, Score(profile, file, movie)) < 0)
                {
                    _logger.Debug("Keeping {0}, it is better than the new file for its language slot(s)", file);
                    continue;
                }

                toReplace.Add(file);
            }

            return toReplace;
        }

        // A file is redundant when it replaces nothing and each of its language slots already has a file that is at least as good,
        // e.g. a Danish file next to an equally good English + Danish file.
        public bool IsRedundant(LocalMovie localMovie)
        {
            var movie = localMovie.Movie;
            var newSlots = LanguageSlotHelper.GetSlots(localMovie);

            if (!newSlots.Any() || GetFilesToReplace(localMovie).Any())
            {
                return false;
            }

            var profile = movie.QualityProfile;
            var newFile = new MovieFile { Quality = localMovie.Quality };
            var newScore = localMovie.CustomFormatScore;
            var files = GetMovieFiles(movie);

            return newSlots.All(slot => files.Any(f => LanguageSlotHelper.GetSlots(movie, f).Contains(slot) &&
                                                       Compare(profile, f, Score(profile, f, movie), newFile, newScore) >= 0));
        }

        // Turning the feature off (zero or one wanted language) keeps one file per movie: the primary file,
        // unless one language is still wanted and only an additional file has it, then that file is kept instead.
        // The other files stay on disk, only their database records are removed.
        public void Handle(MovieEditedEvent message)
        {
            if (message.OldMovie == null || !message.OldMovie.IsMultiLanguage() || message.Movie.IsMultiLanguage())
            {
                return;
            }

            UnlinkAdditionalFiles(message.Movie);
        }

        public void Handle(MoviesBulkEditedEvent message)
        {
            foreach (var movie in message.Movies.Where(m => !m.IsMultiLanguage()))
            {
                UnlinkAdditionalFiles(movie);
            }
        }

        private void UnlinkAdditionalFiles(Movie movie)
        {
            var files = _mediaFileService.GetFilesByMovie(movie.Id);
            var current = _movieService.GetMovie(movie.Id);

            if (files.Count < 2 || current == null)
            {
                return;
            }

            var keep = SelectFileToKeep(current, files);

            if (keep != null && keep.Id != current.MovieFileId)
            {
                _logger.Debug("Keeping file {0} for {1} instead of file {2}", keep.Id, current, current.MovieFileId);

                current.MovieFileId = keep.Id;
                _movieService.SetFileId(current, keep.Id);
            }

            var unlinked = files.Where(f => f.Id != current.MovieFileId).ToList();

            if (!unlinked.Any())
            {
                return;
            }

            _logger.Info("{0} no longer keeps a file per language, unlinking {1} additional file(s). The files are kept on disk.", current, unlinked.Count);

            foreach (var file in unlinked)
            {
                file.Movie = current;

                // NoLinkedEpisodes only removes the database record, nothing is deleted from disk
                _mediaFileService.Delete(file, DeleteMediaFileReason.NoLinkedEpisodes);
            }
        }

        // When exactly one language is still wanted keep a file with that language if there is one, otherwise the primary file.
        private static MovieFile SelectFileToKeep(Movie movie, List<MovieFile> files)
        {
            var primary = files.FirstOrDefault(f => f.Id == movie.MovieFileId);
            var remaining = LanguageSlotHelper.GetWantedLanguages(movie);

            if (remaining.Count != 1)
            {
                return primary;
            }

            var language = remaining.Single();

            if (primary != null && HasLanguage(primary, language))
            {
                return primary;
            }

            var candidates = files.Where(f => HasLanguage(f, language)).ToList();

            if (!candidates.Any())
            {
                return primary;
            }

            var qualityProfile = movie.QualityProfile;

            return qualityProfile == null
                ? candidates.MaxBy(f => f.DateAdded)
                : candidates.OrderByDescending(f => f.Quality, new QualityModelComparer(qualityProfile))
                            .ThenByDescending(f => f.DateAdded)
                            .First();
        }

        private static bool HasLanguage(MovieFile file, Language language)
        {
            return LanguageSlotHelper.GetFileLanguages(file).Contains(language);
        }

        // Builds a copy of the movie where MovieFileId/MovieFile point at the file the release competes with
        // for its language slot(s), so the existing upgrade/cutoff/proper specifications work unchanged.
        // The file is the best file of the weakest target slot: a release is wanted if it improves at least one slot.
        // If any target slot has no file the movie is treated as missing.
        private Movie CreateSlotView(Movie movie, List<Language> slots)
        {
            var files = GetMovieFiles(movie);
            var comparisonFile = SelectComparisonFile(movie, movie.QualityProfile, slots, files);
            var view = movie.ShallowClone();

            view.MovieFileId = comparisonFile?.Id ?? 0;
            view.MovieFile = comparisonFile;

            _logger.Trace("Language slot(s) {0} for {1}: comparing against {2}", string.Join(", ", slots), movie, comparisonFile?.ToString() ?? "nothing (slot missing)");

            return view;
        }

        private MovieFile SelectComparisonFile(Movie movie, QualityProfile profile, List<Language> slots, List<MovieFile> files)
        {
            MovieFile weakest = null;
            var weakestScore = 0;

            foreach (var slot in slots)
            {
                var covering = files.Where(f => LanguageSlotHelper.GetSlots(movie, f).Contains(slot)).ToList();

                if (!covering.Any())
                {
                    return null;
                }

                MovieFile best = null;
                var bestScore = 0;

                foreach (var file in covering)
                {
                    var score = Score(profile, file, movie);

                    if (best == null || Compare(profile, file, score, best, bestScore) > 0)
                    {
                        best = file;
                        bestScore = score;
                    }
                }

                if (weakest == null || Compare(profile, best, bestScore, weakest, weakestScore) < 0)
                {
                    weakest = best;
                    weakestScore = bestScore;
                }
            }

            return weakest;
        }

        private int Score(QualityProfile profile, MovieFile file, Movie movie)
        {
            return profile.CalculateCustomFormatScore(_formatService.ParseCustomFormat(file, movie) ?? new List<CustomFormat>());
        }

        private static int Compare(QualityProfile profile, MovieFile left, int leftScore, MovieFile right, int rightScore)
        {
            var qualityCompare = new QualityModelComparer(profile).Compare(left.Quality, right.Quality);

            return qualityCompare != 0 ? qualityCompare : leftScore.CompareTo(rightScore);
        }
    }
}
