import { describe, expect, it } from 'vitest';

import {
  booleanSettingValue,
  humanizeSettingName,
  isBooleanSetting,
  isSettingOn,
} from './settingPresentation';

describe('humanizeSettingName', () => {
  it('drops the section prefix from an upper snake key', () => {
    expect(humanizeSettingName('POWER_OFFICE_CREATE_PROJECTS', 'PowerOffice')).toBe(
      'Create projects'
    );
  });

  it('keeps the key whole when the section is not its prefix', () => {
    expect(humanizeSettingName('POWER_OFFICE_APP_KEY', 'Billing')).toBe('Power office app key');
  });

  it('keeps a key that is only the section prefix', () => {
    expect(humanizeSettingName('POWER_OFFICE', 'PowerOffice')).toBe('Power office');
  });

  it('uses the property of a type-qualified key', () => {
    expect(humanizeSettingName('OrganizationSmtpSettings.FromAddress', 'SMTP')).toBe(
      'From address'
    );
  });

  it('returns the name when there is nothing to humanize', () => {
    expect(humanizeSettingName('', null)).toBe('');
  });
});

describe('isBooleanSetting', () => {
  it('accepts the Boolean type', () => {
    expect(isBooleanSetting({ type: 'Boolean' })).toBe(true);
  });

  it('accepts allowed values of exactly true and false, in any order or case', () => {
    expect(isBooleanSetting({ type: 'String', allowedValues: ['True', 'false'] })).toBe(true);
  });

  it('rejects other allowed values', () => {
    expect(isBooleanSetting({ type: 'String', allowedValues: ['Production', 'Demo'] })).toBe(false);
    expect(isBooleanSetting({ type: 'String', allowedValues: ['true', 'false', 'auto'] })).toBe(
      false
    );
    expect(isBooleanSetting({ type: 'String' })).toBe(false);
  });
});

describe('isSettingOn', () => {
  it('reads true in any case and anything else as off', () => {
    expect(isSettingOn('True')).toBe(true);
    expect(isSettingOn('false')).toBe(false);
    expect(isSettingOn(undefined)).toBe(false);
  });
});

describe('booleanSettingValue', () => {
  it('stores the casing the setting allows', () => {
    expect(booleanSettingValue({ allowedValues: ['True', 'False'] }, true)).toBe('True');
  });

  it('falls back to lower case', () => {
    expect(booleanSettingValue({}, false)).toBe('false');
  });
});
