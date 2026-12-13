using System.Collections.Generic;
using System.Linq;
using Dapper;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.LanguageSlots;
using NzbDrone.Core.Movies;

namespace NzbDrone.Core.Housekeeping.Housekeepers
{
    public class CleanupOrphanedMovieFiles : IHousekeepingTask
    {
        private readonly IMainDatabase _database;
        private readonly IMovieRepository _movieRepository;

        public CleanupOrphanedMovieFiles(IMainDatabase database, IMovieRepository movieRepository)
        {
            _database = database;
            _movieRepository = movieRepository;
        }

        public void Clean()
        {
            // Movies with several wanted languages keep additional files linked through MovieFiles.MovieId
            var multiLanguageMovieIds = (_movieRepository.GetWithWantedLanguages() ?? new List<Movie>())
                                                        .Where(m => m.IsMultiLanguage())
                                                        .Select(m => m.Id)
                                                        .ToList();

            using var mapper = _database.OpenConnection();

            if (multiLanguageMovieIds.Any())
            {
                mapper.Execute(@"DELETE FROM ""MovieFiles""
                                 WHERE ""Id"" IN (
                                 SELECT ""MovieFiles"".""Id"" FROM ""MovieFiles""
                                 LEFT OUTER JOIN ""Movies""
                                 ON ""MovieFiles"".""Id"" = ""Movies"".""MovieFileId""
                                 WHERE ""Movies"".""Id"" IS NULL
                                 AND ""MovieFiles"".""MovieId"" NOT IN (" + string.Join(",", multiLanguageMovieIds) + "))");

                return;
            }

            mapper.Execute(@"DELETE FROM ""MovieFiles""
                             WHERE ""Id"" IN (
                             SELECT ""MovieFiles"".""Id"" FROM ""MovieFiles""
                             LEFT OUTER JOIN ""Movies""
                             ON ""MovieFiles"".""Id"" = ""Movies"".""MovieFileId""
                             WHERE ""Movies"".""Id"" IS NULL)");
        }
    }
}
