import { getTranslations } from 'next-intl/server';

import { Heading } from '@eventuras/ratio-ui/core/Heading';
import { Panel } from '@eventuras/ratio-ui/core/Panel';

import {
  getV3OrganizationsByOrganizationIdSettings,
  type OrganizationSettingDto,
  OrganizationSettingSensitivity,
} from '@/lib/eventuras-sdk';
import { getOrganizationId } from '@/utils/organization';

import { SettingEditor } from './SettingEditor';
import { SettingInfo } from './SettingInfo';
import { humanizeSettingName } from './settingPresentation';

/** Credential-looking names, for an API old enough not to classify settings itself. */
const SECRET_NAME = /key|secret|token|password|pwd/i;

/**
 * The API classifies settings; the name check is a fallback for a deployment where
 * the web app is ahead of it. Without it a version skew would print a credential in
 * clear text — the failure this page exists to avoid.
 */
const isSecret = (setting: OrganizationSettingDto) => {
  if (setting.sensitivity) {
    return setting.sensitivity === OrganizationSettingSensitivity.SECRET;
  }
  return (
    SECRET_NAME.test(setting.name ?? '') && setting.type !== 'Number' && setting.type !== 'Boolean'
  );
};

/** An older API reports no isSet and still sends the value, so fall back to it. */
const isSet = (setting: OrganizationSettingDto) => setting.isSet ?? Boolean(setting.value);

/** Groups by section name; the empty key collects settings the API left unsectioned. */
const groupBySection = (settings: OrganizationSettingDto[]) => {
  const sections = new Map<string, OrganizationSettingDto[]>();
  for (const setting of settings) {
    const section = setting.section ?? '';
    const existing = sections.get(section);
    if (existing) {
      existing.push(setting);
    } else {
      sections.set(section, [setting]);
    }
  }
  return [...sections.entries()];
};

/**
 * The registered organization settings and whether each one is configured —
 * the integrations (SMTP, SendGrid, PowerOffice, Twilio) this installation talks to.
 */
export const OrganizationSettings = async () => {
  const t = await getTranslations();

  // getOrganizationId throws when ORGANIZATION_ID is unset — on a fresh install
  // that would take down the very page you opened to find out what is wrong.
  let organizationId: number;
  try {
    organizationId = getOrganizationId();
  } catch {
    return <Panel status="warning">{t('admin.system.settings.noOrganization')}</Panel>;
  }

  const response = await getV3OrganizationsByOrganizationIdSettings({ path: { organizationId } });

  if (response.error || !response.data) {
    return <Panel status="error">{t('admin.system.settings.error')}</Panel>;
  }
  if (response.data.length === 0) {
    return <Panel status="info">{t('admin.system.settings.empty')}</Panel>;
  }

  /** A translated label for a known setting, else one made from its key. */
  const labelFor = (setting: OrganizationSettingDto) => {
    const name = setting.name ?? '';
    const key = `admin.system.settings.labels.${name}`;
    return name && t.has(key) ? t(key) : humanizeSettingName(name, setting.section);
  };

  return (
    <>
      {groupBySection(response.data).map(([section, settings]) => (
        <section key={section || 'unsectioned'} className="mt-4 first:mt-0">
          <Heading as="h3">{section || t('admin.system.settings.otherSection')}</Heading>
          <ul className="divide-y divide-border-1">
            {settings.map((setting, index) => {
              const label = labelFor(setting);
              return (
                <li
                  key={setting.name ?? `${section}-${index}`}
                  className="grid items-center gap-x-4 gap-y-2 py-2 md:grid-cols-2"
                >
                  <span className="flex min-w-0 items-center gap-1">
                    <span className="font-medium">{label}</span>
                    <SettingInfo
                      label={label}
                      name={setting.name ?? ''}
                      description={setting.description}
                    />
                  </span>
                  <SettingEditor
                    setting={setting}
                    label={label}
                    secret={isSecret(setting)}
                    isSet={isSet(setting)}
                  />
                </li>
              );
            })}
          </ul>
        </section>
      ))}
    </>
  );
};
