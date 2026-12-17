import type {
  CustomerField,
  CustomerFieldDifferenceDto,
  InvoicePreviewDto,
} from '@/lib/eventuras-sdk';

export type FieldChoice = 'keep' | 'update';
export type FieldChoices = Partial<Record<CustomerField, FieldChoice>>;

/** Empty in the accounting system: always filled in, so there is nothing to choose. */
export const isFilledIn = (difference: CustomerFieldDifferenceDto): boolean =>
  !difference.accountingValue;

/** The choices the default rules would make. */
export function defaultChoices(fields: CustomerFieldDifferenceDto[]): FieldChoices {
  return Object.fromEntries(
    fields.filter(f => f.field).map(f => [f.field, f.updatedByDefault ? 'update' : 'keep'] as const)
  );
}

/** Overwrite every differing field with the payer's details. */
export function overwriteAll(fields: CustomerFieldDifferenceDto[]): FieldChoices {
  return Object.fromEntries(fields.filter(f => f.field).map(f => [f.field, 'update'] as const));
}

/** The fields to send as customerFieldsToUpdate. */
export function fieldsToUpdate(choices: FieldChoices): CustomerField[] {
  return (Object.entries(choices) as [CustomerField, FieldChoice][])
    .filter(([, choice]) => choice === 'update')
    .map(([field]) => field);
}

/** An existing customer with a field that differs: someone has to choose before sending. */
export const needsReview = (preview: InvoicePreviewDto): boolean =>
  Boolean(preview.customerExists) && (preview.fields ?? []).some(f => !isFilledIn(f));
