'use client';

import { useState } from 'react';
import { useTranslations } from 'next-intl';

import { Badge } from '@eventuras/ratio-ui/core/Badge';
import { Button } from '@eventuras/ratio-ui/core/Button';
import { Input, Select, Switch } from '@eventuras/ratio-ui/forms';
import { useToast } from '@eventuras/ratio-ui/toast';

import type { OrganizationSettingDto } from '@/lib/eventuras-sdk';

import { updateOrganizationSetting } from './organizationSettingsActions';
import { booleanSettingValue, isBooleanSetting, isSettingOn } from './settingPresentation';

const inputTypes: Partial<Record<string, string>> = {
  Number: 'number',
  Url: 'url',
  Email: 'email',
};
const inputType = (type: OrganizationSettingDto['type']) => inputTypes[type ?? ''] ?? 'text';

/**
 * Edits one organization setting. A secret is write-only: the page shows whether it
 * is set and takes a new value, but never has the current one to show.
 * A true/false setting is a switch that saves when flipped.
 */
export function SettingEditor({
  setting,
  label,
  secret,
  isSet,
}: Readonly<{ setting: OrganizationSettingDto; label: string; secret: boolean; isSet: boolean }>) {
  const t = useTranslations('admin.system.settings');
  const toast = useToast();
  const [editing, setEditing] = useState(false);
  const [value, setValue] = useState('');
  const [saving, setSaving] = useState(false);
  const [on, setOn] = useState(() => isSettingOn(setting.value));
  const name = setting.name ?? '';

  const save = async (next: string) => {
    setSaving(true);
    const result = await updateOrganizationSetting(name, next);
    setSaving(false);
    if (!result.success) {
      toast.error(result.error.message);
      return false;
    }
    toast.success(t('saved'));
    setValue('');
    setEditing(false);
    return true;
  };

  const status = (
    <Badge variant="subtle" status={isSet ? 'success' : 'neutral'}>
      {t(isSet ? 'set' : 'notSet')}
    </Badge>
  );

  if (!secret && isBooleanSetting(setting)) {
    return (
      <Switch
        size="sm"
        aria-label={label}
        isSelected={on}
        isDisabled={saving}
        onChange={async next => {
          setOn(next);
          if (!(await save(booleanSettingValue(setting, next)))) setOn(!next);
        }}
      />
    );
  }

  if (setting.allowedValues?.length) {
    return (
      <Select
        aria-label={label}
        size="sm"
        isDisabled={saving}
        value={setting.value ?? ''}
        placeholder={t('choose')}
        options={setting.allowedValues.map(v => ({ value: v, label: v }))}
        onChange={next => next && next !== setting.value && void save(next)}
      />
    );
  }

  if (!editing) {
    let editLabel = t('edit');
    if (secret) editLabel = t(isSet ? 'replace' : 'setValue');

    return (
      <span className="flex flex-wrap items-center gap-2">
        {secret && (
          <Badge variant="subtle" status="info">
            {t('secret')}
          </Badge>
        )}
        {secret || !isSet ? (
          status
        ) : (
          <span className="font-mono text-xs break-words">{setting.value}</span>
        )}
        <Button
          variant="secondary"
          size="sm"
          onClick={() => {
            setValue(secret ? '' : (setting.value ?? ''));
            setEditing(true);
          }}
        >
          {editLabel}
        </Button>
      </span>
    );
  }

  return (
    <form
      className="flex flex-wrap items-center gap-2"
      onSubmit={e => {
        e.preventDefault();
        void save(value);
      }}
    >
      <Input
        aria-label={label}
        name={name}
        type={secret ? 'password' : inputType(setting.type)}
        autoComplete={secret ? 'new-password' : 'off'}
        value={value}
        onChange={e => setValue(e.target.value)}
        placeholder={secret ? t('newValue') : undefined}
        autoFocus
      />
      <Button type="submit" size="sm" disabled={saving || (secret && value.trim() === '')}>
        {t('save')}
      </Button>
      <Button
        type="button"
        variant="secondary"
        size="sm"
        disabled={saving}
        onClick={() => {
          setValue('');
          setEditing(false);
        }}
      >
        {t('cancel')}
      </Button>
    </form>
  );
}
