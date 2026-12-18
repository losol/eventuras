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

type EditorProps = Readonly<{
  setting: OrganizationSettingDto;
  label: string;
  secret: boolean;
  isSet: boolean;
}>;

/** Saves one setting with toast feedback; resolves true on success. */
function useSaveSetting(name: string) {
  const t = useTranslations('admin.system.settings');
  const toast = useToast();
  const [saving, setSaving] = useState(false);

  const save = async (next: string) => {
    setSaving(true);
    const result = await updateOrganizationSetting(name, next);
    setSaving(false);
    if (!result.success) {
      toast.error(result.error.message);
      return false;
    }
    toast.success(t('saved'));
    return true;
  };

  return { save, saving };
}

/**
 * Edits one organization setting. A secret is write-only: the page shows whether it
 * is set and takes a new value, but never has the current one to show.
 * A true/false setting is a switch that saves when flipped.
 */
export function SettingEditor(props: EditorProps) {
  const { setting, secret } = props;
  if (!secret && isBooleanSetting(setting)) return <BooleanSetting {...props} />;
  if (setting.allowedValues?.length) return <ChoiceSetting {...props} />;
  return <TextSetting {...props} />;
}

function BooleanSetting({ setting, label }: EditorProps) {
  const { save, saving } = useSaveSetting(setting.name ?? '');
  const [on, setOn] = useState(() => isSettingOn(setting.value));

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

function ChoiceSetting({ setting, label }: EditorProps) {
  const t = useTranslations('admin.system.settings');
  const { save, saving } = useSaveSetting(setting.name ?? '');

  return (
    <Select
      aria-label={label}
      size="sm"
      isDisabled={saving}
      value={setting.value ?? ''}
      placeholder={t('choose')}
      options={(setting.allowedValues ?? []).map(v => ({ value: v, label: v }))}
      onChange={next => next && next !== setting.value && void save(next)}
    />
  );
}

function TextSetting(props: EditorProps) {
  const [editing, setEditing] = useState(false);
  return editing ? (
    <TextSettingForm {...props} onClose={() => setEditing(false)} />
  ) : (
    <TextSettingValue {...props} onEdit={() => setEditing(true)} />
  );
}

/** The stored value, or for a secret only whether one is set. */
function TextSettingValue({
  setting,
  secret,
  isSet,
  onEdit,
}: EditorProps & { onEdit: () => void }) {
  const t = useTranslations('admin.system.settings');
  let editLabel = t('edit');
  if (secret) editLabel = t(isSet ? 'replace' : 'setValue');

  return (
    <span className="flex flex-wrap items-center gap-2">
      {secret && (
        <Badge variant="subtle" status="info">
          {t('secret')}
        </Badge>
      )}
      {!secret && isSet ? (
        <span className="font-mono text-xs break-words">{setting.value}</span>
      ) : (
        <Badge variant="subtle" status={isSet ? 'success' : 'neutral'}>
          {t(isSet ? 'set' : 'notSet')}
        </Badge>
      )}
      <Button variant="secondary" size="sm" onClick={onEdit}>
        {editLabel}
      </Button>
    </span>
  );
}

/** A secret starts empty; anything else starts from its stored value. */
function TextSettingForm({
  setting,
  label,
  secret,
  onClose,
}: EditorProps & { onClose: () => void }) {
  const t = useTranslations('admin.system.settings');
  const name = setting.name ?? '';
  const { save, saving } = useSaveSetting(name);
  const [value, setValue] = useState(secret ? '' : (setting.value ?? ''));

  return (
    <form
      className="flex flex-wrap items-center gap-2"
      onSubmit={async e => {
        e.preventDefault();
        if (await save(value)) onClose();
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
      <Button type="button" variant="secondary" size="sm" disabled={saving} onClick={onClose}>
        {t('cancel')}
      </Button>
    </form>
  );
}
