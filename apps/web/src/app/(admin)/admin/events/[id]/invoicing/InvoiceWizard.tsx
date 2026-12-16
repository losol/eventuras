'use client';

import { useState } from 'react';
import { useTranslations } from 'next-intl';

import { Logger } from '@eventuras/logger';
import { Button } from '@eventuras/ratio-ui/core/Button';
import { Text } from '@eventuras/ratio-ui/core/Text';
import { Checkbox, CheckBoxLabel, RadioGroup, Switch } from '@eventuras/ratio-ui/forms';
import { Drawer } from '@eventuras/ratio-ui/layout/Drawer';
import { Stack } from '@eventuras/ratio-ui/layout/Stack';
import { useToast } from '@eventuras/ratio-ui/toast';

import { InvoicePreviewDto, OrderDto } from '@/lib/eventuras-sdk';
import { showInvoiceFeedback } from '@/lib/invoice-feedback';
import { getPaymentMethodLabel } from '@/lib/paymentMethod';

import {
  defaultChoices,
  FieldChoice,
  FieldChoices,
  fieldsToUpdate,
  isFilledIn,
  overwriteAll,
} from './customerFieldChoices';
import { getInvoiceableOrders, previewInvoice, sendInvoice } from './invoicingActions';

const logger = Logger.create({
  namespace: 'web:admin:invoicing',
  context: { component: 'InvoiceWizard' },
});

type Outcome = 'sent' | 'skipped' | 'failed';

const payerOf = (order: OrderDto) =>
  order.registration?.customerName ?? order.user?.name ?? `#${order.orderId}`;

