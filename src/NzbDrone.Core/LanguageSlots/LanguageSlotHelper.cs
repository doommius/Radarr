using System;
using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Languages;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.Movies;
using NzbDrone.Core.Parser;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.LanguageSlots
{
    // Helpers for keeping one file per wanted language ("language slot") for a movie.
    // A file fills every slot whose language it contains, so a file with English and Danish audio
    // fills both the English and the Danish slot.
    public static class LanguageSlotHelper
    {
        public static List<Language> GetWantedLanguages(Movie movie)
        {
            if (movie?.WantedLanguages == null)
            {
                return new List<Language>();
            }

            var originalLanguage = GetOriginalLanguage(movie);

            return movie.WantedLanguages
                .Where(l => l != null)
                .Select(l => l == Language.Original ? originalLanguage : l)
                .Where(l => l != null && l.Id > 0 && l != Language.Any && l != Language.Original)
                .Distinct()
                .ToList();
        }

        // Opt-in: zero or one wanted language keeps the single file behaviour.
        public static bool IsMultiLanguage(this Movie movie)
        {
            return GetWantedLanguages(movie).Count > 1;
        }

        public static List<Language> GetSlots(Movie movie, IEnumerable<Language> languages)
        {
            var originalLanguage = GetOriginalLanguage(movie);

            var set = (languages ?? Enumerable.Empty<Language>())
                .Where(l => l != null)
                .Select(l => l == Language.Original ? originalLanguage : l)
                .Where(l => l != null)
                .ToHashSet();

            return GetWantedLanguages(movie).Where(set.Contains).ToList();
        }

        // Languages of a file: what was parsed/aggregated at import (which already prefers media info)
        // plus the audio languages from media info, so an older file without stored audio languages still counts.
        public static List<Language> GetFileLanguages(MovieFile movieFile)
        {
            var languages = new List<Language>();

            if (movieFile?.Languages != null)
            {
                languages.AddRange(movieFile.Languages.Where(l => l != null));
            }

            var audioStreams = movieFile?.MediaInfo?.AudioStreams;

            if (audioStreams != null)
            {
                foreach (var stream in audioStreams)
                {
                    if (stream == null)
                    {
                        continue;
                    }

                    if (stream.Title != null && stream.Title.Contains("commentary", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var language = stream.Language == null ? null : IsoLanguages.Find(stream.Language)?.Language;

                    if (language != null)
                    {
                        languages.Add(language);
                    }
                }
            }

            return languages.Distinct().ToList();
        }

        public static List<Language> GetSlots(Movie movie, MovieFile movieFile)
        {
            return GetSlots(movie, GetFileLanguages(movieFile));
        }

        public static List<Language> GetSlots(LocalMovie localMovie)
        {
            return GetSlots(localMovie.Movie, new MovieFile { Languages = localMovie.Languages, MediaInfo = localMovie.MediaInfo });
        }

        public static bool CoversAll(IEnumerable<Language> covering, IEnumerable<Language> required)
        {
            var set = covering.ToHashSet();

            return required.All(set.Contains);
        }

        public static string GetSlotToken(IEnumerable<Language> slots)
        {
            var codes = slots.Select(l => IsoLanguages.Get(l)?.TwoLetterCode?.ToUpperInvariant() ?? l.Name)
                             .Where(c => !string.IsNullOrWhiteSpace(c))
                             .Distinct()
                             .ToList();

            return codes.Any() ? $"[{string.Join("+", codes)}]" : string.Empty;
        }

        // Files of a movie besides its primary file
        public static List<MovieFile> GetAdditionalFiles(Movie movie, IEnumerable<MovieFile> movieFiles)
        {
            return movieFiles.Where(f => f.MovieId == movie.Id && f.Id != movie.MovieFileId).ToList();
        }

        private static Language GetOriginalLanguage(Movie movie)
        {
            if (movie?.MovieMetadata == null || !movie.MovieMetadata.IsLoaded)
            {
                return null;
            }

            return movie.MovieMetadata.Value?.OriginalLanguage;
        }
    }
}
