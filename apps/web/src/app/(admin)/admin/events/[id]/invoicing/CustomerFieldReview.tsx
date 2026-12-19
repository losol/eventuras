'use client';

import { useTranslations } from 'next-intl';

import { RadioGroup, Switch } from '@eventuras/ratio-ui/forms';

import type { CustomerFieldDifferenceDto } from '@/lib/eventuras-sdk';

import {
  defaultChoices,
  type FieldChoice,
  FieldChoices,
  isFilledIn,
  overwriteAll,
} from './customerFieldChoices';

/** The accounting customer next to the payer, field by field, with keep or update for each. */
export function CustomerFieldReview({
  fields,
  choices,
  onChange,
  name = 'choice',
}: Readonly<{
  fields: CustomerFieldDifferenceDto[];
  choices: FieldChoices;
  onChange: (choices: FieldChoices) => void;
  /** Prefix for the radio group names; unique per review when several are on the page. */
  name?: string;
}>) {
  const t = useTranslations('admin.economy.invoicing');
  const choosable = fields.filter(f => !isFilledIn(f));
  const overwrite = choosable.length > 0 && choosable.every(f => choices[f.field!] === 'update');

  return (
    <>
      <Switch
        isSelected={overwrite}
        onChange={value => onChange(value ? overwriteAll(fields) : defaultChoices(fields))}
      >
        {t('overwriteAll')}
      </Switch>
      <table className="w-full text-left">
        <thead>
          <tr>
            <th scope="col">{t('field')}</th>
            <th scope="col">{t('accountingValue')}</th>
            <th scope="col">{t('eventurasValue')}</th>
            <th scope="col">{t('choice')}</th>
          </tr>
        </thead>
        <tbody>
          {fields.map(f => (
            <tr key={f.field}>
              <th scope="row">{t(`fields.${f.field}`)}</th>
              <td>{f.accountingValue ?? '–'}</td>
              <td>{f.eventurasValue ?? '–'}</td>
              <td>
                {isFilledIn(f) ? (
                  t('filledIn')
                ) : (
                  <RadioGroup<FieldChoice>
                    name={`${name}-${f.field}`}
                    value={choices[f.field!] ?? 'keep'}
                    onChange={value => onChange({ ...choices, [f.field!]: value })}
                    options={[
                      { value: 'keep', label: t('keep') },
                      { value: 'update', label: t('update') },
                    ]}
                  />
                )}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </>
  );
}
