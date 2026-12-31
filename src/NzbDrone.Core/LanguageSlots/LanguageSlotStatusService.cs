using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Languages;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.Movies;
using NzbDrone.Core.Qualities;

namespace NzbDrone.Core.LanguageSlots
{
    public class LanguageSlotStatus
    {
        public int MovieId { get; set; }
        public List<Language> Filled { get; set; } = new();
        public List<Language> Missing { get; set; } = new();
    }

    public class LanguageSlotCutoff
    {
        // Movies with several wanted languages, these are checked per language slot
        public List<int> MovieIds { get; set; } = new();

        // Movies with a language slot below the cutoff
        public List<int> CutoffUnmetMovieIds { get; set; } = new();
    }

    public interface ILanguageSlotStatusService
    {
        LanguageSlotStatus GetStatus(Movie movie, List<MovieFile> movieFiles);
        Dictionary<int, LanguageSlotStatus> GetStatus(List<Movie> movies);
        List<int> GetMovieIdsWithMissingSlots();
        LanguageSlotCutoff GetCutoffUnmet(List<QualitiesBelowCutoff> qualitiesBelowCutoff);
    }

    // Slot state per movie for movies with several wanted languages, used by Wanted/Missing, Cutoff Unmet, searches and the API.
    // Only depends on repositories so the movie services can use it.
    public class LanguageSlotStatusService : ILanguageSlotStatusService
    {
        private readonly IMovieRepository _movieRepository;
        private readonly IMediaFileRepository _mediaFileRepository;

        public LanguageSlotStatusService(IMovieRepository movieRepository, IMediaFileRepository mediaFileRepository)
        {
            _movieRepository = movieRepository;
            _mediaFileRepository = mediaFileRepository;
        }

        public LanguageSlotStatus GetStatus(Movie movie, List<MovieFile> movieFiles)
        {
            if (!movie.IsMultiLanguage())
            {
                return null;
            }

            var wanted = LanguageSlotHelper.GetWantedLanguages(movie);
            var filled = GetLinkedFiles(movie, movieFiles)
                .SelectMany(f => LanguageSlotHelper.GetSlots(movie, f))
                .ToHashSet();

            return new LanguageSlotStatus
            {
                MovieId = movie.Id,
                Filled = wanted.Where(filled.Contains).ToList(),
                Missing = wanted.Where(l => !filled.Contains(l)).ToList()
            };
        }

        public Dictionary<int, LanguageSlotStatus> GetStatus(List<Movie> movies)
        {
            var multiLanguageMovies = movies.Where(m => m.IsMultiLanguage()).ToList();

            if (!multiLanguageMovies.Any())
            {
                return new Dictionary<int, LanguageSlotStatus>();
            }

            var files = _mediaFileRepository.GetFilesByMovies(multiLanguageMovies.Select(m => m.Id).ToList()).ToLookup(f => f.MovieId);

            return multiLanguageMovies.ToDictionary(m => m.Id, m => GetStatus(m, files[m.Id].ToList()));
        }

        // Movies that have a (primary) file but miss a file for at least one wanted language.
        // Movies without any file are already found by MovieFileId = 0.
        public List<int> GetMovieIdsWithMissingSlots()
        {
            var movies = GetMultiLanguageMovies().Where(m => m.MovieFileId > 0).ToList();

            return GetStatus(movies).Values.Where(s => s.Missing.Any()).Select(s => s.MovieId).ToList();
        }

        // A slot is below cutoff when none of the files filling it has a quality at or above the cutoff.
        public LanguageSlotCutoff GetCutoffUnmet(List<QualitiesBelowCutoff> qualitiesBelowCutoff)
        {
            var result = new LanguageSlotCutoff();
            var movies = GetMultiLanguageMovies();

            if (!movies.Any())
            {
                return result;
            }

            var filesByMovie = _mediaFileRepository.GetFilesByMovies(movies.Select(m => m.Id).ToList()).ToLookup(f => f.MovieId);

            foreach (var movie in movies)
            {
                result.MovieIds.Add(movie.Id);

                var belowCutoff = qualitiesBelowCutoff.Where(q => q.ProfileId == movie.QualityProfileId)
                                                      .SelectMany(q => q.QualityIds)
                                                      .ToHashSet();

                if (!belowCutoff.Any() || movie.MovieFileId == 0)
                {
                    continue;
                }

                var files = GetLinkedFiles(movie, filesByMovie[movie.Id].ToList());
                var slots = files.SelectMany(f => LanguageSlotHelper.GetSlots(movie, f)).Distinct();

                var anySlotBelowCutoff = slots.Any(slot => files.Where(f => LanguageSlotHelper.GetSlots(movie, f).Contains(slot))
                                                                .All(f => belowCutoff.Contains(f.Quality.Quality.Id)));

                if (anySlotBelowCutoff)
                {
                    result.CutoffUnmetMovieIds.Add(movie.Id);
                }
            }

            return result;
        }

        private List<Movie> GetMultiLanguageMovies()
        {
            return _movieRepository.GetWithWantedLanguages().Where(m => m.IsMultiLanguage()).ToList();
        }

        private static List<MovieFile> GetLinkedFiles(Movie movie, List<MovieFile> movieFiles)
        {
            return (movieFiles ?? new List<MovieFile>()).Where(f => f.MovieId == movie.Id).ToList();
        }
    }
}
