import React from 'react';
import Alert from 'Components/Alert';
import { kinds } from 'Helpers/Props';
import useMovie from 'Movie/useMovie';
import { keepsFilePerLanguage } from 'Movie/WantedLanguages/getWantedLanguages';
import translate from 'Utilities/String/translate';
import MovieFileEditorTableContentConnector from './MovieFileEditorTableContentConnector';
import styles from './MovieFileEditorTable.css';

interface MovieFileEditorTableProps {
  movieId: number;
}

function MovieFileEditorTable(props: MovieFileEditorTableProps) {
  const { movieId } = props;
  const movie = useMovie(movieId);

  const missingLanguages =
    movie && keepsFilePerLanguage(movie) ? movie.missingLanguages ?? [] : [];

  return (
    <div className={styles.container}>
      {missingLanguages.length ? (
        <Alert kind={kinds.WARNING}>
          {translate('MissingLanguagesList', {
            languages: missingLanguages
              .map((language) => language.name)
              .join(', '),
          })}
        </Alert>
      ) : null}

      <MovieFileEditorTableContentConnector movieId={movieId} />
    </div>
  );
}

export default MovieFileEditorTable;
