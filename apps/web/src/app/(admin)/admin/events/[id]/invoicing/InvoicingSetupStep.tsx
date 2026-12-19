'use client';

import { useLocale, useTranslations } from 'next-intl';

import { formatPrice } from '@eventuras/core/currency';
import { Badge } from '@eventuras/ratio-ui/core/Badge';
import { Heading } from '@eventuras/ratio-ui/core/Heading';
import { Panel } from '@eventuras/ratio-ui/core/Panel';
import { Table } from '@eventuras/ratio-ui/core/Table';
import { Text } from '@eventuras/ratio-ui/core/Text';
import { Stack } from '@eventuras/ratio-ui/layout/Stack';

import type { EventInvoicingSetupDto } from '@/lib/eventuras-sdk';

import {
  productBadge,
  productKey,
  projectBadge,
  projectNote,
  type StateBadge,
} from './invoicingSetup';

/** The accounting system's name, e.g. PowerOffice, or a generic word for it. */
function useProviderName(setup: EventInvoicingSetupDto | null) {
  const t = useTranslations('admin.economy.invoicing.setup');
  return setup?.provider || t('accountingSystem');
}

/** One line above the wizard when the setup is in order. */
export function InvoicingSetupNote({ setup }: Readonly<{ setup: EventInvoicingSetupDto }>) {
  const t = useTranslations('admin.economy.invoicing.setup');
  const provider = useProviderName(setup);
  const note = projectNote(setup.project);
  const project = (() => {
    switch (note.kind) {
      case 'code':
        return t('projectCode', { code: note.code });
      case 'disabled':
        return t('projectsDisabled');
      case 'unavailable':
        return note.message ?? t('projectUnavailable');
      default:
        return null;
    }
  })();

  return (
    <Text>
      {t('ready', { provider })}
      {project && ` · ${project}`}
    </Text>
  );
}

type InvoicingSetupStepProps = {
  setup: EventInvoicingSetupDto | null;
  /** Why the setup could not be checked or created. */
  error: string | null;
};

/** What the event needs in the accounting system, and what will be created. */
export function InvoicingSetupStep({ setup, error }: Readonly<InvoicingSetupStepProps>) {
  const t = useTranslations('admin.economy.invoicing.setup');
  const locale = useLocale();
  const provider = useProviderName(setup);
  const project = setup?.project;
  const products = setup?.products ?? [];

  return (
    <Stack gap="md">
      <Heading as="h3" size="sm">
        {t('title', { provider })}
      </Heading>
      {error && (
        <Panel status="error" accent="flush">
          <p>{error}</p>
        </Panel>
      )}
      {setup && <Text>{t('intro', { provider })}</Text>}

      {project && (
        <section aria-labelledby="invoicing-setup-project">
          <Heading as="h4" size="sm" id="invoicing-setup-project">
            {t('project')}
          </Heading>
          <Text>
            {[project.code, project.name].filter(Boolean).join(' · ') || t('noProjectCode')}{' '}
            <StateLabel badge={projectBadge(project.state)} />
          </Text>
          {project.message && <Text>{project.message}</Text>}
        </section>
      )}

      {products.length > 0 && (
        <div className="overflow-x-auto">
          <Table>
            <Table.Caption>{t('products')}</Table.Caption>
            <Table.Header>
              <Table.Row>
                <Table.HeadCell scope="col">{t('code')}</Table.HeadCell>
                <Table.HeadCell scope="col">{t('name')}</Table.HeadCell>
                <Table.HeadCell scope="col" className="text-right">
                  {t('price')}
                </Table.HeadCell>
                <Table.HeadCell scope="col" className="text-right">
                  {t('vat')}
                </Table.HeadCell>
                <Table.HeadCell scope="col">{t('salesAccount')}</Table.HeadCell>
                <Table.HeadCell scope="col">{t('state')}</Table.HeadCell>
              </Table.Row>
            </Table.Header>
            <Table.Body>
              {products.map(product => (
                <Table.Row key={productKey(product)}>
                  <Table.Cell className="whitespace-nowrap">{product.code}</Table.Cell>
                  <Table.Cell>
                    {product.name}
                    {product.message && <Text>{product.message}</Text>}
                  </Table.Cell>
                  <Table.Cell className="text-right tabular-nums whitespace-nowrap">
                    {formatPrice(product.price ?? 0, undefined, locale)}
                  </Table.Cell>
                  <Table.Cell className="text-right tabular-nums">
                    {product.vatPercent ?? 0} %
                  </Table.Cell>
                  <Table.Cell className="tabular-nums">{product.salesAccount ?? '–'}</Table.Cell>
                  <Table.Cell>
                    <StateLabel badge={productBadge(product.state)} />
                  </Table.Cell>
                </Table.Row>
              ))}
            </Table.Body>
          </Table>
        </div>
      )}
    </Stack>
  );
}

function StateLabel({ badge }: Readonly<{ badge: StateBadge | null }>) {
  const t = useTranslations('admin.economy.invoicing.setup.states');
  if (!badge) return null;
  return (
    <Badge variant="soft" status={badge.status}>
      {t(badge.key)}
    </Badge>
  );
}
