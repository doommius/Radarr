using System.Linq;
using NLog;
using NzbDrone.Core.Download;
using NzbDrone.Core.LanguageSlots;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.MediaFiles.MovieImport.Specifications
{
    // Movies with several wanted languages only import files that fill at least one language slot,
    // a file in another language would otherwise be kept next to the language files.
    public class WantedLanguagesSpecification : IImportDecisionEngineSpecification
    {
        private readonly Logger _logger;

        public WantedLanguagesSpecification(Logger logger)
        {
            _logger = logger;
        }

        public ImportSpecDecision IsSatisfiedBy(LocalMovie localMovie, DownloadClientItem downloadClientItem)
        {
            var movie = localMovie.Movie;

            if (movie == null || !movie.IsMultiLanguage())
            {
                return ImportSpecDecision.Accept();
            }

            if (LanguageSlotHelper.GetSlots(localMovie).Any())
            {
                return ImportSpecDecision.Accept();
            }

            var languages = string.Join(", ", LanguageSlotHelper.GetFileLanguages(new MovieFile { Languages = localMovie.Languages, MediaInfo = localMovie.MediaInfo }));
            var wanted = string.Join(", ", LanguageSlotHelper.GetWantedLanguages(movie));

            _logger.Debug("File languages ({0}) do not match any wanted language ({1}), skipping", languages, wanted);

            return ImportSpecDecision.Reject(ImportRejectionReason.WantedLanguageNotMatched, "File languages ({0}) do not match any wanted language ({1})", languages, wanted);
        }
    }
}
