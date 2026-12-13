using System.Collections.Generic;
using System.Linq;
using NLog;
using NzbDrone.Core.Languages;
using NzbDrone.Core.LanguageSlots;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.DecisionEngine.Specifications
{
    // Only active for movies with two or more wanted languages: a release has to fill at least one language slot.
    public class WantedLanguagesSpecification : IDownloadDecisionEngineSpecification
    {
        private readonly Logger _logger;

        public WantedLanguagesSpecification(Logger logger)
        {
            _logger = logger;
        }

        public SpecificationPriority Priority => SpecificationPriority.Default;
        public RejectionType Type => RejectionType.Permanent;

        public DownloadSpecDecision IsSatisfiedBy(RemoteMovie subject, ReleaseDecisionInformation information)
        {
            var movie = subject.Movie;

            if (movie == null || !movie.IsMultiLanguage())
            {
                return DownloadSpecDecision.Accept();
            }

            var slots = LanguageSlotHelper.GetSlots(movie, subject.Languages);

            if (!slots.Any())
            {
                var wanted = string.Join(", ", LanguageSlotHelper.GetWantedLanguages(movie));
                var languages = string.Join(", ", subject.Languages ?? new List<Language>());

                _logger.Debug("Release languages {0} do not match any wanted language ({1}), rejecting.", languages, wanted);

                return DownloadSpecDecision.Reject(DownloadRejectionReason.WantedLanguageNotMatched, "Release languages ({0}) do not match any wanted language ({1})", languages, wanted);
            }

            return DownloadSpecDecision.Accept();
        }
    }
}
