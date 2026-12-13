import React, { useCallback, useMemo } from 'react';
import { useSelector } from 'react-redux';
import FormInputGroup from 'Components/Form/FormInputGroup';
import { inputTypes } from 'Helpers/Props';
import Language from 'Language/Language';
import createLanguagesSelector from 'Store/Selectors/createLanguagesSelector';
import { InputChanged } from 'typings/inputs';
import { Failure } from 'typings/pending';

interface WantedLanguagesInputProps {
  name: string;
  value: Language[];
  helpText?: string;
  errors?: Failure[];
  warnings?: Failure[];
  onChange: (change: InputChanged<Language[]>) => void;
}

// Multi select of the movie's wanted languages; Original resolves to the movie's original language.
function WantedLanguagesInput({
  name,
  value,
  onChange,
  ...otherProps
}: WantedLanguagesInputProps) {
  const { items } = useSelector(createLanguagesSelector());

  const values = useMemo(() => {
    return items
      .filter((language) => language.id !== 0)
      .map((language) => ({ key: language.id, value: language.name }));
  }, [items]);

  const selectedIds = useMemo(
    () => (value ?? []).map((language) => language.id),
    [value]
  );

  const handleChange = useCallback(
    ({ value: ids }: InputChanged<number | number[]>) => {
      const languages = (Array.isArray(ids) ? ids : [ids])
        .map((id) => items.find((language) => language.id === id))
        .filter((language): language is Language => !!language)
        .map(({ id, name: languageName }) => ({ id, name: languageName }));

      onChange({ name, value: languages });
    },
    [name, items, onChange]
  );

  return (
    <FormInputGroup
      {...otherProps}
      type={inputTypes.LANGUAGE_SELECT}
      name={name}
      // The language select is a multi select when given an array of ids
      value={selectedIds as unknown as number}
      values={values}
      onChange={
        handleChange as unknown as (change: InputChanged<number>) => void
      }
    />
  );
}

export default WantedLanguagesInput;
