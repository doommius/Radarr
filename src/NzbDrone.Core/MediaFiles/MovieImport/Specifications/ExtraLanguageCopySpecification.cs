using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NLog;
using NzbDrone.Core.Download;
using NzbDrone.Core.Languages;
using NzbDrone.Core.LanguageSlots;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.MediaFiles.MovieImport.Specifications
{
    // When language slots are turned off the extra language files stay in the movie folder.
    // A disk scan should not import one of them over the movie's file, so a file in the movie folder that carries
    // a language slot tag (e.g. "[DA]") is skipped when it misses a language the movie's file has: the one language
    // still wanted, or with no wanted languages any language of the existing file.
    public class ExtraLanguageCopySpecification : IImportDecisionEngineSpecification
    {
        private static readonly Regex LanguageSlotTagRegex = new Regex(@"\[[A-Z]{2,3}(?:\+[A-Z]{2,3})*\]", RegexOptions.Compiled);

        private readonly Logger _logger;

        public ExtraLanguageCopySpecification(Logger logger)
        {
            _logger = logger;
        }

        public ImportSpecDecision IsSatisfiedBy(LocalMovie localMovie, DownloadClientItem downloadClientItem)
        {
            var movie = localMovie.Movie;

            if (!localMovie.ExistingFile || movie == null || movie.IsMultiLanguage() || movie.MovieFileId == 0)
            {
                return ImportSpecDecision.Accept();
            }

            if (!LanguageSlotTagRegex.IsMatch(Path.GetFileNameWithoutExtension(localMovie.Path) ?? string.Empty))
            {
                return ImportSpecDecision.Accept();
            }

            var movieFile = movie.MovieFile;

            if (movieFile == null)
            {
                return ImportSpecDecision.Accept();
            }

            var languages = KnownLanguages(new MovieFile { Languages = localMovie.Languages, MediaInfo = localMovie.MediaInfo });

            if (!languages.Any())
            {
                return ImportSpecDecision.Accept();
            }

            var wanted = LanguageSlotHelper.GetWantedLanguages(movie);
            var existingLanguages = KnownLanguages(movieFile);
            var required = wanted.Count == 1 ? wanted.Intersect(existingLanguages).ToList() : existingLanguages;

            if (required.Any() && !LanguageSlotHelper.CoversAll(languages, required))
            {
                _logger.Debug("{0} looks like an extra language copy ({1}) of a movie that already has a file ({2}), skipping", localMovie.Path, string.Join(", ", languages), string.Join(", ", existingLanguages));

                return ImportSpecDecision.Reject(ImportRejectionReason.ExtraLanguageCopy,
                    "Extra language copy ({0}) of a movie that already has a file ({1}), keeping one file per language is off for this movie",
                    string.Join(", ", languages),
                    string.Join(", ", existingLanguages));
            }

            return ImportSpecDecision.Accept();
        }

        private static List<Language> KnownLanguages(MovieFile file)
        {
            return LanguageSlotHelper.GetFileLanguages(file)
                                     .Where(l => l != Language.Unknown && l != Language.Original && l != Language.Any)
                                     .ToList();
        }
    }
}
