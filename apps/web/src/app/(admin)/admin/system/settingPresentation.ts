import type { OrganizationSettingDto } from '@/lib/eventuras-sdk';

/** Splits `POWER_OFFICE_X`, `FromAddress` or `from-name` into words. */
const words = (text: string) =>
  text
    .replaceAll(/([a-z0-9])([A-Z])/g, '$1 $2')
    .split(/[\s_-]+/)
    .filter(Boolean);

/**
 * A readable label from a setting key, for settings without a translation:
 * `POWER_OFFICE_CREATE_PROJECTS` in section `PowerOffice` gives "Create projects",
 * `OrganizationSmtpSettings.FromAddress` gives "From address".
 */
export const humanizeSettingName = (name: string, section?: string | null): string => {
  let parts = words(name.slice(name.lastIndexOf('.') + 1));
  const prefix = words(section ?? '').map(word => word.toLowerCase());
  if (
    prefix.length > 0 &&
    parts.length > prefix.length &&
    prefix.every((word, index) => parts[index]?.toLowerCase() === word)
  ) {
    parts = parts.slice(prefix.length);
  }
  if (parts.length === 0) return name;
  const text = parts.join(' ').toLowerCase();
  return text.charAt(0).toUpperCase() + text.slice(1);
};

/** True for a Boolean setting, or one whose only allowed values are true and false. */
export const isBooleanSetting = (
  setting: Pick<OrganizationSettingDto, 'type' | 'allowedValues'>
) => {
  if (setting.type === 'Boolean') return true;
  const allowed = (setting.allowedValues ?? []).map(value => value.trim().toLowerCase()).sort();
  return allowed.length === 2 && allowed[0] === 'false' && allowed[1] === 'true';
};

export const isSettingOn = (value?: string | null) => value?.trim().toLowerCase() === 'true';

/** The value to store for on or off, in the casing the setting allows. */
export const booleanSettingValue = (
  setting: Pick<OrganizationSettingDto, 'allowedValues'>,
  on: boolean
): string => {
  const wanted = String(on);
  return setting.allowedValues?.find(value => value.trim().toLowerCase() === wanted) ?? wanted;
};
