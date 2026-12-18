'use client';

import { Dialog, DialogTrigger, Popover } from 'react-aria-components';
import { useTranslations } from 'next-intl';

import { ActionButton } from '@eventuras/ratio-ui/core/ActionButton';
import { CopyButton } from '@eventuras/ratio-ui/core/CopyButton';
import { Info } from '@eventuras/ratio-ui/icons';

/**
 * An info button beside a setting's label. It opens a popover with the API's
 * description and the setting key, so neither takes a line in the list.
 */
export function SettingInfo({
  label,
  name,
  description,
}: Readonly<{ label: string; name: string; description?: string | null }>) {
  const t = useTranslations('admin.system.settings');

  return (
    <DialogTrigger>
      <ActionButton variant="ghost" size="sm" aria-label={t('about', { label })}>
        <Info size={16} aria-hidden="true" />
      </ActionButton>
      <Popover
        placement="bottom start"
        className="max-w-sm rounded-lg border border-border-1 bg-card p-3 text-sm shadow-(--popover-shadow)"
      >
        <Dialog aria-label={label} className="space-y-2 outline-hidden">
          {description && <p>{description}</p>}
          <p className="flex items-center gap-2">
            <code className="font-mono text-xs break-all text-(--text-muted)">{name}</code>
            <CopyButton value={name} size="sm" aria-label={t('copyKey')} />
          </p>
        </Dialog>
      </Popover>
    </DialogTrigger>
  );
}
