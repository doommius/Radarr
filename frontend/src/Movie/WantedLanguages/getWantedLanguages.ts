import Language from 'Language/Language';

interface MovieLanguages {
  wantedLanguages?: Language[];
  originalLanguage?: Language;
}

// Wanted languages with "Original" shown as the movie's original language
export function getWantedLanguages(movie: MovieLanguages): Language[] {
  const { wantedLanguages = [], originalLanguage } = movie;

  const resolved = wantedLanguages
    .map((language) =>
      language.id === -2 && originalLanguage ? originalLanguage : language
    )
    .filter((language) => language.id > 0);

  return resolved.filter(
    (language, index) =>
      resolved.findIndex((l) => l.id === language.id) === index
  );
}

// Two or more wanted languages keep one file per language
export function keepsFilePerLanguage(movie: MovieLanguages): boolean {
  return getWantedLanguages(movie).length > 1;
}

export function getWantedLanguageNames(movie: MovieLanguages): string {
  return getWantedLanguages(movie)
    .map((language) => language.name)
    .join(', ');
}