export function InvoiceWizard({ eventId }: Readonly<{ eventId: number }>) {
  const t = useTranslations('admin.economy.invoicing');
  const toast = useToast();

  const [isOpen, setIsOpen] = useState(false);
  const [orders, setOrders] = useState<OrderDto[] | null>(null);
  const [selected, setSelected] = useState<Set<number>>(new Set());
  const [queue, setQueue] = useState<OrderDto[]>([]);
  const [index, setIndex] = useState(0);
  const [preview, setPreview] = useState<InvoicePreviewDto | null>(null);
  const [choices, setChoices] = useState<FieldChoices>({});
  const [overwrite, setOverwrite] = useState(false);
  const [busy, setBusy] = useState(false);
  const [outcomes, setOutcomes] = useState<Record<number, Outcome>>({});

  const current = queue[index];
  const step = (() => {
    if (orders === null) return 'loading';
    if (queue.length === 0) return 'select';
    return current ? 'review' : 'done';
  })();

  const open = async () => {
    setIsOpen(true);
    setOrders(null);
    setQueue([]);
    setIndex(0);
    setOutcomes({});
    const result = await getInvoiceableOrders(eventId);
    if (!result.success) {
      toast.error(result.error.message);
      setOrders([]);
      return;
    }
    setOrders(result.data);
    setSelected(new Set(result.data.map(o => o.orderId!)));
  };

  const loadPreview = async (order: OrderDto | undefined) => {
    setPreview(null);
    setOverwrite(false);
    if (!order) return;
    const result = await previewInvoice(order.orderId!);
    if (!result.success) {
      toast.error(result.error.message);
      return;
    }
    setPreview(result.data);
    setChoices(defaultChoices(result.data.fields ?? []));
  };

  const start = () => {
    const chosen = (orders ?? []).filter(o => selected.has(o.orderId!));
    setQueue(chosen);
    setIndex(0);
    void loadPreview(chosen[0]);
  };

  const next = (order: OrderDto, outcome: Outcome) => {
    setOutcomes(o => ({ ...o, [order.orderId!]: outcome }));
    setIndex(index + 1);
    void loadPreview(queue[index + 1]);
  };

  const send = async (order: OrderDto) => {
    setBusy(true);
    const result = await sendInvoice(eventId, order.orderId!, fieldsToUpdate(choices));
    setBusy(false);
    if (!result.success) {
      logger.error({ orderId: order.orderId, error: result.error }, 'Failed to send invoice');
      toast.error(t('sendFailed'));
      next(order, 'failed');
      return;
    }
    showInvoiceFeedback(toast, result.data);
    next(order, 'sent');
  };

  const fields = preview?.fields ?? [];
  const count = (outcome: Outcome) => Object.values(outcomes).filter(o => o === outcome).length;

  return (
    <>
      <Button variant="primary" onClick={open} testId="invoice-wizard-open">
        {t('open')}
      </Button>
      <Drawer isOpen={isOpen} onClose={() => setIsOpen(false)} size="lg">
        <Drawer.Header as="h2">{t('title')}</Drawer.Header>
        <Drawer.Body>
          {step === 'loading' && <Text>{t('loading')}</Text>}

          {step === 'select' && orders?.length === 0 && <Text>{t('nothingToInvoice')}</Text>}

          {step === 'select' && orders && orders.length > 0 && (
            <Stack gap="sm">
              <Text>{t('selectIntro')}</Text>
              <Checkbox
                id="invoice-select-all"
                checked={selected.size === orders.length}
                onChange={e =>
                  setSelected(e.target.checked ? new Set(orders.map(o => o.orderId!)) : new Set())
                }
              >
                <CheckBoxLabel>{t('selectAll', { count: orders.length })}</CheckBoxLabel>
              </Checkbox>
              {orders.map(order => (
                <Checkbox
                  key={order.orderId}
                  id={`invoice-order-${order.orderId}`}
                  checked={selected.has(order.orderId!)}
                  onChange={e => {
                    const nextSelected = new Set(selected);
                    if (e.target.checked) nextSelected.add(order.orderId!);
                    else nextSelected.delete(order.orderId!);
                    setSelected(nextSelected);
                  }}
                >
                  <CheckBoxLabel>
                    {payerOf(order)} · #{order.orderId} ·{' '}
                    {getPaymentMethodLabel(order.paymentMethod)}
                  </CheckBoxLabel>
                </Checkbox>
              ))}
            </Stack>
          )}

          {step === 'review' && current && (
            <Stack gap="md">
              <Text>
                {t('progress', { current: index + 1, total: queue.length })}: {payerOf(current)} · #
                {current.orderId}
              </Text>
              {!preview && <Text>{t('lookingUp')}</Text>}
              {preview && !preview.supportsCustomers && <Text>{t('noCustomers')}</Text>}
              {preview?.supportsCustomers && !preview.customerExists && (
                <Text>{t('newCustomer')}</Text>
              )}
              {preview?.customerExists && fields.length === 0 && <Text>{t('noDifferences')}</Text>}
              {preview?.customerExists && fields.length > 0 && (
                <>
                  <Switch
                    isSelected={overwrite}
                    onChange={value => {
                      setOverwrite(value);
                      setChoices(value ? overwriteAll(fields) : defaultChoices(fields));
                    }}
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
                                name={`choice-${f.field}`}
                                value={choices[f.field!] ?? 'keep'}
                                disabled={overwrite}
                                onChange={value => setChoices(c => ({ ...c, [f.field!]: value }))}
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
              )}
            </Stack>
          )}

          {step === 'done' && (
            <Text>
              {t('summary', {
                sent: count('sent'),
                skipped: count('skipped'),
                failed: count('failed'),
              })}
            </Text>
          )}
        </Drawer.Body>
        <Drawer.Footer>
          {step === 'select' && (
            <Button variant="primary" disabled={selected.size === 0} onClick={start}>
              {t('start', { count: selected.size })}
            </Button>
          )}
          {step === 'review' && current && (
            <>
              <Button variant="primary" disabled={!preview || busy} onClick={() => send(current)}>
                {t('send')}
              </Button>
              <Button variant="secondary" disabled={busy} onClick={() => next(current, 'skipped')}>
                {t('skip')}
              </Button>
            </>
          )}
          {step === 'done' && (
            <Button variant="primary" onClick={() => setIsOpen(false)}>
              {t('close')}
            </Button>
          )}
        </Drawer.Footer>
      </Drawer>
    </>
  );
}
