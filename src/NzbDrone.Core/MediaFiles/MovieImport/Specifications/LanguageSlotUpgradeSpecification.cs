using NLog;
using NzbDrone.Core.Download;
using NzbDrone.Core.LanguageSlots;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.MediaFiles.MovieImport.Specifications
{
    // Movies with several wanted languages: a file is only imported when it fills an empty language slot
    // or replaces a file, not when its slots already have files that are at least as good.
    public class LanguageSlotUpgradeSpecification : IImportDecisionEngineSpecification
    {
        private readonly ILanguageSlotService _languageSlotService;
        private readonly Logger _logger;

        public LanguageSlotUpgradeSpecification(ILanguageSlotService languageSlotService, Logger logger)
        {
            _languageSlotService = languageSlotService;
            _logger = logger;
        }

        public ImportSpecDecision IsSatisfiedBy(LocalMovie localMovie, DownloadClientItem downloadClientItem)
        {
            var movie = localMovie.Movie;

            if (movie == null || !movie.IsMultiLanguage() || movie.MovieFileId == 0)
            {
                return ImportSpecDecision.Accept();
            }

            if (_languageSlotService.IsRedundant(localMovie))
            {
                _logger.Debug("Language slot(s) of {0} already have files that are at least as good, skipping", localMovie.Path);

                return ImportSpecDecision.Reject(ImportRejectionReason.NotQualityUpgrade, "Not an upgrade for the language slot(s) of this file");
            }

            return ImportSpecDecision.Accept();
        }
    }
}
